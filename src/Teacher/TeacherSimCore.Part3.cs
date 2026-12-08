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
        public static bool IsAdministrator()
        {
            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var p = new System.Security.Principal.WindowsPrincipal(id);
                    return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        public string PortConflict()
        {
            try
            {
                var listeners = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners();
                foreach (var ep in listeners)
                {
                    if (ep.Port == PORT)
                        return "端口 " + PORT + " 已被占用（极域学生端/教师端可能正在本机运行），请先退出后再启动模拟器";
                    if (ep.Port == SPORT)
                        return "会话端口 " + SPORT + " 已被占用，请切换频道或退出占用程序后再试";
                }
            }
            catch { }

            string ex = ExcludedPortHint();
            if (ex != null) return ex;
            return null;
        }

        public string ExcludedPortHint()
        {
            var ranges = GetExcludedPortRanges();
            if (ranges == null) return null;
            foreach (int p in new int[] { PORT, SPORT })
            {
                foreach (var r in ranges)
                {
                    if (p >= r.Item1 && p <= r.Item2)
                        return "端口 " + p + " 落在 Windows 排除端口范围 " + r.Item1 + "-" + r.Item2 +
                            "（通常由 Hyper-V/WSL/移动热点/WinNAT 保留，管理员也无法绑定）。" +
                            "解决办法：1) 以管理员身份运行 net stop winnat 后重启电脑再试；" +
                            "2) 关闭 Hyper-V、WSL、移动热点等虚拟化功能后重启；" +
                            "3) 若排除的是会话端口，切换频道即可避开。";
                }
            }
            return null;
        }

        static List<Tuple<int, int>> GetExcludedPortRanges()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("netsh", "interface ipv4 show excludedportrange protocol=udp");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    string outText = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    var list = new List<Tuple<int, int>>();
                    var re = new System.Text.RegularExpressions.Regex(@"\d+");
                    foreach (var line in outText.Split('\n'))
                    {
                        var ms = re.Matches(line);
                        if (ms.Count >= 2)
                        {
                            int a, b;
                            if (int.TryParse(ms[0].Value, out a) && int.TryParse(ms[1].Value, out b) && b > a)
                                list.Add(Tuple.Create(a, b));
                        }
                    }
                    return list;
                }
            }
            catch { return null; }
        }

        public void Stop()
        {
            if (!Running) return;
            runningFlag = false;
            Running = false;
                try { if (sock != null) sock.Close(); } catch { }
                try { if (sock2 != null) sock2.Close(); } catch { }
                try { if (sockSniff != null) { sockSniff.Close(); sockSniff = null; } } catch { }
                try { if (sockDisc != null) { sockDisc.Close(); sockDisc = null; } } catch { }
                Thread[] ths = { thBroadcast, thSession, thMainRecv, thSessionRecv, thSniff, thDisc };
            foreach (var t in ths)
                if (t != null && t.IsAlive) { try { t.Join(1000); } catch { } }
            lock (bsTimers)
            {
                foreach (var t in bsTimers.Values) try { t.Dispose(); } catch { }
                bsTimers.Clear();
            }

            List<string> viewIps;
            lock (remoteLock) viewIps = new List<string>(remoteViews.Keys);
            foreach (var sip in viewIps) StopRemoteView(sip);
            List<string> ctrlIps;
            lock (remoteControls) ctrlIps = new List<string>(remoteControls.Keys);
            foreach (var sip in ctrlIps) StopRemoteControl(sip);
            Log("[停止] 教师端模拟器已停止");
        }

        Socket CreateSocket(string group, int port)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
            s.Bind(new IPEndPoint(IPAddress.Any, port));

            try
            {
                s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership,
                    new MulticastOption(IPAddress.Parse(group), IPAddress.Parse(LocalIp)));
            }
            catch { }
            try
            {
                s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.Parse(LocalIp));
            }
            catch { }
            try { s.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 32); } catch { }
            return s;
        }

        public static string GetLocalIp()
        {
            try
            {
                var nics = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
                List<string> virtNames = new List<string>(new string[] { "tap", "tun", "vpn", "virtual", "vmware", "virtualbox", "hyper-v", "loopback", "docker", "wsl", "bluetooth", "wan miniport", "teredo", "isatap" });

                var phys = new List<System.Net.NetworkInformation.NetworkInterface>();
                var rest = new List<System.Net.NetworkInformation.NetworkInterface>();
                foreach (var ni in nics)
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    string desc = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    bool v = false;
                    foreach (string k in virtNames)
                        if (desc.Contains(k)) { v = true; break; }
                    if (v) rest.Add(ni); else phys.Add(ni);
                }
                List<System.Net.NetworkInformation.NetworkInterface> pool = phys.Count > 0 ? phys : rest;

                foreach (var ni in pool)
                    if (HasGateway(ni)) { string g = FirstIpv4(ni); if (g != null) return g; }
                foreach (var ni in pool)
                {
                    string ip = FirstIpv4(ni);
                    if (ip != null) return ip;
                }
                return "127.0.0.1";
            }
            catch { return "127.0.0.1"; }
        }

        static bool HasGateway(System.Net.NetworkInformation.NetworkInterface ni)
        {
            try
            {
                foreach (var gw in ni.GetIPProperties().GatewayAddresses)
                    if (gw.Address.AddressFamily == AddressFamily.InterNetwork && !gw.Address.Equals(IPAddress.Any))
                        return true;
            }
            catch { }
            return false;
        }

        static string FirstIpv4(System.Net.NetworkInformation.NetworkInterface ni)
        {
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string ip = ua.Address.ToString();
                    if (ip.StartsWith("127.") || ip.StartsWith("169.254")) continue;
                    return ip;
                }
            }
            catch { }
            return null;
        }

        List<IPEndPoint> BuildTargets(string group, int port)
        {
            var list = new List<IPEndPoint>();
            if (group != LocalIp) list.Add(new IPEndPoint(IPAddress.Parse(group), port));

            try
            {
                string[] p = LocalIp.Split('.');
                if (p.Length == 4)
                    list.Add(new IPEndPoint(IPAddress.Parse(p[0] + "." + p[1] + "." + p[2] + ".255"), port));
            }
            catch { }
            return list;
        }

        void SendToTargets(Socket s, byte[] pkt, List<IPEndPoint> targets, string label)
        {
            int sent = 0;
            foreach (var t in targets)
            {
                try { s.SendTo(pkt, t); sent++; }
                catch { }
            }
            if (sent == 0) Log("[警告] " + label + " 无可用发送目标");
        }

        byte[] lastCmdData;
        void SendMessCommand(string sip, byte[] data)
        {
            if (data == null || data.Length < 4) return;
            int subLen = 16 + data.Length;
            int payloadLen = 4 + subLen + 3;
            byte[] pkt = Concat(
                LE(M_MESS), LE(LinkIdFor(sip)), LE(1u),
                IPBytes(sip),
                LE((uint)payloadLen),
                LE((uint)subLen), BE(0x80000000u), LE(1u), LE(1u),
                data, new byte[3]);
            try { sock2.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
            try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
            try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), DISC_PORT)); } catch { }
            try { sock2.SendTo(pkt, new IPEndPoint(IPAddress.Parse(SMCAST), SPORT)); } catch { }
            try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(MCAST), DISC_PORT)); } catch { }
            SendSpoof(pkt, sip);
        }
        static byte[] IPBytes(string ip) { return IPAddress.Parse(ip).GetAddressBytes(); }

        uint LinkIdFor(string sip)
        {
            lock (studentsLock)
            {
                StudentInfo si;
                if (Students.TryGetValue(sip, out si) && si.LinkId != 0) return si.LinkId;
            }
            return 1;
        }

        void SendSpoof(byte[] pkt, string sip)
        {
            string tip = RealTeacherIp;
            if (tip.Length == 0 || tip == LocalIp) return;
            RawUdp raw = GetRaw();
            if (raw == null) return;
            var dsts = new List<int>();
            int pp = PeerPort(sip);
            if (pp > 0) dsts.Add(pp);
            dsts.Add(SPORT);
            dsts.Add(DISC_PORT);
            dsts.Add(PORT);
            int trp = PeerPort(tip);
            int[] srcs = trp > 0
                ? new int[] { trp, PORT, DISC_PORT, SPORT, 1044 }
                : new int[] { PORT, DISC_PORT, SPORT, 1044 };
            foreach (int sp in srcs)
                foreach (int dp in dsts)
                    try { raw.Send(tip, sp, sip, dp, pkt); } catch { }
        }

        void SendMessLockUnlock(string sip, bool unlock)
        {

            var ips = new List<byte[]>();
            bool hasTarget = false;
            lock (studentsLock)
            {
                foreach (KeyValuePair<string, StudentInfo> kv in Students)
                    if (kv.Value.LoggedIn)
                    {
                        ips.Add(IPBytes(kv.Key));
                        if (kv.Key == sip) hasTarget = true;
                    }
            }

            if (!hasTarget) ips.Add(IPBytes(sip));
            byte[] body = unlock
                ? Concat(LE(0x20u), LE(0x90000000u), new byte[] { 1 })
                : Concat(LE(32u), LE(0x80000000u), LE(1u), LE(1u),
                         LE(0x0Au), LE(0u), LE(0x00FFFFFFu), LE(0u), new byte[] { 0xA0, 0x05, 0x20 });
            byte[] pkt = Concat(LE(M_MESS), LE(LinkIdFor(sip)), LE((uint)ips.Count), Concat(ips.ToArray()),
                                LE((uint)(4 + body.Length)), body);

            if (!silentMode)
            {
                try
                {
                    using (var es = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                    {
                        es.Bind(new IPEndPoint(IPAddress.Any, 0));
                        es.SendTo(pkt, new IPEndPoint(IPAddress.Parse(SMCAST), SPORT));
                        es.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT));
                        es.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), DISC_PORT));
                        es.SendTo(pkt, new IPEndPoint(IPAddress.Parse(MCAST), DISC_PORT));
                    }
                }
                catch (Exception e) { Log("[命令] 锁定包发送失败：" + e.Message); }
            }
            SendSpoof(pkt, sip);
        }        static byte[] BE(uint v) { return new byte[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v }; }

        void SendComdPacket(byte[] pkt, string sip)
        {

            if (!silentMode)
            {
                try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
                try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
                try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(MCAST), PORT)); } catch { }
                int pp = PeerPort(sip);
                if (pp > 0)
                {
                    try { sock.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), pp)); } catch { }
                    try { sock2.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), pp)); } catch { }
                }
                try { sock2.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
                try { sock2.SendTo(pkt, new IPEndPoint(IPAddress.Parse(SMCAST), SPORT)); } catch { }
            }

            if (!silentMode) SendMessCommand(sip, lastCmdData);

            if (!silentMode)
            {
                try
                {
                    if (sockDisc != null)
                    {
                        sockDisc.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), DISC_PORT));
                        sockDisc.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), SPORT));
                        sockDisc.SendTo(pkt, new IPEndPoint(IPAddress.Parse(sip), PORT));
                    }
                }
                catch { }
            }

            string tip = RealTeacherIp;
            if (tip.Length > 0 && tip != LocalIp)
            {
                RawUdp raw = GetRaw();
                if (raw != null)
                {
                    int pp2 = PeerPort(sip);
                    int[] dsts = pp2 > 0 ? new int[] { pp2, SPORT, PORT, DISC_PORT } : new int[] { SPORT, PORT, DISC_PORT };

                    int trp = PeerPort(tip);
                    int[] srcs = trp > 0
                        ? new int[] { trp, PORT, DISC_PORT, SPORT, 1044 }
                        : new int[] { PORT, DISC_PORT, SPORT, 1044 };
                    foreach (int sp in srcs)
                        foreach (int dp in dsts)
                            try { raw.Send(tip, sp, sip, dp, pkt); } catch { }
                }
            }

            if (!silentMode)
            {
                try
                {
                    int dlen = (int)R32(pkt, 0x24);
                    byte[] cdata = new byte[dlen];
                    Array.Copy(pkt, 0x28, cdata, 0, dlen);
                    byte[] inner = Concat(LE(0x80000010u), LE((uint)(dlen + 5)),
                                          LE((uint)dlen), cdata);
                    byte[] mess = BuildMess(sip, inner);
                    try { sock2.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
                    try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), PORT)); } catch { }
                    try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), SPORT)); } catch { }
                    int pp3 = PeerPort(sip);
                    if (pp3 > 0) { try { sock.SendTo(mess, new IPEndPoint(IPAddress.Parse(sip), pp3)); } catch { } }
                }
                catch { }
            }

            lastCmdAt = DateTime.Now;
        }

        DateTime lastCmdAt = DateTime.MinValue;

        readonly Dictionary<string, int> peerPorts = new Dictionary<string, int>();

        void NotePeerPort(string sip, int port)
        {
            if (port <= 0) return;
            lock (peerPorts)
            {
                int old;
                if (peerPorts.TryGetValue(sip, out old) && old == port) return;
                peerPorts[sip] = port;
                Log("[端口] " + sip + " 学生端命令端口=" + port);
            }
        }

        int PeerPort(string sip)
        {
            lock (peerPorts)
            {
                int p;
                return peerPorts.TryGetValue(sip, out p) ? p : 0;
            }
        }

        byte[] BuildAnnoMin()
        {
            return Concat(LE(M_ANNO), LE(teacherNodeId));
        }
    }
}
