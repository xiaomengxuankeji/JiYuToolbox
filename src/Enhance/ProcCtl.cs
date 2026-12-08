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
    internal static class ProcCtl
    {
        const uint PROCESS_SUSPEND_RESUME = 0x0800;

        static System.Windows.Forms.Timer watch;
        static Action<string> watchLog;

        [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public static List<Process> Targets()
        {
            List<Process> list = new List<Process>();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string n = (p.ProcessName ?? "").ToLowerInvariant();
                    if (n == "studentmain" || n == "student" || n == "topmain" || n == "jk_main")
                        list.Add(p);
                }
                catch { }
            }
            return list;
        }

        public static void SuspendJiYu(Action<string> log)
        {
            int n = 0;
            foreach (Process p in Targets())
            {
                IntPtr h = IntPtr.Zero;
                try
                {
                    h = OpenProcess(PROCESS_SUSPEND_RESUME, false, (uint)p.Id);
                    if (h != IntPtr.Zero && NtSuspendProcess(h) == 0) { n++; if (log != null) log("[进程] 已挂起：" + p.ProcessName + " (" + p.Id + ")"); }
                }
                catch { }
                finally { if (h != IntPtr.Zero) CloseHandle(h); }
            }
            if (log != null) log("[进程] 挂起完成，共 " + n + " 个极域进程");
        }

        public static void ResumeJiYu(Action<string> log)
        {
            int n = 0;
            foreach (Process p in Targets())
            {
                IntPtr h = IntPtr.Zero;
                try
                {
                    h = OpenProcess(PROCESS_SUSPEND_RESUME, false, (uint)p.Id);
                    if (h != IntPtr.Zero && NtResumeProcess(h) == 0) { n++; if (log != null) log("[进程] 已恢复：" + p.ProcessName + " (" + p.Id + ")"); }
                }
                catch { }
                finally { if (h != IntPtr.Zero) CloseHandle(h); }
            }
            if (log != null) log("[进程] 恢复完成，共 " + n + " 个极域进程");
        }

        public static void KillJiYu(Action<string> log)
        {
            int n = 0;
            foreach (Process p in Targets())
            {
                try { p.Kill(); n++; if (log != null) log("[进程] 已结束：" + p.ProcessName + " (" + p.Id + ")"); }
                catch (Exception e) { if (log != null) log("[进程] 结束失败：" + e.Message); }
            }
            if (log != null) log("[进程] 强杀完成，共 " + n + " 个极域进程");
        }

        public static void StartWatch(Action<string> log)
        {
            if (watch != null) return;
            watchLog = log;
            watch = new System.Windows.Forms.Timer();
            watch.Interval = 1000;
            watch.Tick += delegate { TickWatch(); };
            watch.Start();
            if (log != null) log("[阻断] 已开启：新出现的极域进程将被立即结束");
        }

        public static void StopWatch()
        {
            if (watch != null) { try { watch.Stop(); watch.Dispose(); } catch { } watch = null; }
            if (watchLog != null) watchLog("[阻断] 已停止");
        }

        static void TickWatch()
        {
            foreach (Process p in Targets())
            {
                try
                {
                    string nm = p.ProcessName;
                    p.Kill();
                    if (watchLog != null) watchLog("[阻断] 已结束新出现的极域进程：" + nm + " (" + p.Id + ")");
                }
                catch { }
            }
        }
    }
}
