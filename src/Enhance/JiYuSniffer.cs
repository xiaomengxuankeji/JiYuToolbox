using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiYuToolbox
{
    internal static class JiYuSniffer
    {
        const uint M_OONC = 0x434E4F4F, M_NANC = 0x434E414E, M_CANC = 0x434E4143, M_SINC = 0x434E4953;
        const uint M_DMOC = 0x434F4D44, M_LOGO = 0x4F474F4C, M_FNXT = 0x54584E46;
        const uint M_LOGI = 0x49474F4C, M_KACA = 0x4143414B, M_TRMC = 0x434D5254;

        static Thread thA, thB;
        static volatile bool running;
        static Action<string> log;
        static readonly HashSet<string> teachers = new HashSet<string>();
        static readonly HashSet<string> peers = new HashSet<string>();
        static readonly Dictionary<uint, DateTime> lastCmd = new Dictionary<uint, DateTime>();
        static bool firewall;

        public static bool Firewall { get { return firewall; } set { firewall = value; } }

        public static void Start(Action<string> logSink)
        {
            if (running) return;
            log = logSink;
            running = true;
            lock (teachers) teachers.Clear();
            lock (peers) peers.Clear();
            lock (lastCmd) lastCmd.Clear();

            thA = new Thread(delegate() { LoopOne(4705); });
            thA.IsBackground = true;
            thA.Name = "JY-Sniff-4705";
            thA.Start();

            thB = new Thread(delegate() { LoopOne(4808); });
            thB.IsBackground = true;
            thB.Name = "JY-Sniff-4808";
            thB.Start();

            if (log != null) log("[监听] 已开始监听 4705 / 4808（组播 224.50.50.42 / 224.20.20.20）");
        }

        public static void Stop()
        {
            if (!running) return;
            running = false;
            if (log != null) log("[监听] 已停止");
        }

        static void LoopOne(int port)
        {
            UdpClient u = null;
            try
            {
                u = new UdpClient();
                u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                u.Client.Bind(new IPEndPoint(IPAddress.Any, port));
                try { u.JoinMulticastGroup(IPAddress.Parse("224.50.50.42")); } catch { }
                try { u.JoinMulticastGroup(IPAddress.Parse("224.20.20.20")); } catch { }
                while (running)
                {
                    try
                    {
                        IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] d = u.Receive(ref ep);
                        Handle(d, ep, port);
                    }
                    catch (SocketException) { }
                    catch (ObjectDisposedException) { break; }
                }
            }
            catch (Exception e) { if (log != null) log("[监听] 端口 " + port + " 不可用：" + e.Message); }
            finally { try { if (u != null) u.Close(); } catch { } }
        }

        static void Handle(byte[] d, IPEndPoint ep, int port)
        {
            if (d == null || d.Length < 8) return;
            uint mag = R32(d, 0);
            string ip = ep.Address.ToString();

            if (mag == M_OONC || mag == M_NANC || mag == M_CANC || mag == M_SINC)
            {
                bool isNew;
                lock (teachers) isNew = teachers.Add(ip);
                if (!isNew) return;
                int ch = 0;
                if (d.Length >= 0x24) ch = (int)(R32(d, 0x20) & 0xFFFF);
                if (log != null) log("[信道] 发现教师端：" + ip + (ch > 0 ? "  频道 " + ch : "") + "  (" + MagicName(mag) + ":" + port + ")");
                return;
            }
            if (mag == M_DMOC) { ParseDmoc(d, ip); return; }
            if (mag == M_LOGO) { if (log != null) log("[信道] 收到下课/登出包（LOGO）来自 " + ip); return; }
            if (mag == M_FNXT) { if (log != null) log("[信道] 收到结束课堂包（FNXT）来自 " + ip); return; }
            if (mag == M_LOGI || mag == M_KACA || mag == M_TRMC)
            {
                bool isNew;
                lock (peers) isNew = peers.Add(ip);
                if (isNew && log != null) log("[信道] 发现学生端在线：" + ip + "  (" + MagicName(mag) + ")");
            }
        }

        static void ParseDmoc(byte[] d, string ip)
        {
            int off;
            if (d.Length >= 0x38 && R32(d, 0x2C) == 0x800) off = 0x34;
            else if (d.Length >= 0x30) off = 0x28;
            else return;
            if (d.Length < off + 4) return;

            uint cmd = R32(d, off);
            DateTime last;
            lock (lastCmd)
            {
                if (lastCmd.TryGetValue(cmd, out last) && (DateTime.Now - last).TotalMilliseconds < 1500) return;
                lastCmd[cmd] = DateTime.Now;
            }

            if (log != null) log("[命令] 教师 " + ip + " 下发 0x" + cmd.ToString("X2") + "  " + CmdName(cmd));
            if (!firewall) return;

            if (cmd == 0x13 || cmd == 0x14)
            {
                if (log != null) log("[防火墙] 拦截关机/重启命令：中止系统关机 + 挂起极域");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    for (int i = 0; i < 8; i++)
                    {
                        try
                        {
                            ProcessStartInfo psi = new ProcessStartInfo("shutdown.exe", "/a");
                            psi.UseShellExecute = false;
                            psi.CreateNoWindow = true;
                            psi.RedirectStandardOutput = true;
                            psi.RedirectStandardError = true;
                            using (Process p = Process.Start(psi)) { p.WaitForExit(1200); }
                        }
                        catch { }
                        Thread.Sleep(400);
                    }
                });
                ProcCtl.SuspendJiYu(log);
                LockBreaker.Release();
                JiYuWindowSweeper.SweepOnce(true);
            }
            else if (cmd == 0x0A)
            {
                if (log != null) log("[防火墙] 拦截锁屏命令：立即解除");
                LockBreaker.Release();
            }
            else if (cmd == 0x15)
            {
                if (log != null) log("[防火墙] 检测到“退出学生端”命令（无法阻止，进程将自行退出）");
            }
        }

        static string MagicName(uint m)
        {
            if (m == M_OONC) return "OONC";
            if (m == M_NANC) return "NANC";
            if (m == M_CANC) return "CANC";
            if (m == M_SINC) return "SINC";
            if (m == M_LOGI) return "LOGI";
            if (m == M_KACA) return "KACA";
            if (m == M_TRMC) return "TRMC";
            return "0x" + m.ToString("X8");
        }

        internal static string CmdName(uint c)
        {
            switch (c)
            {
                case 0x02: return "关闭所有程序";
                case 0x06: return "公告";
                case 0x09: return "文件限制";
                case 0x0A: return "锁屏";
                case 0x0B: return "解锁";
                case 0x0F: return "运行程序";
                case 0x10: return "Ctrl+Alt+Del";
                case 0x13: return "重启";
                case 0x14: return "关机";
                case 0x15: return "退出学生端";
                case 0x18: return "打开网页/文件";
                default: return "命令";
            }
        }

        static uint R32(byte[] b, int o)
        {
            if (b == null || o < 0 || o + 4 > b.Length) return 0;
            return (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
        }
    }
}
