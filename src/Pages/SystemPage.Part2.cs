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
        private void UnblockAll()
        {

            AppendLog("===== 一键解除全部限制（强化版）=====");

            if (!IsAdmin())
            {
                AppendLog("警告：未以管理员身份运行，部分操作将失败！");
                AppendLog("请点击「以管理员身份重启」后再执行本操作。");
            }

            AppendLog(">>> 第1步：清除守护进程");
            string[] watchdogProcs = { "WatchDog", "JYWatchDog", "JYGuard", "JYGuardService",
                                        "Guardian", "GuardianService", "GuardSrv", "ProtectorSrv",
                                        "MythwareGuard", "MythwareService", "SunloginAssist" };
            ForceKillMultipleRounds(watchdogProcs, 3, 800);

            AppendLog(">>> 第2步：结束全部管控进程（多轮）");
            List<string> allProcs = new List<string>();
            List<string> allSvcNames = new List<string>();
            List<string> allKeywords = new List<string>();
            allProcs.AddRange(ProcsJiYu);
            allProcs.AddRange(ProcsLenovo);
            allProcs.AddRange(ProcsIdv);
            allProcs.AddRange(ProcsSeewo);
            allProcs.AddRange(ProcsOther);
            allSvcNames.AddRange(SvcJiYu);
            allSvcNames.AddRange(SvcLenovo);
            allSvcNames.AddRange(SvcIdv);
            allSvcNames.AddRange(SvcSeewo);
            allSvcNames.AddRange(SvcOther);
            allKeywords.AddRange(KwJiYu);
            allKeywords.AddRange(KwLenovo);
            allKeywords.AddRange(KwIdv);
            allKeywords.AddRange(KwSeewo);
            allKeywords.AddRange(KwOther);

            ForceKillMultipleRounds(allProcs.ToArray(), 3, 800);

            AppendLog(">>> 第3步：禁用管控服务");
            DisableMatchingServices(allSvcNames.ToArray(), allKeywords.ToArray());

            AppendLog(">>> 第4步：禁用相关计划任务");
            DisableScheduledTasks();

            AppendLog(">>> 第5步：封锁管控通信端口");
            BlockFirewall();

            AppendLog(">>> 第6步：清除自启动项");
            CleanRunKeys();

            AppendLog(">>> 第7步：二次清除（防止服务重启拉起进程）");
            Thread.Sleep(1000);
            ForceKillMultipleRounds(allProcs.ToArray(), 2, 500);

            AppendLog(">>> 第8步：解除设备管理器冻结");
            UnblockDeviceManager();
            AppendLog(">>> 第9步：解除设置限制");
            UnblockSettings();
            AppendLog(">>> 第10步：解除U盘限制");
            UnblockUsb();

            AppendLog(">>> 验证：检查残留进程");
            int remaining = VerifyProcessesKilled(allProcs.ToArray());
            if (remaining == 0)
            {
                AppendLog("验证通过：全部管控进程已清除。");
            }
            else
            {
                AppendLog("警告：仍有 " + remaining + " 个管控进程在运行，可能被驱动级守护保护。");
                AppendLog("建议：1)重启电脑后在登录前执行本工具；2)使用「诊断端口占用」查看残留进程。");
            }

            AppendLog("===== 一键解除完成 =====");
            if (remaining == 0)
                AppendLog("教师端应已无法控制本机。如仍有控制，请重启后再次执行。");
            else
                AppendLog("部分进程未能清除，请重启电脑后立即执行本操作。");
        }

        private void DetectPolicyRestriction()
        {
            AppendLog("===== 检测机房策略限制 =====");
            AppendLog(PolicyUnblock.Detect());
        }

        private void UnblockMachinePolicies()
        {
            if (!IsAdmin())
            {
                AppendLog("===== 一键解除机房策略（受限模式）=====");
                AppendLog("警告：未以管理员身份运行，HKLM 项无法删除，仅处理 HKCU 项。");
            }
            else
            {
                AppendLog("===== 一键解除机房策略 =====");
            }
            AppendLog(PolicyUnblock.DoUnblock());
        }

        private void ProbeLoopbackPorts()
        {
            AppendLog("===== 本机回环端口探测 =====");
            AppendLog(PortScan.ScanLoopback(400));
        }

        private void ForceKillMultipleRounds(string[] procs, int rounds, int delayMs)
        {
            if (procs == null || procs.Length == 0) return;
            for (int round = 1; round <= rounds; round++)
            {
                int killed = 0;
                foreach (string n in procs)
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo("taskkill.exe", "/F /T /IM " + n + ".exe");
                        psi.UseShellExecute = false;
                        psi.CreateNoWindow = true;
                        psi.RedirectStandardOutput = true;
                        psi.RedirectStandardError = true;
                        using (Process p = Process.Start(psi))
                        {
                            string o = p.StandardOutput.ReadToEnd();
                            string e = p.StandardError.ReadToEnd();
                            p.WaitForExit(3000);
                            if (o.Contains("成功") || (o.Trim().Length > 0 && !o.Contains("没有运行") && !o.Contains("not found") && !o.Contains("找不到")))
                            {
                                killed++;
                                if (round == 1) AppendLog("  已结束 " + n + " → " + o.Trim());
                            }
                        }
                    }
                    catch { }
                }

                KillPortProcesses();
                if (round < rounds)
                {
                    AppendLog("  第" + round + "轮完成（结束" + killed + "个进程），等待" + delayMs + "ms后继续下一轮…");
                    Thread.Sleep(delayMs);
                }
                else
                {
                    AppendLog("  第" + round + "轮完成（结束" + killed + "个进程），多轮清除结束。");
                }
            }
        }

        private void KillPortProcesses()
        {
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
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        private int VerifyProcessesKilled(string[] procs)
        {
            int remaining = 0;
            Process[] running = Process.GetProcesses();
            foreach (string n in procs)
            {
                foreach (Process p in running)
                {
                    try
                    {
                        if (p.ProcessName.Equals(n, StringComparison.OrdinalIgnoreCase))
                        {
                            remaining++;
                            AppendLog("  残留进程: " + n + " (PID=" + p.Id + ")");
                            break;
                        }
                    }
                    catch { }
                }
            }
            return remaining;
        }

        private static readonly string[][] EnvSignatures = new string[][]
        {

            new string[] { "极域课堂管理系统", "极域", "StudentMain", "StudentService", "StudentMain2",
                "StudentMain3", "JYService", "JYServer", "TDNetFilter", "jfglzs", "mythware" },

            new string[] { "联想智能云教室", "联想智能云教室 客户端", "智能云教室",
                "DeploymentAgent", "PortControl64", "tvnserver32", "WFBSMlogon", "XYNTService" },

            new string[] { "联想IDV云桌面", "ebClnt", "ebmaintain", "Lenovo Cloud Client" },

            new string[] { "联想云教室", "联想云教室 客户端", "联想云教室 服务器", "StudentLogic", "filetransfer", "teachingsystem" },

            new string[] { "网维大师", "nwaisvr", "webadmin", "WangWei", "webadminsvr" },

            new string[] { "Veyon", "VeyonMaster", "VeyonWorker" },
            new string[] { "iTALC", "italc" },
            new string[] { "红蜘蛛", "hzx", "RedSpider", "RedSpiderV3" },
            new string[] { "TopDomain", "topdomain" },
            new string[] { "凌波多媒体教学网", "凌波", "Lingbo", "LingboServer", "LingboClient" },

            new string[] { "希沃白板5", "希沃白板", "EasiNote5", "SeewoService", "希沃", "seewo" },

            new string[] { "班级优化大师", "Easicare", "banjiopt" },

            new string[] { "希沃易+", "EasiAgent", "EasiRecorder", "EasiUpdate", "EasiUpdate3" },

            new string[] { "高效课堂", "高效课堂 版本", "TeachingSystem", "希沃授课助手", "希沃视频展台", "希沃轻白板" },

            new string[] { "国家义务教育质量监测网络测试系统", "质量监测网络测试系统" }
        };

        private static readonly string[] EnvCatCtrl = new string[]
        {
            "极域课堂管理系统", "联想智能云教室", "联想IDV云桌面", "联想云教室",
            "网维大师", "Veyon", "iTALC", "红蜘蛛", "TopDomain", "凌波多媒体教学网"
        };
        private static readonly string[] EnvCatTool = new string[]
        {
            "希沃白板5", "班级优化大师", "希沃易+", "高效课堂"
        };
        private static readonly string[] EnvCatThirdParty = new string[]
        {
            "国家义务教育质量监测网络测试系统"
        };

        private void DetectClassroomEnv()
        {
            AppendLog("===== 教室环境检测（只读扫描） =====");
            try
            {

                HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] uPaths = {
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                    @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
                };
                foreach (string up in uPaths)
                {
                    using (RegistryKey k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(up))
                    {
                        if (k == null) continue;
                        foreach (string sub in k.GetSubKeyNames())
                        {
                            using (RegistryKey sk = k.OpenSubKey(sub))
                            {
                                if (sk == null) continue;
                                object dn = sk.GetValue("DisplayName");
                                if (dn != null) installed.Add(dn.ToString());
                            }
                        }
                    }
                }
                foreach (string name in installed) AppendLog("已安装应用：" + name);
                if (installed.Count == 0) AppendLog("未读取到已安装应用清单（权限不足或系统精简）。");

                string running = RunCmdCapture("tasklist.exe", "/NH").ToUpperInvariant();
                List<string> hits = new List<string>();

                foreach (string[] sig in EnvSignatures)
                {
                    bool hit = false;
                    foreach (string app in installed)
                    {
                        for (int i = 1; i < sig.Length; i++)
                            if (app.IndexOf(sig[i], StringComparison.OrdinalIgnoreCase) >= 0) { hit = true; break; }
                        if (hit) break;
                    }
                    if (hit && !hits.Contains(sig[0])) hits.Add(sig[0]);
                }

                foreach (string[] sig in EnvSignatures)
                {
                    if (hits.Contains(sig[0])) continue;
                    foreach (string p in sig.Skip(1))
                    {
                        string up = p.ToUpperInvariant();
                        if (up.EndsWith(".EXE") || up.EndsWith(".SYS"))
                        {
                            if (running.IndexOf(up) >= 0) { hits.Add(sig[0]); break; }
                        }
                        else if (running.IndexOf(up + ".EXE") >= 0)
                        {
                            hits.Add(sig[0]); break;
                        }
                    }
                }

                if (hits.Count > 0)
                {
                    AppendLog("---- 识别到的教室环境 ----");

                    string[] cats = new string[] { "【管控软件】", "【教学工具】", "【第三方监测】" };
                    string[][] catLists = new string[][] { EnvCatCtrl, EnvCatTool, EnvCatThirdParty };
                    string[] catHints = new string[]
                    {
                        "管控软件：会对学生机进行监控/管控，可用「暂停极域」或「解除限制」处理",
                        "教学工具：授课展示 / 录播 / 家校沟通类，通常不需杀掉，识别即可",
                        "第三方监测：教育场景下的系统监测，可能有限制行为，视情况处理"
                    };
                    for (int ci = 0; ci < cats.Length; ci++)
                    {
                        List<string> sub = new List<string>();
                        foreach (string h in hits)
                            if (Array.IndexOf(catLists[ci], h) >= 0) sub.Add(h);
                        if (sub.Count > 0)
                        {
                            AppendLog(cats[ci] + "  " + catHints[ci]);
                            foreach (string h in sub) AppendLog("  [命中] " + h);
                        }
                    }
                }
                else AppendLog("未识别到常见管控/教学软件（可能为非白名单版本，或需以管理员身份运行）。");

                bool lenovoSmart = hits.Exists(s => s.Contains("联想智能云教室"));
                bool lenovoTeach = hits.Exists(s => s.Contains("联想云教室") || s.Contains("联想IDV"));
                bool jiyu = hits.Exists(s => s.Contains("极域"));
                if (jiyu && (lenovoSmart || lenovoTeach))
                    AppendLog("!! 风险提示：极域与联想系客户端同机共存，官方已确认存在驱动兼容导致的随机蓝屏，" +
                              "以及教师端/服务端同机的端口冲突。建议只保留一套管控软件。");
                if (lenovoSmart)
                    AppendLog("提示：联想智能云教室 V1.x 属于 PXE/IDV 系统部署组件，" +
                              "其部署代理常驻开机自启，即使断开网络也不会自动退出。");
            }
            catch (Exception ex) { AppendLog("环境检测失败：" + ex.Message); }
            AppendLog("教室环境检测完成（本操作为只读，未改动系统）。");
        }

        private void DiagnosePorts()
        {
            AppendLog("===== 端口占用诊断（只读） =====");
            try
            {
                List<int> ports = new List<int>();
                foreach (int p in JiYuPorts)
                    if (!ports.Contains(p)) ports.Add(p);
                if (ports.Count == 0) { AppendLog("端口清单为空。"); return; }

                string netstat = RunCmdCapture("netstat.exe", "-ano");
                if (netstat.Length == 0) { AppendLog("netstat 无输出（权限不足？）。"); return; }

                Dictionary<int, List<string>> found = new Dictionary<int, List<string>>();
                HashSet<string> pids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in netstat.Split('\n'))
                {
                    string[] parts = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 5) continue;
                    string local = parts[1];
                    int colon = local.LastIndexOf(':');
                    if (colon < 0) continue;
                    int port;
                    if (!int.TryParse(local.Substring(colon + 1), out port)) continue;
                    if (!ports.Contains(port)) continue;
                    string state = parts[3];
                    string pid = parts[4].Trim();
                    if (!found.ContainsKey(port)) found[port] = new List<string>();
                    found[port].Add(state + " PID=" + pid);
                    if (pid.Length > 0 && pid != "0" && pid != "4") pids.Add(pid);
                }

                if (found.Count == 0)
                {
                    AppendLog("当前没有任何管控端口被监听/连接。");
                    AppendLog("已检查端口：" + string.Join(", ", ports.ToArray()));
                    AppendLog("提示：管控软件可能使用白名单之外的端口，此时本项仅供参考。");
                    return;
                }

                foreach (int port in found.Keys.OrderBy(p => p))
                {
                    HashSet<string> uniq = new HashSet<string>();
                    foreach (string s in found[port]) if (uniq.Add(s)) AppendLog("端口 " + port + " → " + s);
                }
                AppendLog("---- 占用这些端口的进程名 ----");
                foreach (string pid in pids.OrderBy(x => x))
                {
                    string name = QueryProcName(pid);
                    AppendLog("PID " + pid + " = " + name);
                }
                AppendLog("本操作为只读诊断，未结束任何进程。如需查杀请用「暂停极域」。");
            }
            catch (Exception ex) { AppendLog("端口诊断失败：" + ex.Message); }
        }
    }
}
