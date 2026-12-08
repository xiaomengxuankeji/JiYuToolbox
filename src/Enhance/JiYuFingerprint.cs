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
    internal static class JiYuFingerprint
    {
        static readonly string[] ExeNames = { "StudentMain.exe", "TopMain.exe", "Student.exe", "MasterHelper.exe" };

        public static string Scan()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== 极域指纹 ===");
            List<string> dirs = new List<string>();

            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string n = (p.ProcessName ?? "").ToLowerInvariant();
                    if (!(n.Contains("student") || n.Contains("topmain") || n.Contains("mythware") || n.Contains("jiyu") || n == "gatesrv" || n == "masterhelper")) continue;
                    string path = "";
                    try { path = p.MainModule.FileName; } catch { }
                    sb.AppendLine("进程: " + p.ProcessName + " (PID " + p.Id + ")  " + (path.Length > 0 ? path : "路径不可读（需管理员）"));
                    if (path.Length > 0)
                    {
                        string d = Path.GetDirectoryName(path);
                        if (!string.IsNullOrEmpty(d) && !dirs.Contains(d)) dirs.Add(d);
                    }
                }
                catch { }
            }

            string[] roots = new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)
            };
            string[] subs = new string[] { "TopDomain", "Mythware", "JiYu", "极域" };
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                foreach (string sub in subs)
                {
                    try
                    {
                        string d = Path.Combine(root, sub);
                        if (Directory.Exists(d) && !dirs.Contains(d)) dirs.Add(d);
                    }
                    catch { }
                }
            }

            foreach (string dir in dirs)
            {
                sb.AppendLine("目录: " + dir);
                string exe = null;
                foreach (string name in ExeNames)
                {
                    string f = Path.Combine(dir, name);
                    if (File.Exists(f)) { exe = f; break; }
                }
                if (exe != null)
                {
                    try
                    {
                        FileVersionInfo vi = FileVersionInfo.GetVersionInfo(exe);
                        sb.AppendLine("  主程序: " + Path.GetFileName(exe) + "  版本: " + (vi.FileVersion ?? "未知") + "  产品: " + (vi.ProductVersion ?? "未知"));
                    }
                    catch { sb.AppendLine("  主程序: " + Path.GetFileName(exe)); }
                }
                if (File.Exists(Path.Combine(dir, "TDNetFilter.sys"))) sb.AppendLine("  网络过滤驱动: TDNetFilter.sys 存在");
                string vems = Path.Combine(dir, "vemsclntdriver.sys");
                if (File.Exists(vems)) sb.AppendLine("  云桌面驱动: vemsclntdriver.sys 存在");
            }

            if (dirs.Count == 0) sb.AppendLine("未发现极域安装目录（可能未安装，或当前权限不足）");
            return sb.ToString().TrimEnd();
        }
    }
}
