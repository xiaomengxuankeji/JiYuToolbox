using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace JiYuToolbox
{
    internal static class WinDivertHook
    {
        const int WINDIVERT_LAYER_NETWORK = 0;
        const int WINDIVERT_SHUTDOWN_BOTH = 3;
        const uint M_DMOC = 0x434F4D44;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        static extern IntPtr GetProcAddress(IntPtr h, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool FreeLibrary(IntPtr h);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate IntPtr D_Open([MarshalAs(UnmanagedType.LPStr)] string filter, int layer, short priority, ulong flags);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate bool D_Recv(IntPtr h, IntPtr pPacket, uint packetLen, out uint recvLen, IntPtr pAddr);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate bool D_Send(IntPtr h, IntPtr pPacket, uint packetLen, out uint sendLen, IntPtr pAddr);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate bool D_Shutdown(IntPtr h, int how);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate bool D_Close(IntPtr h);

        static IntPtr lib, handle;
        static D_Open dOpen;
        static D_Recv dRecv;
        static D_Send dSend;
        static D_Shutdown dShutdown;
        static D_Close dClose;

        static Thread th;
        static volatile bool running;
        static Action<string> log;
        static int drops;
        static DateTime lastLog = DateTime.MinValue;

        public static bool Running { get { return running; } }
        public static int Drops { get { return drops; } }
        public static bool BlockAnnounce;
        public static bool BlockOpen;

        static string DeployDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "JYCache", "wd");
            try { Directory.CreateDirectory(dir); } catch { }
            return dir;
        }

        static Stream FindRes(string suffix)
        {
            Assembly asm = typeof(WinDivertHook).Assembly;
            foreach (string n in asm.GetManifestResourceNames())
            {
                if (n == suffix || n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return asm.GetManifestResourceStream(n);
            }
            return null;
        }

        static bool Dump(string resSuffix, string dest)
        {
            try
            {
                using (Stream s = FindRes(resSuffix))
                {
                    if (s == null) return false;
                    using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None))
                        s.CopyTo(fs);
                }
                return true;
            }
            catch { return false; }
        }

        static bool Deploy(Action<string> logSink, out string dllPath)
        {
            dllPath = null;
            string dir = DeployDir();
            bool os64 = Environment.Is64BitOperatingSystem;
            bool p64 = IntPtr.Size == 8;

            string dllRes = p64 ? "wd64.dll" : "wd32.dll";
            string dllDest = Path.Combine(dir, "WinDivert.dll");
            if (!Dump(dllRes, dllDest))
            {
                if (logSink != null) logSink("[钩子] 内置 WinDivert.dll 缺失，无法启用驱动钩子");
                return false;
            }
            Dump("wd64.sys", Path.Combine(dir, "WinDivert64.sys"));
            Dump("wd32.sys", Path.Combine(dir, "WinDivert32.sys"));
            Dump("wd_license.txt", Path.Combine(dir, "LICENSE.txt"));

            if (os64 && !p64)
            {
                string d64 = Path.Combine(dir, "WinDivert64.sys");
                if (!File.Exists(d64) && logSink != null) logSink("[钩子] 32 位进程缺少 64 位驱动文件");
            }
            dllPath = dllDest;
            return true;
        }

        public static bool Start(Action<string> logSink)
        {
            if (running) return true;
            log = logSink;
            drops = 0;

            string dllPath;
            if (!Deploy(logSink, out dllPath)) return false;

            lib = LoadLibraryW(dllPath);
            if (lib == IntPtr.Zero)
            {
                if (log != null) log("[钩子] 加载 WinDivert.dll 失败，错误码 " + Marshal.GetLastWin32Error());
                return false;
            }
            dOpen = (D_Open)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "WinDivertOpen"), typeof(D_Open));
            dRecv = (D_Recv)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "WinDivertRecv"), typeof(D_Recv));
            dSend = (D_Send)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "WinDivertSend"), typeof(D_Send));
            dShutdown = (D_Shutdown)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "WinDivertShutdown"), typeof(D_Shutdown));
            dClose = (D_Close)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib, "WinDivertClose"), typeof(D_Close));
            if (dOpen == null || dRecv == null || dSend == null || dClose == null)
            {
                if (log != null) log("[钩子] WinDivert 导出函数解析失败");
                FreeLibrary(lib); lib = IntPtr.Zero;
                return false;
            }

            handle = dOpen("inbound and udp and (udp.DstPort == 4705 or udp.DstPort == 4808)", WINDIVERT_LAYER_NETWORK, 0, 0);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
            {
                int err = Marshal.GetLastWin32Error();
                if (log != null) log("[钩子] 打开驱动失败，错误码 " + err + (err == 5 ? "（需要管理员权限）" : ""));
                handle = IntPtr.Zero;
                FreeLibrary(lib); lib = IntPtr.Zero;
                return false;
            }

            running = true;
            th = new Thread(Loop);
            th.IsBackground = true;
            th.Name = "JY-WinDivert";
            th.Start();
            if (log != null) log("[钩子] 驱动级命令钩子已启用（入站 UDP 4705/4808，需配合命令防火墙丢弃）");
            return true;
        }

        public static void Stop()
        {
            if (!running && handle == IntPtr.Zero) return;
            running = false;
            try { if (dShutdown != null && handle != IntPtr.Zero) dShutdown(handle, WINDIVERT_SHUTDOWN_BOTH); } catch { }
            try { if (th != null) th.Join(1500); } catch { }
            try { if (dClose != null && handle != IntPtr.Zero) dClose(handle); } catch { }
            handle = IntPtr.Zero;
            try { if (lib != IntPtr.Zero) FreeLibrary(lib); } catch { }
            lib = IntPtr.Zero;
            if (log != null) log("[钩子] 已关闭，本次共丢弃 " + drops + " 个危险命令包");
        }

        static void Loop()
        {
            IntPtr pkt = Marshal.AllocHGlobal(65535);
            IntPtr addr = Marshal.AllocHGlobal(64);
            try
            {
                while (running)
                {
                    uint recvLen = 0;
                    if (!dRecv(handle, pkt, 65535, out recvLen, addr))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (!running || err == 995) break;
                        Thread.Sleep(5);
                        continue;
                    }
                    if (recvLen == 0) continue;

                    int cmd = ExtractCommand(pkt, (int)recvLen);
                    bool drop = false;
                    if (JiYuSniffer.Firewall && IsDangerous(cmd)) drop = true;
                    else if (BlockAnnounce && cmd == 0x06) drop = true;
                    else if (BlockOpen && (cmd == 0x18 || cmd == 0x0F || cmd == 0x09)) drop = true;
                    if (drop)
                    {
                        drops++;
                        if (log != null && (DateTime.Now - lastLog).TotalMilliseconds > 600)
                        {
                            lastLog = DateTime.Now;
                            log("[钩子] 已丢弃教师命令 0x" + cmd.ToString("X2") + "  " + JiYuSniffer.CmdName((uint)cmd) + "（学生端收不到）");
                        }
                        continue;
                    }

                    uint sent = 0;
                    if (!dSend(handle, pkt, recvLen, out sent, addr))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (log != null && (DateTime.Now - lastLog).TotalMilliseconds > 2000)
                        {
                            lastLog = DateTime.Now;
                            log("[钩子] 放行失败，错误码 " + err);
                        }
                    }
                }
            }
            catch (Exception e) { if (log != null) log("[钩子] 线程异常：" + e.Message); }
            finally
            {
                Marshal.FreeHGlobal(pkt);
                Marshal.FreeHGlobal(addr);
            }
        }

        static int ExtractCommand(IntPtr buf, int len)
        {
            if (len < 28) return -1;
            byte v = (byte)(Marshal.ReadByte(buf, 0) >> 4);
            int ipHdr, proto;
            if (v == 4)
            {
                ipHdr = (Marshal.ReadByte(buf, 0) & 0x0F) * 4;
                if (ipHdr < 20 || len < ipHdr + 8) return -1;
                proto = Marshal.ReadByte(buf, 9);
            }
            else if (v == 6)
            {
                ipHdr = 40;
                if (len < ipHdr + 8) return -1;
                proto = Marshal.ReadByte(buf, 6);
            }
            else return -1;
            if (proto != 17) return -1;

            int off = ipHdr + 8;
            if (len < off + 4) return -1;
            if ((uint)Marshal.ReadInt32(buf, off) != M_DMOC) return -1;

            int dataLen = len - off;
            int cmdOff;
            if (dataLen >= 0x38 && Marshal.ReadInt32(buf, off + 0x2C) == 0x800) cmdOff = off + 0x34;
            else if (dataLen >= 0x30) cmdOff = off + 0x28;
            else return -1;
            if (len < cmdOff + 4) return -1;
            return Marshal.ReadInt32(buf, cmdOff);
        }

        static bool IsDangerous(int cmd)
        {
            return cmd == 0x02 || cmd == 0x0A || cmd == 0x13 || cmd == 0x14 || cmd == 0x15;
        }
    }
}
