using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace JiYuToolbox
{
    internal partial class InjectPage : Control
    {
        private void UpdateTargetInfo()
        {
            if (lblTarget == null) return;
            int pid = SelectedPid();
            if (pid <= 0)
            {
                lblTarget.Text = "未选择目标。\r\n\r\n先在上面挑一个极域进程；\r\n若列表为空，取消勾选「只显示极域相关进程」。";
                return;
            }
            StringBuilder sb = new StringBuilder();
            try
            {
                int a = InjectCore.Arch(pid);
                sb.AppendLine("PID " + pid);
                sb.AppendLine("位数：" + (a == 1 ? "32 位" : (a == 2 ? "64 位" : "未知")));
                Process p = Process.GetProcessById(pid);
                sb.AppendLine("进程：" + p.ProcessName + ".exe");
                try { sb.AppendLine("路径：" + p.MainModule.FileName); } catch { sb.AppendLine("路径：读取失败（权限不足）"); }
                sb.AppendLine("线程：" + p.Threads.Count);
                bool cross = (a == 1 && IntPtr.Size == 8);
                sb.AppendLine("执行方式：" + (cross ? "内置 32 位助手（跨位数）" : "主程序直接执行"));
                sb.AppendLine("注入权限：" + (InjectCore.Elevate() ? "SeDebugPrivilege 已启用" : "提权失败（建议以管理员运行）"));
            }
            catch (Exception ex) { sb.AppendLine("读取信息失败：" + ex.Message); }
            lblTarget.Text = sb.ToString();
        }

        private void RefreshModules()
        {
            if (cmbModule == null) return;
            int pid = SelectedPid();
            cmbModule.Items.Clear();
            if (pid <= 0) return;
            try
            {
                List<ModuleInfo> ms = InjectCore.Modules(pid);
                for (int i = 0; i < ms.Count; i++)
                    if (!string.IsNullOrEmpty(ms[i].Name)) cmbModule.Items.Add(ms[i].Name);
                if (cmbModule.Items.Count > 0) cmbModule.SelectedIndex = 0;
                lblStatus.Text = "模块 " + ms.Count + " 个";
                lblStatus.ForeColor = UI.Muted;
            }
            catch { }
        }

        private void DoInject()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            string dll = txtDll.Text.Trim();
            if (dll.Length == 0) { Append("失败：请先选择 DLL"); return; }
            RunAsync("标准 DLL 注入", new string[] { "inject", pid.ToString(), dll });
        }

        private void DoInjectDemo()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            string dll = DemoDll(pid);
            txtDll.Text = dll;
            RunAsync("系统 DLL 演示注入", new string[] { "inject", pid.ToString(), dll });
        }

        private static string DemoDll(int pid)
        {
            int a = InjectCore.Arch(pid);
            string sys = Environment.SystemDirectory;
            string name = "winmm.dll";
            if (a == 1)
            {
                string wow = Path.Combine(Path.GetDirectoryName(sys), "SysWOW64");
                string p = Path.Combine(wow, name);
                if (File.Exists(p)) return p;
            }
            return Path.Combine(sys, name);
        }

        private void DoAutoChain()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先在列表中选择目标进程"); return; }
            RunAsync("一键接管本机", new string[] { "auto", pid.ToString() });
        }

        private void DoBossChain()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先在列表中选择教师端进程"); return; }
            RunAsync("一键反制教师端", new string[] { "boss", pid.ToString() });
        }

        private void DoApc()        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            string dll = txtApcDll.Text.Trim();
            if (dll.Length == 0) { Append("失败：请先选择 DLL"); return; }
            RunAsync("APC 隐蔽注入", new string[] { "apc", pid.ToString(), dll });
        }

        private void DoCall()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("远程函数调用", new string[]
            {
                "call", pid.ToString(), txtDll2.Text.Trim(), txtFunc.Text.Trim(),
                txtA1.Text.Trim(), txtA2.Text.Trim(), txtA3.Text.Trim(), txtA4.Text.Trim()
            });
        }

        private void DoMsgBoxDemo()
        {
            txtDll2.Text = "user32.dll";
            txtFunc.Text = "MessageBoxW";
            txtA1.Text = "s:注入成功：这是从目标进程弹出的窗口";
            txtA2.Text = "s:极域工具箱";
            txtA3.Text = "0";
            txtA4.Text = "";
            DoCall();
        }

        private void DoSleepDemo()
        {
            txtDll2.Text = "kernel32.dll";
            txtFunc.Text = "Sleep";
            txtA1.Text = "8000";
            txtA2.Text = "";
            txtA3.Text = "";
            txtA4.Text = "";
            DoCall();
        }

        private void DoUnload()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            string m = cmbModule.SelectedItem == null ? "" : cmbModule.SelectedItem.ToString();
            if (m.Length == 0) { Append("失败：请先选择模块"); return; }
            RunAsync("远程卸载模块 " + m, new string[] { "unload", pid.ToString(), m });
        }

        private void DoAudit()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("模块审计", new string[] { "modules", pid.ToString() });
        }

        private void DoFreeze()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("冻结进程", new string[] { "freeze", pid.ToString() });
        }

        private void DoResume()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("恢复进程", new string[] { "resume", pid.ToString() });
        }

        private void DoHide()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("隐藏目标窗口", new string[] { "hide", pid.ToString() });
        }

        private void DoClose()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("关闭目标窗口", new string[] { "close", pid.ToString() });
        }

        private void DoWindows()
        {
            int pid = SelectedPid();
            if (pid <= 0) { Append("失败：请先选择目标进程"); return; }
            RunAsync("枚举目标窗口", new string[] { "windows", pid.ToString() });
        }

        private void PickDll(bool primary)
        {
            OpenFileDialog d = new OpenFileDialog();
            d.Title = "选择要注入的 DLL";
            d.Filter = "DLL 文件 (*.dll)|*.dll|所有文件 (*.*)|*.*";
            if (d.ShowDialog() == DialogResult.OK)
            {
                if (primary) txtDll.Text = d.FileName;
                else txtApcDll.Text = d.FileName;
            }
        }

        private void RunAsync(string title, string[] args)
        {
            int pid = 0;
            int.TryParse(args.Length >= 2 ? args[1] : "0", out pid);
            Append("▶ " + title + (pid > 0 ? "  (PID " + pid + ")" : ""));
            lblStatus.Text = "执行中…";
            lblStatus.ForeColor = UI.Accent;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                string r;
                try { r = InjectBridge.Run(args); }
                catch (Exception ex) { r = "失败：" + ex.Message; }
                BeginInvokeSafe(delegate
                {
                    Append(r);
                    lblStatus.Text = r.StartsWith("成功") ? "完成" : "失败";
                    lblStatus.ForeColor = r.StartsWith("成功") ? UI.Green : UI.Red;
                    RefreshModules();
                });
            });
        }

        private void BeginInvokeSafe(MethodInvoker d)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(d); } catch { }
        }

        private void Append(string s)
        {
            if (s == null) return;
            txtLog.AppendText(s + "\r\n");
        }
    }
}
