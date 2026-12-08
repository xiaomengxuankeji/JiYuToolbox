using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace JiYuToolbox
{
    internal static class PortScanner
    {

        public static string PortNote(int port)
        {
            if (port == 4705) return "极域主通道（常见）";
            if (port >= 5000 && port <= 5999) return "极域会话通道段";
            if (port == 8824) return "教程特征端口";
            return "";
        }

        public static List<int> Scan(string ip, int from, int to, int concurrency, int timeoutMs,
            Action<int> onOpen, Action<string> onLog, CancelToken cancel)
        {
            List<int> open = new List<int>();
            object lockObj = new object();
            if (onLog != null) onLog("开始扫描 " + ip + "  端口范围 " + from + " - " + to);

            try
            {
                ParallelOptions po = new ParallelOptions();
                po.MaxDegreeOfParallelism = concurrency;

                Parallel.For(from, to + 1, po, delegate(int port)
                {
                    if (cancel.IsSet) return;
                    if (Probe(ip, port, timeoutMs))
                    {
                        lock (lockObj) open.Add(port);
                        if (onOpen != null) onOpen(port);
                    }
                });
            }
            catch (Exception ex)
            {
                if (onLog != null) onLog("扫描出错：" + ex.Message);
            }

            open.Sort();
            if (onLog != null) onLog("扫描完成，共发现 " + open.Count + " 个可能开放的端口");
            return open;
        }

        private static bool Probe(string ip, int port, int timeoutMs)
        {
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.ReceiveTimeout = timeoutMs;
                    s.Connect(ip, port);
                    s.Send(new byte[] { 0x41, 0x00, 0x00, 0x00 });
                    byte[] buf = new byte[128];
                    try
                    {
                        int n = s.Receive(buf);
                        return n >= 0;
                    }
                    catch (SocketException ex)
                    {
                        if (ex.SocketErrorCode == SocketError.TimedOut) return true;
                        if (ex.SocketErrorCode == SocketError.ConnectionReset) return false;
                        return false;
                    }
                }
            }
            catch { return false; }
        }

        public static string GetLocalIp()
        {
            try
            {
                string[] skip = new string[] { "tap", "tun", "vpn", "virtual", "vmware", "virtualbox",
                    "hyper-v", "loopback", "docker", "wsl", "bluetooth", "wan miniport", "teredo", "isatap" };
                foreach (System.Net.NetworkInformation.NetworkInterface ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    string n = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    bool bad = false;
                    foreach (string k in skip) if (n.Contains(k)) { bad = true; break; }
                    if (bad) continue;
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    foreach (System.Net.NetworkInformation.UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (u.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            byte[] b = u.Address.GetAddressBytes();
                            if (b[0] == 127) continue;
                            return u.Address.ToString();
                        }
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }
    }
}
