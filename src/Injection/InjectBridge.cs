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
    internal static class InjectBridge
    {
        public static string Run(params string[] a)
        {
            if (a == null || a.Length == 0) return "失败：参数为空";
            bool cross = false;
            if (a.Length >= 2)
            {
                int pid = 0;
                int.TryParse(a[1], out pid);
                if (pid > 0 && IntPtr.Size == 8 && InjectCore.Arch(pid) == 1) cross = true;
            }
            if (!cross) return InjectCore.Execute(a);
            return RunHelper(a);
        }

        static string RunHelper(string[] a)
        {
            try
            {
                string exe = EnsureHelper();
                if (exe == null) return "失败：内置 32 位注入助手不可用（资源缺失）";
                ProcessStartInfo psi = new ProcessStartInfo(exe);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                psi.Arguments = Quote(a);
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(30000))
                    {
                        try { p.Kill(); } catch { }
                        return "失败：32 位注入助手超时未返回";
                    }
                    if (output == null || output.Length == 0) return "失败：32 位注入助手无输出（退出码 " + p.ExitCode + "）";
                    return output;
                }
            }
            catch (Exception ex) { return "失败：调用 32 位注入助手出错：" + ex.Message; }
        }

        static string EnsureHelper()
        {
            string dir = Path.Combine(Path.GetTempPath(), "JYCache");
            string file = Path.Combine(dir, "ij32.exe");
            try
            {
                Directory.CreateDirectory(dir);

                using (Stream s = typeof(InjectBridge).Assembly.GetManifestResourceStream("InjectHelper32.exe"))
                {
                    if (s == null)
                    {
                        if (File.Exists(file) && new FileInfo(file).Length > 0) return file;
                        return null;
                    }
                    using (FileStream fs = new FileStream(file, FileMode.Create, FileAccess.Write))
                        s.CopyTo(fs);
                }
                return file;
            }
            catch
            {
                if (File.Exists(file) && new FileInfo(file).Length > 0) return file;
                return null;
            }
        }

        static string Quote(string[] a)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < a.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string s = a[i] == null ? "" : a[i];
                sb.Append('"');
                for (int k = 0; k < s.Length; k++)
                {
                    if (s[k] == '"') sb.Append('\\');
                    sb.Append(s[k]);
                }
                sb.Append('"');
            }
            return sb.ToString();
        }
    }
}
