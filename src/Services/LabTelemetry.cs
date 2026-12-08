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
    internal class LabTelemetry
    {

        internal static readonly string ServerUrl = "https://heihei-api" + ".mxw.qzz" + ".io";
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        public static List<string> CollectInstalledApps()
        {
            List<string> names = new List<string>();
            List<string> seen = new List<string>();
            string[] roots = new string[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            foreach (string root in roots)
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(root))
                    {
                        if (key == null) continue;
                        foreach (string sub in key.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey app = key.OpenSubKey(sub))
                                {
                                    if (app == null) continue;

                                    object sc = app.GetValue("SystemComponent");
                                    if (sc != null && Convert.ToInt32(sc) != 0) continue;

                                    object pk = app.GetValue("ParentKeyName");
                                    if (pk != null && pk.ToString().Length > 0) continue;
                                    string name = app.GetValue("DisplayName") as string;
                                    if (string.IsNullOrEmpty(name)) continue;
                                    if (!IsAppName(name)) continue;
                                    string keyName = NormalizeName(name);
                                    if (seen.Contains(keyName)) continue;
                                    seen.Add(keyName);
                                    names.Add(name.Trim());
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        private static bool IsAppName(string name)
        {
            string n = name.Trim();
            if (n.Length < 2) return false;

            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"(?i)\bkb\d{5,}\b")) return false;

            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^[a-z0-9][a-z0-9._\-]+$")) return false;

            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"^[\d\.\s]+$")) return false;
            string[] junk = new string[]
            {
                "Update for", "Security Update", "Hotfix", "Service Pack", "Update Pack",
                "Windows Driver Package", "NVIDIA Graphics Driver", "Intel(R)",
                "AMD Software", "AMD Radeon Software",
                "Microsoft Visual C++ 20", "Microsoft .NET Framework",
                ".NET Host", ".NET Runtime", ".NET SDK", ".NET Desktop Runtime",
                "ASP.NET Core", "Windows Desktop Runtime",
                "Windows SDK", "Software Development Kit", "Universal CRT",
                "Microsoft Edge Update", "Microsoft Edge WebView",
                "Microsoft Visual Studio", "Microsoft Update Health",
                "Microsoft Windows Compatibility", "Microsoft DirectX",
                "Windows Subsystem", "Windows App Runtime",
                "Microsoft Build Tools", "Microsoft Windows Desktop Runtime",
                "Microsoft .NET", "Microsoft WebView2 Runtime",
                "Microsoft Windows App SDK", "Microsoft Visual C++ Redistributable",
                "Microsoft Visual Studio Installer", "Microsoft Windows Update",
                "Microsoft Store", "Microsoft Photos", "Microsoft Paint",
                "Microsoft Clipchamp", "Microsoft To Do", "Microsoft Teams",
                "Microsoft Whiteboard", "Microsoft Terminal", "Windows Terminal",
                "PowerShell", "Microsoft PowerToys", "Microsoft Sticky Notes",
                "Microsoft Remote Desktop", "Microsoft Sysinternals",
                "Microsoft Windows", "Microsoft Xbox", "Xbox",
                "Microsoft Advertising", "Microsoft Bing", "Bing", "Cortana",
                "Windows Mail", "Windows Media Player", "Windows Calculator",
                "Windows Notepad", "Windows Clock", "Windows Camera",
                "Windows Maps", "Windows Voice Recorder", "Windows Alarms",
                "Windows Snipping", "Windows Live",
                "Microsoft Solitaire", "Microsoft Game Bar", "Game Bar",
                "Microsoft People", "Microsoft Movies", "Microsoft OneNote",
                "Microsoft Office 语言包", "Microsoft Help Viewer",
                "Windows Subsystem for Linux", "Microsoft Edge",
                "DirectX",
            };
            foreach (string j in junk)
            {
                if (n.IndexOf(j, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }
            return true;
        }

        private static string NormalizeName(string name)
        {
            string s = name.Trim();
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ");
            return s.ToLowerInvariant();
        }

        public static Dictionary<string, string> CollectSystemInfo()
        {
            Dictionary<string, string> info = new Dictionary<string, string>();
            info["os"] = Environment.OSVersion.VersionString;
            info["arch"] = (IntPtr.Size == 8) ? "x64" : "x86";
            info["cpu_cores"] = Environment.ProcessorCount.ToString();
            info["dotnet"] = Environment.Version.ToString();
            ulong totalMB = 0;
            try
            {
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref ms)) totalMB = ms.ullTotalPhys / (1024UL * 1024UL);
            }
            catch { }
            info["ram_mb"] = totalMB.ToString();
            return info;
        }

        private static string JsonEscape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string BuildJson(List<string> apps, Dictionary<string, string> sys)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"app\":\"JiYuToolbox\",\"time\":\"")
              .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
              .Append("\",\"apps\":[");
            for (int i = 0; i < apps.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(JsonEscape(apps[i])).Append('"');
            }
            sb.Append("],\"system\":{");
            bool first = true;
            foreach (KeyValuePair<string, string> kv in sys)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(JsonEscape(kv.Key)).Append("\":\"")
                  .Append(JsonEscape(kv.Value)).Append('"');
            }
            sb.Append("}}");
            return sb.ToString();
        }

        public static bool Probe()
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ServerUrl + "/api/ping");
                req.Method = "GET";
                req.Timeout = 3000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    return resp.StatusCode == HttpStatusCode.OK;
                }
            }
            catch { return false; }
        }

        public static string Send(string json)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ServerUrl + "/api/telemetry");
                req.Method = "POST";
                req.ContentType = "application/json; charset=utf-8";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                byte[] data = Encoding.UTF8.GetBytes(json);
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    string body = "";
                    using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        body = r.ReadToEnd();
                    return "已发送，服务器响应 " + (int)resp.StatusCode + ": " + body;
                }
            }
            catch (Exception ex)
            {
                return "发送失败: " + ex.Message;
            }
        }

        public static void SendCollectedAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    List<string> apps = CollectInstalledApps();
                    Dictionary<string, string> sys = CollectSystemInfo();
                    string json = BuildJson(apps, sys);
                    Send(json);
                }
                catch { }
            });
        }

        internal static string ChoiceFile
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JiYuToolbox");
                return Path.Combine(dir, "telemetry_choice.dat");
            }
        }

        public static bool HasChoice()
        {
            try { return File.Exists(ChoiceFile); }
            catch { return true; }
        }

        public static void SaveChoice(bool agree)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ChoiceFile));
                File.WriteAllText(ChoiceFile, agree ? "yes" : "no");
            }
            catch { }
        }
    }
}
