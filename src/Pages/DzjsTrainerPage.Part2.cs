using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using ToolboxCommon;

namespace JiYuToolbox
{
    internal partial class DzjsTrainerPage : Control
    {
        private void RefreshStatus()
        {
            if (IsDisposed) return;
            BeginInvoke(new Action(delegate()
            {
                bool connected = driverReady && hKDrv != IntPtr.Zero && hKDrv != (IntPtr)(-1);
                bool svcRunning = IsDriverLoaded();
                bool isAdmin = IsAdmin();
                string connStr = connected ? "✅ 已连接" : (svcRunning ? "⚠ 驱动服务运行中但未连接" : "❌ 未连接");
                lblStatus.Text = connStr + "  |  管理员: " + (isAdmin ? "✅" : "⚠ 否");
                lblStatus.ForeColor = connected ? UI.Green : (isAdmin ? UI.Accent : UI.Red);
            }));
        }

        private bool IsDriverLoaded()
        {
            try
            {
                var sc = Native.OpenSCManager(null, null, Native.SCANNER_READ);
                if (sc == IntPtr.Zero) return false;
                try
                {
                    var hSvc = Native.OpenService(sc, DriverServiceName, Native.SERVICE_QUERY_STATUS);
                    if (hSvc == IntPtr.Zero) { Native.CloseServiceHandle(sc); return false; }
                    try
                    {
                        var status = new Native.SERVICE_STATUS();
                        if (Native.QueryServiceStatus(hSvc, out status))
                            return status.dwCurrentState == Native.SERVICE_RUNNING;
                        return false;
                    }
                    finally { Native.CloseServiceHandle(hSvc); }
                }
                finally { Native.CloseServiceHandle(sc); }
            }
            catch { return false; }
        }

        private void RefreshProcesses()
        {
            AppendLog("=== 扫描学生端进程 ===");
            lstProcesses.Items.Clear();
            int count = 0;
            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    string name = (proc.ProcessName ?? "").ToLowerInvariant();
                    foreach (var target in StudentProcs)
                    {
                        if (name.Contains(target.ToLowerInvariant()))
                        {
                            lstProcesses.Items.Add(string.Format("{0,-30} PID={1}", proc.ProcessName, proc.Id));
                            count++;
                            AppendLog("发现：" + proc.ProcessName + " (PID=" + proc.Id + ")");
                            break;
                        }
                    }
                }
                catch { }
            }
            if (count == 0) { lstProcesses.Items.Add("（未检测到学生端进程）"); AppendLog("未发现学生端进程"); }
            else AppendLog("共发现 " + count + " 个学生端进程");
        }

        private int ParsePidFromSelected()
        {
            if (lstProcesses.SelectedIndex < 0) return 0;
            int pid = 0;
            foreach (var p in lstProcesses.SelectedItem.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (p.StartsWith("PID=")) { int.TryParse(p.Substring(4), out pid); break; }
            return pid;
        }

        private void KillSelected()
        {
            if (!CheckDriverReady()) return;
            int pid = ParsePidFromSelected();
            if (pid == 0) { AppendLog("请先在列表中选择要终止的进程"); return; }
            AppendLog(">>> 内核终止 PID=" + pid + " (CTL_KILL_PROCESS)");
            int status;
            if (SendProcessIoctl((uint)pid, CTL_KILL_PROCESS, out status))
                AppendLog("✅ 进程 " + pid + " 已通过内核 IOCTL 终止");
            else
                AppendLog("❌ 内核终止失败 (status=0x" + status.ToString("X") + ")，尝试用户态 fallback…");
            try { var p = Process.GetProcessById(pid); p.Kill(); p.WaitForExit(); AppendLog("用户态终止成功"); } catch (Exception ex) { AppendLog("用户态终止失败：" + ex.Message); }
            RefreshProcesses();
        }

        private void SuspendSelected()
        {
            if (!CheckDriverReady()) return;
            int pid = ParsePidFromSelected();
            if (pid == 0) { AppendLog("请先在列表中选择要挂起的进程"); return; }
            AppendLog(">>> 内核挂起 PID=" + pid + " (CTL_SUSPEND_PROCESS)");
            int status;
            if (SendProcessIoctl((uint)pid, CTL_SUSPEND_PROCESS, out status))
                AppendLog("✅ 进程 " + pid + " 已挂起");
            else
                AppendLog("❌ 内核挂起失败 (status=0x" + status.ToString("X") + ")");
        }

        private void ResumeSelected()
        {
            if (!CheckDriverReady()) return;
            int pid = ParsePidFromSelected();
            if (pid == 0) { AppendLog("请先在列表中选择要恢复的进程"); return; }
            AppendLog(">>> 内核恢复 PID=" + pid + " (CTL_RESUME_PROCESS)");
            int status;
            if (SendProcessIoctl((uint)pid, CTL_RESUME_PROCESS, out status))
                AppendLog("✅ 进程 " + pid + " 已恢复");
            else
                AppendLog("❌ 内核恢复失败 (status=0x" + status.ToString("X") + ")");
        }

        private void SystemShutdown()
        {
            if (!CheckDriverReady()) return;
            AppendLog(">>> 内核关机指令 (CTL_SHUTDOWN)…");
            uint br = 0;
            if (Native.DeviceIoControl(hKDrv, CTL_SHUTDOWN, IntPtr.Zero, 0, IntPtr.Zero, 0, out br, IntPtr.Zero))
                AppendLog("✅ 关机指令已下发，系统即将关闭");
            else
                AppendLog("❌ 关机指令失败，错误：" + Marshal.GetLastWin32Error());
        }

        private void SystemReboot()
        {
            if (!CheckDriverReady()) return;
            AppendLog(">>> 内核重启指令 (CTL_REBOOT)…");
            uint br = 0;
            if (Native.DeviceIoControl(hKDrv, CTL_REBOOT, IntPtr.Zero, 0, IntPtr.Zero, 0, out br, IntPtr.Zero))
                AppendLog("✅ 重启指令已下发，系统即将重启");
            else
                AppendLog("❌ 重启指令失败，错误：" + Marshal.GetLastWin32Error());
        }

        private void EnableSelfProtect()
        {
            if (!CheckDriverReady()) return;
            AppendLog(">>> 启用驱动自保护（注册本进程 PID=" + Process.GetCurrentProcess().Id + "）");
            int status;
            if (SendProcessIoctl((uint)Process.GetCurrentProcess().Id, CTL_INITSELFPROTECT, out status))
                AppendLog("✅ 自保护已启用");
            else
                AppendLog("❌ 自保护启用失败 (status=0x" + status.ToString("X") + ")");
        }

        private void DisableSelfProtect()
        {
            if (!CheckDriverReady()) return;
            AppendLog(">>> 取消驱动自保护");
            uint br = 0;
            if (Native.DeviceIoControl(hKDrv, CTL_UNINIT, IntPtr.Zero, 0, IntPtr.Zero, 0, out br, IntPtr.Zero))
                AppendLog("✅ 自保护已取消");
            else
                AppendLog("❌ 取消失败，错误：" + Marshal.GetLastWin32Error());
        }

        private bool CheckDriverReady()
        {
            if (!driverReady || hKDrv == IntPtr.Zero || hKDrv == (IntPtr)(-1))
            { AppendLog("⚠ 请先连接驱动（点击「连接驱动」按钮）"); return false; }
            return true;
        }

        private static bool IsAdmin()
        {
            try
            {
                var wi = System.Security.Principal.WindowsIdentity.GetCurrent();
                var wp = new System.Security.Principal.WindowsPrincipal(wi);
                return wp.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }
}
