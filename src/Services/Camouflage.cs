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
    internal static class Camouflage
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern void SetThreadDescription(IntPtr hThread, IntPtr lpThreadDescription);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetCurrentThread();

        private static readonly string[] BlacklistedProcesses = new string[]
        {
            "360safe", "360taskmgr", "360netman", "360zippp",
            "tdfilefilter", "tdnetfilter", "zmserv", "jfglzsn"
        };

        private static readonly string[] AlgoTypePatterns = new string[]
        {
            "ServerAlgo", "GlobalAlgo", "MockAlgo", "InterpreterAlgo",
            "InvocationAlgo", "EventAlgo", "DefinitionAlgo", "FilterAlgo",
            "DescriptorAlgo", "IteratorAlgo", "MessageAlgo", "listenerAlgo",
            "m_ConfigurationAlgo", "m_RefAlgo", "algoAlgo", "productAlgo",
            "_PoolAlgo", "_ManagerAlgo", "m_PropertyAlgo", "m_TokenAlgo",
            "_FacadeAlgo", "m_HelperAlgo", "stateAlgo", "policyAlgo",
            "customerAlgo", "m_DicAlgo", "dispatcherAlgo", "visitorAlgo",
            "m_ExpressionAlgo", "factoryAlgo", "authenticationAlgo",
            "_ThreadAlgo", "_CallbackAlgo", "WriteAlgo", "FillAlgo",
            "InvokeAlgo", "SelectAlgo", "RemoveAlgo", "ValidateAlgo",
            "VisitAlgo", "PopAlgo", "InterruptAlgo", "RunAlgo", "FindAlgo",
            "DeleteAlgo", "IncludeAlgo", "PublishAlgo", "predicateAlgo",
            "ResolveAlgo", "watcherAlgo", "token", "processAlgo",
            "specificationAlgo", "SearchAlgo", "DefineAlgo", "CancelAlgo",
            "UpdateAlgo", "PushAlgo", "StopAlgo", "MoveAlgo", "SortAlgo",
            "CheckWrapper", "VerifyAlgo", "PrepareAlgo", "InitializeAlgo"
        };

        private static readonly string[] AIPrereqFiles = new string[]
        {
            "Prereq.dll", "ShortcutFlags.dll", "aicustact.dll", "lzmaextractor.dll"
        };

        private static readonly string[] MonitoredDirs = new string[]
        {
            @"C:\Program Files (x86)\",
            @"C:\windows\jf\",
            @"C:\ProgramData\jf\"
        };

        private static readonly string[] HostsProtectionDirs = new string[]
        {
            @"C:\Windows\System32\drivers\etc\"
        };

        private static readonly string[] BlockedDomains = new string[]
        {
            "lanzou.com", "lanzoui.com", "lanzoub.com", "lanzoul.com", "lanzous.com",
            "lanzouu.com", "lanzouq.com", "lanzouv.com", "lanzoue.com",
            "ilanzou.com", "gitee.com", "github.com", "csdn.net",
            "123912.com", "123684.com", "123pan.com",
            "pan.baidu.com", "pan.huang1111.cn", "alipan.com", "weiyun.com",
            "github.io", "astrumstudio.top", "download.csdn.net", "cr173.com",
            "pan.quark.cn", "aliyundrive.com", "cloud.189.cn", "feixin.10086.cn",
            "onedrive.live.com", "icloud.com", "115.com", "pan.sysre.cn",
            "pan.xunlei.com", "dream.superboy.xin", "dzjstools.top",
            "nkxingxh.top", "lzh173.chat", "pjdzjs.us.kg",
            "poki.cn", "poki.com", "poki.homes", "poki.us.com",
            "poki.co.com", "poki.us.org", "poki.ac", "digdig.io",
            "bbbr.com"
        };
        private static readonly string[] MonitoredExtensions = new string[]
        {
            ".exe", ".bat", ".vbs", ".dll", ".scr", ".inf",
            ".reg", ".ps1", ".cmd", ".msi", ".chm", ".hta",
            ".js", ".vbe", ".wsf", ".wsh"
        };

        public static void RenamedProcess()
        {
            try
            {

                int seed = DateTime.Now.Month * DateTime.Now.Day;
                char[] nameChars = new char[5];
                var rng = new Random(seed);
                for (int i = 0; i < 5; i++)
                {
                    int d = rng.Next(0, 26);
                    char c = (char)('a' + d);

                    if (i == 0 && c < 'b') c = (char)(c + 1);
                    nameChars[i] = c;
                }
                string fakeName = new string(nameChars);

                try
                {
                    var desc = Encoding.Unicode.GetBytes(fakeName + "\0");
                    IntPtr ptr = Marshal.AllocHGlobal(desc.Length);
                    Marshal.Copy(desc, 0, ptr, desc.Length);
                    SetThreadDescription(GetCurrentThread(), ptr);
                    Marshal.FreeHGlobal(ptr);
                }
                catch { }

                AppDomain.CurrentDomain.SetData("FakeProcessName", fakeName);

                CheckMonitoredDir();
            }
            catch { }
        }

        public static void CheckMonitoredDir()
        {
            try
            {
                string currentDir = Environment.CurrentDirectory;
                string exePath = Application.ExecutablePath;
                string exeDir = Path.GetDirectoryName(exePath) ?? currentDir;

                bool inMonitoredDir = false;
                foreach (var monDir in MonitoredDirs)
                {
                    if (exeDir.StartsWith(monDir, StringComparison.OrdinalIgnoreCase))
                    {
                        inMonitoredDir = true;
                        break;
                    }
                }

                if (inMonitoredDir)
                {

                    string tempDir = Path.Combine(Path.GetTempPath(), "JiYuT_" +
                        DateTime.Now.Month.ToString("X2") + DateTime.Now.Day.ToString("X2"));
                    Directory.CreateDirectory(tempDir);
                    string newExe = Path.Combine(tempDir, Path.GetFileName(exePath));
                    if (!File.Exists(newExe) || new FileInfo(newExe).Length != new FileInfo(exePath).Length)
                    {
                        File.Copy(exePath, newExe, true);
                    }

                    string marker = Path.Combine(tempDir, ".launched_from_temp");
                    File.WriteAllText(marker, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                    Process.Start(newExe);
                    Application.Exit();
                }

                if (File.Exists(Path.Combine(exeDir, ".launched_from_temp")))
                {

                }
            }
            catch { }
        }

        public static bool IsUnderSurveillance()
        {
            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    string name = proc.ProcessName.ToLowerInvariant();
                    foreach (var black in BlacklistedProcesses)
                    {
                        if (name == black) return true;
                    }
                }
                return false;
            }
            catch { return false; }
        }

        public static bool HasMonitoredFilesInDir(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return false;
                foreach (var ext in MonitoredExtensions)
                {
                    var files = Directory.GetFiles(dir, "*" + ext, SearchOption.TopDirectoryOnly);
                    if (files.Length > 0) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsPortBeingScanned(int port, int timeoutMs = 500)
        {
            try
            {

                var connections = System.Net.NetworkInformation.IPGlobalProperties
                    .GetIPGlobalProperties().GetActiveTcpConnections();
                foreach (var conn in connections)
                {

                    if (conn.RemoteEndPoint.Port > 1024 &&
                        conn.RemoteEndPoint.Port < 65535 &&
                        conn.State.ToString() == "Established")
                    {

                        string remoteIp = conn.RemoteEndPoint.Address.ToString();
                        if (IsInternalIp(remoteIp)) continue;
                    }
                }
            }
            catch { }
            return false;
        }

        private static bool IsInternalIp(string ip)
        {
            try
            {
                var parts = ip.Split('.');
                if (parts.Length != 4) return false;
                byte b0 = byte.Parse(parts[0]);
                byte b1 = byte.Parse(parts[1]);

                return b0 == 10 ||
                    (b0 == 172 && b1 >= 16 && b1 <= 31) ||
                    (b0 == 192 && b1 == 168);
            }
            catch { return false; }
        }

        public static bool IsManagementServerRunning(int port = 4805)
        {
            try
            {
                var listeners = System.Net.NetworkInformation.IPGlobalProperties
                    .GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (var listener in listeners)
                {
                    if (listener.Port == port) return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsHostsTampered()
        {
            try
            {
                string hostsPath = @"C:\Windows\System32\drivers\etc\hosts";
                if (!File.Exists(hostsPath)) return false;

                string content = File.ReadAllText(hostsPath, Encoding.UTF8);

                foreach (var domain in BlockedDomains)
                {
                    if (content.Contains(domain)) return true;
                }

                if (content.Contains("0.0.0.0")) return true;
                return false;
            }
            catch { return false; }
        }

        public static void BackupAndCleanHosts()
        {
            try
            {
                string hostsPath = @"C:\Windows\System32\drivers\etc\hosts";
                if (!File.Exists(hostsPath)) return;

                string backupPath = hostsPath + ".jy_backup";
                if (!File.Exists(backupPath))
                    File.Copy(hostsPath, backupPath, true);

                string content = File.ReadAllText(hostsPath, Encoding.UTF8);
                foreach (var domain in BlockedDomains)
                {
                    content = content.Replace(domain, "");
                    content = content.Replace("0.0.0.0 " + domain, "");
                    content = content.Replace("127.0.0.1 " + domain, "");
                }
                content = content.Replace("0.0.0.0", "");
                content = content.Replace("127.0.0.1", "");

                File.WriteAllText(hostsPath, content, Encoding.UTF8);
            }
            catch { }
        }

        public static void MonitorHostsIntegrity()
        {
            try
            {
                string hostsPath = @"C:\Windows\System32\drivers\etc\hosts";
                if (!File.Exists(hostsPath)) return;

                string backupPath = hostsPath + ".jy_backup";
                if (File.Exists(backupPath))
                {
                    string current = File.ReadAllText(hostsPath, Encoding.UTF8);
                    string backup = File.ReadAllText(backupPath, Encoding.UTF8);
                    if (current != backup)
                    {

                        File.Copy(backupPath, hostsPath, true);
                    }
                }
            }
            catch { }
        }

        public static bool HasAlgoObfuscationLayer()
        {
            try
            {
                var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
                foreach (var asm in loadedAssemblies)
                {
                    try
                    {
                        var types = asm.GetTypes();
                        foreach (var t in types)
                        {
                            string typeName = t.FullName ?? t.Name;
                            foreach (var pattern in AlgoTypePatterns)
                            {
                                if (typeName.Contains(pattern)) return true;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public static bool HasAIPrereqComponents()
        {
            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        foreach (ProcessModule mod in proc.Modules)
                        {
                            string moduleName = Path.GetFileName(mod.FileName ?? "");
                            foreach (var prereq in AIPrereqFiles)
                            {
                                if (moduleName.Equals(prereq, StringComparison.OrdinalIgnoreCase))
                                    return true;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public static bool IsFullySurveilled()
        {
            return IsUnderSurveillance()
                || IsManagementServerRunning()
                || IsHostsTampered()
                || HasAlgoObfuscationLayer()
                || HasAIPrereqComponents();
        }
    }
}
