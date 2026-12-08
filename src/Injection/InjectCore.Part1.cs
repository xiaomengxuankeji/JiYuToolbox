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
        const uint PROCESS_TERMINATE = 0x0001;
        const uint PROCESS_CREATE_THREAD = 0x0002;
        const uint PROCESS_VM_OPERATION = 0x0008;
        const uint PROCESS_VM_READ = 0x0010;
        const uint PROCESS_VM_WRITE = 0x0020;
        const uint PROCESS_QUERY_INFORMATION = 0x0400;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const uint PROCESS_SUSPEND_RESUME = 0x0800;
        const uint PROCESS_ALL = PROCESS_TERMINATE | PROCESS_CREATE_THREAD | PROCESS_VM_OPERATION
            | PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_QUERY_INFORMATION | PROCESS_SUSPEND_RESUME;

        const uint MEM_COMMIT = 0x1000;
        const uint MEM_RESERVE = 0x2000;
        const uint MEM_RELEASE = 0x8000;
        const uint PAGE_READWRITE = 0x04;
        const uint PAGE_EXECUTE_READWRITE = 0x40;

        const uint TH32CS_SNAPMODULE = 0x00000008;
        const uint TH32CS_SNAPMODULE32 = 0x00000010;
        const uint TH32CS_SNAPTHREAD = 0x00000004;

        const uint THREAD_SET_CONTEXT = 0x0010;
        const uint THREAD_QUERY_INFORMATION = 0x0040;

        const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        const uint TOKEN_QUERY = 0x0008;
        const int SE_PRIVILEGE_ENABLED = 0x0002;

        const int SW_HIDE = 0;
        const uint WM_CLOSE = 0x0010;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr addr, int size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool VirtualFreeEx(IntPtr h, IntPtr addr, int size, uint type);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out int written);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateRemoteThread(IntPtr h, IntPtr attrs, int stackSize, IntPtr start, IntPtr param, uint flags, out int tid);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetExitCodeThread(IntPtr hThread, out uint code);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibrary(string path);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)]
        static extern IntPtr GetProcAddress(IntPtr mod, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool IsWow64Process(IntPtr h, out bool wow);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenThread(uint access, bool inherit, int tid);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern int QueueUserAPC(IntPtr pfn, IntPtr thread, IntPtr data);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Module32FirstW(IntPtr snap, ref MODULEENTRY32W me);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool Module32NextW(IntPtr snap, ref MODULEENTRY32W me);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool Thread32First(IntPtr snap, ref THREADENTRY32 te);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool Thread32Next(IntPtr snap, ref THREADENTRY32 te);
        [DllImport("ntdll.dll")]
        static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")]
        static extern int NtResumeProcess(IntPtr h);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr h, uint acc, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool LookupPrivilegeValue(string host, string name, ref LUID luid);
        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES st, int len, IntPtr prev, IntPtr retLen);

        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumProc cb, IntPtr lp);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool PostMessage(IntPtr h, uint msg, IntPtr wp, IntPtr lp);

        delegate bool EnumProc(IntPtr h, IntPtr lp);

        [StructLayout(LayoutKind.Sequential)]
        struct LUID { public int LowPart; public int HighPart; }
        [StructLayout(LayoutKind.Sequential)]
        struct TOKEN_PRIVILEGES { public int PrivilegeCount; public LUID Luid; public int Attributes; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MODULEENTRY32W
        {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public IntPtr modBaseAddr;
            public uint modBaseSize;
            public IntPtr hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExePath;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct THREADENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ThreadID;
            public uint th32OwnerProcessID;
            public int tpBasePri;
            public int tpDeltaPri;
            public uint dwFlags;
        }

        public static bool Elevate()
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token)) return false;
                LUID luid = new LUID();
                if (!LookupPrivilegeValue(null, "SeDebugPrivilege", ref luid)) return false;
                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Luid = luid;
                tp.Attributes = SE_PRIVILEGE_ENABLED;
                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch { return false; }
            finally { if (token != IntPtr.Zero) CloseHandle(token); }
        }

        public static int Arch(int pid)
        {
            if (pid <= 0) return 0;
            if (!Environment.Is64BitOperatingSystem) return 1;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) h = OpenProcess(PROCESS_QUERY_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return 0;
            try
            {
                bool wow = false;
                if (!IsWow64Process(h, out wow)) return 0;
                return wow ? 1 : 2;
            }
            finally { CloseHandle(h); }
        }

        static bool SameArch(int pid, out string err)
        {
            err = "";
            int a = Arch(pid);
            if (a == 0) { err = "无法查询目标进程位数（权限不足或进程已退出）"; return false; }
            int host = IntPtr.Size == 4 ? 1 : 2;
            if (a == host) return true;
            err = "位数不匹配：目标 " + (a == 1 ? "32 位" : "64 位") + "，当前进程 " + (host == 1 ? "32 位" : "64 位");
            return false;
        }

        static string ArchText(int a)
        {
            return a == 1 ? "32 位" : (a == 2 ? "64 位" : "未知");
        }

        public static List<ModuleInfo> Modules(int pid)
        {
            List<ModuleInfo> list = new List<ModuleInfo>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, pid);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return list;
            try
            {
                MODULEENTRY32W me = new MODULEENTRY32W();
                me.dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32W));
                bool ok = Module32FirstW(snap, ref me);
                while (ok)
                {
                    ModuleInfo mi = new ModuleInfo();
                    mi.Name = me.szModule;
                    mi.Base = me.modBaseAddr;
                    mi.Size = (int)me.modBaseSize;
                    mi.Path = me.szExePath;
                    list.Add(mi);
                    ok = Module32NextW(snap, ref me);
                }
            }
            catch { }
            finally { CloseHandle(snap); }
            return list;
        }

        static IntPtr FindModuleBase(int pid, string dllName)
        {
            string want = Path.GetFileName(dllName);
            List<ModuleInfo> ms = Modules(pid);
            for (int i = 0; i < ms.Count; i++)
                if (string.Equals(Path.GetFileName(ms[i].Name), want, StringComparison.OrdinalIgnoreCase))
                    return ms[i].Base;
            return IntPtr.Zero;
        }

        static bool ModuleLoaded(int pid, string dllName)
        {
            string want = Path.GetFileName(dllName);
            List<ModuleInfo> ms = Modules(pid);
            for (int i = 0; i < ms.Count; i++)
                if (string.Equals(Path.GetFileName(ms[i].Name), want, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        static IntPtr RemoteProcAddress(int pid, string dllName, string funcName)
        {
            IntPtr localMod = GetModuleHandle(dllName);
            if (localMod == IntPtr.Zero)
            {
                try { localMod = LoadLibrary(Path.Combine(Environment.SystemDirectory, dllName)); } catch { }
            }
            if (localMod == IntPtr.Zero) return IntPtr.Zero;
            IntPtr localProc = GetProcAddress(localMod, funcName);
            if (localProc == IntPtr.Zero) return IntPtr.Zero;
            IntPtr targetBase = FindModuleBase(pid, dllName);
            if (targetBase == IntPtr.Zero) return IntPtr.Zero;
            long off = (long)localProc - (long)localMod;
            return new IntPtr((long)targetBase + off);
        }

        static List<int> ThreadsOf(int pid)
        {
            List<int> list = new List<int>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return list;
            try
            {
                THREADENTRY32 te = new THREADENTRY32();
                te.dwSize = (uint)Marshal.SizeOf(typeof(THREADENTRY32));
                bool ok = Thread32First(snap, ref te);
                while (ok)
                {
                    if ((int)te.th32OwnerProcessID == pid) list.Add((int)te.th32ThreadID);
                    ok = Thread32Next(snap, ref te);
                }
            }
            catch { }
            finally { CloseHandle(snap); }
            return list;
        }

        static IntPtr OpenTarget(int pid, out string err)
        {
            err = "";
            IntPtr h = OpenProcess(PROCESS_ALL, false, pid);
            if (h == IntPtr.Zero)
                h = OpenProcess(PROCESS_CREATE_THREAD | PROCESS_VM_OPERATION | PROCESS_VM_WRITE
                    | PROCESS_VM_READ | PROCESS_QUERY_INFORMATION | PROCESS_SUSPEND_RESUME, false, pid);
            if (h == IntPtr.Zero)
                err = "OpenProcess 被拒绝（错误 " + Marshal.GetLastWin32Error() + "），请以管理员身份运行";
            return h;
        }

        public static string InjectDll(int pid, string dllPath)
        {
            Elevate();
            string err;
            if (!SameArch(pid, out err)) return "失败：" + err;
            if (!File.Exists(dllPath)) return "失败：DLL 不存在 → " + dllPath;
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            IntPtr buf = IntPtr.Zero, th = IntPtr.Zero;
            try
            {
                byte[] pathBytes = Encoding.Unicode.GetBytes(dllPath);
                int size = pathBytes.Length + 2;
                buf = VirtualAllocEx(h, IntPtr.Zero, size, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                if (buf == IntPtr.Zero) return "失败：VirtualAllocEx 失败，错误 " + Marshal.GetLastWin32Error();
                int written = 0;
                if (!WriteProcessMemory(h, buf, pathBytes, pathBytes.Length, out written))
                    return "失败：WriteProcessMemory 失败，错误 " + Marshal.GetLastWin32Error();
                IntPtr start = RemoteProcAddress(pid, "kernel32.dll", "LoadLibraryW");
                if (start == IntPtr.Zero) return "失败：无法定位目标进程中的 LoadLibraryW（kernel32 未在模块列表中找到）";
                int tid = 0;
                th = CreateRemoteThread(h, IntPtr.Zero, 0, start, buf, 0, out tid);
                if (th == IntPtr.Zero) return "失败：CreateRemoteThread 失败，错误 " + Marshal.GetLastWin32Error() + "（可能被目标进程或安全策略拦截）";
                uint wr = WaitForSingleObject(th, 8000);
                uint code = 0;
                GetExitCodeThread(th, out code);
                string verify = ModuleLoaded(pid, dllPath) ? "模块审计：已在目标模块列表中找到该 DLL" : "模块审计：暂未在模块列表中发现（可能延迟加载）";
                if (code == 259) return "成功：远程线程已创建（PID " + pid + "），LoadLibraryW 尚未返回；" + verify;
                if (code != 0) return "成功：DLL 已注入 → " + Path.GetFileName(dllPath) + "，LoadLibraryW 返回 0x" + code.ToString("X") + "；" + verify;
                return "失败：LoadLibraryW 返回 0（目标拒绝加载该 DLL，可能是位数/依赖/路径问题）；" + verify;
            }
            catch (Exception ex) { return "失败：" + ex.Message; }
            finally
            {
                if (th != IntPtr.Zero) CloseHandle(th);
                if (buf != IntPtr.Zero) VirtualFreeEx(h, buf, 0, MEM_RELEASE);
                CloseHandle(h);
            }
        }

        public static string ApcInject(int pid, string dllPath)
        {
            Elevate();
            string err;
            if (!SameArch(pid, out err)) return "失败：" + err;
            if (!File.Exists(dllPath)) return "失败：DLL 不存在 → " + dllPath;
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            IntPtr buf = IntPtr.Zero;
            try
            {
                byte[] pathBytes = Encoding.Unicode.GetBytes(dllPath);
                buf = VirtualAllocEx(h, IntPtr.Zero, pathBytes.Length + 2, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                if (buf == IntPtr.Zero) return "失败：VirtualAllocEx 失败，错误 " + Marshal.GetLastWin32Error();
                int written = 0;
                if (!WriteProcessMemory(h, buf, pathBytes, pathBytes.Length, out written))
                    return "失败：WriteProcessMemory 失败，错误 " + Marshal.GetLastWin32Error();
                IntPtr start = RemoteProcAddress(pid, "kernel32.dll", "LoadLibraryW");
                if (start == IntPtr.Zero) return "失败：无法定位 LoadLibraryW";
                List<int> tids = ThreadsOf(pid);
                int queued = 0, denied = 0;
                for (int i = 0; i < tids.Count; i++)
                {
                    IntPtr th = OpenThread(THREAD_SET_CONTEXT, false, tids[i]);
                    if (th == IntPtr.Zero)
                    {
                        th = OpenThread(THREAD_SET_CONTEXT | THREAD_QUERY_INFORMATION, false, tids[i]);
                    }
                    if (th == IntPtr.Zero) { denied++; continue; }
                    try
                    {
                        int r = QueueUserAPC(start, th, buf);
                        if (r != 0) queued++;
                        else denied++;
                    }
                    finally { CloseHandle(th); }
                }
                if (queued == 0) return "失败：APC 未能排队（线程 " + tids.Count + " 个，全部被拒绝）";
                string verify = ModuleLoaded(pid, dllPath) ? "模块审计：DLL 已出现在目标模块列表" : "模块审计：DLL 尚未出现在模块列表";
                return "成功：已向 " + queued + " 个线程排队 APC（共 " + tids.Count + " 个线程，拒绝 " + denied + " 个）；"
                    + "线程进入可警报等待时执行；" + verify;
            }
            catch (Exception ex) { return "失败：" + ex.Message; }
            finally
            {
                if (buf != IntPtr.Zero) VirtualFreeEx(h, buf, 0, MEM_RELEASE);
                CloseHandle(h);
            }
        }

        public static string RemoteCall(int pid, string dllName, string funcName, string a1, string a2, string a3, string a4)
        {
            Elevate();
            string err;
            if (!SameArch(pid, out err)) return "失败：" + err;
            if (string.IsNullOrEmpty(funcName)) return "失败：函数名为空";
            IntPtr h = OpenTarget(pid, out err);
            if (h == IntPtr.Zero) return "失败：" + err;
            List<IntPtr> allocs = new List<IntPtr>();
            IntPtr stubMem = IntPtr.Zero, dataMem = IntPtr.Zero, th = IntPtr.Zero;
            try
            {
                IntPtr fn = RemoteProcAddress(pid, dllName, funcName);
                if (fn == IntPtr.Zero) return "失败：目标进程未加载 " + dllName + " 或找不到导出函数 " + funcName;

                string[] raw = new string[] { a1, a2, a3, a4 };
                IntPtr[] vals = new IntPtr[4];
                for (int i = 0; i < 4; i++)
                {
                    vals[i] = IntPtr.Zero;
                    string s = raw[i] == null ? "" : raw[i].Trim();
                    if (s.Length == 0) continue;
                    if (s.StartsWith("s:", StringComparison.OrdinalIgnoreCase))
                    {
                        string text = s.Substring(2);
                        byte[] wb = Encoding.Unicode.GetBytes(text);
                        IntPtr mem = VirtualAllocEx(h, IntPtr.Zero, wb.Length + 2, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                        if (mem == IntPtr.Zero) return "失败：分配远程字符串失败，错误 " + Marshal.GetLastWin32Error();
                        int wr0 = 0;
                        WriteProcessMemory(h, mem, wb, wb.Length, out wr0);
                        allocs.Add(mem);
                        vals[i] = mem;
                    }
                    else if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    {
                        int n;
                        try { n = Convert.ToInt32(s.Substring(2), 16); } catch { n = 0; }
                        vals[i] = new IntPtr(n);
                    }
                    else
                    {
                        int n;
                        if (int.TryParse(s, out n)) vals[i] = new IntPtr(n);
                    }
                }

                byte[] data = BuildData(fn, vals);
                dataMem = VirtualAllocEx(h, IntPtr.Zero, data.Length, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
                if (dataMem == IntPtr.Zero) return "失败：分配参数块失败，错误 " + Marshal.GetLastWin32Error();
                int wr1 = 0;
                if (!WriteProcessMemory(h, dataMem, data, data.Length, out wr1)) return "失败：写入参数块失败";

                byte[] stub = IntPtr.Size == 8 ? Stub64 : Stub32;
                stubMem = VirtualAllocEx(h, IntPtr.Zero, stub.Length, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
                if (stubMem == IntPtr.Zero) return "失败：分配 stub 失败，错误 " + Marshal.GetLastWin32Error();
                int wr2 = 0;
                if (!WriteProcessMemory(h, stubMem, stub, stub.Length, out wr2)) return "失败：写入 stub 失败";

                int tid = 0;
                th = CreateRemoteThread(h, IntPtr.Zero, 0, stubMem, dataMem, 0, out tid);
                if (th == IntPtr.Zero) return "失败：CreateRemoteThread 失败，错误 " + Marshal.GetLastWin32Error() + "（可能被拦截）";
                WaitForSingleObject(th, 5000);
                uint code = 0;
                GetExitCodeThread(th, out code);
                if (code == 259) return "成功：远程线程已启动并在运行中（" + dllName + "!" + funcName + "），如弹窗请到目标窗口处理";
                return "成功：" + dllName + "!" + funcName + " 已在目标进程执行，线程返回 0x" + code.ToString("X");
            }
            catch (Exception ex) { return "失败：" + ex.Message; }
            finally
            {
                if (th != IntPtr.Zero) CloseHandle(th);
                if (stubMem != IntPtr.Zero) VirtualFreeEx(h, stubMem, 0, MEM_RELEASE);
                if (dataMem != IntPtr.Zero) VirtualFreeEx(h, dataMem, 0, MEM_RELEASE);
                for (int i = 0; i < allocs.Count; i++) VirtualFreeEx(h, allocs[i], 0, MEM_RELEASE);
                CloseHandle(h);
            }
        }

        static readonly byte[] Stub64 = new byte[]
        {
            0x48, 0x8B, 0x01,
            0x4C, 0x8B, 0x49, 0x20,
            0x4C, 0x8B, 0x41, 0x18,
            0x48, 0x8B, 0x51, 0x10,
            0x48, 0x8B, 0x49, 0x08,
            0x48, 0x83, 0xEC, 0x28,
            0xFF, 0xD0,
            0x48, 0x83, 0xC4, 0x28,
            0xC3
        };

        static readonly byte[] Stub32 = new byte[]
        {
            0x8B, 0x74, 0x24, 0x04,
            0x8B, 0x06,
            0x89, 0xE5,
            0xFF, 0x76, 0x10,
            0xFF, 0x76, 0x0C,
            0xFF, 0x76, 0x08,
            0xFF, 0x76, 0x04,
            0xFF, 0xD0,
            0x89, 0xEC,
            0xC3
        };
    }
}
