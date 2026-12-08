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
    internal partial class MainForm : Form
    {
        private static List<ToolItem> ScanToolsFromBundle()
        {
            List<ToolItem> list = new List<ToolItem>();
            HashSet<string> seen = new HashSet<string>();
            List<string> entries;
            try { entries = Bundle.ListEntries(); }
            catch { return list; }
            Dictionary<string, List<string>> byDir = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string e in entries)
            {
                string rel = e.Replace('/', '\\').TrimStart('\\');

                if (rel.StartsWith(BuiltinDirName + "\\", StringComparison.OrdinalIgnoreCase))
                    rel = rel.Substring(BuiltinDirName.Length + 1);
                if (rel.Length == 0) continue;
                string ext = Path.GetExtension(rel).ToLowerInvariant();
                if (Array.IndexOf(IncludedExt, ext) < 0) continue;
                string fn = Path.GetFileName(rel);
                if (IsExcludedName(fn)) continue;
                string dir = GetDirOf(rel);
                if (!byDir.ContainsKey(dir)) byDir[dir] = new List<string>();
                byDir[dir].Add(rel);
            }
            foreach (KeyValuePair<string, List<string>> kv in byDir)
            {
                if (kv.Key.Length == 0) continue;
                string dirName = Path.GetFileName(kv.Key.TrimEnd('\\'));
                string cat = FriendlyCategory(dirName);
                foreach (string rel in kv.Value)
                {
                    if (!seen.Add(rel)) continue;
                    list.Add(MakeItem(ResolveToolPath(rel), cat, dirName, rel));
                }
            }
            if (byDir.ContainsKey(""))
            {
                foreach (string rel in byDir[""])
                {
                    if (!seen.Add(rel)) continue;
                    list.Add(MakeItem(ResolveToolPath(rel), "主目录工具", "", rel));
                }
            }
            return list;
        }

        private static string ResolveToolPath(string rel)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string p1 = Path.Combine(baseDir, BuiltinDirName, rel);
            try { if (File.Exists(p1)) return p1; } catch { }
            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JiYuToolbox", BuiltinDirName, rel);
            try { if (File.Exists(fallback)) return fallback; } catch { }
            return p1;
        }

        private static string GetDirOf(string path)
        {
            int idx = path.LastIndexOf('\\');
            if (idx < 0) idx = path.LastIndexOf('/');
            if (idx < 0) return "";
            return path.Substring(0, idx);
        }

        private static void ScanIntentionalDirs(string baseDir, List<ToolItem> list, HashSet<string> seen)
        {
            if (!Directory.Exists(baseDir)) return;
            try
            {
                foreach (string dir in Directory.GetDirectories(baseDir))
                {
                    string dirName = Path.GetFileName(dir);
                    if (Array.IndexOf(ExcludedDirs, dirName) >= 0) continue;
                    if (dirName == BuiltinDirName) continue;
                    if (!IsIntentionalDir(dirName)) continue;
                    ScanDirRunnable(dir, FriendlyCategory(dirName), dirName, list, seen);
                }
            }
            catch { }
        }

        private static bool IsIntentionalDir(string dirName)
        {
            if (dirName.StartsWith("【")) return true;
            if (dirName.StartsWith("备用")) return true;
            if (dirName.Contains("端口扫描")) return true;
            if (dirName.Contains("我的世界")) return true;
            return false;
        }

        private static void ScanRoot(string baseDir, List<ToolItem> list, HashSet<string> seen)
        {
            if (!Directory.Exists(baseDir)) return;
            try
            {
                string[] dirs = Directory.GetDirectories(baseDir);
                foreach (string dir in dirs)
                {
                    string dirName = Path.GetFileName(dir);
                    if (Array.IndexOf(ExcludedDirs, dirName) >= 0) continue;
                    if (dirName == BuiltinDirName)
                    {

                        string[] subs = Directory.GetDirectories(dir);
                        foreach (string sub in subs)
                        {
                            string subName = Path.GetFileName(sub);
                            if (Array.IndexOf(ExcludedDirs, subName) >= 0) continue;
                            ScanDirRunnable(sub, FriendlyCategory(subName), subName, list, seen);
                        }
                        ScanDirRunnable(dir, "主目录工具", "", list, seen);
                        continue;
                    }
                    ScanDirRunnable(dir, FriendlyCategory(dirName), dirName, list, seen);
                }
                string[] rootFiles = Directory.GetFiles(baseDir);
                foreach (string f in rootFiles)
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (Array.IndexOf(IncludedExt, ext) < 0) continue;
                    string fn = Path.GetFileName(f);
                    if (IsExcludedName(fn)) continue;
                    if (!seen.Add(f)) continue;
                    list.Add(MakeItem(f, "主目录工具", "", null));
                }
            }
            catch { }
        }

        private static void ScanDirRunnable(string dir, string cat, string folderName, List<ToolItem> list, HashSet<string> seen)
        {
            List<string> files = new List<string>();
            CollectRunnable(dir, files, 0);
            foreach (string f in files)
            {
                string fn = Path.GetFileName(f);
                if (IsExcludedName(fn)) continue;
                if (!seen.Add(f)) continue;
                list.Add(MakeItem(f, cat, folderName, null));
            }
        }

        private static void CollectRunnable(string dir, List<string> files, int depth)
        {
            if (depth > 5) return;
            string dirName = Path.GetFileName(dir);
            if (Array.IndexOf(ExcludedDirs, dirName) >= 0) return;
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (Array.IndexOf(IncludedExt, ext) >= 0) files.Add(f);
                }
                foreach (string d in Directory.GetDirectories(dir))
                    CollectRunnable(d, files, depth + 1);
            }
            catch { }
        }

        private static ToolItem MakeItem(string path, string category, string folderName, string rel)
        {
            ToolItem t = new ToolItem();
            t.Path = path;
            t.Category = category;
            t.Rel = rel;
            string fn = Path.GetFileNameWithoutExtension(path);
            t.Name = fn;
            t.Tag = CategoryTagFor(category);
            t.Desc = LookupDesc(fn, folderName);
            return t;
        }

        private static string CategoryTagFor(string cat)
        {
            if (cat == "推荐工具") return "推荐";
            if (cat == "备用工具") return "备用";
            if (cat == "端口扫描") return "教程";
            if (cat == "我的世界") return "游戏";
            if (cat == "Mythland") return "反控";
            return "工具";
        }

        private static string LookupDesc(string name, string folder)
        {
            string key = (name ?? "").ToLowerInvariant();
            if (DescMap.ContainsKey(key)) return DescMap[key];
            string fk = (folder ?? "").ToLowerInvariant();
            if (FolderDescMap.ContainsKey(fk)) return FolderDescMap[fk];
            if (key.StartsWith("eaglymc")) return "网页版我的世界（Eaglercraft），可离线游玩";
            return "";
        }

        private static readonly Dictionary<string, string> DescMap = new Dictionary<string, string>
        {
            { "jiyutrainer", "投屏窗口化、黑屏拦截、键盘锁破解 —— 最推荐" },
            { "jiyutrainer-旧版winxp", "旧版投屏/拦截工具，WinXP 专用" },
            { "云课堂工具箱", "反向控制的最强工具" },
            { "jiyukiller_release", "反老师控制的功能较为丰富" },
            { "notopdomain", "可反向控制、攻击等功能，投屏破解一般" },
            { "skieskiller52", "攻击向工具，仅高级玩法" },
            { "unmythware_v4.5专业版", "高级反控制、反向控制多种功能" },
            { "再见极域1.1", "小巧，推荐用于解除网络、U盘限制" },
            { "再见极域", "最小巧，功能一般" },
            { "极域tool 2.3.0.0", "小巧轻量，可以魔改极域" },
            { "极域杀手", "可关闭老师电脑" },
            { "极域杀手classic", "解除劫持、伪装工具，集多种功能于一身，操作简单" },
            { "极域杀手new", "针对新版（2025）极域打造" },
            { "极域电子教室克星", "伪装、查找密码的推荐工具" },
            { "极域破解合集", "含一些特殊功能" },
            { "窗口隐藏工具-hidehelper", "窗口快捷隐藏工具" },
            { "cch cleaner for zm jfglzs", "功能一般且少" },
            { "scltk-i686-msvcrt", "SCLTK 32 位版，支持多教室管理软件" },
            { "scltk-x86_64-ucrt", "SCLTK 64 位版，支持多教室管理软件" },
            { "夕颜若雪工具箱2.1", "最全最实用的工具合集" },
            { "极域killer v1.1.1.489", "极域终结者系列，解除劫持" },
            { "极域杀死工具", "小巧轻量，功能一般" },
            { "jiyu", "JiYuhacker 备份版（备用方案）" },
            { "极域课堂反控制程序7.0", "极域课堂反控制（备用方案）" },
            { "极域反控助手", "反控制助手（备用方案）" },
            { "多桌面工具", "多桌面切换（备用方案）" },
            { "jiyu_udp_attack", "极域端口扫描 / 攻击工具" },
            { "mythland.control", "Mythland 控制端：屏幕监控 / 远程控制 / 文件管理 / 一键部署" },
            { "agent", "Mythland 被控端：双击运行即连接控制端，可加 -hide 静默" },
            { "config", "Mythland 配置：修改控制端名称等" },
            { "ntsd", "系统调试辅助（Mythland 内置组件）" },
        };

        private static readonly Dictionary<string, string> FolderDescMap = new Dictionary<string, string>
        {
            { "scltk", "SCLTK：支持机房管理助手、极域、联想智能云、红蜘蛛、伽卡他卡、凌波、Veyon" },
            { "夕颜若雪", "最全最实用的工具合集" },
            { "极域killer", "极域终结者系列，解除劫持、伪装" },
            { "极域tool 2.3.0.0", "小巧轻量，可以魔改极域" },
            { "极域杀死工具", "小巧轻量，功能一般" },
            { "冷麟极域课堂反控制7.0", "极域课堂反控制（备用方案）" },
            { "极域反控助手", "反控制助手（备用方案）" },
            { "jiyuhacker-makein 2023-summer", "JiYuhacker 备份版（备用方案）" },
            { "mythland", "Mythland 反控套装：控制端 + 被控端 + 配置工具" },
        };
    }
}
