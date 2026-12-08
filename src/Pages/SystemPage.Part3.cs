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
    internal partial class SystemPage : Control
    {
        private string QueryProcName(string pid)
        {
            try
            {
                string o = RunCmdCapture("tasklist.exe", "/FI \"PID eq " + pid + "\" /NH");
                o = o.Trim();
                if (o.Length == 0) return "（未找到）";
                return o.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
            }
            catch { return "（查询失败）"; }
        }

        private string RunCmdCapture(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    return o;
                }
            }
            catch { return ""; }
        }

        private void KillProcesses(string[] procs)
        {
            if (procs == null || procs.Length == 0) return;
            foreach (string n in procs)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("taskkill.exe", "/F /T /IM " + n + ".exe");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    using (Process p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(3000);
                        if (o.Trim().Length > 0 && !o.Contains("没有运行")) AppendLog(o.Trim());
                    }
                }
                catch { }
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netstat.exe", "-ano");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    HashSet<string> pids = new HashSet<string>();
                    foreach (string line in o.Split('\n'))
                    {
                        string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length < 5) continue;
                        string local = parts[1];
                        int colon = local.LastIndexOf(':');
                        if (colon < 0) continue;
                        int port;
                        if (!int.TryParse(local.Substring(colon + 1), out port)) continue;
                        foreach (int jp in JiYuPorts)
                            if (port == jp) { pids.Add(parts[4].Trim()); break; }
                    }
                    foreach (string pid in pids)
                    {
                        if (pid == "0" || pid == "4") continue;
                        try
                        {
                            ProcessStartInfo k = new ProcessStartInfo("taskkill.exe", "/F /T /PID " + pid);
                            k.UseShellExecute = false;
                            k.CreateNoWindow = true;
                            k.RedirectStandardOutput = true;
                            using (Process kp = Process.Start(k))
                            {
                                string ko = kp.StandardOutput.ReadToEnd();
                                kp.WaitForExit(3000);
                                if (ko.Trim().Length > 0 && !ko.Contains("没有运行")) AppendLog(ko.Trim());
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private void KillProcesses()
        {
            KillProcesses(JiYuProcs);
        }

        private void DisableMatchingServices(string[] svcNames, string[] keywords)
        {
            if (svcNames != null)
                foreach (string s in svcNames)
                {
                    RunSc("stop", s);
                    RunSc("config", s + " start= disabled");
                }
            if (keywords == null || keywords.Length == 0) return;
            try
            {
                using (RegistryKey k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                {
                    if (k == null) return;
                    foreach (string name in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey sk = k.OpenSubKey(name))
                            {
                                if (sk == null) continue;
                                object ip = sk.GetValue("ImagePath");
                                if (ip == null) continue;
                                string path = ip.ToString().ToLowerInvariant();
                                bool hit = false;
                                foreach (string kw in keywords)
                                    if (path.Contains(kw)) { hit = true; break; }
                                if (hit)
                                {
                                    RunSc("stop", name);
                                    RunSc("config", name + " start= disabled");
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private void DisableMatchingServices()
        {
            DisableMatchingServices(JiYuSvcNames, JiYuKeywords);
        }

        private void CleanRunKeys()
        {
            string[] paths = {
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"
            };
            foreach (string path in paths)
            {
                try
                {
                    RegistryHive hive = path.StartsWith("Software") ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                    using (RegistryKey k = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64).OpenSubKey(path, true))
                    {
                        if (k == null) continue;
                        List<string> toDelete = new List<string>();
                        foreach (string vn in k.GetValueNames())
                        {
                            object v = k.GetValue(vn);
                            if (v == null) continue;
                            string s = v.ToString().ToLowerInvariant();
                            foreach (string kw in JiYuKeywords)
                                if (s.Contains(kw)) { toDelete.Add(vn); break; }
                        }
                        foreach (string vn in toDelete)
                        {
                            k.DeleteValue(vn, false);
                            AppendLog("已删除自启动项 " + path + "\\" + vn);
                        }
                    }
                }
                catch { }
            }
        }

        private void RunSc(string arg, string svc)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("sc.exe", arg + " " + svc);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    string msg = o.Trim();
                    if (msg.Length == 0) msg = "（无输出）";
                    AppendLog("sc " + arg + " " + svc + " → " + msg);
                }
            }
            catch (Exception ex) { AppendLog("sc " + arg + " " + svc + " 失败：" + ex.Message); }
        }

        private void DisableScheduledTasks()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", "/query /fo csv /nh");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.StandardOutputEncoding = System.Text.Encoding.GetEncoding(936);
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    foreach (string line in o.Split('\n'))
                    {
                        string task = line.Trim();
                        if (task.Length == 0) continue;

                        if (!task.StartsWith("\"")) continue;
                        int q2 = task.IndexOf('"', 1);
                        if (q2 < 0) continue;
                        string name = task.Substring(1, q2 - 1);
                        string low = name.ToLowerInvariant();
                        bool hit = false;
                        foreach (string kw in JiYuKeywords)
                            if (low.Contains(kw)) { hit = true; break; }
                        if (!hit) continue;
                        try
                        {
                            ProcessStartInfo d = new ProcessStartInfo("schtasks.exe", "/change /tn \"" + name + "\" /disable");
                            d.UseShellExecute = false;
                            d.CreateNoWindow = true;
                            d.RedirectStandardOutput = true;
                            using (Process dp = Process.Start(d))
                            {
                                string oo = dp.StandardOutput.ReadToEnd();
                                dp.WaitForExit(5000);
                                AppendLog("已禁用计划任务 " + name);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private void BlockFirewall()
        {
            foreach (int port in JiYuPorts)
            {
                string rule = "JiYuBlock_" + port;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("netsh.exe",
                        "advfirewall firewall add rule name=\"" + rule + "\" dir=in protocol=any localport=" + port + " action=block");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    using (Process p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(5000);
                        if (o.Trim().Length > 0) AppendLog("防火墙封锁 " + port + " → " + o.Trim());
                    }
                }
                catch { }
            }
        }

        private void UnblockFirewall()
        {
            foreach (int port in JiYuPorts)
            {
                string rule = "JiYuBlock_" + port;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("netsh.exe",
                        "advfirewall firewall delete rule name=\"" + rule + "\"");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    using (Process p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(5000);
                        if (o.Trim().Length > 0) AppendLog("解除防火墙封锁 " + port + " → " + o.Trim());
                    }
                }
                catch { }
            }
        }

        private void DeleteRegValue(RegistryHive hive, string path, string value)
        {
            try
            {
                using (RegistryKey k = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64).OpenSubKey(path, true))
                {
                    if (k != null && k.GetValue(value) != null)
                    {
                        k.DeleteValue(value, false);
                        AppendLog("已删除 " + path + "\\" + value);
                    }
                }
            }
            catch { }
        }

        private void SetRegDword(RegistryHive hive, string path, string value, int data)
        {
            try
            {
                RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using (RegistryKey k = baseKey.OpenSubKey(path, true) ?? baseKey.CreateSubKey(path))
                {
                    if (k != null)
                    {
                        k.SetValue(value, data, RegistryValueKind.DWord);
                        AppendLog("已设置 " + path + "\\" + value + " = " + data);
                    }
                }
            }
            catch { }
        }

        private static bool IsAdmin()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    System.Security.Principal.WindowsPrincipal p = new System.Security.Principal.WindowsPrincipal(id);
                    return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        private void RelaunchAsAdmin()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                Application.Exit();
            }
            catch
            {
                AppendLog("无法以管理员身份启动（用户取消或系统限制）。");
            }
        }

        private void LayoutPanels()
        {
            int W = Width, H = Height;
            if (W < 300 || H < 200) return;

            topBar.Bounds = new Rectangle(0, 0, W, topH);
            footBar.Bounds = new Rectangle(0, H - footH, W, footH);
            foreach (Control c in footBar.Controls)
                if (c is Label) c.Location = new Point(UI.P(18), UI.P(11));

            int x = UI.P(18);
            lblTitle.Location = new Point(x, UI.P(21)); x += lblTitle.Width + UI.P(16);
            lblStatus.Location = new Point(x, UI.P(24));

            int yTop = topH + UI.P(16);
            int noteH = UI.P(124);
            lblNote.SetBounds(UI.P(18), yTop, W - UI.P(36), noteH);

            int bodyTop = yTop + noteH + UI.P(8);
            int bodyH = H - bodyTop - logH - UI.P(16) - footH - UI.P(10);
            body.SetBounds(UI.P(18), bodyTop, W - UI.P(36), bodyH);
            int rowW = Math.Max(UI.P(200), W - UI.P(36) - UI.P(4));
            foreach (Panel r in rows) r.Width = rowW;

            lblLogTitle.Location = new Point(UI.P(18), H - footH - logH - UI.P(8));
            txtLog.SetBounds(UI.P(18), H - footH - logH + UI.P(12), W - UI.P(36), logH - UI.P(26));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPanels();
        }

        private void BeginInvokeSafe(Action a)
        {
            try
            {
                if (IsDisposed) return;
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch { }
        }

        private void AppendLogSafe(string m) { BeginInvokeSafe(delegate() { AppendLog(m); }); }

        private void AppendLog(string s)
        {
            if (IsDisposed) return;
            try { txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n"); }
            catch { }
        }
    }
}
