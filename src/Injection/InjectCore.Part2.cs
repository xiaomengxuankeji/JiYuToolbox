using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace JiYuToolbox
{
    internal static partial class InjectCore
    {
        static byte[] BuildData(IntPtr fn, IntPtr[] args)
        {
            int ps = IntPtr.Size;
            byte[] b = new byte[ps * 5];
            PutPtr(b, 0, fn);
            for (int i = 0; i < 4; i++) PutPtr(b, ps * (i + 1), args[i]);
            return b;
        }

        static void PutPtr(byte[] b, int off, IntPtr v)
        {
            if (IntPtr.Size == 8)
            {
                byte[] t = BitConverter.GetBytes((long)v);
                Array.Copy(t, 0, b, off, 8);
            }
            else
            {
                byte[] t = BitConverter.GetBytes((int)v);
                Array.Copy(t, 0, b, off, 4);
            }
        }

        public static string UnloadModule(int pid, string moduleName)
        {
            Elevate();
            string err;
            if (!SameArch(pid, out err)) return "失败：" + err;
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            IntPtr th = IntPtr.Zero;
            try
            {
                IntPtr baseAddr = FindModuleBase(pid, moduleName);
                if (baseAddr == IntPtr.Zero) return "失败：目标进程未加载模块 " + moduleName;
                IntPtr fn = RemoteProcAddress(pid, "kernel32.dll", "FreeLibrary");
                if (fn == IntPtr.Zero) return "失败：无法定位 FreeLibrary";
                int tid = 0;
                th = CreateRemoteThread(h, IntPtr.Zero, 0, fn, baseAddr, 0, out tid);
                if (th == IntPtr.Zero) return "失败：CreateRemoteThread 失败，错误 " + Marshal.GetLastWin32Error();
                WaitForSingleObject(th, 5000);
                uint code = 0;
                GetExitCodeThread(th, out code);
                string verify = ModuleLoaded(pid, moduleName) ? "模块审计：该模块仍在列表中（加载计数 >1，未被卸载）" : "模块审计：该模块已从列表移除";
                if (code == 259) return "成功：FreeLibrary 调用已发起，尚未返回；" + verify;
                return (code != 0 ? "成功：" : "失败：") + "FreeLibrary(" + moduleName + ") 返回 " + code + "；" + verify;
            }
            catch (Exception ex) { return "失败：" + ex.Message; }
            finally { if (th != IntPtr.Zero) CloseHandle(th); CloseHandle(h); }
        }

        public static string Freeze(int pid)
        {
            Elevate();
            string err;
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            try
            {
                int r = NtSuspendProcess(h);
                if (r == 0) return "成功：已冻结进程 PID " + pid + "（线程全部挂起，进程不退出）";
                return "失败：NtSuspendProcess 返回 0x" + r.ToString("X8");
            }
            finally { CloseHandle(h); }
        }

        public static string Resume(int pid)
        {
            Elevate();
            string err;
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            try
            {
                int r = NtResumeProcess(h);
                if (r == 0) return "成功：已恢复进程 PID " + pid;
                return "失败：NtResumeProcess 返回 0x" + r.ToString("X8");
            }
            finally { CloseHandle(h); }
        }

        static List<IntPtr> WindowsOf(int pid)
        {
            List<IntPtr> list = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr lp)
            {
                int p = 0;
                GetWindowThreadProcessId(h, out p);
                if (p == pid) list.Add(h);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static string WindowList(int pid)
        {
            List<IntPtr> ws = WindowsOf(pid);
            if (ws.Count == 0) return "目标进程没有顶层窗口";
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("目标窗口共 " + ws.Count + " 个：");
            for (int i = 0; i < ws.Count; i++)
            {
                StringBuilder t = new StringBuilder(256);
                GetWindowTextW(ws[i], t, 256);
                sb.AppendLine("  HWND 0x" + ws[i].ToInt64().ToString("X") + "  "
                    + (IsWindowVisible(ws[i]) ? "显示" : "隐藏") + "  " + t.ToString());
            }
            return sb.ToString().TrimEnd();
        }

        public static string HideWindows(int pid)
        {
            List<IntPtr> ws = WindowsOf(pid);
            int n = 0;
            for (int i = 0; i < ws.Count; i++)
                if (ShowWindow(ws[i], SW_HIDE)) n++;
            if (ws.Count == 0) return "目标进程没有顶层窗口";
            return "成功：已对 " + ws.Count + " 个窗口发送隐藏命令，实际生效 " + n + " 个";
        }

        public static string CloseWindows(int pid)
        {
            List<IntPtr> ws = WindowsOf(pid);
            int n = 0;
            for (int i = 0; i < ws.Count; i++)
                if (PostMessage(ws[i], WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) n++;
            if (ws.Count == 0) return "目标进程没有顶层窗口";
            return "成功：已向 " + n + " 个窗口投递 WM_CLOSE";
        }

        public static string State(int pid)
        {
            StringBuilder sb = new StringBuilder();
            int a = Arch(pid);
            sb.Append("PID " + pid + "  " + ArchText(a));
            try
            {
                Process p = Process.GetProcessById(pid);
                sb.Append("  " + p.ProcessName + ".exe");
                try { sb.Append("  " + p.MainModule.FileName); } catch { }
                sb.Append("  线程 " + p.Threads.Count);
            }
            catch { }
            List<IntPtr> ws = WindowsOf(pid);
            sb.Append("  窗口 " + ws.Count);
            return sb.ToString();
        }

        public static string ModuleAudit(int pid)
        {
            List<ModuleInfo> ms = Modules(pid);
            if (ms.Count == 0) return "失败：无法枚举模块（权限不足或进程已退出）";
            StringBuilder sb = new StringBuilder();
            int ext = 0;
            for (int i = 0; i < ms.Count; i++)
            {
                string path = ms[i].Path == null ? "" : ms[i].Path;
                bool system = path.IndexOf("\\Windows\\", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("\\WinSxS\\", StringComparison.OrdinalIgnoreCase) >= 0;
                if (system) continue;
                ext++;
                sb.AppendLine("  0x" + ms[i].Base.ToInt64().ToString("X") + "  " + ms[i].Name + "  " + path);
            }
            if (ext == 0) return "模块审计：共 " + ms.Count + " 个模块，其中没有非系统模块";
            return "模块审计：共 " + ms.Count + " 个模块，非系统模块 " + ext + " 个：\r\n" + sb.ToString().TrimEnd();
        }

        static string Step(StringBuilder sb, string name, string result)
        {
            sb.AppendLine("[" + name + "] " + result);
            return result;
        }

        public static string AutoChain(int pid)
        {
            Elevate();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 一键接管 PID " + pid + " ===");

            Step(sb, "1 解除限制窗口", UnlockRestrictionWindows(pid));
            Step(sb, "2 关闭极域窗口", CloseWindows(pid));
            Step(sb, "3 模块审计", ModuleAudit(pid));
            sb.AppendLine("一键接管完成（每步结果见上，失败项请单独排查）");
            return sb.ToString().TrimEnd();
        }

        public static string BossChain(int pid)
        {
            Elevate();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 一键反制 PID " + pid + " ===");
            Step(sb, "1 隐藏窗口", HideWindows(pid));
            string f = Freeze(pid);
            Step(sb, "2 冻结进程", f);
            if (!f.StartsWith("成功"))
                sb.AppendLine("提示：冻结失败，可能已被目标进程保护；可尝试单独【关闭窗口】。");
            sb.AppendLine("一键反制完成（教师端被挂起，可用【恢复进程】还原）");
            return sb.ToString().TrimEnd();
        }

        static string UnlockRestrictionWindows(int pid)
        {
            List<IntPtr> ws = WindowsOf(pid);
            if (ws.Count == 0) return "目标进程没有顶层窗口";
            int hidden = 0, closed = 0;
            for (int i = 0; i < ws.Count; i++)
            {
                IntPtr w = ws[i];
                if (!IsWindowVisible(w)) continue;
                if (ShowWindow(w, SW_HIDE)) { hidden++; }
                PostMessage(w, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                closed++;
            }
            return "可见窗口 " + hidden + " 个已隐藏，并向 " + closed + " 个窗口发送 WM_CLOSE";
        }

        public static string Execute(string[] a)
        {
            if (a == null || a.Length == 0) return "失败：没有命令";
            string cmd = a[0].ToLowerInvariant();
            int pid = a.Length >= 2 ? ParseInt(a[1]) : 0;
            try
            {
                switch (cmd)
                {
                    case "inject":
                        if (a.Length < 3) return "失败：缺少 DLL 路径";
                        return InjectDll(pid, a[2]);
                    case "apc":
                        if (a.Length < 3) return "失败：缺少 DLL 路径";
                        return ApcInject(pid, a[2]);
                    case "call":
                        if (a.Length < 3) return "失败：缺少 DLL 名";
                        return RemoteCall(pid, a[2], a.Length >= 4 ? a[3] : "",
                            a.Length >= 5 ? a[4] : "", a.Length >= 6 ? a[5] : "",
                            a.Length >= 7 ? a[6] : "", a.Length >= 8 ? a[7] : "");
                    case "unload":
                        if (a.Length < 3) return "失败：缺少模块名";
                        return UnloadModule(pid, a[2]);
                    case "freeze":
                        return Freeze(pid);
                    case "resume":
                        return Resume(pid);
                    case "hide":
                        return HideWindows(pid);
                    case "close":
                        return CloseWindows(pid);
                    case "windows":
                        return WindowList(pid);
                    case "modules":
                        return ModuleAudit(pid);
                    case "state":
                        return State(pid);
                    case "auto":
                        return AutoChain(pid);
                    case "boss":
                        return BossChain(pid);
                    default:
                        return "失败：未知命令 " + cmd;
                }
            }
            catch (Exception ex)
            {
                return "失败：" + ex.GetType().Name + "：" + ex.Message;
            }
        }

        static int ParseInt(string s)
        {
            int n = 0;
            int.TryParse(s, out n);
            return n;
        }
    }
}
