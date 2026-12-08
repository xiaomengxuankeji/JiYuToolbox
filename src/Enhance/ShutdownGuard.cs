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
    internal static class ShutdownGuard
    {
        const int WM_QUERYENDSESSION = 0x0011;
        const int WM_ENDSESSION = 0x0016;

        class HiddenWnd : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_QUERYENDSESSION) { m.Result = IntPtr.Zero; return; }
                if (m.Msg == WM_ENDSESSION) { m.Result = IntPtr.Zero; return; }
                base.WndProc(ref m);
            }
        }

        static HiddenWnd wnd;
        static System.Windows.Forms.Timer timer;
        static Action<string> log;

        public static void Start(Action<string> logSink)
        {
            if (timer != null) return;
            log = logSink;
            if (wnd == null)
            {
                wnd = new HiddenWnd();
                CreateParams cp = new CreateParams();
                cp.Caption = "JYEnhance_ShutdownGuard";
                cp.Style = 0;
                wnd.CreateHandle(cp);
            }
            timer = new System.Windows.Forms.Timer();
            timer.Interval = 600;
            timer.Tick += delegate { Tick(); };
            timer.Start();
            if (log != null) log("[拦截关机] 已开启：拒绝关机消息 + 监控极域 Shutdown.exe");
        }

        public static void Stop()
        {
            if (timer != null) { try { timer.Stop(); timer.Dispose(); } catch { } timer = null; }
            if (wnd != null) { try { wnd.DestroyHandle(); } catch { } wnd = null; }
            if (log != null) log("[拦截关机] 已关闭");
        }

        static void Tick()
        {
            string[] names = new string[] { "Shutdown", "shutdown" };
            foreach (string n in names)
            {
                Process[] ps;
                try { ps = Process.GetProcessesByName(n); } catch { continue; }
                foreach (Process p in ps)
                {
                    try
                    {
                        string path = "";
                        try { path = p.MainModule.FileName; } catch { }
                        if (path.Length == 0) continue;
                        string lp = path.ToLowerInvariant();
                        if (lp.Contains("mythware") || lp.Contains("极域") || lp.Contains("jiyu") || lp.Contains("student"))
                        {
                            p.Kill();
                            if (log != null) log("[拦截关机] 已拦截极域关机辅助进程：" + path);
                        }
                    }
                    catch { }
                }
            }
        }
    }
}
