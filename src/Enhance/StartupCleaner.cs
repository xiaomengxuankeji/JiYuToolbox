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
    internal static class StartupCleaner
    {
        static readonly string[] Subs = new string[]
        {
            @"Software\Microsoft\Windows\CurrentVersion\Run",
            @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
            @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"
        };

        static bool Match(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            string s = v.ToLowerInvariant();
            return s.Contains("mythware") || s.Contains("jiyu") || s.Contains("topdomain") || s.Contains("studentmain") || s.Contains("极域");
        }

        public static string Scan()
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            foreach (string sub in Subs)
            {
                n += ScanRoot(Registry.CurrentUser, "HKCU", sub, sb);
                n += ScanRoot(Registry.LocalMachine, "HKLM", sub, sb);
            }
            if (n == 0) return "未发现极域相关自启项";
            return "发现 " + n + " 个极域自启项：\r\n" + sb.ToString().TrimEnd();
        }

        static int ScanRoot(RegistryKey root, string label, string sub, StringBuilder sb)
        {
            int n = 0;
            try
            {
                using (RegistryKey k = root.OpenSubKey(sub))
                {
                    if (k == null) return 0;
                    foreach (string name in k.GetValueNames())
                    {
                        string v = "";
                        try { v = k.GetValue(name) as string; } catch { }
                        if (Match(v)) { sb.AppendLine("  " + label + "\\" + sub + "\\" + name + " = " + v); n++; }
                    }
                }
            }
            catch { }
            return n;
        }

        public static int Clean(Action<string> log)
        {
            string dir = Path.Combine(Path.GetTempPath(), "JYCache");
            string bak = Path.Combine(dir, "run_backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".reg");
            try
            {
                Directory.CreateDirectory(dir);
                StringBuilder reg = new StringBuilder("Windows Registry Editor Version 5.00\r\n\r\n");
                foreach (string root in new string[] { "HKCU", "HKLM" })
                {
                    string key = root + @"\Software\Microsoft\Windows\CurrentVersion\Run";
                    string tmp = Path.Combine(dir, "run_tmp.reg");
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    RegExec("export \"" + key + "\" \"" + tmp + "\" /y");
                    try
                    {
                        if (File.Exists(tmp))
                        {
                            string body = File.ReadAllText(tmp, Encoding.Unicode);
                            int idx = body.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            if (idx >= 0) body = body.Substring(idx + 4);
                            reg.Append(body);
                            File.Delete(tmp);
                        }
                    }
                    catch { }
                }
                File.WriteAllText(bak, reg.ToString(), Encoding.Unicode);
            }
            catch { }

            int n = 0;
            foreach (string sub in Subs)
            {
                n += CleanRoot(Registry.CurrentUser, sub, log);
                n += CleanRoot(Registry.LocalMachine, sub, log);
            }
            if (log != null) log("[自启] 清理 " + n + " 项，备份：" + bak);
            return n;
        }

        static int CleanRoot(RegistryKey root, string sub, Action<string> log)
        {
            int n = 0;
            try
            {
                using (RegistryKey k = root.OpenSubKey(sub, true))
                {
                    if (k == null) return 0;
                    foreach (string name in k.GetValueNames())
                    {
                        string v = "";
                        try { v = k.GetValue(name) as string; } catch { }
                        if (!Match(v)) continue;
                        try
                        {
                            k.DeleteValue(name, false);
                            n++;
                            if (log != null) log("[自启] 已删除：" + name + " = " + v);
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return n;
        }

        static string RegExec(string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("reg.exe", args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(8000);
                    return o ?? "";
                }
            }
            catch (Exception e) { return "错误：" + e.Message; }
        }
    }
}
