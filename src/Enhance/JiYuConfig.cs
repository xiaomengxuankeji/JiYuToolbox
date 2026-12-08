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
    internal static class JiYuConfig
    {
        static readonly string[] KeyPaths = new string[]
        {
            @"HKLM\SOFTWARE\TopDomain",
            @"HKLM\SOFTWARE\WOW6432Node\TopDomain",
            @"HKLM\SOFTWARE\Mythware",
            @"HKLM\SOFTWARE\WOW6432Node\Mythware"
        };

        public static string Backup(Action<string> log)
        {
            string dir = Path.Combine(Path.GetTempPath(), "JYCache");
            try { Directory.CreateDirectory(dir); } catch { return null; }
            string file = Path.Combine(dir, "jiyu_cfg_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".reg");
            StringBuilder sb = new StringBuilder("Windows Registry Editor Version 5.00\r\n\r\n");
            int ok = 0;
            foreach (string key in KeyPaths)
            {
                string tmp = Path.Combine(dir, "cfg_tmp.reg");
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                RegExec("export \"" + key + "\" \"" + tmp + "\" /y");
                try
                {
                    if (File.Exists(tmp) && new FileInfo(tmp).Length > 0)
                    {
                        string body = File.ReadAllText(tmp, Encoding.Unicode);
                        int idx = body.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                        if (idx >= 0) body = body.Substring(idx + 4);
                        sb.Append(body);
                        ok++;
                    }
                }
                catch { }
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            if (ok == 0)
            {
                if (log != null) log("[配置] 没有可导出的极域注册表项（或需要管理员权限）");
                return null;
            }
            try { File.WriteAllText(file, sb.ToString(), Encoding.Unicode); }
            catch (Exception e) { if (log != null) log("[配置] 写入失败：" + e.Message); return null; }
            if (log != null) log("[配置] 已备份 " + ok + " 个根键 → " + file);
            return file;
        }

        public static void Restore(string file, Action<string> log)
        {
            string o = RegExec("import \"" + file + "\"");
            if (log != null) log("[配置] 已导入 " + file + (o.Trim().Length > 0 ? "（" + o.Trim() + "）" : ""));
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
