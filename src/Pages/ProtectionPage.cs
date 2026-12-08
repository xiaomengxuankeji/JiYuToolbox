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
    internal class ProtectionPage : Control
    {
        private Label lblTitle, lblStatus, lblNote, lblLogTitle;
        private TextBox txtLog;
        private Panel topBar, footBar;
        private FlowLayoutPanel body;
        private System.Windows.Forms.Timer watchdogTimer;
        private bool watchdogRunning = false;
        private readonly int topH = UI.P(58), footH = UI.P(36), logH = UI.P(120);

        public ProtectionPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
            StartWatchdog();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        public void Shutdown() { try { if (watchdogTimer != null) watchdogTimer.Stop(); } catch { } }

        private void AppendLog(string msg)
        {
            if (IsDisposed) return;
            string ts = DateTime.Now.ToString("HH:mm:ss");
            try { BeginInvoke(new Action(delegate() { txtLog.AppendText("[" + ts + "] " + msg + "\r\n"); })); } catch { }
        }

        private Panel MakeCard()
        {
            Panel p = new Panel();
            p.BackColor = UI.SideBg;
            p.Height = UI.P(120);
            p.Margin = new Padding(0, 0, 0, UI.P(8));
            return p;
        }

        private void Build()
        {
            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "防护中心";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Text;
            lblTitle.AutoSize = true;
            topBar.Controls.Add(lblTitle);

            lblStatus = new Label();
            lblStatus.Font = UI.SubFont;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(UI.P(140), UI.P(22));
            topBar.Controls.Add(lblStatus);

            lblNote = new Label();
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.Text = "实时监测本机安全状态 · 看门狗守护开关";
            lblNote.AutoSize = true;
            lblNote.Location = new Point(UI.P(140), UI.P(42));
            topBar.Controls.Add(lblNote);

            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;
            body.BackColor = UI.Bg;
            body.Padding = new Padding(UI.P(18), UI.P(16), UI.P(18), UI.P(8));
            Controls.Add(body);

            AddStatusCard();
            AddWatchdogCard();
            AddInfoCard();

            lblLogTitle = new Label();
            lblLogTitle.Text = "运行日志";
            lblLogTitle.Font = UI.CatFontBold;
            lblLogTitle.ForeColor = UI.Text;
            lblLogTitle.AutoSize = true;
            lblLogTitle.Location = new Point(UI.P(18), Height - logH - footH - UI.P(8));
            Controls.Add(lblLogTitle);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = UI.LogBg;
            txtLog.ForeColor = UI.InputText;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = UI.MonoFont;
            txtLog.Location = new Point(UI.P(18), Height - logH - footH + UI.P(12));
            txtLog.Size = new Size(Width - UI.P(36), logH - UI.P(26));
            Controls.Add(txtLog);

            footBar = new Panel();
            footBar.BackColor = UI.HeaderBg;
            footBar.Bounds = new Rectangle(0, Height - footH, Width, footH);
            Controls.Add(footBar);
            Label lblDecl = new Label();
            lblDecl.Text = "防护中心用于监测本机安全状态 · 仅供学习测试，请勿用于违法用途";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.Location = new Point(UI.P(18), UI.P(11));
            lblDecl.AutoSize = true;
            footBar.Controls.Add(lblDecl);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPanels();
        }

        private void LayoutPanels()
        {
            int W = Width, H = Height;
            if (W < 300 || H < 200) return;

            topBar.Bounds = new Rectangle(0, 0, W, topH);
            footBar.Bounds = new Rectangle(0, H - footH, W, footH);
            foreach (Control c in footBar.Controls)
                if (c is Label) c.Location = new Point(UI.P(18), UI.P(11));

            lblTitle.Location = new Point(UI.P(18), UI.P(8));
            lblStatus.Location = new Point(UI.P(140), UI.P(22));
            lblNote.Location = new Point(UI.P(140), UI.P(42));

            int bodyTop = topH + UI.P(4);
            int bodyH = H - bodyTop - logH - UI.P(16) - footH - UI.P(10);
            body.SetBounds(UI.P(18), bodyTop, W - UI.P(36), bodyH);

            int cardW = Math.Max(UI.P(200), body.Width - body.Padding.Left - body.Padding.Right);
            foreach (Control c in body.Controls)
            {
                c.Width = cardW;
                foreach (Control inner in c.Controls)
                {
                    if (inner is RoundPanel) inner.Width = cardW - UI.P(28);
                }
            }

            lblLogTitle.Location = new Point(UI.P(18), H - footH - logH - UI.P(8));
            txtLog.SetBounds(UI.P(18), H - footH - logH + UI.P(12), W - UI.P(36), logH - UI.P(26));
        }

        private void AddStatusCard()
        {
            Panel card = MakeCard();
            Label lbl = new Label();
            lbl.Text = "实时监控状态";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            RoundPanel statusPanel = new RoundPanel();
            statusPanel.Bounds = new Rectangle(UI.P(14), UI.P(44), card.Width - UI.P(28), UI.P(36));
            statusPanel.FillColor = UI.Panel;
            statusPanel.Radius = UI.P(6);
            statusPanel.DrawBorder = true;
            statusPanel.BorderColor = UI.LineSoft;
            statusPanel.Tag = "status";
            statusPanel.Paint += (s, pe) =>
            {
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rp = (RoundPanel)s;
                using (var gp = UI.Rounded(rp.ClientRectangle, rp.Radius))
                {
                    using (var b = new SolidBrush(rp.FillColor)) g.FillPath(b, gp);
                    if (rp.DrawBorder) { using (var p = new Pen(rp.BorderColor)) g.DrawPath(p, gp); }
                }
                bool surveilled = Camouflage.IsFullySurveilled();
                g.FillEllipse(surveilled ? Brushes.Orange : Brushes.LimeGreen, UI.P(18), UI.P(10), UI.P(10), UI.P(10));
                TextRenderer.DrawText(g, surveilled ? "检测到监控进程" : "未检测到监控", UI.SubFont,
                    new Rectangle(UI.P(34), 0, rp.Width - UI.P(40), rp.Height),
                    surveilled ? UI.Amber : UI.Green, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            };
            card.Controls.Add(statusPanel);
            body.Controls.Add(card);
        }

        private void AddWatchdogCard()
        {
            Panel card = MakeCard();
            Label lbl = new Label();
            lbl.Text = "看门狗守护";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            Label desc = new Label();
            desc.Text = "自动检测监控进程并在发现时切换隐身广播模式";
            desc.Font = UI.SubFont;
            desc.ForeColor = UI.Muted;
            desc.Location = new Point(UI.P(14), UI.P(40));
            desc.AutoSize = true;
            card.Controls.Add(desc);

            FlatButton btnToggle = new FlatButton();
            btnToggle.Text = "启动守护";
            btnToggle.Primary = true;
            btnToggle.Size = new Size(UI.P(120), UI.P(32));
            btnToggle.Location = new Point(UI.P(14), UI.P(64));
            btnToggle.Tag = "wdBtn";
            btnToggle.Clicked += delegate { ToggleWatchdog(); };
            card.Controls.Add(btnToggle);

            Label lblWdg = new Label();
            lblWdg.Text = "守护：未运行";
            lblWdg.Font = UI.SubFont;
            lblWdg.ForeColor = UI.Muted;
            lblWdg.Location = new Point(UI.P(144), UI.P(70));
            lblWdg.AutoSize = true;
            lblWdg.Tag = "wdLabel";
            card.Controls.Add(lblWdg);
            body.Controls.Add(card);
        }

        private void AddInfoCard()
        {
            Panel card = MakeCard();
            Label lbl = new Label();
            lbl.Text = "系统信息";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            RoundPanel infoPanel = new RoundPanel();
            infoPanel.Bounds = new Rectangle(UI.P(14), UI.P(44), card.Width - UI.P(28), UI.P(80));
            infoPanel.FillColor = UI.Panel;
            infoPanel.Radius = UI.P(6);
            infoPanel.DrawBorder = true;
            infoPanel.BorderColor = UI.LineSoft;
            infoPanel.Paint += (s, pe) =>
            {
                Graphics g = pe.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rp = (RoundPanel)s;
                using (var gp = UI.Rounded(rp.ClientRectangle, rp.Radius))
                {
                    using (var b = new SolidBrush(rp.FillColor)) g.FillPath(b, gp);
                    if (rp.DrawBorder) { using (var p = new Pen(rp.BorderColor)) g.DrawPath(p, gp); }
                }
                bool admin = IsAdmin();
                TextRenderer.DrawText(g, (admin ? "管理员权限: 已获取" : "管理员权限: 未获取"),
                    UI.SubFont, new Rectangle(UI.P(16), UI.P(8), rp.Width - UI.P(32), UI.P(20)),
                    admin ? UI.Green : UI.Red, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "工作目录: " + AppDomain.CurrentDomain.BaseDirectory,
                    UI.SubFont, new Rectangle(UI.P(16), UI.P(34), rp.Width - UI.P(32), UI.P(20)),
                    UI.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            };
            card.Controls.Add(infoPanel);
            body.Controls.Add(card);
        }

        private void ToggleWatchdog()
        {
            watchdogRunning = !watchdogRunning;
            if (watchdogRunning)
            {
                watchdogTimer = new System.Windows.Forms.Timer();
                watchdogTimer.Interval = 15000;
                watchdogTimer.Tick += delegate
                {
                    try
                    {
                        bool surveillance = Camouflage.IsFullySurveilled();
                        AppendLog("守护检测: " + (surveillance ? "检测到监控进程" : "正常"));
                        if (surveillance && MainForm.CurrentTeacherPage != null && MainForm.CurrentTeacherPage.Sim != null)
                        {
                            if (MainForm.CurrentTeacherPage.Sim.GetBroadcastMode() != TeacherSimCore.BroadcastMode.Stealth)
                            {
                                MainForm.CurrentTeacherPage.Sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
                                AppendLog("已切换至隐身模式");
                            }
                        }
                    }
                    catch (Exception ex) { AppendLog("守护异常: " + ex.Message); }
                };
                watchdogTimer.Start();
                AppendLog("看门狗守护已启动");
            }
            else
            {
                if (watchdogTimer != null) watchdogTimer.Stop();
                if (watchdogTimer != null) watchdogTimer.Dispose();
                watchdogTimer = null;
                AppendLog("看门狗守护已停止");
            }
            foreach (Control c in body.Controls)
                foreach (Control inner in c.Controls)
                    if ((inner.Tag as string) == "wdLabel")
                        inner.Text = "守护：" + (watchdogRunning ? "运行中" : "未运行");
            foreach (Control c in body.Controls)
                foreach (Control inner in c.Controls)
                    if ((inner.Tag as string) == "wdBtn")
                        ((FlatButton)inner).Text = watchdogRunning ? "停止守护" : "启动守护";
        }

        private void StartWatchdog()
        {
            AppendLog("防护中心已启动");
            bool surveilled = Camouflage.IsFullySurveilled();
            bool admin = IsAdmin();
            lblStatus.Text = surveilled ? "检测到低风险" : "安全";
            lblStatus.ForeColor = surveilled ? UI.Amber : UI.Green;
            AppendLog("管理员权限: " + (admin ? "是" : "否"));
            AppendLog("监控检测: " + (surveilled ? "是" : "否"));
        }

        private static bool IsAdmin()
        {
            try
            {
                var wi = System.Security.Principal.WindowsIdentity.GetCurrent();
                var wp = new System.Security.Principal.WindowsPrincipal(wi);
                return wp.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }
}
