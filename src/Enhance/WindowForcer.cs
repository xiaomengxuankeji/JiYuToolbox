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
    internal static class WindowForcer
    {
        public static bool OnlyJiYu = true;

        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        const uint WS_VISIBLE = 0x10000000;
        const int WS_POPUP = unchecked((int)0x80000000);
        const int WS_OVERLAPPEDWINDOW = 0x00CF0000;
        const int WS_EX_TOPMOST = 0x00000008;
        const int WS_EX_TOOLWINDOW = 0x00000080;
        const uint SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040, SWP_NOACTIVATE = 0x0010, SWP_NOZORDER = 0x0004;
        const uint MONITOR_DEFAULTTONEAREST = 2;

        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int idx);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int idx, int val);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

        static System.Windows.Forms.Timer timer;
        static Action<string> log;
        static readonly Dictionary<IntPtr, DateTime> done = new Dictionary<IntPtr, DateTime>();

        public static void Start(Action<string> logSink)
        {
            if (timer != null) return;
            log = logSink;
            done.Clear();
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 500;
            timer.Tick += delegate { Tick(); };
            timer.Start();
            if (log != null) log("[窗口化] 已开启（" + (OnlyJiYu ? "仅极域进程" : "全部全屏程序") + "）");
        }

        public static void Stop()
        {
            if (timer != null) { try { timer.Stop(); timer.Dispose(); } catch { } timer = null; }
            if (log != null) log("[窗口化] 已关闭");
        }

        static void Tick()
        {
            try
            {
                uint self = (uint)Process.GetCurrentProcess().Id;
                EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    try
                    {
                        if (!IsWindowVisible(h)) return true;
                        string cls = "";
                        try { StringBuilder sb = new StringBuilder(64); GetClassName(h, sb, 64); cls = sb.ToString(); } catch { }
                        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Button" || cls == "SysShadow") return true;

                        uint pid;
                        GetWindowThreadProcessId(h, out pid);
                        if (pid == self || pid == 0) return true;

                        DateTime last;
                        if (done.TryGetValue(h, out last) && (DateTime.Now - last).TotalSeconds < 3) return true;

                        RECT r;
                        if (!GetWindowRect(h, out r)) return true;
                        IntPtr mon = MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST);
                        if (mon == IntPtr.Zero) return true;
                        MONITORINFO mi = new MONITORINFO();
                        mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                        if (!GetMonitorInfo(mon, ref mi)) return true;
                        RECT mr = mi.rcMonitor;

                        bool full = r.Left <= mr.Left + 2 && r.Top <= mr.Top + 2 && r.Right >= mr.Right - 2 && r.Bottom >= mr.Bottom - 2;
                        if (!full) return true;

                        if (OnlyJiYu && !IsJiYu(pid)) return true;

                        int sw = mr.Right - mr.Left, sh = mr.Bottom - mr.Top;
                        int w = sw * 3 / 4, hh = sh * 3 / 4;
                        int x = mr.Left + (sw - w) / 2, y = mr.Top + (sh - hh) / 2;

                        int style = GetWindowLong(h, GWL_STYLE);
                        style &= ~WS_POPUP;
                        style |= WS_OVERLAPPEDWINDOW | unchecked((int)WS_VISIBLE);
                        SetWindowLong(h, GWL_STYLE, style);
                        int ex = GetWindowLong(h, GWL_EXSTYLE);
                        ex &= ~(WS_EX_TOPMOST | WS_EX_TOOLWINDOW);
                        SetWindowLong(h, GWL_EXSTYLE, ex);
                        SetWindowPos(h, new IntPtr(-2), x, y, w, hh, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOACTIVATE | SWP_NOZORDER);
                        done[h] = DateTime.Now;
                        if (log != null) log("[窗口化] 已改为窗口模式：" + cls);
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
        }

        static bool IsJiYu(uint pid)
        {
            try
            {
                Process p = Process.GetProcessById((int)pid);
                string n = (p.ProcessName ?? "").ToLowerInvariant();
                return n.Contains("student") || n.Contains("topmain") || n.Contains("mythware") || n.Contains("jiyu");
            }
            catch { return false; }
        }
    }
}
