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
    internal static class JiYuServiceCtl
    {
        static readonly List<string> changed = new List<string>();
        static readonly string[] Keys = { "mythware", "topdomain", "jiyu", "veclassroom", "vems" };

        static bool Match(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            foreach (string k in Keys) if (n.Contains(k)) return true;
            return false;
        }

        static string Run(string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("sc.exe", args);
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

        public static string StopAll(Action<string> log)
        {
            List<string> names = Query();
            if (names.Count == 0)
            {
                if (log != null) log("[服务] 未发现极域相关服务（或需要管理员权限）");
                return "未发现服务";
            }
            int n = 0;
            foreach (string s in names)
            {
                Run("stop \"" + s + "\"");
                Run("config \"" + s + "\" start= disabled");
                if (!changed.Contains(s)) changed.Add(s);
                if (log != null) log("[服务] 已停止并禁用：" + s);
                n++;
            }
            Save();
            return "已停止 " + n + " 个";
        }

        public static string RestoreAll(Action<string> log)
        {
            if (changed.Count == 0) Load();
            if (changed.Count == 0)
            {
                if (log != null) log("[服务] 没有本工具停用过的服务记录");
                return "无需恢复";
            }
            int c = changed.Count;
            foreach (string s in changed)
            {
                Run("config \"" + s + "\" start= auto");
                Run("start \"" + s + "\"");
                if (log != null) log("[服务] 已恢复：" + s);
            }
            changed.Clear();
            Save();
            return "已恢复 " + c + " 个";
        }

        static string StorePath()
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "JYCache");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "svc_stopped.txt");
            }
            catch { return null; }
        }

        static void Save()
        {
            try
            {
                string p = StorePath();
                if (p == null) return;
                if (changed.Count == 0) { if (File.Exists(p)) File.Delete(p); return; }
                File.WriteAllLines(p, changed.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        static void Load()
        {
            try
            {
                string p = StorePath();
                if (p == null || !File.Exists(p)) return;
                foreach (string s in File.ReadAllLines(p, Encoding.UTF8))
                {
                    string t = (s ?? "").Trim();
                    if (t.Length > 0 && !changed.Contains(t)) changed.Add(t);
                }
            }
            catch { }
        }

        public static string DeleteAll(Action<string> log)
        {
            List<string> names = Query();
            if (names.Count == 0)
            {
                if (log != null) log("[卸载] 未发现极域服务（或需要管理员权限）");
                return "未发现服务";
            }
            int n = 0;
            foreach (string s in names)
            {
                Run("stop \"" + s + "\"");
                string o = Run("delete \"" + s + "\"");
                if (log != null) log("[卸载] 已删除服务：" + s + (o.Trim().Length > 0 ? "  " + o.Trim() : ""));
                n++;
            }
            if (changed.Count > 0) { changed.Clear(); Save(); }
            return "已删除 " + n + " 个服务";
        }

        static List<string> Query()
        {
            List<string> list = new List<string>();
            string output = Run("query type= service state= all");
            string[] lines = (output ?? "").Split('\n');
            foreach (string raw in lines)
            {
                string t = raw.Trim();
                if (!t.StartsWith("SERVICE_NAME:", StringComparison.OrdinalIgnoreCase)) continue;
                string name = t.Substring("SERVICE_NAME:".Length).Trim();
                if (name.Length > 0 && Match(name) && !list.Contains(name)) list.Add(name);
            }
            return list;
        }
    }
}
