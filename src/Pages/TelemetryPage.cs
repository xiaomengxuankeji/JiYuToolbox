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
    internal class TelemetryPage : Control
    {
        private Label lblTitle, lblStatus, lblNote, lblLogTitle, lblConn;
        private TextBox txtLog;
        private CheckBox chkAgree;
        private FlatButton btnSend, btnClearChoice;
        private Panel topBar, footBar;
        private FlowLayoutPanel body;
        private List<Panel> cards = new List<Panel>();
        private readonly int topH = UI.P(58), footH = UI.P(36), logH = UI.P(130);

        public TelemetryPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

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
            lblNote.Location = new Point(UI.P(18), UI.P(32));

            int bodyTop = topH + UI.P(4);
            int bodyH = H - bodyTop - logH - UI.P(16) - footH - UI.P(10);
            body.SetBounds(UI.P(18), bodyTop, W - UI.P(36), bodyH);
            int cardW = Math.Max(UI.P(200), body.Width);
            foreach (Panel card in cards)
            {
                card.Width = cardW;
            }

            lblLogTitle.Location = new Point(UI.P(18), H - footH - logH - UI.P(8));
            txtLog.SetBounds(UI.P(18), H - footH - logH + UI.P(12), W - UI.P(36), logH - UI.P(26));
        }

        private void AppendLog(string msg)
        {
            if (IsDisposed) return;
            string ts = DateTime.Now.ToString("HH:mm:ss");
            try { BeginInvoke(new Action(delegate() { txtLog.AppendText("[" + ts + "] " + msg + "\r\n"); })); } catch { }
        }

        private Panel MakeCard(int h)
        {
            Panel p = new Panel();
            p.BackColor = UI.SideBg;
            p.Height = UI.P(h);
            p.Margin = new Padding(0, 0, 0, UI.P(8));
            cards.Add(p);
            return p;
        }

        private void Build()
        {
            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "实验室数据回传";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Text;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(UI.P(18), UI.P(8));
            topBar.Controls.Add(lblTitle);

            lblNote = new Label();
            lblNote.Text = "收集已安装软件列表与系统信息，发送至实验室服务器";
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.AutoSize = true;
            lblNote.Location = new Point(UI.P(18), UI.P(32));
            topBar.Controls.Add(lblNote);

            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;
            body.BackColor = UI.Bg;
            body.Padding = new Padding(UI.P(2), UI.P(2), UI.P(2), UI.P(2));
            Controls.Add(body);

            AddDescCard();
            AddWarningCard();
            AddConnCard();
            AddAgreeCard();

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
            lblDecl.Text = "默认不收集不发送 · 必须勾选同意后才执行 · 仅限实验室授权环境使用";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.Location = new Point(UI.P(18), UI.P(11));
            lblDecl.AutoSize = true;
            footBar.Controls.Add(lblDecl);

            LayoutPanels();
            CheckConnection();
        }

        private void AddDescCard()
        {
            Panel card = MakeCard(150);
            Label lbl = new Label();
            lbl.Text = "收集内容说明";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            Label desc = new Label();
            desc.Text = "1. 已安装软件名称列表（来自注册表，不含文件内容）\r\n2. 系统信息：系统版本 / CPU 核心数 / 内存大小 / 系统架构 / .NET 版本\r\n\r\n不收集：用户名、个人文件、聊天记录、浏览记录、IP 地址等。";
            desc.Font = UI.SubFont;
            desc.ForeColor = UI.Muted;
            desc.Location = new Point(UI.P(14), UI.P(40));
            desc.AutoSize = true;
            card.Controls.Add(desc);
            body.Controls.Add(card);
        }

        private void AddWarningCard()
        {
            Panel card = MakeCard(100);
            Label lbl = new Label();
            lbl.Text = "【隐私提醒】";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Amber;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            Label desc = new Label();
            desc.Text = "数据将发送至实验室服务器。自己测试时请勿勾选同意，避免收集到不必要数据以及个人隐私。仅限已获授权的实验室环境使用。";
            desc.Font = UI.SubFont;
            desc.ForeColor = UI.Amber;
            desc.Location = new Point(UI.P(14), UI.P(40));
            desc.AutoSize = true;
            card.Controls.Add(desc);
            body.Controls.Add(card);
        }

        private void AddConnCard()
        {
            Panel card = MakeCard(92);
            Label lbl = new Label();
            lbl.Text = "实验室连接状态";
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            card.Controls.Add(lbl);

            lblConn = new Label();
            lblConn.Text = "检测中...";
            lblConn.Font = UI.SubFont;
            lblConn.ForeColor = UI.Muted;
            lblConn.Location = new Point(UI.P(14), UI.P(44));
            lblConn.AutoSize = true;
            card.Controls.Add(lblConn);

            FlatButton btnProbe = new FlatButton();
            btnProbe.Text = "重新检测";
            btnProbe.Size = new Size(UI.P(90), UI.P(28));
            btnProbe.Location = new Point(UI.P(200), UI.P(42));
            btnProbe.Clicked += delegate { CheckConnection(); };
            card.Controls.Add(btnProbe);
            body.Controls.Add(card);
        }

        private void CheckConnection()
        {
            try { lblConn.Text = "检测中..."; lblConn.ForeColor = UI.Muted; } catch { }
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = LabTelemetry.Probe();
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        lblConn.Text = ok ? "已连接实验室（在线）" : "未连接实验室（离线）";
                        lblConn.ForeColor = ok ? UI.Green : UI.Red;
                    }));
                }
                catch { }
            });
        }

        private void AddAgreeCard()
        {
            Panel card = MakeCard(116);
            chkAgree = new CheckBox();
            chkAgree.Text = "我已阅读并理解以上说明，同意将上述数据发送至实验室服务器";
            chkAgree.Font = UI.SubFont;
            chkAgree.ForeColor = UI.Text;
            chkAgree.BackColor = UI.SideBg;
            chkAgree.Location = new Point(UI.P(12), UI.P(14));
            chkAgree.AutoSize = true;
            chkAgree.CheckedChanged += delegate { btnSend.Enabled = chkAgree.Checked; };
            card.Controls.Add(chkAgree);

            btnSend = new FlatButton();
            btnSend.Text = "收集并发送";
            btnSend.Primary = true;
            btnSend.Enabled = false;
            btnSend.Size = new Size(UI.P(140), UI.P(34));
            btnSend.Location = new Point(UI.P(14), UI.P(48));
            btnSend.Clicked += delegate { OnSend(); };
            card.Controls.Add(btnSend);

            btnClearChoice = new FlatButton();
            btnClearChoice.Text = "清除同意记录";
            btnClearChoice.Size = new Size(UI.P(140), UI.P(34));
            btnClearChoice.Location = new Point(UI.P(164), UI.P(48));
            btnClearChoice.Clicked += delegate { OnClearChoice(); };
            card.Controls.Add(btnClearChoice);

            lblStatus = new Label();
            lblStatus.Font = UI.SubFont;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.Location = new Point(UI.P(170), UI.P(90));
            lblStatus.AutoSize = true;
            card.Controls.Add(lblStatus);
            body.Controls.Add(card);
        }

        private void OnClearChoice()
        {
            try
            {
                if (File.Exists(LabTelemetry.ChoiceFile))
                {
                    File.Delete(LabTelemetry.ChoiceFile);
                    lblStatus.ForeColor = UI.Green;
                    lblStatus.Text = "已清除，下次启动将重新询问";
                    AppendLog("已清除同意记录，下次启动将重新询问");
                }
                else
                {
                    lblStatus.ForeColor = UI.Muted;
                    lblStatus.Text = "当前没有同意记录";
                    AppendLog("当前没有同意记录，无需清除");
                }
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = UI.Red;
                lblStatus.Text = "清除失败";
                AppendLog("清除同意记录失败: " + ex.Message);
            }
        }

        private void OnSend()
        {
            if (!chkAgree.Checked) { AppendLog("请先勾选同意声明"); return; }
            btnSend.Enabled = false;
            AppendLog("已在后台开始收集数据");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    List<string> apps = LabTelemetry.CollectInstalledApps();
                    Dictionary<string, string> sys = LabTelemetry.CollectSystemInfo();
                    string json = LabTelemetry.BuildJson(apps, sys);
                    AppendLog("收集到已安装软件 " + apps.Count + " 个");
                    AppendLog("待发送数据 " + json.Length + " 字符");
                    string result = LabTelemetry.Send(json);
                    AppendLog(result);
                    try
                    {
                        BeginInvoke(new Action(delegate
                        {
                            lblStatus.Text = result;
                            btnSend.Enabled = chkAgree.Checked;
                        }));
                    }
                    catch { }
                }
                catch (Exception ex)
                {
                    AppendLog("数据收集失败: " + ex.Message);
                    try { BeginInvoke(new Action(delegate { btnSend.Enabled = chkAgree.Checked; })); } catch { }
                }
            });
        }
    }
}
