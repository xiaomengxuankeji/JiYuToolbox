using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ToolboxCommon
{
    public static class PolicyUnblock
    {
        static string[] ExplorerVals =
        {
            "NoControlPanel", "NoSettings", "NoWindowsUpdate", "NoControlPanelAccess",
            "NoDispCPL", "NoDisplayCPL", "NoRun", "NoFind", "NoFolderOptions",
            "NoTaskbar", "NoTrayContextMenu", "NoViewContextMenu", "NoDesktop",
            "NoSetTaskbar", "NoStartMenuMorePrograms", "NoChangeStartMenu"
        };

        static string[] SystemVals =
        {
            "DisableRegistryTools", "DisableTaskMgr", "NoDispBackgroundPage",
            "NoDispScrSavPage", "NoDispSettingsPage", "NoDispAppearancePage",
            "NoVisualStyleChoice", "NoColorChoice", "NoSizeChoice"
        };

        static string[] GpoPaths =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer",
            @"SOFTWARE\Policies\Microsoft\Windows\Explorer",
            @"SOFTWARE\Policies\Microsoft\Windows\CurrentVersion\Policies\Explorer",
            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Restrictions"
        };

        static string[] GpoSystemPaths =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
            @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"
        };

        static string[] GpoSystemVals =
        {
            "DisableTaskMgr", "DisableRegistryTools", "DisableCAcls", "NoChangePassword",
            "DisableStatusMessages", "HideLegacyActionItems"
        };

        static string[] GpoDevMgrPaths =
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer"
        };

        static string[] GpoDevMgrVals =
        {
            "DisableDeviceManager", "NoDevMgrUpdate", "NoDevMgrSnapin", "NoDevMgrTree"
        };

        public static string DoUnblock()
        {
            StringBuilder log = new StringBuilder();
            int n = 0;

            foreach (RegistryHive hv in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                string prefix = (hv == RegistryHive.CurrentUser) ? "HKCU" : "HKLM";
                RegistryKey root = RegistryKey.OpenBaseKey(hv, RegistryView.Default);

                foreach (string p in GpoPaths)
                {
                    foreach (string v in ExplorerVals)
                    {
                        if (DeleteRegValue(root, p, v)) { n++; }
                    }
                }

                foreach (string p in GpoSystemPaths)
                {
                    foreach (string v in SystemVals)
                    {
                        if (DeleteRegValue(root, p, v)) { n++; }
                    }
                    foreach (string v in GpoSystemVals)
                    {
                        if (DeleteRegValue(root, p, v)) { n++; }
                    }
                }

                foreach (string p in GpoDevMgrPaths)
                {
                    foreach (string v in GpoDevMgrVals)
                    {
                        if (DeleteRegValue(root, p, v)) { n++; }
                    }
                }

                if (DeleteRegValue(root, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies", "DontRunGPEDitor")) n++;
                if (DeleteRegValue(root, @"SOFTWARE\Policies\Microsoft\Windows\GroupPolicy", "DontRunGPOMessage")) n++;

                foreach (string exe in new[] { "devmgmt.msc", "mmc.exe", "taskmgr.exe", "regedit.exe", "gpedit.msc" })
                {
                    string ifeo = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + exe;
                    if (DeleteRegValue(root, ifeo, "Debugger")) n++;
                    if (DeleteRegValue(root, ifeo, "GlobalFlag")) n++;
                }
            }

            if (n == 0) log.Append("未检测到机房策略限制，系统处于正常状态。");
            else log.Append("已解除 " + n + " 项策略限制（任务管理器/注册表/控制面板/设备管理器/组策略）。");
            log.Append("\n如需完全生效，部分项目需注销或重启后恢复。");
            return log.ToString();
        }

        static bool DeleteRegValue(RegistryKey root, string path, string name)
        {
            try
            {
                RegistryKey k = root.OpenSubKey(path);
                if (k == null) return false;
                try
                {
                    object v = k.GetValue(name);
                    if (v == null) return false;
                    k.DeleteValue(name, false);
                    return true;
                }
                finally { k.Close(); }
            }
            catch { return false; }
        }

        public static string Detect()
        {
            StringBuilder sb = new StringBuilder();
            int found = 0;
            foreach (RegistryHive hv in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                RegistryKey root = RegistryKey.OpenBaseKey(hv, RegistryView.Default);
                string prefix = (hv == RegistryHive.CurrentUser) ? "HKCU" : "HKLM";
                foreach (string p in GpoSystemPaths)
                {
                    RegistryKey k = root.OpenSubKey(p);
                    if (k == null) continue;
                    try
                    {
                        foreach (string v in SystemVals)
                            if (k.GetValue(v) != null) { sb.Append(prefix + "\\" + p + " :: " + v + "\r\n"); found++; }
                        foreach (string v in GpoSystemVals)
                            if (k.GetValue(v) != null) { sb.Append(prefix + "\\" + p + " :: " + v + "\r\n"); found++; }
                    }
                    finally { k.Close(); }
                }
                foreach (string p in GpoPaths)
                {
                    RegistryKey k = root.OpenSubKey(p);
                    if (k == null) continue;
                    try
                    {
                        foreach (string v in ExplorerVals)
                            if (k.GetValue(v) != null) { sb.Append(prefix + "\\" + p + " :: " + v + "\r\n"); found++; }
                    }
                    finally { k.Close(); }
                }

                foreach (string p in GpoDevMgrPaths)
                {
                    RegistryKey k = root.OpenSubKey(p);
                    if (k == null) continue;
                    try
                    {
                        foreach (string v in GpoDevMgrVals)
                            if (k.GetValue(v) != null) { sb.Append(prefix + "\\" + p + " :: " + v + "\r\n"); found++; }
                    }
                    finally { k.Close(); }
                }
            }
            if (found == 0) return "未检测到任何机房策略限制。";
            return "检测到 " + found + " 项策略限制：\r\n" + sb.ToString();
        }
    }
}
