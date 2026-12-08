using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ToolboxCommon
{
    public static class PortScan
    {

        public static string ScanTeacherEndpoint(int maxConns, int timeoutMs)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 局域网端口探测（最大 " + maxConns + " 连接，超时 " + timeoutMs + "ms） ===");
            sb.AppendLine("正在探测本机回环与同网段常用端口...");

            int[] ports = { 4705, 4806, 5000, 5512, 5900, 5800, 6100, 6200, 6300, 7626, 7636, 8000, 8088, 8090, 9000, 9100, 10086, 20108 };

            sb.AppendLine("\r\n--- 本机回环 (127.0.0.1) ---");
            for (int p = 0; p < ports.Length; p++)
            {
                if (CheckTcp(127, 0, 0, 1, ports[p], timeoutMs))
                {
                    sb.AppendLine("  开放: 127.0.0.1:" + ports[p]);
                }
            }

            sb.AppendLine("\r\n--- 局域网网段探测 (取首个活动网卡同网段) ---");
            IPAddress localIp = GetLocalIp();
            if (localIp == null)
            {
                sb.AppendLine("  未找到活动网卡 IP，跳过局域网探测。");
                sb.AppendLine("\r\n扫描完成。开放端口见上方列表。");
                return sb.ToString();
            }

            byte[] ipb = localIp.GetAddressBytes();
            byte a = ipb[0], b = ipb[1], c = ipb[2];
            int last = ipb[3];
            int start = Math.Max(1, last - 10), end = Math.Min(254, last + 10);

            int found = 0;
            for (int ip4 = start; ip4 <= end && found < maxConns; ip4++)
            {
                int[] keyPorts = { 4705, 4806, 5900, 6100, 7626, 8000, 8088 };
                for (int pi = 0; pi < keyPorts.Length && found < maxConns; pi++)
                {
                    if (CheckTcp(a, b, c, (byte)ip4, keyPorts[pi], timeoutMs))
                    {
                        string ip = a + "." + b + "." + c + "." + ip4;
                        sb.AppendLine("  开放: " + ip + ":" + keyPorts[pi]);
                        found++;
                    }
                }
            }

            sb.AppendLine("\r\n共发现 " + found + " 个开放端口。扫描完成。");
            return sb.ToString();
        }

        public static string ScanLoopback(int timeoutMs)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 本机回环 (127.0.0.1) 常用端口探测（超时 " + timeoutMs + "ms） ===");
            int[] ports = { 4705, 4806, 5000, 5512, 5800, 5900, 6100, 6200, 6300, 7626, 7636, 8000, 8088, 8090, 9000, 9100, 10086, 20108 };
            int found = 0;
            for (int p = 0; p < ports.Length; p++)
            {
                if (CheckTcp(127, 0, 0, 1, ports[p], timeoutMs))
                {
                    sb.AppendLine("  开放: 127.0.0.1:" + ports[p]);
                    found++;
                }
            }
            if (found == 0) sb.AppendLine("  未检测到开放的本机常用端口。");
            sb.AppendLine("\r\n共发现 " + found + " 个开放端口。扫描完成。");
            return sb.ToString();
        }

        static bool CheckTcp(byte a, byte b, byte c, byte d, int port, int timeoutMs)
        {
            try
            {
                TcpClient tc = new TcpClient();
                IAsyncResult ar = tc.BeginConnect(a + "." + b + "." + c + "." + d, port, null, null);
                bool ok = ar.AsyncState != null ? false : ar.AsyncWaitHandle.WaitOne(timeoutMs, false);
                if (ok)
                {
                    tc.EndConnect(ar);
                    tc.Close();
                    return true;
                }
                tc.Close();
                return false;
            }
            catch { return false; }
        }

        static IPAddress GetLocalIp()
        {
            try
            {

                foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip;
                }
            }
            catch { }
            return null;
        }
    }
}
