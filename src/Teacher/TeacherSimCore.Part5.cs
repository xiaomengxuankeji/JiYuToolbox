using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace JiYuToolbox
{
    public partial class TeacherSimCore
    {
        public void StartScreenBroadcast(string sip, string groupIp, int port, uint senderId = 0)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                StartNativeScreenBroadcast(groupIp, port);
                byte[] data = new byte[0x2A];
                W32(data, 0x00, 0x8000u);
                W32(data, 0x04, senderId != 0 ? senderId : teacherNodeId);
                Array.Copy(IpBytes(groupIp), 0, data, 0x1C, 4);
                Array.Copy(LE((ushort)port), 0, data, 0x20, 2);
                SendComdPacket(BuildComdPacket(data), sip);
                Log("[投屏] 启动 -> " + sip + " 组播 " + groupIp + ":" + port);
            }
            catch (Exception e) { Log("[投屏] 启动失败：" + e.Message); }
        }

        public void StopScreenBroadcast(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                SendComdPacket(BuildComdPacket(LE(0x10000u)), sip);
                Log("[投屏] 停止 -> " + sip);
            }
            catch (Exception e) { Log("[投屏] 停止失败：" + e.Message); }
            StopNativeScreenBroadcast();
        }

        System.Diagnostics.Process nativeProc;
        readonly object nativeSenderLock = new object();

        string BroadcastAbiArg()
        {
            switch (protocolMode)
            {
                case ProtocolMode.V6:
                case ProtocolMode.V2021: return "207";
                case ProtocolMode.V2022:
                case ProtocolMode.V2023:
                case ProtocolMode.V2024:
                case ProtocolMode.V2025: return "27";
                default: return "auto";
            }
        }

        public bool StartNativeScreenBroadcast(string groupIp, int port)
        {
            lock (nativeSenderLock)
            {
                try
                {
                    if (nativeProc != null && !nativeProc.HasExited) return true;
                    string dir = FindJiYuDllDir();
                    if (dir == null)
                    {
                        Log("[投屏] 未找到极域教师端 DLL（LibDeskMonitor.dll / libTDDesk2.dll / LibComLayer.dll）");
                        return false;
                    }
                    string host = EnsureBroadcastHost();
                    if (host == null) { Log("[投屏] 无法释放 32 位广播宿主"); return false; }
                    var psi = new System.Diagnostics.ProcessStartInfo(host);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    string abi = BroadcastAbiArg();
                    psi.Arguments = "--dll \"" + dir + "\" --group \"" + groupIp + "\" --port " + port + " --ip \"" + LocalIp + "\" --ver " + abi;
                    System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi);
                    if (p == null) { Log("[投屏] 广播宿主启动失败"); return false; }
                    p.OutputDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Log("[投屏] " + e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrEmpty(e.Data)) Log("[投屏] " + e.Data); };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    nativeProc = p;
                    Log("[投屏] 原生发送端已启动 -> " + groupIp + ":" + port + "  dll=" + dir + "  abi=" + abi);
                    return true;
                }
                catch (Exception e) { Log("[投屏] 原生发送端启动异常：" + e.Message); return false; }
            }
        }

        public void StopNativeScreenBroadcast()
        {
            lock (nativeSenderLock)
            {
                if (nativeProc == null) return;
                try { if (!nativeProc.HasExited) nativeProc.Kill(); } catch { }
                try { nativeProc.Dispose(); } catch { }
                nativeProc = null;
                Log("[投屏] 原生发送端已停止");
            }
        }

        string fcGroup = "225.2.0.11";
        string fcSession = "225.2.0.12";
        int fcPort = 6054;
        int fcPacket = 1024;
        int fcSpeed = 8192;

        public string FileCastGroup { get { return fcGroup; } }
        public string FileCastSession { get { return fcSession; } }
        public int FileCastPort { get { return fcPort; } }
        public int FileCastPacket { get { return fcPacket; } }
        public int FileCastSpeed { get { return fcSpeed; } }
        public string FileCastSummary
        {
            get { return fcGroup + ":" + fcPort + " / 会话 " + fcSession + " / 包 " + fcPacket + " / 限速 " + fcSpeed; }
        }

        Process nativeFileProc;
        readonly object nativeFileLock = new object();

        static string FileCastSettingsFile
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JiYuToolbox");
                return Path.Combine(dir, "filecast.dat");
            }
        }

        static bool IsMulticast(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return b.Length == 4 && b[0] >= 224 && b[0] <= 239;
        }

        static bool ValidFileCast(string group, string session, int port, int packet, int speed, out string err)
        {
            err = "";
            IPAddress ga, sa;
            if (!IPAddress.TryParse(group, out ga) || !IsMulticast(ga))
            { err = "组播组 IP 无效（应为 224.0.0.0 ~ 239.255.255.255）"; return false; }
            if (!IPAddress.TryParse(session, out sa) || !IsMulticast(sa))
            { err = "会话组 IP 无效（应为 224.0.0.0 ~ 239.255.255.255）"; return false; }
            if (port < 1 || port > 65535) { err = "端口无效（1 ~ 65535）"; return false; }
            if (packet < 256 || packet > 60000) { err = "包大小无效（256 ~ 60000）"; return false; }
            if (speed < 1 || speed > 65535) { err = "限速无效（1 ~ 65535）"; return false; }
            return true;
        }

        public bool ConfigureFileCast(string group, string session, int port, int packet, int speed, out string err)
        {
            group = (group ?? "").Trim();
            session = (session ?? "").Trim();
            if (!ValidFileCast(group, session, port, packet, speed, out err)) return false;
            fcGroup = group;
            fcSession = session;
            fcPort = port;
            fcPacket = packet;
            fcSpeed = speed;
            SaveFileCastSettings();
            Log("[分发] 频道参数已更新：" + FileCastSummary);
            return true;
        }

        public void LoadFileCastSettings()
        {
            try
            {
                string file = FileCastSettingsFile;
                if (!File.Exists(file)) return;
                string g = fcGroup, s = fcSession;
                int port = fcPort, packet = fcPacket, speed = fcSpeed;
                foreach (string line in File.ReadAllLines(file))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "group") g = v;
                    else if (k == "session") s = v;
                    else if (k == "port") int.TryParse(v, out port);
                    else if (k == "packet") int.TryParse(v, out packet);
                    else if (k == "speed") int.TryParse(v, out speed);
                }
                string err;
                if (ValidFileCast(g, s, port, packet, speed, out err))
                {
                    fcGroup = g; fcSession = s; fcPort = port; fcPacket = packet; fcSpeed = speed;
                    Log("[分发] 已载入频道参数：" + FileCastSummary);
                }
                else Log("[分发] 配置文件无效，沿用默认参数：" + err);
            }
            catch { }
        }

        void SaveFileCastSettings()
        {
            try
            {
                string file = FileCastSettingsFile;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file, new string[] {
                    "group=" + fcGroup,
                    "session=" + fcSession,
                    "port=" + fcPort,
                    "packet=" + fcPacket,
                    "speed=" + fcSpeed
                });
            }
            catch { }
        }

        public byte[] BuildFileCastCfg()
        {
            byte[] cfg = new byte[32];
            Buffer.BlockCopy(IPAddress.Parse(fcGroup).GetAddressBytes(), 0, cfg, 0, 4);
            WriteU16(cfg, 4, (ushort)fcPort);
            Buffer.BlockCopy(IPAddress.Parse(fcSession).GetAddressBytes(), 0, cfg, 6, 4);
            WriteU16(cfg, 10, (ushort)fcPort);
            WriteU32(cfg, 12, (uint)fcSpeed);
            WriteU32(cfg, 16, (uint)fcPacket);
            WriteU32(cfg, 20, 0x10);
            WriteU32(cfg, 24, 0x60);
            WriteU32(cfg, 28, 0x04);
            return cfg;
        }

        public void SendFileCastTrigger(string sip, bool start, byte[] cfg)
        {
            byte[] payload;
            if (start)
                payload = Concat(LE(45u), LE(0x2000u), LE(0x80000000u), cfg, new byte[] { 0 });
            else
                payload = Concat(LE(13u), LE(0x2000u), LE(0x90000000u), new byte[] { 0 });
            SendMessToStudent(sip, payload);
        }

        static string EnsureFileCastHost()
        {
            string dir = Path.Combine(Path.Combine(Path.GetTempPath(), "JYCache"), "fc");
            try
            {
                Directory.CreateDirectory(dir);
                string[] names = { "FileCastHost32.exe", "LibNET30.dll", "msvcr80.dll", "msvcp80.dll" };
                foreach (string n in names)
                {
                    string dst = Path.Combine(dir, n);
                    using (Stream s = typeof(TeacherSimCore).Assembly.GetManifestResourceStream(n))
                    {
                        if (s == null) return null;
                        using (FileStream fs = new FileStream(dst, FileMode.Create, FileAccess.Write))
                            s.CopyTo(fs);
                    }
                }
                return dir;
            }
            catch { return null; }
        }

        public bool StartNativeFileCast(string path, out string msg)
        {
            msg = "";
            lock (nativeFileLock)
            {
                if (nativeFileProc != null)
                {
                    try { if (!nativeFileProc.HasExited) nativeFileProc.Kill(); } catch { }
                    try { nativeFileProc.Dispose(); } catch { }
                    nativeFileProc = null;
                }
                string dir = EnsureFileCastHost();
                if (dir == null) { msg = "原生分发组件缺失（LibNET30/VC80）"; return false; }
                List<string> ips = new List<string>();
                lock (studentsLock)
                {
                    foreach (KeyValuePair<string, StudentInfo> kv in Students)
                        if (kv.Value.LoggedIn) ips.Add(kv.Key);
                }
                if (ips.Count == 0) { msg = "当前没有在线学生"; return false; }

                byte[] cfg = BuildFileCastCfg();
                foreach (string ip in ips) SendFileCastTrigger(ip, true, cfg);

                string exe = Path.Combine(dir, "FileCastHost32.exe");
                string args = "--dll \"" + dir + "\" --local \"" + LocalIp + "\" --session \"" + fcSession +
                              "\" --port " + fcPort + " --chunk " + fcPacket + " --speed " + fcSpeed +
                              " --file \"" + path + "\"";
                Log("[分发] 频道 " + FileCastSummary);
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Process p = new Process();
                p.StartInfo = psi;
                p.OutputDataReceived += delegate(object se, DataReceivedEventArgs e)
                { if (!string.IsNullOrEmpty(e.Data)) Log("[分发] " + e.Data); };
                p.ErrorDataReceived += delegate(object se, DataReceivedEventArgs e)
                { if (!string.IsNullOrEmpty(e.Data)) Log("[分发] " + e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                nativeFileProc = p;
                msg = "已向 " + ips.Count + " 台学生触发原生文件分发";
                return true;
            }
        }

        public void StopNativeFileCast()
        {
            lock (nativeFileLock)
            {
                byte[] cfg = BuildFileCastCfg();
                List<string> ips = new List<string>();
                lock (studentsLock)
                {
                    foreach (KeyValuePair<string, StudentInfo> kv in Students)
                        if (kv.Value.LoggedIn) ips.Add(kv.Key);
                }
                foreach (string ip in ips) SendFileCastTrigger(ip, false, cfg);
                if (nativeFileProc != null)
                {
                    try { if (!nativeFileProc.HasExited) nativeFileProc.Kill(); } catch { }
                    try { nativeFileProc.Dispose(); } catch { }
                    nativeFileProc = null;
                }
                Log("[分发] 已停止原生文件分发");
            }
        }

        static string EnsureBroadcastHost()
        {
            string dir = Path.Combine(Path.GetTempPath(), "JYCache");
            string file = Path.Combine(dir, "bcast32.exe");
            try
            {
                Directory.CreateDirectory(dir);
                using (Stream s = typeof(TeacherSimCore).Assembly.GetManifestResourceStream("BroadcastHost32.exe"))
                {
                    if (s == null) { if (File.Exists(file) && new FileInfo(file).Length > 0) return file; return null; }
                    using (FileStream fs = new FileStream(file, FileMode.Create, FileAccess.Write)) s.CopyTo(fs);
                }
                return file;
            }
            catch { if (File.Exists(file) && new FileInfo(file).Length > 0) return file; return null; }
        }

        static string FindJiYuDllDir()
        {
            var cands = new List<string>();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir)) { cands.Add(baseDir); cands.Add(Path.Combine(baseDir, "_ativas")); }
            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcessesByName("TeacherMain"))
                {
                    try { cands.Add(Path.GetDirectoryName(p.MainModule.FileName)); } catch { }
                    p.Dispose();
                }
            }
            catch { }
            string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            string pf = Environment.GetEnvironmentVariable("ProgramFiles");
            if (!string.IsNullOrEmpty(pf86)) cands.Add(pf86);
            if (!string.IsNullOrEmpty(pf)) cands.Add(pf);
            foreach (var c in cands)
            {
                if (string.IsNullOrEmpty(c) || !Directory.Exists(c)) continue;
                if (HasJiYuDlls(c)) return c;
                string f = SearchJiYuDllDir(c, 0);
                if (f != null) return f;
            }
            return null;
        }

        static bool HasJiYuDlls(string d)
        {
            return File.Exists(Path.Combine(d, "LibDeskMonitor.dll"))
                && File.Exists(Path.Combine(d, "libTDDesk2.dll"))
                && File.Exists(Path.Combine(d, "LibComLayer.dll"));
        }

        static string SearchJiYuDllDir(string root, int depth)
        {
            if (depth > 3) return null;
            try
            {
                foreach (var d in Directory.GetDirectories(root))
                {
                    string n = Path.GetFileName(d).ToLowerInvariant();
                    if (n == "windows" || n == "winsxs" || n == "assembly" || n == "microsoft") continue;
                    if (HasJiYuDlls(d)) return d;
                    string r = SearchJiYuDllDir(d, depth + 1);
                    if (r != null) return r;
                }
            }
            catch { }
            return null;
        }

        public void SendRenameStudent(string sip, string name)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                byte[] data = Concat(LE(0x05u), Encoding.Unicode.GetBytes(name + "\0"));
                SendComdPacket(BuildComdPacket(data), sip);
                Log("[命令] 修改显示名 -> " + sip + "：" + name);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendLockScreen(string sip, bool unlock)
        {
            if (!EnsureStudent(sip)) return;
            try
            {

                byte[] data = Concat(LE(unlock ? 0x0Bu : 0x0Au), LE(0u), LE(0x00FFFFFFu), LE(0u));
                SendComdPacket(BuildComdPacket(data), sip);
                SendMessLockUnlock(sip, unlock);
                Log("[命令] " + (unlock ? "解锁屏幕" : "锁定屏幕") + " -> " + sip);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendCtrlAltDel(string sip)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                SendComdPacket(BuildComdPacket(LE(0x10u)), sip);
                Log("[命令] 发送 Ctrl+Alt+Del -> " + sip);
            }
            catch (Exception e) { Log("[命令] 发送失败：" + e.Message); }
        }

        public void SendChat(string sip, string text)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                byte[] textUtf16 = Encoding.Unicode.GetBytes(text + "\0");
                int wcharCount = textUtf16.Length / 2;
                byte[] payload = Concat(LE(16 + textUtf16.Length), LE(0x800), LE(0), LE(wcharCount), textUtf16);
                SendMessToStudent(sip, payload);
                Log("[命令] 聊天消息 -> " + sip + "：" + text);
            }
            catch (Exception e) { Log("[命令] 聊天发送失败：" + e.Message); }
        }

        public void RequestInfo(string sip, int rtype = 0)
        {
            if (!EnsureStudent(sip)) return;
            try
            {
                byte[] payload = Concat(LE(16), LE(0x100000), LE(0), LE(rtype));
                SendMessToStudent(sip, payload);
                Log("[信息] 请求 rtype=" + rtype + " -> " + sip);
            }
            catch (Exception e) { Log("[信息] 请求失败：" + e.Message); }
        }
    }
}
