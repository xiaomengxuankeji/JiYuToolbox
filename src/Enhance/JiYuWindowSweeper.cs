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
    internal static class JiYuWindowSweeper
    {
        const int WM_CLOSE = 0x0010;
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);

        static System.Windows.Forms.Timer loop;
        static Action<string> log;

        public static string SweepOnce(bool close)
        {
            List<int> pids = new List<int>();
            foreach (Process p in ProcCtl.Targets()) pids.Add(p.Id);
            if (pids.Count == 0) return "未发现极域进程";

            int hid = 0, closed = 0;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (!pids.Contains((int)pid)) return true;
                    if (!IsWindowVisible(h)) return true;
                    StringBuilder sb = new StringBuilder(128);
                    GetClassName(h, sb, 128);
                    string cls = sb.ToString();
                    if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Button") return true;
                    ShowWindow(h, 0);
                    hid++;
                    if (close) { PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); closed++; }
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return "已隐藏 " + hid + " 个极域窗口" + (close ? "，发送关闭 " + closed + " 个" : "");
        }

        public static void StartLoop(Action<string> logSink)
        {
            if (loop != null) return;
            log = logSink;
            loop = new System.Windows.Forms.Timer();
            loop.Interval = 800;
            loop.Tick += delegate { try { SweepOnce(false); } catch { } };
            loop.Start();
            if (log != null) log("[清场] 持续清场已开启（每 0.8 秒扫描一次）");
        }

        public static void StopLoop()
        {
            if (loop != null) { try { loop.Stop(); loop.Dispose(); } catch { } loop = null; }
            if (log != null) log("[清场] 持续清场已关闭");
        }
    }
}
