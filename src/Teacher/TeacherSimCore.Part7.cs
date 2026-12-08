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
        void MainRecvLoop()
        {
            sock.ReceiveTimeout = 1000;
            byte[] buf = new byte[4096];
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
            while (runningFlag)
            {
                try
                {
                    int n = sock.ReceiveFrom(buf, ref ep);
                    var sip = ((IPEndPoint)ep).Address.ToString();
                    if (sip == LocalIp) continue;
                    NotePeerPort(sip, ((IPEndPoint)ep).Port);
                    byte[] d = new byte[n]; Array.Copy(buf, d, n);
                    if (n < 4) continue;
                    CaptureForReplay(d, (IPEndPoint)ep);
                    uint mag = R32(d, 0);
                    Trace("4705", sip, ((IPEndPoint)ep).Port, d, n);
                    if (mag == M_OONC || mag == M_NANC || mag == M_CANC) continue;

                    RegisterFromTraffic(sip, mag);

                    if (mag == M_KACA) { sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), PORT)); }
                    else if (mag == M_LOGI)
                    {

                        HandleLogin(sip, R32(d, 4));
                    }
                    else if (mag == M_TRMC)
                    {

                        if ((DateTime.Now - lastCmdAt).TotalSeconds < 3)
                        {

                            lastCmdAt = DateTime.MinValue;
                            Log("[回执] " + sip + " 已收到命令事务（TRMC " + n + " 字节）");
                        }
                        bool requested;
                        lock (previewRequested) requested = previewRequested.Contains(sip);
                        if (requested)
                            sock.SendTo(BuildDmoc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                        else
                            sock.SendTo(BuildLpntNext(false), new IPEndPoint(IPAddress.Parse(sip), PORT));
                    }
                    else if (mag == M_TRNT) { }
                    else if (mag == M_DENT) { HandleDent(d, sip); }
                    else if (mag == M_LANT) { HandleLant(d, sip); }
                    else if (mag == M_MESS) { HandleMess(d, sip); }
                    else if (mag == M_LOGO)
                    {
                        lock (studentsLock)
                            if (Students.Remove(sip)) Log("[登录] 学生 " + sip + " 已登出");
                            else if (!IsRealTeacher(sip)) Log("[下课] 收到 " + sip + " 的 LOGO（真教师课堂学生已登出）");
                    }

                    else if (mag == M_TFNC)
                    {

                        try { sock.SendTo(BuildTfnc(d), new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
                    }
                    else if (mag == M_TQNC)
                    {

                        try
                        {
                            sock.SendTo(BuildOonc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                            sock.SendTo(BuildTqnc(), new IPEndPoint(IPAddress.Parse(sip), PORT));
                            sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), PORT));
                        }
                        catch { }
                    }
                    else if (mag == M_JRTC) {  }
                    else if (mag == M_NCTC || mag == M_PANC || mag == M_TRXT) {  }
                    else { LogUnknownMagic(sip, mag); }
                }
                catch (SocketException) { }
                catch (Exception e) { if (runningFlag) Log("[主通道] 异常：" + e.Message); }
            }
        }

        void SessionRecvLoop()
        {
            sock2.ReceiveTimeout = 1000;
            byte[] buf = new byte[4096];
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
            while (runningFlag)
            {
                try
                {
                    int n = sock2.ReceiveFrom(buf, ref ep);
                    var sip = ((IPEndPoint)ep).Address.ToString();
                    if (sip == LocalIp) continue;
                    NotePeerPort(sip, ((IPEndPoint)ep).Port);
                    byte[] d = new byte[n]; Array.Copy(buf, d, n);
                    if (n < 4) continue;
                    CaptureForReplay(d, (IPEndPoint)ep);
                    uint mag = R32(d, 0);
                    Trace("会话", sip, ((IPEndPoint)ep).Port, d, n);
                    if (mag == M_ANNO)
                    {

                        int sp = ((IPEndPoint)ep).Port;
                        lock (realLock) if (realTeacherFound && sip == realTeacherIp && sp > 0) realSessPort = sp;
                    }
                    RegisterFromTraffic(sip, mag);

                    if (mag == M_LOGI) HandleLogin(sip, R32(d, 4));
                    else if (mag == M_MESS)
                    {

                        bool known;
                        lock (studentsLock) known = Students.ContainsKey(sip);
                        if (!known) HandleLogin(sip);
                        HandleMess(d, sip);
                    }
                    else if (mag == M_ANNO) { }
                    else if (mag == M_LOGO)
                    {
                        lock (studentsLock)
                            if (Students.Remove(sip)) Log("[登录] 学生 " + sip + " 已登出");
                            else if (!IsRealTeacher(sip)) Log("[下课] 收到 " + sip + " 的 LOGO（真教师课堂学生已登出）");
                    }
                }
                catch (SocketException) { }
                catch (Exception e) { if (runningFlag) Log("[会话通道] 异常：" + e.Message); }
            }
        }

        void DiscRecvLoop()
        {
            sockDisc.ReceiveTimeout = 1000;
            byte[] buf = new byte[4096];
            EndPoint ep = new IPEndPoint(IPAddress.Any, 0);
            while (runningFlag && sockDisc != null)
            {
                try
                {
                    int n = sockDisc.ReceiveFrom(buf, ref ep);
                    var sip = ((IPEndPoint)ep).Address.ToString();
                    if (sip == LocalIp) continue;
                    byte[] d = new byte[n]; Array.Copy(buf, d, n);
                    if (n < 4) continue;
                    CaptureForReplay(d, (IPEndPoint)ep);
                    uint mag = R32(d, 0);
                    Trace("4988", sip, ((IPEndPoint)ep).Port, d, n);
                    LearnRealTeacher(d, n, sip, mag);
                    if (sip != selfLocalIp && (mag == M_OONC || mag == M_CANC || mag == M_NANC))
                    {
                        int sp = ((IPEndPoint)ep).Port;
                        lock (realLock) if (realTeacherFound && sip == realTeacherIp && sp > 0) realDiscPort = sp;
                    }

                    if ((mag == M_TQNC || mag == M_FNXT) && n >= 0x20)
                    {
                        bool fromTeacher;
                        lock (realLock) fromTeacher = realTeacherFound && sip == realTeacherIp;
                        if (fromTeacher)
                        {
                            byte[] copy = new byte[n];
                            Array.Copy(d, 0, copy, 0, n);
                            bool isNew = false;
                            lock (realLock)
                            {
                                if (mag == M_TQNC && n == 0x20 && realTqncPkt == null) { realTqncPkt = copy; isNew = true; }
                                else if (mag == M_FNXT && n == 0x36 && realFnxtPkt == null) { realFnxtPkt = copy; isNew = true; }
                            }
                            if (isNew) Log("[下课] 已缓存真实教师 " + MagicName(mag) + "（" + n + " 字节），可原样回放");
                        }
                    }
                    if (mag == M_OONC || mag == M_NANC || mag == M_CANC) continue;
                    RegisterFromTraffic(sip, mag);

                    if (mag == M_KACA)
                    {

                        try { sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
                        try { sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), DISC_PORT)); } catch { }
                        try { sock.SendTo(BuildWaca(sip), new IPEndPoint(IPAddress.Parse(sip), ((IPEndPoint)ep).Port)); } catch { }
                    }
                    else if (mag == M_LOGI) HandleLogin(sip, R32(d, 4));
                    else if (mag == M_MESS) HandleMess(d, sip);
                }
                catch (SocketException) { }
                catch (Exception e) { if (runningFlag) Log("[发现通道] 异常：" + e.Message); }
            }
        }

        void CaptureForReplay(byte[] d, IPEndPoint from)
        {
            if (d.Length >= 0x20) LearnRealTeacher(d, d.Length, from.Address.ToString(), R32(d, 0));
            if (!replayCapture) return;
            lock (replayLock)
            {
                if (replayCache.Count >= 64) return;
                foreach (var p in replayCache)
                    if (p.Data.Length == d.Length && HeadEqual(p.Data, d)) return;
                byte[] copy = new byte[d.Length];
                Array.Copy(d, 0, copy, 0, d.Length);
                replayCache.Add(new ReplayPacket { Data = copy, Target = new IPEndPoint(from.Address, from.Port) });
            }
        }

        static bool HeadEqual(byte[] a, byte[] b)
        {
            int n = Math.Min(a.Length, 24);
            for (int i = 0; i < n; i++) if (a[i] != b[i]) return false;
            return true;
        }

        class RawUdp
        {
            Socket s;
            ushort ipId;
            readonly Random rnd = new Random();
            public RawUdp(string localIp)
            {
                s = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.Udp);
                s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.HeaderIncluded, true);
                try
                {
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface,
                        IPAddress.Parse(localIp).GetAddressBytes());
                    s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 32);
                }
                catch { }
            }
            public void Send(string srcIp, int srcPort, string dstIp, int dstPort, byte[] payload)
            {
                byte[] si = IPAddress.Parse(srcIp).GetAddressBytes();
                byte[] di = IPAddress.Parse(dstIp).GetAddressBytes();
                int total = 20 + 8 + payload.Length;
                byte[] p = new byte[total];
                p[0] = 0x45;
                p[1] = 0;
                p[2] = (byte)(total >> 8); p[3] = (byte)total;
                ipId += (ushort)(1 + rnd.Next(60000));
                p[4] = (byte)(ipId >> 8); p[5] = (byte)ipId;
                p[6] = 0; p[7] = 0;
                p[8] = 32; p[9] = 17;
                p[10] = 0; p[11] = 0;
                Array.Copy(si, 0, p, 12, 4);
                Array.Copy(di, 0, p, 16, 4);
                int sum = 0;
                for (int i = 0; i < 20; i += 2) sum += (p[i] << 8) | p[i + 1];
                while ((sum >> 16) != 0) sum = (sum & 0xFFFF) + (sum >> 16);
                sum = ~sum & 0xFFFF;
                p[10] = (byte)(sum >> 8); p[11] = (byte)sum;
                p[20] = (byte)(srcPort >> 8); p[21] = (byte)srcPort;
                p[22] = (byte)(dstPort >> 8); p[23] = (byte)dstPort;
                int ulen = 8 + payload.Length;
                p[24] = (byte)(ulen >> 8); p[25] = (byte)ulen;
                p[26] = 0; p[27] = 0;
                Array.Copy(payload, 0, p, 28, payload.Length);
                s.SendTo(p, new IPEndPoint(IPAddress.Parse(dstIp), 0));
            }
        }

        [DllImport("iphlpapi.dll")]
        static extern int SendARP(uint dest, uint src, byte[] mac, ref int len);
        [DllImport("iphlpapi.dll")]
        static extern int GetIpNetTable(IntPtr table, ref int size, bool order);

        List<KeyValuePair<string, byte[]>> ArpPeers(string tip)
        {
            var list = new List<KeyValuePair<string, byte[]>>();
            try
            {
                int size = 0;
                GetIpNetTable(IntPtr.Zero, ref size, false);
                if (size <= 0) return list;
                IntPtr buf = Marshal.AllocHGlobal(size);
                try
                {
                    if (GetIpNetTable(buf, ref size, false) != 0) return list;
                    int count = Marshal.ReadInt32(buf);
                    string[] me = LocalIp.Split('.');
                    for (int i = 0; i < count; i++)
                    {
                        IntPtr row = new IntPtr(buf.ToInt64() + 4 + i * 24);
                        int plen = Marshal.ReadInt32(row, 4);
                        if (plen != 6) continue;
                        byte[] mac = new byte[6];
                        Marshal.Copy(new IntPtr(row.ToInt64() + 8), mac, 0, 6);
                        bool zero = true;
                        for (int k = 0; k < 6; k++) if (mac[k] != 0) { zero = false; break; }
                        if (zero) continue;
                        byte[] ab = BitConverter.GetBytes(Marshal.ReadInt32(row, 16));
                        string ip = new IPAddress(ab).ToString();
                        string[] p = ip.Split('.');
                        if (p.Length != 4) continue;
                        if (p[0] != me[0] || p[1] != me[1] || p[2] != me[2]) continue;
                        if (ip == LocalIp || ip == tip) continue;
                        list.Add(new KeyValuePair<string, byte[]>(ip, mac));
                    }
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { }
            return list;
        }

        static byte[] ArpMac(string ip)
        {
            try
            {
                byte[] b = IPAddress.Parse(ip).GetAddressBytes();
                uint dst = BitConverter.ToUInt32(b, 0);
                byte[] mac = new byte[6];
                int len = 6;
                if (SendARP(dst, 0, mac, ref len) != 0 || len < 6) return null;
                return mac;
            }
            catch { return null; }
        }

        readonly HashSet<string> diagLogged = new HashSet<string>();
        void LogUnknownMagic(string sip, uint mag)
        {
            string key = sip + ":" + mag.ToString("X8");
            lock (diagLogged)
            {
                if (diagLogged.Count >= 20 || !diagLogged.Add(key)) return;
            }
            char[] c = new char[4];
            for (int i = 0; i < 4; i++) c[i] = (char)((mag >> (8 * i)) & 0xFF);
            Log("[诊断] 收到非学生报文 " + new string(c) + "(0x" + mag.ToString("X8") + ") <- " + sip);
        }

        static string ChannelMcast(int ch) { return SESSION_MCAST_PREFIX + "." + (ch + 1) + ".1"; }
        static int ChannelPort(int ch) { return SESSION_BASE_PORT + ch * SESSION_PORT_STRIDE; }

        static string ReadUtf16(byte[] d, int off, int len)
        {
            var sb = new StringBuilder();
            for (int i = off; i + 1 < len && i + 1 < d.Length; i += 2)
            {
                ushort w = (ushort)(d[i] | (d[i + 1] << 8));
                if (w == 0) break;
                sb.Append((char)w);
            }
            return sb.ToString();
        }

        static void LearnRealTeacher(byte[] d, int len, string sip, uint mag)
        {
            if (d == null || len < 0x20) return;
            if (sip == selfLocalIp) return;
            uint nodeId = 0;
            int ch = 0;
            string name = null;
            byte[] guid = null;
            if (mag == M_NANC || mag == M_CANC)
            {
                if (len < 0x24) return;
                nodeId = R32(d, 0x20);
                ch = d[0x1C] & 0xFF;
                guid = new byte[16];
                Array.Copy(d, 0x0C, guid, 0, 16);
                if (mag == M_NANC) name = ReadUtf16(d, 0x24, len);
            }
            else if (mag == M_OONC)
            {
                nodeId = R32(d, 0x1C);
                ch = (int)R32(d, 0x20);
                guid = new byte[16];
                Array.Copy(d, 0x0C, guid, 0, 16);
            }
            else if (mag == M_TQNC)
            {
                ch = (int)R32(d, 0x1C);
            }
            else return;

            if (nodeId != 0 && nodeId == selfNodeId) return;
            bool first = false;
            lock (realLock)
            {
                if (nodeId != 0 && !realTeacherFound) first = true;
                if (nodeId != 0) { realNodeId = nodeId; realTeacherIp = sip; realTeacherFound = true; }
                if (ch > 0 && ch <= 253) realChannel = ch;
                if (guid != null) realGuid = guid;
                if (!string.IsNullOrEmpty(name)) realName = name;
            }
            if (first)
            {
                var l = logSink;
                if (l != null) l("[嗅探] 发现真实教师 " + sip + " 节点=0x" + nodeId.ToString("X8") +
                    " 频道=" + ch + "，可用“接管课堂”踢回未登录后连接");
            }
        }

        static byte[] BuildCancFor(uint nodeId, byte[] guid, int ch, string name)
        {
            if (guid == null || guid.Length < 16) guid = new byte[16];
            if (string.IsNullOrEmpty(name)) name = "Teacher";
            byte[] nw = Encoding.Unicode.GetBytes(name + "\0");
            int nameChars = nw.Length / 2 - 1;
            byte[] body = new byte[0x54];
            W32(body, 0x00, (uint)(ch & 0xFF) | ((uint)nameChars << 17));
            body[0x01] = 0;
            W32(body, 0x04, nodeId);
            W32(body, 0x08, 0);
            W32(body, 0x0C, 1);
            Array.Copy(nw, 0, body, 0x10, Math.Min(nw.Length, body.Length - 0x10));
            byte[] head = new byte[0x1C];
            Array.Copy(LE(M_CANC), 0, head, 0, 4);
            Array.Copy(LE(0x10000), 0, head, 4, 4);
            Array.Copy(LE(0x54), 0, head, 8, 4);
            Array.Copy(guid, 0, head, 0x0C, 16);
            return Concat(head, body);
        }
    }
}
