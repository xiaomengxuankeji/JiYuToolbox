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
        private TextBox txtLog;
        private Label lblStatus, lblTitle, lblNote, lblLogTitle;
        private Panel topBar, footBar;
        private FlowLayoutPanel body;
        private List<Panel> rows = new List<Panel>();
        private readonly int topH = UI.P(58), footH = UI.P(36), logH = UI.P(130);
        private volatile bool running;

        private static readonly string[] JiYuProcs = new string[]
        {
            "StudentMain", "StudentService", "JYService", "JYMonitor", "Monitor",
            "WatchDog", "TeacherMain", "StudentClient", "JYClient", "JYGuard",
            "jfglzs", "zmservice", "zmclient", "mythware", "Mythware",
            "StudentMainService", "JYStudent", "JYTeacher", "JYWatchDog",
            "StudentMain2", "StudentMain3", "JYMain", "JYHelper", "JYUpdate",
            "TopDomain", "TopDomainService", "TopDomainStudent", "TopDomainTeacher",
            "LanStar", "LanStarStudent", "LanStarService", "LanStarMonitor",
            "Redu", "ReduStudent", "ReduService", "XingXing", "XingXingStudent",
            "eMen", "eMenStudent", "eMenService", "ClassMaster", "ClassMasterStudent",
            "NetOp", "NetOpStudent", "NetOpService", "iTALC", "italc",
            "Veyon", "VeyonService", "VeyonMaster", "VeyonWorker",

            "DeploymentAgent", "PortControl64", "tvnserver32", "WFBSMlogon", "XYNTService",

            "ebClnt", "ebmaintain",

            "nwaisvr", "webadmin", "WebAdmin", "WangWei", "WANGWEI", "webadminsvr",

            "RedSpider", "RedSpiderV3", "hzx", "hongzhibi",

            "Lingbo", "LingboServer", "LingboClient",

            "TeachingSystem", "SeewoService", "SeewoHelper", "EasiNote5", "EasiAgent",
            "EasiRecorder", "EasiUpdate", "EasiUpdate3", "Easicare", "EasiCamera",

            "极域", "极域学生端", "极域电子教室", "极域教师端",

            "GATESRV", "GateSrv", "StudentEXE", "MasterService", "StudentAssist",
            "JYGuardService", "JYNetService", "JYScreenService", "JYCameraService",
            "JYFileService", "JYHeartbeat", "JYBroadcast", "JYReceiver",
            "StudentMainv6", "StudentMainv7", "StudentMainEx", "StudentMainNew",
            "JYMaster", "JYSlave", "JYNode", "JYSession", "JYChannel",
            "TopDomainv6", "TopDomainv7", "TopDomainEx", "TopDomainNew",
            "MythwareService", "MythwareGuard", "MythwareAgent",
            "Guardian", "GuardianService", "GuardSrv", "ProtectorSrv",
            "SunloginClient", "SunloginAssist",

            "ScreenCast", "ScreenCapture", "ScreenMonitor", "DesktopShare",
            "RemoteCmd", "RemoteExec", "FileTransfer", "MessagePush",
            "NetFilter", "TDNetFilter", "TDNetFilter64", "PacketFilter"
        };

        private static readonly string[] JiYuSvcNames = new string[]
        {
            "StudentMain", "JYService", "StudentService", "JYClient", "JYGuard",
            "Mythware", "TopDomain", "LanStar", "Redu", "eMen", "ClassMaster",
            "NetOp", "VeyonService", "Veyon", "italc",

            "ebclnt", "EBClnt",

            "XYNTService", "DeploymentAgent", "DeploymentAgentService", "TVNService",
            "LantianTVN", "LenovoCloudClient", "LenovoCloud", "TVNServer",

            "LingboServer", "LingboClient", "Lingbo",

            "TeachingSystem", "SeewoService", "SeewoHelper"
        };

        private static readonly string[] JiYuKeywords = new string[]
        {

            "studentmain", "极域", "jfglzs", "mythware", "电子教室", "学生端", "jiyu",

            "topdomain", "lanstar", "redu", "emen", "classmaster", "netop", "veyon", "italc",

            "ebclnt", "ebmaintain", "lenovo", "云教室", "云桌面",
            "deployagent", "tvnserver", "xyn", "wfbsm",

            "nwaisvr", "webadmin", "wangwei", "redspider", "hzx",

            "seewo", "希沃", "easinote", "easiagent", "easicare", "teachingsystem", "高效课堂",

            "电子监考", "机房管理", "监控"
        };

        private static readonly int[] JiYuPorts = new int[]
            { 4705, 4704, 4806, 4700, 4701, 4702, 4703, 4000, 5000, 5512, 7001, 7002, 32767,
              8080, 8000, 8001, 7000, 7003, 7004, 7315, 7626, 30000, 30001, 30002, 30003,
              30004, 30005, 30006, 30007, 30008, 30009, 30010 };

        private static readonly string[] ProcsJiYu = new string[]
        { "StudentMain", "StudentService", "JYService", "JYMonitor", "Monitor",
          "WatchDog", "TeacherMain", "StudentClient", "JYClient", "JYGuard",
          "jfglzs", "zmservice", "zmclient", "mythware", "Mythware",
          "StudentMainService", "JYStudent", "JYTeacher", "JYWatchDog",
          "StudentMain2", "StudentMain3", "JYMain", "JYHelper", "JYUpdate",

          "GATESRV", "GateSrv", "StudentEXE", "MasterService", "StudentAssist",
          "JYGuardService", "JYNetService", "JYScreenService", "JYCameraService",
          "JYFileService", "JYHeartbeat", "JYBroadcast", "JYReceiver",
          "StudentMainv6", "StudentMainv7", "StudentMainEx", "StudentMainNew",
          "JYMaster", "JYSlave", "JYNode", "JYSession", "JYChannel",
          "TopDomainv6", "TopDomainv7", "TopDomainEx", "TopDomainNew",
          "MythwareService", "MythwareGuard", "MythwareAgent",
          "Guardian", "GuardianService", "GuardSrv", "ProtectorSrv",
          "SunloginClient", "SunloginAssist",
          "ScreenCast", "ScreenCapture", "ScreenMonitor", "DesktopShare",
          "RemoteCmd", "RemoteExec", "FileTransfer", "MessagePush",
          "NetFilter", "TDNetFilter", "TDNetFilter64", "PacketFilter" };
        private static readonly string[] ProcsLenovo = new string[]
        { "DeploymentAgent", "PortControl64", "tvnserver32", "WFBSMlogon", "XYNTService" };
        private static readonly string[] ProcsIdv = new string[]
        { "ebClnt", "ebmaintain" };
        private static readonly string[] ProcsSeewo = new string[]
        { "TeachingSystem", "SeewoService", "SeewoHelper", "EasiNote5", "EasiAgent",
          "EasiRecorder", "EasiUpdate", "EasiUpdate3", "Easicare", "EasiCamera" };
        private static readonly string[] ProcsOther = new string[]
        { "nwaisvr", "webadmin", "WebAdmin", "WangWei", "WANGWEI", "webadminsvr",
          "RedSpider", "RedSpiderV3", "hzx", "hongzhibi",
          "Lingbo", "LingboServer", "LingboClient",
          "TopDomain", "TopDomainService", "TopDomainStudent", "TopDomainTeacher",
          "LanStar", "LanStarStudent", "LanStarService", "LanStarMonitor",
          "Redu", "ReduStudent", "ReduService", "XingXing", "XingXingStudent",
          "eMen", "eMenStudent", "eMenService", "ClassMaster", "ClassMasterStudent",
          "NetOp", "NetOpStudent", "NetOpService", "iTALC", "italc",
          "Veyon", "VeyonService", "VeyonMaster", "VeyonWorker" };

        private static readonly string[] SvcJiYu = new string[]
        { "StudentMain", "JYService", "StudentService", "JYClient", "JYGuard", "Mythware",

          "GATESRV", "GateSrv", "JYGuardService", "JYNetService", "JYScreenService",
          "JYCameraService", "JYFileService", "MasterService", "StudentAssist",
          "GuardianService", "GuardSrv", "ProtectorSrv", "MythwareService", "MythwareGuard",
          "TDNetFilter", "TDNetFilter64", "JYHeartbeat", "JYBroadcast" };
        private static readonly string[] SvcLenovo = new string[]
        { "XYNTService", "DeploymentAgent", "DeploymentAgentService", "TVNService",
          "LantianTVN", "LenovoCloudClient", "LenovoCloud", "TVNServer" };
        private static readonly string[] SvcIdv = new string[]
        { "ebclnt", "EBClnt" };
        private static readonly string[] SvcSeewo = new string[]
        { "TeachingSystem", "SeewoService", "SeewoHelper" };
        private static readonly string[] SvcOther = new string[]
        { "TopDomain", "LanStar", "Redu", "eMen", "ClassMaster", "NetOp",
          "VeyonService", "Veyon", "italc",
          "LingboServer", "LingboClient", "Lingbo" };

        private static readonly string[] KwJiYu = new string[]
        { "studentmain", "极域", "jfglzs", "mythware", "电子教室", "学生端", "jiyu",

          "gatesrv", "studentex", "masterservice", "studentassist",
          "jyguard", "jynet", "jyscreen", "jycamera", "jyfile", "jyheartbeat",
          "jybroadcast", "jyreceiver", "jymaster", "jyslave", "jynode",
          "guardian", "guardsrv", "protector", "screencast", "screencapture",
          "screentmonitor", "desktopshare", "remotecmd", "remotelab",
          "tdnetfilter", "packetfilter" };
        private static readonly string[] KwLenovo = new string[]
        { "deployagent", "tvnserver", "xyn", "wfbsm", "lenovo", "云教室", "云桌面" };
        private static readonly string[] KwIdv = new string[] { "ebclnt", "ebmaintain" };
        private static readonly string[] KwSeewo = new string[]
        { "seewo", "希沃", "easinote", "easiagent", "easicare", "teachingsystem", "高效课堂" };
        private static readonly string[] KwOther = new string[]
        { "topdomain", "lanstar", "redu", "emen", "classmaster", "netop", "veyon", "italc",
          "nwaisvr", "webadmin", "wangwei", "redspider", "hzx",
          "lingbo", "电子监考", "机房管理", "监控" };

        public SystemPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        public void Shutdown() { }

        private void Build()
        {
            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "系统修复";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Text;
            lblTitle.AutoSize = true;
            topBar.Controls.Add(lblTitle);

            lblStatus = new Label();
            lblStatus.Text = IsAdmin() ? "管理员权限" : "未以管理员身份运行（部分功能受限）";
            lblStatus.Font = UI.SubFont;
            lblStatus.ForeColor = IsAdmin() ? UI.Green : UI.Red;
            lblStatus.AutoSize = true;
            topBar.Controls.Add(lblStatus);

            lblNote = new Label();
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.Text = "用于解除极域客户端对系统的限制：\r\n· 暂停极域：结束进程并禁用自启服务，防止自动重连\r\n· 解除设备管理器 / 设置 / U盘限制，关闭自动关机检测\r\n· 已适配教室环境：联想智能云教室 / 联想云教室 / IDV 云桌面 / 网吧·电子教室软件\r\n· 建议以管理员身份运行，效果最佳";
            lblNote.BackColor = UI.HeaderBg;
            Controls.Add(lblNote);

            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;
            body.BackColor = UI.HeaderBg;
            body.Padding = new Padding(UI.P(2), UI.P(2), UI.P(2), UI.P(2));
            Controls.Add(body);

            AddAction("暂停极域", "结束极域进程并禁用自启服务，防止自动重连", false, PauseJiYu);
            AddAction("恢复极域", "重新启用被暂停的极域服务", false, ResumeJiYu);
            AddAction("解除设备管理器冻结", "结束劫持进程，恢复设备管理器可用", false, UnblockDeviceManager);
            AddAction("解除设置限制", "恢复 Windows 设置可正常打开", false, UnblockSettings);
            AddAction("解除U盘限制", "恢复 USB 存储设备可正常识别", false, UnblockUsb);
            AddAction("关闭自动关机检测", "结束监控进程并禁用相关服务", false, DisableAutoShutdown);
            AddAction("检测教室环境", "只读扫描：找出本机已装的极域 / 联想智能云教室 / 联想云教室 / IDV 等管控软件", false, DetectClassroomEnv);
            AddAction("诊断端口占用", "只读：列出管控通信端口当前被谁占用（PID + 进程名）", false, DiagnosePorts);
            AddAction("检测机房策略限制", "只读：检测任务管理器 / 注册表 / 控制面板 / 设备管理器 / 组策略 被锁定的项目", false, DetectPolicyRestriction);
            AddAction("★ 一键解除机房策略", "批量删除被锁定的注册表项（任务管理器 / 注册表 / 控制面板 / 设备管理器 / 组策略），部分需重启生效", true, UnblockMachinePolicies);
            AddAction("本机回环端口探测", "只读：探测 127.0.0.1 上的电子教室常用服务端口是否开放", false, ProbeLoopbackPorts);
            AddAction("一键解除全部限制", "直接执行：多轮杀进程+禁服务+封端口+清自启+解除系统限制（无需确认对话框）", true, UnblockAll);
            if (!IsAdmin())
                AddAction("以管理员身份重启", "重新以管理员权限启动本程序", false, RelaunchAsAdmin);

            lblLogTitle = new Label();
            lblLogTitle.Text = "运行日志";
            lblLogTitle.Font = UI.CatFontBold;
            lblLogTitle.ForeColor = UI.Text;
            lblLogTitle.AutoSize = true;
            Controls.Add(lblLogTitle);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = UI.LogBg;
            txtLog.ForeColor = UI.InputText;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = UI.MonoFont;
            Controls.Add(txtLog);

            footBar = new Panel();
            footBar.BackColor = UI.HeaderBg;
            Controls.Add(footBar);
            Label lblDecl = new Label();
            lblDecl.Text = "系统修复用于解除极域 / 联想智能云教室 / 联想云教室等管控软件对系统的限制 · 需管理员权限 · 仅供学习测试，请勿用于违法用途";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.AutoSize = true;
            footBar.Controls.Add(lblDecl);

            LayoutPanels();
        }

        private static Form FindParentForm(Control ctrl)
        {
            Control c = ctrl;
            while (c != null)
            {
                Form form = c as Form;
                if (form != null) return form;
                c = c.Parent;
            }
            return null;
        }

        private void AddAction(string text, string desc, bool danger, Action act)
        {
            Panel row = new Panel();
            row.BackColor = UI.HeaderBg;
            row.Height = UI.P(50);

            FlatButton b = new FlatButton();
            b.Text = text;
            b.Danger = danger;
            b.AutoSize = false;
            b.Size = new Size(UI.P(170), UI.P(30));
            b.Location = new Point(UI.P(2), UI.P(10));
            b.Clicked += delegate { RunAction(text, act); };
            row.Controls.Add(b);

            Label d = new Label();
            d.Text = desc;
            d.Font = UI.SubFont;
            d.ForeColor = UI.Muted;
            d.AutoSize = true;
            d.Location = new Point(UI.P(2) + b.Width + UI.P(16), UI.P(16));
            row.Controls.Add(d);

            rows.Add(row);
            body.Controls.Add(row);
        }

        private void RunAction(string name, Action act)
        {
            if (running) { AppendLog("正在执行上一步操作，请稍候…"); return; }
            running = true;
            SetBusy(true);
            Thread t = new Thread(delegate()
            {
                try { act(); }
                catch (Exception ex) { AppendLogSafe("操作失败：" + ex.Message); }
                BeginInvokeSafe(delegate() { running = false; SetBusy(false); });
            });
            t.IsBackground = true;
            t.Start();
        }

        private void SetBusy(bool busy)
        {
            if (busy)
            {
                lblStatus.Text = "执行中…";
                lblStatus.ForeColor = UI.Accent;
            }
            else
            {
                lblStatus.Text = IsAdmin() ? "管理员权限" : "未以管理员身份运行（部分功能受限）";
                lblStatus.ForeColor = IsAdmin() ? UI.Green : UI.Red;
            }
        }

        private void PauseJiYu()
        {

            using (var dlg = new PauseConfirmForm())
            {
                Form owner = FindParentForm(this);
                dlg.ShowDialog(owner);
                if (dlg.DialogResult != DialogResult.OK)
                {
                    AppendLog("用户取消操作。");
                    return;
                }
                bool jiyu   = dlg.Categories["jiyu"];
                bool lenovo = dlg.Categories["lenovo"];
                bool idv    = dlg.Categories["idv"];
                bool seewo  = dlg.Categories["seewo"];
                bool other  = dlg.Categories["other"];
                bool tasks  = dlg.DisableTasks;
                bool fw     = dlg.BlockFirewall;
                bool run    = dlg.CleanRunKeys;

                AppendLog("===== 暂停管控软件 =====");
                AppendLog("用户选择：极域=" + jiyu + " 联想云教室=" + lenovo +
                          " IDV=" + idv + " 希沃=" + seewo + " 其他=" + other +
                          " 计划任务=" + tasks + " 防火墙=" + fw + " 自启项=" + run);

                List<string> allProcs = new List<string>();
                List<string> allSvcNames = new List<string>();
                List<string> allKeywords = new List<string>();
                if (jiyu)    { allProcs.AddRange(ProcsJiYu);    allSvcNames.AddRange(SvcJiYu);      allKeywords.AddRange(KwJiYu); }
                if (lenovo)  { allProcs.AddRange(ProcsLenovo);  allSvcNames.AddRange(SvcLenovo);     allKeywords.AddRange(KwLenovo); }
                if (idv)     { allProcs.AddRange(ProcsIdv);     allSvcNames.AddRange(SvcIdv);        allKeywords.AddRange(KwIdv); }
                if (seewo)   { allProcs.AddRange(ProcsSeewo);   allSvcNames.AddRange(SvcSeewo);      allKeywords.AddRange(KwSeewo); }
                if (other)   { allProcs.AddRange(ProcsOther);   allSvcNames.AddRange(SvcOther);       allKeywords.AddRange(KwOther); }

                if (allProcs.Count > 0 || JiYuPorts.Length > 0)
                    KillProcesses(allProcs.ToArray());
                if (allSvcNames.Count > 0 || allKeywords.Count > 0)
                    DisableMatchingServices(allSvcNames.ToArray(), allKeywords.ToArray());
                if (tasks)  DisableScheduledTasks();
                if (fw)     BlockFirewall();
                if (run)    CleanRunKeys();

                AppendLog("暂停完成。已结束选定进程、禁用选定服务/计划任务、封锁通信端口，防止自动重连。");
            }
        }

        private void ResumeJiYu()
        {
            AppendLog("===== 恢复极域 =====");
            UnblockFirewall();
            foreach (string s in JiYuSvcNames)
            {
                RunSc("config", s + " start= auto");
                RunSc("start", s);
            }
            AppendLog("恢复完成。");
        }

        private void UnblockDeviceManager()
        {
            AppendLog("===== 解除设备管理器冻结 =====");
            KillProcesses();
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "DisableDeviceManager");
            DeleteRegValue(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Policies\System", "DisableDeviceManager");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDevMgrUpdate");
            DeleteRegValue(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoDevMgrUpdate");

            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\devmgmt.msc", "Debugger");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\mmc.exe", "Debugger");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\devmgmt.msc", "GlobalFlag");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\mmc.exe", "GlobalFlag");
            AppendLog("设备管理器限制已解除。");
        }

        private void UnblockSettings()
        {
            AppendLog("===== 解除设置限制 =====");
            string[] explorerVals = { "NoControlPanel", "NoSettings", "NoWindowsUpdate", "NoControlPanelAccess",
                                      "NoDispCPL", "NoDisplayCPL", "NoRun", "NoFind", "NoFolderOptions",
                                      "NoTaskbar", "NoTrayContextMenu", "NoViewContextMenu", "NoDesktop",
                                      "NoSetTaskbar", "NoStartMenuMorePrograms", "NoChangeStartMenu" };
            foreach (string v in explorerVals)
            {
                DeleteRegValue(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", v);
                DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", v);
            }
            string[] systemVals = { "DisableRegistryTools", "DisableTaskMgr", "NoDispBackgroundPage",
                                    "NoDispScrSavPage", "NoDispSettingsPage", "NoDispAppearancePage",
                                    "NoVisualStyleChoice", "NoColorChoice", "NoSizeChoice" };
            foreach (string v in systemVals)
            {
                DeleteRegValue(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Policies\System", v);
                DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", v);
            }
            AppendLog("设置限制已解除。");
        }

        private void UnblockUsb()
        {
            AppendLog("===== 解除U盘限制 =====");
            SetRegDword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\USBSTOR", "Start", 3);
            SetRegDword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\USBHUB", "Start", 3);
            SetRegDword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\USBHUB3", "Start", 3);
            SetRegDword(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Services\UsbStor", "Start", 3);
            string[] vals = { "DenyDeviceIDs", "DenyDeviceIDsRetroactive", "DenyUnspecified", "DenyUnspecifiedRetroactive" };
            foreach (string v in vals)
            {
                DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions", v);
                DeleteRegValue(RegistryHive.CurrentUser, @"Software\Policies\Microsoft\Windows\DeviceInstall\Restrictions", v);
            }

            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_All");
            DeleteRegValue(RegistryHive.CurrentUser, @"Software\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_All");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_Read");
            DeleteRegValue(RegistryHive.CurrentUser, @"Software\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_Read");
            DeleteRegValue(RegistryHive.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_Write");
            DeleteRegValue(RegistryHive.CurrentUser, @"Software\Policies\Microsoft\Windows\RemovableStorageDevices", "Deny_Write");
            AppendLog("U盘限制已解除（可能需重启或重新插拔U盘生效）。");
        }

        private void DisableAutoShutdown()
        {
            AppendLog("===== 关闭自动关机检测 =====");
            KillProcesses();
            DisableMatchingServices();
            DisableScheduledTasks();
            BlockFirewall();
            AppendLog("自动关机检测已关闭。");
        }
    }
}
