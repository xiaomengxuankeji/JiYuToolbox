using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JiYuToolbox
{
    public partial class TeacherSimCore
    {
        void RemoteViewLoop(RemoteViewSession s)
        {
            TcpClient client = null;
            NetworkStream ns = null;
            try
            {
                client = new TcpClient();
                client.Connect(s.Sip, TCP_COMM_PORT);
                client.ReceiveTimeout = 1000;
                ns = client.GetStream();
                s.Client = client;
                s.Connected = true;

                byte[] hello = Concat(LE(UMSP_VERSION), LE(UMSP_SELECT_MAGIC), LE(8), LE(1), LE(DESK_CHANNEL));
                ns.Write(hello, 0, hello.Length);
                if (OnRemoteViewState != null) { try { OnRemoteViewState(s.Sip, true); } catch { } }
                Log("[远程查看] TCP 已连接 " + s.Sip + ":4806");

                byte[] buf = new byte[65536];
                byte[] stream = new byte[0];
                while (!s.Stop)
                {
                    int n;
                    try { n = ns.Read(buf, 0, buf.Length); }
                    catch { n = 0; }
                    if (n == 0)
                    {
                        if (s.Stop) break;
                        continue;
                    }
                    stream = Concat(stream, Slice(buf, 0, n));
                    while (stream.Length >= 12)
                    {
                        uint version = ReadU32(stream, 0);
                        uint magic = ReadU32(stream, 4);
                        int payloadLen = (int)ReadU32(stream, 8);
                        if (payloadLen > MAX_FRAME_SIZE + 0x10000) { stream = new byte[0]; break; }
                        int packetLen = 12 + payloadLen;
                        if (stream.Length < packetLen) break;
                        byte[] payload = Slice(stream, 12, packetLen - 12);
                        stream = Slice(stream, packetLen, stream.Length - packetLen);
                        if (magic != UMSP_DATA_MAGIC) continue;
                        if (payload.Length < 4) continue;
                        uint channel = ReadU32(payload, 0);
                        if (channel == DESK_CHANNEL) HandleRemoteFragment(s, Slice(payload, 4, payload.Length - 4));
                    }
                }
            }
            catch (Exception e)
            {
                if (!s.Stop) Log("[远程查看] " + s.Sip + " 接收结束：" + e.Message);
            }
            finally
            {
                try { if (ns != null) ns.Close(); } catch { }
                try { if (client != null) client.Close(); } catch { }
                lock (remoteLock)
                {
                    RemoteViewSession cur;
                    if (remoteViews.TryGetValue(s.Sip, out cur) && cur == s) remoteViews.Remove(s.Sip);
                }
                if (OnRemoteViewState != null) { try { OnRemoteViewState(s.Sip, false); } catch { } }
                Log("[远程查看] " + s.Sip + " 会话退出，共 " + s.FrameCount + " 帧");
            }
        }

        void HandleRemoteFragment(RemoteViewSession s, byte[] data)
        {
            if (data.Length < 12) return;
            uint frameSeq = ReadU32(data, 0);
            uint offset = ReadU32(data, 4);
            uint total = ReadU32(data, 8);
            byte[] fragment = Slice(data, 12, data.Length - 12);
            if (total < 1 || total > MAX_FRAME_SIZE) return;
            if (offset > total || fragment.Length > total - offset) return;
            byte[] frame;
            byte[] seen;
            int received;
            lock (s.Fragments)
            {
                if (!s.Fragments.TryGetValue(frameSeq, out frame))
                {
                    frame = new byte[total];
                    seen = new byte[total];
                    s.Fragments[frameSeq] = frame;
                    s.FragSeen[frameSeq] = seen;
                    s.FragReceived[frameSeq] = 0;
                    if (s.Fragments.Count > 4)
                    {
                        uint oldest = 0;
                        foreach (uint k in s.Fragments.Keys) { oldest = k; break; }
                        if (oldest != frameSeq)
                        {
                            s.Fragments.Remove(oldest);
                            s.FragSeen.Remove(oldest);
                            s.FragReceived.Remove(oldest);
                        }
                    }
                }
                seen = s.FragSeen[frameSeq];
                received = s.FragReceived[frameSeq];
                int end = (int)offset + fragment.Length;
                int newBytes = 0;
                for (int i = (int)offset; i < end; i++)
                    if (seen[i] == 0) { seen[i] = 1; newBytes++; }
                Buffer.BlockCopy(fragment, 0, frame, (int)offset, fragment.Length);
                received += newBytes;
                s.FragReceived[frameSeq] = received;
                if (received < total) return;
                s.Fragments.Remove(frameSeq);
                s.FragSeen.Remove(frameSeq);
                s.FragReceived.Remove(frameSeq);
            }
            HandleRemoteRecord(s, frame);
        }

        void HandleRemoteRecord(RemoteViewSession s, byte[] record)
        {
            if (record.Length < 64) return;
            uint magic = ReadU32(record, 0);
            byte[] payload = Slice(record, 64, record.Length - 64);

            int width = Math.Abs((int)ReadU32(record, 20) - (int)ReadU32(record, 12));
            int height = Math.Abs((int)ReadU32(record, 24) - (int)ReadU32(record, 16));
            if (width <= 0 || height <= 0) return;
            s.FrameCount++;
            if (magic == MAGIC_JPEG)
            {
                int soi = IndexOf(payload, new byte[] { 0xFF, 0xD8 });
                byte[] jpeg = soi >= 0 ? Slice(payload, soi, payload.Length - soi) : payload;
                if (OnRemoteFrame != null) { try { OnRemoteFrame(s.Sip, jpeg, width, height); } catch { } }
            }

        }

        byte[] BuildRemoteControlPayload(string sip, uint mode, int port)
        {
            byte[] payload = new byte[53];
            WriteU32(payload, 0, 53);
            WriteU32(payload, 4, 8);
            WriteU32(payload, 8, 0);
            WriteAscii(payload, 12, "MCMD");
            WriteU32(payload, 16, mode);
            WriteIp(payload, 20, sip);
            WriteU16(payload, 24, (ushort)port);
            return payload;
        }

        public bool StartRemoteControl(string sip)
        {
            RemoteViewSession view;
            lock (remoteLock) { remoteViews.TryGetValue(sip, out view); }
            if (view == null || !view.Connected)
            {
                Log("[远程控制] " + sip + " 屏幕通道未连接，请先远程查看");
                return false;
            }
            int port = new Random().Next(49152, 65535);
            var state = new RemoteControlState { Port = port, ReadyAt = DateTime.Now.AddMilliseconds(350) };
            try
            {
                state.Sock = new UdpClient(0);
                byte[] pkt = BuildComdPacketLegacy(0x80000010, BuildRemoteControlPayload(sip, 2, port), GUID_CMD);
                SendComdPacket(pkt, sip);
                lock (remoteControls)
                {
                    RemoteControlState old;
                    if (remoteControls.TryGetValue(sip, out old)) { try { old.Sock.Close(); } catch { } }
                    remoteControls[sip] = state;
                }
                if (OnRemoteControlState != null) { try { OnRemoteControlState(sip, true); } catch { } }
                Log("[远程控制] 已启动 -> " + sip + "，输入端口 " + port);
                return true;
            }
            catch (Exception e)
            {
                Log("[远程控制] 启动失败：" + e.Message);
                return false;
            }
        }

        public void StopRemoteControl(string sip)
        {
            RemoteControlState state;
            lock (remoteControls) { remoteControls.TryGetValue(sip, out state); }
            int port = state != null ? state.Port : 0;
            if (state != null)
            {
                lock (remoteControls) remoteControls.Remove(sip);
                try { state.Sock.Close(); } catch { }
            }
            try
            {
                byte[] pkt = BuildComdPacketLegacy(0x80000010, BuildRemoteControlPayload(sip, 1, port), GUID_CMD);
                SendComdPacket(pkt, sip);
            }
            catch { }
            if (OnRemoteControlState != null) { try { OnRemoteControlState(sip, false); } catch { } }
            Log("[远程控制] 已停止 -> " + sip);
        }

        public bool SendRemoteMouse(string sip, uint action, int x, int y, uint data = 0, uint swapped = 0)
        {
            RemoteControlState state;
            lock (remoteControls) { remoteControls.TryGetValue(sip, out state); }
            if (state == null) return false;
            if (DateTime.Now < state.ReadyAt) Thread.Sleep((int)(state.ReadyAt - DateTime.Now).TotalMilliseconds);
            byte[] payload = Concat(LE(action), LE(x), LE(y), LE(data), LE(swapped));
            return SendRemoteInput(sip, state, 1, payload);
        }

        public bool SendRemoteKey(string sip, ushort virtualKey, bool keyUp = false, bool extended = false)
        {
            RemoteControlState state;
            lock (remoteControls) { remoteControls.TryGetValue(sip, out state); }
            if (state == null) return false;
            if (DateTime.Now < state.ReadyAt) Thread.Sleep((int)(state.ReadyAt - DateTime.Now).TotalMilliseconds);
            ushort scanCode = (ushort)MapVirtualKey(virtualKey, 0);
            uint flags = (uint)((extended ? 1 : 0) | (keyUp ? 0x80 : 0));
            byte[] payload = Concat(LE(scanCode), LE(virtualKey), LE(flags), new byte[12]);
            return SendRemoteInput(sip, state, 16, payload);
        }

        bool SendRemoteInput(string sip, RemoteControlState state, uint kind, byte[] payload)
        {
            if (payload.Length != 20) return false;
            try
            {
                byte[] packet = Concat(LE(0x2321347C), LE(kind), payload);
                state.Sock.Send(packet, packet.Length, sip, state.Port);
                state.InputCount++;
                return true;
            }
            catch { return false; }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern uint MapVirtualKey(uint uCode, uint uMapType);

        static void WriteU32(byte[] b, int off, uint v) { BitConverter.GetBytes(v).CopyTo(b, off); }
        static void WriteU16(byte[] b, int off, ushort v) { BitConverter.GetBytes(v).CopyTo(b, off); }
        static void WriteIp(byte[] b, int off, string ip)
        {
            string[] parts = ip.Split('.');
            for (int i = 0; i < 4 && i < parts.Length; i++) b[off + i] = byte.Parse(parts[i]);
        }
        static void WriteAscii(byte[] b, int off, string s)
        {
            byte[] a = Encoding.ASCII.GetBytes(s);
            a.CopyTo(b, off);
        }
        static uint ReadU32(byte[] b, int off) { return BitConverter.ToUInt32(b, off); }
        static byte[] Slice(byte[] b, int off, int len)
        {
            if (off >= b.Length) return new byte[0];
            if (len <= 0) return new byte[0];
            if (off + len > b.Length) len = b.Length - off;
            byte[] r = new byte[len];
            Buffer.BlockCopy(b, off, r, 0, len);
            return r;
        }
        static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                bool ok = true;
                for (int j = 0; j < needle.Length; j++)
                    if (haystack[i + j] != needle[j]) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        void ClearState()
        {
            lock (studentsLock) Students.Clear();
            lock (previews) previews.Clear();
            lock (completedFrames) completedFrames.Clear();
            lock (previewRequested) previewRequested.Clear();
            lock (bsTimers)
            {
                foreach (var t in bsTimers.Values) try { t.Dispose(); } catch { }
                bsTimers.Clear();
            }
        }

        public static List<int> ScanChannels(int maxChannel = 10)
        {
            var result = new List<int>();
            string localIp = GetLocalIp();
            var rng = new Random();
            for (int ch = 1; ch <= maxChannel; ch++)
            {

                int delay = rng.Next(2000, 4000);
                Thread.Sleep(delay);

                string smcast = SESSION_MCAST_PREFIX + "." + (ch + 1) + ".1";
                int sport = SESSION_BASE_PORT + ch * SESSION_PORT_STRIDE;
                try
                {
                    using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
                        s.Bind(new IPEndPoint(IPAddress.Any, sport));
                        try
                        {
                            s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership,
                                new MulticastOption(IPAddress.Parse(smcast), IPAddress.Parse(localIp)));
                        }
                        catch { }
                        try { s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.Parse(localIp)); } catch { }

                        byte[] anno = Concat(LE(M_ANNO), LE(1));
                        try { s.SendTo(anno, new IPEndPoint(IPAddress.Parse(smcast), sport)); } catch { }

                        try
                        {

                            s.SendTo(BuildNancPacket(ch, localIp, Environment.MachineName),
                                new IPEndPoint(IPAddress.Parse(TEACHER_GROUP), TEACHER_PORT));
                            s.SendTo(anno, new IPEndPoint(IPAddress.Parse(TEACHER_GROUP), TEACHER_PORT));
                            s.SendTo(anno, new IPEndPoint(IPAddress.Parse(MCAST), PORT));
                        }
                        catch { }

                        s.ReceiveTimeout = 300;
                        byte[] buf = new byte[1024];
                        EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        DateTime end = DateTime.Now.AddMilliseconds(300);
                        while (DateTime.Now < end)
                        {
                            try
                            {
                                int n = s.ReceiveFrom(buf, ref ep);
                                if (n < 4) continue;
                                uint mag = R32(buf, 0);
                                if (mag == M_LOGI || mag == M_MESS || mag == M_KACA || mag == M_TRMC || mag == M_TRNT)
                                {
                                    result.Add(ch);
                                    break;
                                }
                                LearnRealTeacher(buf, n, ((IPEndPoint)ep).Address.ToString(), mag);
                            }
                            catch { break; }
                        }
                    }
                }
                catch { }
            }
            return result;
        }

        public static readonly string[] DefaultNetworks = new string[]
        {
            "194.168.12.52", "194.168.11.52"
        };

        public static bool HasLocalIp(string ip)
        {
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && ua.Address.ToString() == ip) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool AddSecondaryIp(string ip)
        {
            try
            {
                if (HasLocalIp(ip)) return true;
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    string desc = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("loopback") || desc.Contains("tap") || desc.Contains("tun")) continue;
                    string ifname = ni.Name;
                    var psi = new System.Diagnostics.ProcessStartInfo("netsh",
                        "interface ip add address \"" + ifname + "\" " + ip + " 255.255.255.0");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.Verb = "runas";
                    using (var p = System.Diagnostics.Process.Start(psi))
                    {
                        p.WaitForExit(8000);
                        return HasLocalIp(ip);
                    }
                }
            }
            catch { }
            return false;
        }

        public void Start()
        {
            if (Running) return;
            try
            {
                sock = CreateSocket(MCAST, PORT);
                sock2 = CreateSocket(SMCAST, SPORT);

                try
                {
                    sockSniff = CreateSocket(TEACHER_GROUP, TEACHER_PORT);
                    thSniff = new Thread(SniffLoop); thSniff.IsBackground = true; thSniff.Start();
                }
                catch (Exception ex) { Log("[启动] 4808 监听失败（仅影响嗅探真实教师）：" + ex.Message); }

                try
                {
                    sockDisc = CreateSocket(MCAST, DISC_PORT);
                    thDisc = new Thread(DiscRecvLoop); thDisc.IsBackground = true; thDisc.Start();
                }
                catch (Exception ex) { Log("[启动] 4988 发现端口监听失败（学生端班级列表将不可用，可能被本机学生端占用）：" + ex.Message); }
                Running = true;
                runningFlag = true;
                thBroadcast = new Thread(BroadcastLoop); thBroadcast.IsBackground = true; thBroadcast.Start();
                thSession = new Thread(SessionAnnoLoop); thSession.IsBackground = true; thSession.Start();
                thMainRecv = new Thread(MainRecvLoop); thMainRecv.IsBackground = true; thMainRecv.Start();
                thSessionRecv = new Thread(SessionRecvLoop); thSessionRecv.IsBackground = true; thSessionRecv.Start();
                Log("[启动] 教师端模拟器已启动  " + LocalIp + "  频道 " + ChannelId);
                Log("[启动] 教师宣告 " + TEACHER_GROUP + ":" + TEACHER_PORT + "  收包 " + MCAST + ":" + PORT);
            }
            catch (Exception e)
            {

                try { if (sock != null) { sock.Close(); sock = null; } } catch { }
                try { if (sock2 != null) { sock2.Close(); sock2 = null; } } catch { }
                try { if (sockDisc != null) { sockDisc.Close(); sockDisc = null; } } catch { }
                Running = false;
                runningFlag = false;
                string hint = "";
                var se = e as SocketException;
                if (se != null)
                {
                    if (se.SocketErrorCode == SocketError.AddressAlreadyInUse)
                        hint = "（端口被占用：极域学生端/教师端可能正在本机运行，请先退出后再启动模拟器）";
                    else if (se.SocketErrorCode == SocketError.AccessDenied)
                    {
                        string ex = ExcludedPortHint();
                        hint = ex != null ? "（" + ex + "）" : "（权限不足：请以管理员身份运行本工具）";
                    }
                    else if (se.SocketErrorCode == SocketError.AddressNotAvailable)
                        hint = "（网络地址不可用：请检查本机 IP 配置）";
                    else if (se.SocketErrorCode == SocketError.NetworkUnreachable)
                        hint = "（网络不可达：请检查网卡/网段配置）";
                }
                Log("[启动] 失败：" + e.Message + hint);
            }
        }
    }
}
