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
    internal static class HotkeyHub
    {
        const int WM_HOTKEY = 0x0312;
        const uint MOD_ALT = 0x0001;
        const int ID_W = 0x4A01, ID_C = 0x4A02, ID_B = 0x4A03;

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);

        class Wnd : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY)
                {
                    int id = m.WParam.ToInt32();
                    try
                    {
                        if (id == ID_W) MinimizeFore();
                        else if (id == ID_C) KillFore();
                        else if (id == ID_B) BringMain();
                    }
                    catch { }
                    return;
                }
                base.WndProc(ref m);
            }
        }

        static Wnd wnd;
        static Action<string> log;

        public static bool Start(Action<string> logSink)
        {
            if (wnd != null) return true;
            log = logSink;
            wnd = new Wnd();
            CreateParams cp = new CreateParams();
            cp.Caption = "JYEnhance_Hotkeys";
            cp.Style = 0;
            wnd.CreateHandle(cp);
            bool a = RegisterHotKey(wnd.Handle, ID_W, MOD_ALT, 0x57);
            bool b = RegisterHotKey(wnd.Handle, ID_C, MOD_ALT, 0x43);
            bool c = RegisterHotKey(wnd.Handle, ID_B, MOD_ALT, 0x42);
            if (!a && !b && !c)
            {
                try { wnd.DestroyHandle(); } catch { }
                wnd = null;
                if (log != null) log("[快捷键] 注册失败，可能已被其他程序占用");
                return false;
            }
            if (log != null) log("[快捷键] 已启用：Alt+W 最小化焦点窗口 / Alt+C 结束焦点进程 / Alt+B 唤回本程序");
            return true;
        }

        public static void Stop()
        {
            if (wnd == null) return;
            try { UnregisterHotKey(wnd.Handle, ID_W); } catch { }
            try { UnregisterHotKey(wnd.Handle, ID_C); } catch { }
            try { UnregisterHotKey(wnd.Handle, ID_B); } catch { }
            try { wnd.DestroyHandle(); } catch { }
            wnd = null;
            if (log != null) log("[快捷键] 已关闭");
        }

        static bool IsSelf(uint pid)
        {
            return pid == (uint)Process.GetCurrentProcess().Id;
        }

        static void MinimizeFore()
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return;
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid == 0 || IsSelf(pid)) return;
            ShowWindow(h, 6);
        }

        static void KillFore()
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return;
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid == 0 || IsSelf(pid)) return;
            try
            {
                Process p = Process.GetProcessById((int)pid);
                string n = (p.ProcessName ?? "").ToLowerInvariant();
                if (n == "explorer" || n == "csrss" || n == "winlogon" || n == "dwm") return;
                p.Kill();
                if (log != null) log("[快捷键] 已结束焦点进程：" + p.ProcessName + " (" + pid + ")");
            }
            catch { }
        }

        static void BringMain()
        {
            try
            {
                if (Application.OpenForms.Count == 0) return;
                Form f = Application.OpenForms[0];
                f.Show();
                if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
                f.Activate();
                SetForegroundWindow(f.Handle);
            }
            catch { }
        }
    }
}
