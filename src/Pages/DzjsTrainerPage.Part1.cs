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
    internal partial class DzjsTrainerPage : Control
    {
        private Label lblTitle, lblStatus, lblNote, lblLogTitle, lblDecl;
        private TextBox txtLog;
        private Panel topBar, footBar;
        private FlowLayoutPanel body;
        private ListBox lstProcesses;
        private readonly int topH = UI.P(58), footH = UI.P(44), logH = UI.P(88);
        private volatile bool running;
        private const uint JDRV_DEVICE_TYPE = 0x8338u;
        private const uint JDRV_PROTOCOL_VERSION = 3u;
        private const uint JDRV_PROTOCOL_MAGIC = 0x5652444Au;
        private const uint JDRV_ARCHITECTURE_X64 = 64u;

        private const uint CTL_QUERY_VERSION   = (JDRV_DEVICE_TYPE << 16) | (1u << 14) | (0x800u << 2);
        private const uint CTL_KILL_PROCESS    = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x803u << 2);
        private const uint CTL_SUSPEND_PROCESS = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x804u << 2);
        private const uint CTL_RESUME_PROCESS  = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x805u << 2);
        private const uint CTL_SHUTDOWN        = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x806u << 2);
        private const uint CTL_REBOOT          = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x807u << 2);
        private const uint CTL_INITSELFPROTECT = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x802u << 2);
        private const uint CTL_UNINIT          = (JDRV_DEVICE_TYPE << 16) | (2u << 14) | (0x809u << 2);

        private const string DEVICE_PATH = @"\\.\\JKRK";
        private static readonly string DriverServiceName = "JiYuTrainerDriver";

        private static readonly string[] StudentProcs = new string[]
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
            "极域", "极域学生端", "极域电子教室", "极域教师端"
        };

        private IntPtr hKDrv = IntPtr.Zero;
        private bool driverReady = false;
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct JDRV_VERSION_RESPONSE
        { public uint size; public uint magic; public uint version; public uint architecture; public uint capabilities; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct JDRV_PROCESS_REQUEST
        { public uint size; public uint version; public uint processId; public uint reserved; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct JDRV_OPERATION_RESPONSE
        { public uint size; public int status; }

        public DzjsTrainerPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        private void AppendLog(string s)
        {
            if (IsDisposed) return;
            try { if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLog), s); return; } txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n"); } catch { }
        }
        private bool SendIoctl(uint ioctlCode, IntPtr inBuf, uint inSize, IntPtr outBuf, uint outSize, out uint bytesRet)
        {
            bytesRet = 0;
            return Native.DeviceIoControl(hKDrv, ioctlCode, inBuf, inSize, outBuf, outSize, out bytesRet, IntPtr.Zero);
        }

        private bool QueryVersion(out JDRV_VERSION_RESPONSE ver)
        {
            ver = new JDRV_VERSION_RESPONSE();
            int bufSize = Marshal.SizeOf(typeof(JDRV_VERSION_RESPONSE));
            var buf = new byte[bufSize];
            uint br = 0;
            GCHandle ghBuf = GCHandle.Alloc(buf, GCHandleType.Pinned);
            try {
                if (!Native.DeviceIoControl(hKDrv, CTL_QUERY_VERSION, IntPtr.Zero, 0, ghBuf.AddrOfPinnedObject(), (uint)bufSize, out br, IntPtr.Zero)) return false;
                if (br < (uint)bufSize) return false;
                ver = (JDRV_VERSION_RESPONSE)Marshal.PtrToStructure(ghBuf.AddrOfPinnedObject(), typeof(JDRV_VERSION_RESPONSE));
            } finally { ghBuf.Free(); }
            return ver.magic == JDRV_PROTOCOL_MAGIC && ver.version == JDRV_PROTOCOL_VERSION && ver.architecture == JDRV_ARCHITECTURE_X64;
        }

        private bool SendProcessIoctl(uint pid, uint ioctlCode, out int status)
        {
            status = -1;
            int reqSize = Marshal.SizeOf(typeof(JDRV_PROCESS_REQUEST));
            int respSize = Marshal.SizeOf(typeof(JDRV_OPERATION_RESPONSE));
            var req = new JDRV_PROCESS_REQUEST { size = (uint)reqSize, version = JDRV_PROTOCOL_VERSION, processId = pid, reserved = 0 };
            var resp = new JDRV_OPERATION_RESPONSE();
            var reqBuf = new byte[reqSize];
            var respBuf = new byte[respSize];
            GCHandle rgh = GCHandle.Alloc(reqBuf, GCHandleType.Pinned);
            GCHandle rsh = GCHandle.Alloc(respBuf, GCHandleType.Pinned);
            try
            {
                Marshal.StructureToPtr(req, rgh.AddrOfPinnedObject(), false);
                uint br = 0;
                bool ok = Native.DeviceIoControl(hKDrv, ioctlCode, rgh.AddrOfPinnedObject(), (uint)reqSize, rsh.AddrOfPinnedObject(), (uint)respSize, out br, IntPtr.Zero);
                if (ok && br >= (uint)respBuf.Length) resp = (JDRV_OPERATION_RESPONSE)Marshal.PtrToStructure(rsh.AddrOfPinnedObject(), typeof(JDRV_OPERATION_RESPONSE));
                status = resp.status;
                return ok && resp.status == 0;
            }
            finally { rgh.Free(); rsh.Free(); }
        }
        private void Build()
        {
            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Height = topH;
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "Dzjs-Trainer · 内核级对抗工具";
            lblTitle.Font = UI.F("Microsoft YaHei UI", 11f, FontStyle.Bold);
            lblTitle.ForeColor = UI.Accent;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(UI.P(16), UI.P(14));
            topBar.Controls.Add(lblTitle);

            lblStatus = new Label();
            lblStatus.Text = "未连接";
            lblStatus.Font = UI.SubFont;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(UI.P(16), UI.P(42));
            topBar.Controls.Add(lblStatus);

            lblNote = new Label();
            lblNote.Text = @"来源：Dzjs-Trainer（开源 C++ 项目）· 内核驱动 + API Hook 技术栈
核心能力：内核进程终止、系统关机/重启、进程挂起/恢复、驱动自保护
⚠ 需管理员权限 · 仅供学习研究，请勿用于违法用途";
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.BackColor = UI.SideBg;
            lblNote.AutoSize = false;
            lblNote.Padding = new System.Windows.Forms.Padding(UI.P(12));
            Controls.Add(lblNote);

            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;

            body.BackColor = UI.Panel;
            body.Padding = new Padding(UI.P(16), UI.P(8), UI.P(16), UI.P(8));
            Controls.Add(body);

            AddRow("⚡ 驱动连接", "打开 \\\\.\\JKRK 设备并通过 IOCTL 验证协议", new FlatButton[]
            {
                MakeBtn("连接驱动", Color.FromArgb(40, 167, 69), () => LoadDriver()),
                MakeBtn("断开驱动", UI.Red, () => CloseDriver()),
                MakeBtn("刷新状态", UI.Muted, () => RefreshStatus()),
            }, new Label[] { new Label { Text = "JiYuTrainerDriver.sys", Font = UI.HintFont, ForeColor = UI.Muted, AutoSize = true } });

            AddRow("🛡 驱动自保护", "向驱动注册本进程为保护目标", new FlatButton[]
            {
                MakeBtn("启用保护", Color.FromArgb(0, 123, 255), () => EnableSelfProtect()),
                MakeBtn("取消保护", UI.Amber, () => DisableSelfProtect()),
            }, new Label[] { });

            AddRow("💀 内核进程干预", "通过 CTL_KILL/SUSPEND/RESUME_PROCESS 直接操作目标进程", new FlatButton[]
            {
                MakeBtn("终止选中进程", UI.Red, () => KillSelected()),
                MakeBtn("挂起选中进程", UI.Amber, () => SuspendSelected()),
                MakeBtn("恢复选中进程", Color.FromArgb(40, 167, 69), () => ResumeSelected()),
                MakeBtn("刷新进程列表", UI.Muted, () => RefreshProcesses()),
            }, new Label[] { new Label { Text = "需先选择进程", Font = UI.HintFont, ForeColor = UI.Muted, AutoSize = true } });

            AddRow("⏻ 系统控制", "通过驱动下发 Kernel 级关机/重启指令", new FlatButton[]
            {
                MakeBtn("系统关机", UI.Red, () => SystemShutdown()),
                MakeBtn("系统重启", UI.Amber, () => SystemReboot()),
            }, new Label[] { new Label { Text = "危险操作，需谨慎", Font = UI.HintFont, ForeColor = UI.Red, AutoSize = true } });

            var procLabel = new Label();
            procLabel.Text = "学生端进程列表";
            procLabel.Font = UI.CatFontBold;
            procLabel.ForeColor = UI.Text;
            procLabel.AutoSize = false;
            procLabel.Size = new Size(UI.P(860), UI.P(26));
            procLabel.Margin = new Padding(0, UI.P(10), 0, UI.P(2));
            procLabel.Padding = new Padding(0, UI.P(2), 0, UI.P(2));
            procLabel.TextAlign = ContentAlignment.MiddleLeft;
            body.Controls.Add(procLabel);

            lstProcesses = new ListBox();
            lstProcesses.FormattingEnabled = true;
            lstProcesses.BackColor = UI.LogBg;
            lstProcesses.ForeColor = UI.InputText;
            lstProcesses.BorderStyle = BorderStyle.None;
            lstProcesses.Font = UI.MonoFont;

            lstProcesses.IntegralHeight = false;
            lstProcesses.Size = new Size(UI.P(828), UI.P(84));
            lstProcesses.SelectionMode = SelectionMode.One;
            body.Controls.Add(lstProcesses);

            lblLogTitle = new Label();
            lblLogTitle.Text = "运行日志";
            lblLogTitle.Font = UI.CatFontBold;
            lblLogTitle.ForeColor = UI.Text;
            lblLogTitle.AutoSize = false;
            lblLogTitle.Padding = new Padding(0, UI.P(4), 0, UI.P(2));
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

            lblDecl = new Label();
            lblDecl.Text = "Dzjs-Trainer 基于 C++ 内核驱动与 API Hook 技术 · 源码来自 https://github.com/dzjs-team/Dzjs-Trainer · 仅供学习研究";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.AutoSize = false;
            lblDecl.Height = UI.P(24);
            lblDecl.Location = new Point(UI.P(16), (footH - UI.P(24)) / 2);
            footBar.Controls.Add(lblDecl);

            LayoutPage();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPage();
        }

        private void LayoutPage()
        {
            int w = Width, h = Height;
            if (w < 100 || h < 100) return;
            int pad = UI.P(12);
            int logTitleH = UI.P(26);
            int minBody = UI.P(60);
            int minLog = UI.P(56);
            int minList = UI.P(56);

            Size m = TextRenderer.MeasureText(lblNote.Text, lblNote.Font,
                new Size(Math.Max(UI.P(60), w - pad * 2), 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            int noteH = m.Height + pad * 2 + UI.P(6);
            if (noteH < UI.P(66)) noteH = UI.P(66);

            int bodyY = topH + noteH;
            body.SuspendLayout();
            body.Bounds = new Rectangle(0, bodyY, w, Math.Max(UI.P(100), h - bodyY - UI.P(100)));
            body.ResumeLayout(false);
            body.PerformLayout();

            int contentH = MeasureBody();
            int logHv = logH;
            int bodyH = h - footH - logHv - logTitleH - topH - noteH;
            if (bodyH < contentH)
            {

                for (int i = 0; i < 3 && bodyH < contentH; i++)
                {
                    int need = contentH - bodyH;
                    int cut = Math.Min(need, Math.Max(0, lstProcesses.Height - minList));
                    if (cut <= 0) break;
                    lstProcesses.Height -= cut;
                    contentH = MeasureBody();
                    bodyH = h - footH - logHv - logTitleH - topH - noteH;
                }

                logHv = Math.Max(minLog, logHv - Math.Max(0, contentH - bodyH));
                bodyH = h - footH - logHv - logTitleH - topH - noteH;
                if (bodyH < contentH && bodyH < minBody) bodyH = minBody;
            }
            else if (bodyH > contentH)
            {

                if (lstProcesses.Height < UI.P(84))
                {
                    lstProcesses.Height = UI.P(84);
                    contentH = MeasureBody();
                    bodyH = h - footH - logHv - logTitleH - topH - noteH;
                    if (bodyH < contentH)
                    {
                        int need = contentH - bodyH;
                        int cut = Math.Min(need, Math.Max(0, lstProcesses.Height - minList));
                        if (cut > 0) lstProcesses.Height -= cut;
                        contentH = MeasureBody();
                        bodyH = h - footH - logHv - logTitleH - topH - noteH;
                    }
                }

                bodyH = contentH;
                logHv = h - footH - bodyH - logTitleH - topH - noteH;
                if (logHv > logH) logHv = logH;
                if (logHv < minLog) logHv = minLog;
            }
            int logY = h - footH - logHv;
            topBar.Bounds = new Rectangle(0, 0, w, topH);
            lblNote.Bounds = new Rectangle(0, topH, w, noteH);
            footBar.Bounds = new Rectangle(0, h - footH, w, footH);
            txtLog.Bounds = new Rectangle(0, logY, w, logHv);
            lblLogTitle.Bounds = new Rectangle(UI.P(16), logY - logTitleH, w - UI.P(32), logTitleH);
            body.SuspendLayout();
            body.Bounds = new Rectangle(0, topH + noteH, w, bodyH);

            body.AutoScrollPosition = new Point(0, 0);
            body.ResumeLayout(false);
            body.PerformLayout();
            if (lblDecl != null)
            {
                lblDecl.Width = w - UI.P(32);
                lblDecl.Location = new Point(UI.P(16), (footH - lblDecl.Height) / 2);
            }
        }

        private int MeasureBody()
        {
            body.PerformLayout();
            if (body.Controls.Count == 0) return UI.P(60);
            Control lastCtl = body.Controls[body.Controls.Count - 1];

            return lastCtl.Bottom + lastCtl.Margin.Bottom + body.Padding.Bottom + UI.P(8);
        }

        private FlatButton MakeBtn(string text, Color color, Action action)
        {
            var b = new FlatButton();
            b.Text = text;
            b.ForeColor = color;
            b.Size = new Size(UI.P(104), UI.P(30));
            b.Margin = new Padding(0, 0, UI.P(8), 0);
            b.Clicked += delegate { RunAction(text, action); };
            return b;
        }

        private void AddRow(string header, string desc, FlatButton[] btns, Label[] extras)
        {
            var row = new FlowLayoutPanel();
            row.BackColor = Color.Transparent;
            row.FlowDirection = FlowDirection.LeftToRight;
            row.WrapContents = true;
            row.AutoSize = true;
            row.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row.Padding = new Padding(0, UI.P(4), 0, UI.P(4));
            var hdr = new Label();
            hdr.Text = header;
            hdr.Font = UI.CatFontBold;
            hdr.ForeColor = UI.Accent;
            hdr.AutoSize = false;
            hdr.Size = new Size(UI.P(126), UI.P(20));
            hdr.Margin = new Padding(0, 0, UI.P(8), 0);
            hdr.TextAlign = ContentAlignment.MiddleLeft;
            row.Controls.Add(hdr);
            var ds = new Label();
            ds.Text = desc;
            ds.Font = UI.SubFont;
            ds.ForeColor = UI.Muted;
            ds.AutoSize = false;
            ds.Size = new Size(UI.P(196), UI.P(20));
            ds.TextAlign = ContentAlignment.MiddleLeft;
            row.Controls.Add(ds);
            foreach (var b in btns) row.Controls.Add(b);
            foreach (var e in extras) row.Controls.Add(e);
            body.Controls.Add(row);
        }

        private void RunAction(string name, Action act)
        {
            if (running) { AppendLog("正在执行：" + name + "，请稍候…"); return; }
            running = true;
            Thread t = new Thread(delegate()
            {
                try { act(); }
                catch (Exception ex) { AppendLog("错误 [" + name + "]：" + ex.Message); }
                BeginInvoke(new Action(delegate() { running = false; }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void LoadDriver()
        {
            AppendLog("=== 加载 JiYuTrainerDriver ===");
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string drvPath = null;
            foreach (var c in new string[] {
                Path.Combine(exeDir, "JiYuTrainerDriver.sys"),
                Path.Combine(exeDir, "drivers", "JiYuTrainerDriver.sys"),
                Path.Combine(exeDir, "Dzjs-Trainer-main", "JiYuTrainerDriver", "x64", "Debug", "JiYuTrainerDriver.sys"),
                Path.Combine(exeDir, "Dzjs-Trainer-main", "JiYuTrainerDriver", "x64", "Release", "JiYuTrainerDriver.sys"),
            }) { if (File.Exists(c)) { drvPath = c; break; } }
            if (drvPath == null) { AppendLog("未找到 JiYuTrainerDriver.sys，请先编译 Dzjs-Trainer 或将 .sys 放入工具目录"); return; }
            AppendLog("驱动路径：" + drvPath);

            var sc = Native.OpenSCManager(null, null, Native.SC_MANAGER_ALL_ACCESS);
            if (sc == IntPtr.Zero) { AppendLog("打开 SCM 失败：" + Marshal.GetLastWin32Error()); return; }
            try
            {
                var hSvc = Native.CreateService(sc, DriverServiceName, DriverServiceName,
                    Native.SERVICE_ALL_ACCESS, Native.SERVICE_KERNEL_DRIVER, Native.SERVICE_DEMAND_START,
                    Native.SERVICE_ERROR_IGNORE, drvPath, null, IntPtr.Zero, null, null, null);
                if (hSvc == IntPtr.Zero)
                {
                    uint err = (uint)Marshal.GetLastWin32Error();
                    if (err == 187) AppendLog("服务已存在，尝试启动…");
                    else { AppendLog("创建服务失败，错误码：" + err); return; }
                }
                else AppendLog("服务创建成功");

                if (!Native.StartService(hSvc, 0u, IntPtr.Zero))
                {
                    uint err = (uint)Marshal.GetLastWin32Error();
                    if (err == 1056) AppendLog("服务已在运行（复用已有驱动）");
                    else { AppendLog("启动服务失败，错误码：" + err); return; }
                }
                else AppendLog("驱动服务已启动");
            }
            finally { Native.CloseServiceHandle(sc); }

            Thread.Sleep(500);
            hKDrv = Native.CreateFile(DEVICE_PATH,
                Native.GENERIC_READ | Native.GENERIC_WRITE,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING,
                Native.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (hKDrv == IntPtr.Zero || hKDrv == (IntPtr)(-1))
            {
                uint err = (uint)Marshal.GetLastWin32Error();
                AppendLog("打开 " + DEVICE_PATH + " 失败，错误码：" + err);
                AppendLog("可能原因：驱动签名不符 / 服务未正确加载 / 需以管理员身份运行");
                return;
            }
            AppendLog("设备句柄已获取：" + hKDrv.ToInt64().ToString("X"));

            JDRV_VERSION_RESPONSE ver;
            if (!QueryVersion(out ver))
            {
                uint err = (uint)Marshal.GetLastWin32Error();
                AppendLog("驱动协议验证失败，错误码：" + err);
                Native.CloseHandle(hKDrv);
                hKDrv = IntPtr.Zero;
                return;
            }
            AppendLog("✅ 驱动连接成功！ver=" + ver.version + " cap=0x" + ver.capabilities.ToString("X"));
            driverReady = true;
        }

        private void CloseDriver()
        {
            AppendLog("=== 断开驱动连接 ===");
            if (hKDrv != IntPtr.Zero && hKDrv != (IntPtr)(-1))
            {
                if (Native.CloseHandle(hKDrv)) AppendLog("设备句柄已关闭");
                else AppendLog("关闭句柄失败：" + Marshal.GetLastWin32Error());
                hKDrv = IntPtr.Zero;
            }
            driverReady = false;
        }
    }
}
