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
        private void InitUi()
        {
            int hdrH = UI.P(58);
            int barH = UI.P(52);
            int ftrH = UI.P(42);

            dragPanel = new BgPanel();
            dragPanel.Bounds = new Rectangle(0, 0, Width - UI.P(138), hdrH);
            dragPanel.BackColor = UI.HeaderBg;
            dragPanel.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    Native.ReleaseCapture();
                    Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                }
            };
            Controls.Add(dragPanel);

            dragPanel.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ToggleMaximize();
            };

            btnMin = new TitleBarButton(TitleBarButton.Kind.Min);
            btnMin.Location = new Point(Width - UI.P(138), 0);
            btnMin.Clicked += delegate { WindowState = FormWindowState.Minimized; };
            Controls.Add(btnMin);

            btnMax = new TitleBarButton(TitleBarButton.Kind.Max);
            btnMax.Location = new Point(Width - UI.P(92), 0);
            btnMax.Clicked += delegate { ToggleMaximize(); };
            Controls.Add(btnMax);

            btnClose = new TitleBarButton(TitleBarButton.Kind.Close);
            btnClose.Location = new Point(Width - UI.P(46), 0);
            btnClose.Clicked += delegate { Close(); };
            Controls.Add(btnClose);

            RoundPanel brandBadge = new RoundPanel();
            brandBadge.Bounds = new Rectangle(UI.P(22), UI.P(14), UI.P(32), UI.P(32));
            brandBadge.Radius = UI.P(8);
            brandBadge.FillColor = UI.Panel;
            brandBadge.DrawBorder = true;
            brandBadge.BorderColor = UI.LineSoft;
            brandBadge.Paint += delegate(object s, PaintEventArgs pe)
            {
                Graphics pg = pe.Graphics;
                pg.SmoothingMode = SmoothingMode.AntiAlias;
                if (appIcon != null)
                {

                    Rectangle rc = new Rectangle(UI.P(3), UI.P(3), brandBadge.Width - UI.P(6), brandBadge.Height - UI.P(6));
                    using (GraphicsPath gp = UI.Rounded(rc, UI.P(6)))
                    {
                        pg.SetClip(gp);
                        pg.DrawIcon(appIcon, rc);
                        pg.ResetClip();
                    }
                }
                else
                {
                    TextRenderer.DrawText(pg, "极", UI.F("Microsoft YaHei UI", 13f, FontStyle.Bold),
                        new Rectangle(0, 0, brandBadge.Width, brandBadge.Height),
                        Color.FromArgb(24, 20, 12), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            dragPanel.Controls.Add(brandBadge);

            Label lblTitle = new Label();
            lblTitle.Text = "极域工具箱";
            lblTitle.Font = UI.TitleFont;
            lblTitle.ForeColor = UI.Text;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Location = new Point(UI.P(66), UI.P(10));
            lblTitle.AutoSize = true;
            dragPanel.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "工具启动器 · JiYu Toolbox";
            lblSub.Font = UI.SubFont;
            lblSub.ForeColor = UI.Muted;
            lblSub.BackColor = Color.Transparent;
            lblSub.Location = new Point(UI.P(66), UI.P(34));
            lblSub.AutoSize = true;
            dragPanel.Controls.Add(lblSub);

            using (Graphics g = CreateGraphics())
            {
                int lw = TextRenderer.MeasureText(lblTitle.Text, UI.TitleFont).Width;
                lblSub.Location = new Point(UI.P(66) + lw + UI.P(14), UI.P(20));
            }

            bar = new BgPanel();
            bar.Bounds = new Rectangle(0, hdrH, Width, barH);
            bar.BackColor = UI.HeaderBg;
            Controls.Add(bar);

            RoundPanel searchShell = new RoundPanel();
            searchShell.Bounds = new Rectangle(UI.P(24), UI.P(10), UI.P(304), UI.P(32));
            searchShell.FillColor = UI.Panel;
            searchShell.Radius = UI.P(8);
            searchShell.DrawBorder = true;
            searchShell.BorderColor = UI.LineSoft;
            searchShell.Paint += delegate(object s, PaintEventArgs pe)
            {
                Graphics pg = pe.Graphics;
                pg.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen pp = new Pen(UI.Faint, 1.6f))
                {
                    pg.DrawEllipse(pp, UI.P(10), UI.P(10), UI.P(12), UI.P(12));
                    pg.DrawLine(pp, UI.P(20), UI.P(20), UI.P(26), UI.P(26));
                }
            };
            bar.Controls.Add(searchShell);

            txtSearch = new TextBox();
            txtSearch.Font = UI.HintFont;
            txtSearch.BackColor = UI.Panel;
            txtSearch.ForeColor = UI.Muted;
            txtSearch.BorderStyle = BorderStyle.None;
            txtSearch.Location = new Point(UI.P(34), UI.P(15));
            txtSearch.Size = new Size(UI.P(284), UI.P(22));
            txtSearch.Text = "搜索工具…";
            txtSearch.GotFocus += delegate
            {
                if (txtSearch.Text == "搜索工具…") { txtSearch.Text = ""; txtSearch.ForeColor = UI.Text; }
            };
            txtSearch.LostFocus += delegate
            {
                if (txtSearch.Text.Length == 0) { txtSearch.ForeColor = UI.Muted; txtSearch.Text = "搜索工具…"; }
            };
            txtSearch.TextChanged += delegate
            {
                searchText = (txtSearch.Text == "搜索工具…") ? "" : txtSearch.Text.Trim();

                if (searchText.Length > 0 && viewMode != "tools") SetView("tools");
                else RebuildGrid();
            };
            bar.Controls.Add(txtSearch);

            txtSearch.BringToFront();

            lblCount = new Label();
            lblCount.Font = UI.HintFont;
            lblCount.ForeColor = UI.Muted;
            lblCount.AutoSize = true;
            lblCount.Location = new Point(UI.P(340), UI.P(18));
            bar.Controls.Add(lblCount);

            bInfo = MakeDocButton("使用说明", "用前必读.txt", bar, -4);
            bIntro = MakeDocButton("工具介绍", "软件介绍.txt", bar, -3);
            bThanks = MakeDocButton("鸣谢", "感谢.txt", bar, -2);
            bExtract = new FlatButton();
            bExtract.Text = "解压全部";
            bExtract.Primary = true;
            bExtract.AutoSize = false;
            bExtract.Size = new Size(UI.P(82), UI.P(28));
            bExtract.Location = new Point(Width - UI.P(24) - UI.P(82) - UI.P(10) - UI.P(72) * 3 - UI.P(10) * 2, UI.P(12));
            bExtract.Clicked += delegate { ExtractAll(); };
            bar.Controls.Add(bInfo);
            bar.Controls.Add(bIntro);
            bar.Controls.Add(bThanks);
            bar.Controls.Add(bExtract);

            sidebar = new BgPanel();
            sidebar.Bounds = new Rectangle(0, hdrH + barH, UI.P(180), Height - hdrH - barH - ftrH);

            sidebar.BackColor = UI.SideBg;
            sidebar.AutoScroll = true;
            Controls.Add(sidebar);

            btnTeacher = new CategoryButton();
            btnTeacher.Text = "教师端模拟器";
            btnTeacher.TagText = "NEW";
            btnTeacher.Key = "__teacher__";
            btnTeacher.Location = new Point(0, UI.P(10));
            btnTeacher.Width = UI.P(180);
            btnTeacher.Clicked += delegate { SetView(viewMode == "teacher" ? "tools" : "teacher"); };
            sidebar.Controls.Add(btnTeacher);

            btnScan = new CategoryButton();
            btnScan.Text = "端口扫描";
            btnScan.Key = "__scan__";
            btnScan.Location = new Point(0, UI.P(58));
            btnScan.Width = UI.P(180);
            btnScan.Clicked += delegate { SetView(viewMode == "scan" ? "tools" : "scan"); };
            sidebar.Controls.Add(btnScan);

            btnSys = new CategoryButton();
            btnSys.Text = "系统修复";
            btnSys.TagText = "NEW";
            btnSys.Key = "__sys__";
            btnSys.Location = new Point(0, UI.P(106));
            btnSys.Width = UI.P(180);
            btnSys.Clicked += delegate { SetView(viewMode == "sys" ? "tools" : "sys"); };
            sidebar.Controls.Add(btnSys);

            btnDzjs = new CategoryButton();
            btnDzjs.Text = "内核对抗";
            btnDzjs.Key = "__dzjs__";
            btnDzjs.Location = new Point(0, UI.P(154));
            btnDzjs.Width = UI.P(180);
            btnDzjs.Clicked += delegate { SetView(viewMode == "dzjs" ? "tools" : "dzjs"); };
            sidebar.Controls.Add(btnDzjs);

            btnProtection = new CategoryButton();
            btnProtection.Text = "防护中心";
            btnProtection.TagText = "NEW";
            btnProtection.Key = "__protection__";
            btnProtection.Location = new Point(0, UI.P(202));
            btnProtection.Width = UI.P(180);
            btnProtection.Clicked += delegate { SetView(viewMode == "protection" ? "tools" : "protection"); };
            sidebar.Controls.Add(btnProtection);

            btnTelemetry = new CategoryButton();
            btnTelemetry.Text = "实验室回传";
            btnTelemetry.TagText = "NEW";
            btnTelemetry.Key = "__telemetry__";
            btnTelemetry.Location = new Point(0, UI.P(250));
            btnTelemetry.Width = UI.P(180);
            btnTelemetry.Clicked += delegate { SetView(viewMode == "telemetry" ? "tools" : "telemetry"); };
            sidebar.Controls.Add(btnTelemetry);

            btnInject = new CategoryButton();
            btnInject.Text = "注入中心";
            btnInject.TagText = "注入";
            btnInject.Key = "__inject__";
            btnInject.Location = new Point(0, UI.P(298));
            btnInject.Width = UI.P(180);
            btnInject.Clicked += delegate { SetView(viewMode == "inject" ? "tools" : "inject"); };
            sidebar.Controls.Add(btnInject);

            btnEnhance = new CategoryButton();
            btnEnhance.Text = "增强中心";
            btnEnhance.TagText = "NEW";
            btnEnhance.Key = "__enhance__";
            btnEnhance.Location = new Point(0, UI.P(346));
            btnEnhance.Width = UI.P(180);
            btnEnhance.Clicked += delegate { SetView(viewMode == "enhance" ? "tools" : "enhance"); };
            sidebar.Controls.Add(btnEnhance);

            Label lblCatIcon = new Label();
            lblCatIcon.Text = "■";
            lblCatIcon.Font = UI.F("Microsoft YaHei UI", 7f, FontStyle.Regular);
            lblCatIcon.ForeColor = UI.Accent;
            lblCatIcon.Location = new Point(UI.P(20), UI.P(394));
            lblCatIcon.AutoSize = true;
            sidebar.Controls.Add(lblCatIcon);

            Label lblCats = new Label();
            lblCats.Text = "分类";
            lblCats.Font = UI.CatFontBold;
            lblCats.ForeColor = UI.Muted;
            lblCats.Location = new Point(UI.P(32), UI.P(390));
            lblCats.AutoSize = true;
            sidebar.Controls.Add(lblCats);

            Label catLine = new Label();
            catLine.BackColor = UI.LineSoft;
            catLine.Bounds = new Rectangle(UI.P(20), UI.P(420), UI.P(140), 1);
            sidebar.Controls.Add(catLine);

            BuildCategoryButtons();

            contentPanel = new BgPanel();
            contentPanel.Bounds = new Rectangle(UI.P(180), hdrH + barH, Width - UI.P(180), Height - hdrH - barH - ftrH);
            contentPanel.BackColor = Color.Transparent;
            Controls.Add(contentPanel);

            teacherPanel = new BgPanel();
            teacherPanel.Bounds = contentPanel.Bounds;
            teacherPanel.BackColor = Color.Transparent;
            teacherPanel.Visible = false;
            Controls.Add(teacherPanel);
            teacherPage = new TeacherPage();
            teacherPage.Dock = DockStyle.Fill;
            teacherPanel.Controls.Add(teacherPage);

            scanPanel = new BgPanel();
            scanPanel.Bounds = contentPanel.Bounds;
            scanPanel.BackColor = Color.Transparent;
            scanPanel.Visible = false;
            Controls.Add(scanPanel);
            scanPage = new ScanPage();
            scanPage.Dock = DockStyle.Fill;
            scanPanel.Controls.Add(scanPage);

            sysPanel = new BgPanel();
            sysPanel.Bounds = contentPanel.Bounds;
            sysPanel.BackColor = Color.Transparent;
            sysPanel.Visible = false;
            Controls.Add(sysPanel);
            sysPage = new SystemPage();
            sysPage.Dock = DockStyle.Fill;
            sysPanel.Controls.Add(sysPage);

            dzjsPanel = new BgPanel();
            dzjsPanel.Bounds = contentPanel.Bounds;
            dzjsPanel.BackColor = Color.Transparent;
            dzjsPanel.Visible = false;
            Controls.Add(dzjsPanel);
            dzjsPage = new DzjsTrainerPage();
            dzjsPage.Dock = DockStyle.Fill;
            dzjsPanel.Controls.Add(dzjsPage);

            protectionPanel = new BgPanel();
            protectionPanel.Bounds = contentPanel.Bounds;
            protectionPanel.BackColor = Color.Transparent;
            protectionPanel.Visible = false;
            Controls.Add(protectionPanel);
            protectionPage = new ProtectionPage();
            protectionPage.Dock = DockStyle.Fill;
            protectionPanel.Controls.Add(protectionPage);

            telemetryPanel = new BgPanel();
            telemetryPanel.Bounds = contentPanel.Bounds;
            telemetryPanel.BackColor = Color.Transparent;
            telemetryPanel.Visible = false;
            Controls.Add(telemetryPanel);
            telemetryPage = new TelemetryPage();
            telemetryPage.Dock = DockStyle.Fill;
            telemetryPanel.Controls.Add(telemetryPage);

            injectPanel = new BgPanel();
            injectPanel.Bounds = contentPanel.Bounds;
            injectPanel.BackColor = Color.Transparent;
            injectPanel.Visible = false;
            Controls.Add(injectPanel);
            injectPage = new InjectPage();
            injectPage.Dock = DockStyle.Fill;
            injectPanel.Controls.Add(injectPage);

            enhancePanel = new BgPanel();
            enhancePanel.Bounds = contentPanel.Bounds;
            enhancePanel.BackColor = Color.Transparent;
            enhancePanel.Visible = false;
            Controls.Add(enhancePanel);
            enhancePage = new EnhancePage();
            enhancePage.Dock = DockStyle.Fill;
            enhancePanel.Controls.Add(enhancePage);

            flow = new FlowLayoutPanel();
            flow.Bounds = contentPanel.Bounds;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = true;
            flow.AutoScroll = true;

            flow.BackColor = UI.Panel;
            flow.Padding = new Padding(UI.P(18), UI.P(18), UI.P(8), UI.P(8));
            Controls.Add(flow);

            footer = new BgPanel();
            footer.Bounds = new Rectangle(0, Height - ftrH, Width, ftrH);
            footer.BackColor = UI.HeaderBg;
            Controls.Add(footer);

            Label lblDecl = new Label();
            lblDecl.Text = "工具版权归原作者所有 · 仅供学习与测试 · 使用时请注意安全";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.Location = new Point(UI.P(24), UI.P(14));
            lblDecl.AutoSize = true;
            footer.Controls.Add(lblDecl);

            bWeb = new FlatButton();
            bWeb.Text = "官方Q群";
            bWeb.AutoSize = false;
            bWeb.Size = new Size(UI.P(86), UI.P(26));
            bWeb.Location = new Point(Width - UI.P(24) - UI.P(86) * 2 - UI.P(10), UI.P(8));
            bWeb.Clicked += delegate { OpenUrl("https://qm.qq.com/q/e8mRuHk0I8"); };
            footer.Controls.Add(bWeb);

            bContact = new FlatButton();
            bContact.Text = "联系作者";
            bContact.AutoSize = false;
            bContact.Size = new Size(UI.P(86), UI.P(26));
            bContact.Location = new Point(Width - UI.P(24) - UI.P(86), UI.P(8));
            ContextMenuStrip contactMenu = BuildContactMenu();
            bContact.Clicked += delegate { contactMenu.Show(bContact, new Point(0, bContact.Height + UI.P(2))); };
            footer.Controls.Add(bContact);

            LayoutRoot();

            antiWatchdogTimer = new System.Windows.Forms.Timer();
            antiWatchdogTimer.Interval = 30000;
            antiWatchdogTimer.Tick += delegate
            {
                try
                {

                    bool surveillance = Camouflage.IsFullySurveilled();

                    Camouflage.MonitorHostsIntegrity();

                    if (teacherPage != null && teacherPage.Sim != null)
                    {
                        if (surveillance && teacherPage.Sim.GetBroadcastMode() != TeacherSimCore.BroadcastMode.Stealth)
                            teacherPage.Sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
                        else if (!surveillance && teacherPage.Sim.GetBroadcastMode() == TeacherSimCore.BroadcastMode.Stealth)
                            teacherPage.Sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Normal);
                    }
                }
                catch { }
            };
            antiWatchdogTimer.Start();

            if (AutoStealthMode && teacherPage != null && teacherPage.Sim != null)
                teacherPage.Sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
        }

        public static bool AutoStealthMode { get; set; }

        internal static TeacherPage CurrentTeacherPage { get { return teacherPage; } }

        private System.Windows.Forms.Timer antiWatchdogTimer;

        private FlatButton MakeDocButton(string text, string fileName, Control parent, int offsetRight)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.AutoSize = false;
            b.Size = new Size(UI.P(72), UI.P(28));
            b.Location = new Point(parent.Width - UI.P(24) - UI.P(72) * (5 + offsetRight) - UI.P(10) * (4 + offsetRight), UI.P(12));
            b.Clicked += delegate
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                if (!File.Exists(p) && Bundle.HasBundle())
                {
                    try
                    {
                        bool extracted = Bundle.ExtractEntry(BuiltinDirName + "/" + fileName, AppDomain.CurrentDomain.BaseDirectory, null);
                        if (extracted) p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                    }
                    catch { }
                }
                if (File.Exists(p)) { try { Process.Start(p); } catch { } }
                else { MessageBox.Show("未找到 " + fileName, "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            };
            return b;
        }
    }
}
