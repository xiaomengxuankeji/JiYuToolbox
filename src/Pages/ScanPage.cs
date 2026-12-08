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
    internal class ScanPage : Control
    {
        private TextBox txtIp, txtLog;
        private ComboBox cmbRange;
        private ListView lstResults;
        private Label lblStatus, lblCount, lblTitle, lblHint, lblLog, lblNote, lblIpL, lblRgL;
        private FlatButton btnStart, btnStop;
        private Panel topBar, footBar;
        private readonly int topH = UI.P(64), leftW = UI.P(250), footH = UI.P(36), logH = UI.P(110);
        private volatile bool scanning;
        private CancelToken cancelTok = new CancelToken();

        public ScanPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {

        }

        public void Shutdown() { cancelTok.IsSet = true; scanning = false; }

        private void Build()
        {

            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "端口扫描器";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Text;
            lblTitle.AutoSize = true;
            topBar.Controls.Add(lblTitle);

            lblIpL = new Label();
            lblIpL.Text = "目标 IP";
            lblIpL.Font = UI.SubFont;
            lblIpL.ForeColor = UI.Muted;
            lblIpL.AutoSize = true;
            topBar.Controls.Add(lblIpL);

            txtIp = new TextBox();
            txtIp.Font = UI.HintFont;
            txtIp.BackColor = UI.InputBg;
            txtIp.ForeColor = UI.Text;
            txtIp.BorderStyle = BorderStyle.FixedSingle;
            txtIp.Size = new Size(UI.P(130), UI.P(30));
            txtIp.Text = PortScanner.GetLocalIp();
            topBar.Controls.Add(txtIp);

            lblRgL = new Label();
            lblRgL.Text = "范围";
            lblRgL.Font = UI.SubFont;
            lblRgL.ForeColor = UI.Muted;
            lblRgL.AutoSize = true;
            topBar.Controls.Add(lblRgL);

            cmbRange = new ComboBox();
            cmbRange.Font = UI.HintFont;
            cmbRange.BackColor = UI.InputBg;
            cmbRange.ForeColor = UI.Text;
            cmbRange.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRange.Size = new Size(UI.P(150), UI.P(28));
            cmbRange.Items.Add("快速 · 1000-9999（四位数）");
            cmbRange.Items.Add("完整 · 1-65535");
            cmbRange.SelectedIndex = 0;
            topBar.Controls.Add(cmbRange);

            btnStart = new FlatButton();
            btnStart.Text = "开始扫描";
            btnStart.Success = true;
            btnStart.Size = new Size(UI.P(86), UI.P(30));
            btnStart.Clicked += delegate { StartScan(); };
            topBar.Controls.Add(btnStart);

            btnStop = new FlatButton();
            btnStop.Text = "停止";
            btnStop.Danger = true;
            btnStop.Size = new Size(UI.P(60), UI.P(30));
            btnStop.Enabled = false;
            btnStop.Clicked += delegate { cancelTok.IsSet = true; AppendLog("正在停止…"); };
            topBar.Controls.Add(btnStop);

            lblStatus = new Label();
            lblStatus.Text = "就绪";
            lblStatus.Font = UI.SubFont;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.AutoSize = true;
            topBar.Controls.Add(lblStatus);

            lblNote = new Label();
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.Text = "扫描原理（非打开，内置实现）：\r\n向目标主机的 UDP 端口发送探测包，\r\n依据 ICMP 反馈判断端口状态：\r\n· 收到响应 → 开放\r\n· 收到端口不可达 → 关闭\r\n· 无反馈超时 → 可能开放\r\n\r\n极域电子教室的通信端口为四位数\r\n（常见 4705 主通道、5000+ 会话段），\r\n教程推荐优先扫描四位数端口。";
            lblNote.BackColor = UI.HeaderBg;
            Controls.Add(lblNote);

            lblCount = new Label();
            lblCount.Font = UI.CatFontBold;
            lblCount.ForeColor = UI.Accent;
            lblCount.AutoSize = true;
            lblCount.Text = "0 个开放端口";
            Controls.Add(lblCount);

            lblHint = new Label();
            lblHint.Font = UI.SubFont;
            lblHint.ForeColor = UI.Muted;
            lblHint.AutoSize = true;
            lblHint.Text = "仅列出开放 / 可能开放的端口";
            Controls.Add(lblHint);

            lstResults = new ListView();
            lstResults.View = View.Details;
            lstResults.FullRowSelect = true;
            lstResults.GridLines = true;
            lstResults.BackColor = UI.InputBg;
            lstResults.ForeColor = UI.Text;
            lstResults.BorderStyle = BorderStyle.FixedSingle;
            lstResults.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lstResults.Columns.Add("端口", UI.P(90));
            lstResults.Columns.Add("状态", UI.P(110));
            lstResults.Columns.Add("说明", UI.P(220));
            Controls.Add(lstResults);

            lblLog = new Label();
            lblLog.Text = "运行日志";
            lblLog.Font = UI.CatFontBold;
            lblLog.ForeColor = UI.Text;
            lblLog.AutoSize = true;
            Controls.Add(lblLog);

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
            lblDecl.Text = "扫描原理基于极域端口扫描教程（Jiyu_udp_attack 思路）· 仅供学习测试，请勿用于违法用途";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.AutoSize = true;
            footBar.Controls.Add(lblDecl);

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

            int x = UI.P(18);
            lblTitle.Location = new Point(x, UI.P(21)); x += lblTitle.Width + UI.P(16);
            lblIpL.Location = new Point(x, UI.P(25)); x += lblIpL.Width + UI.P(6);
            txtIp.Location = new Point(x, UI.P(17)); x += txtIp.Width + UI.P(12);
            lblRgL.Location = new Point(x, UI.P(25)); x += lblRgL.Width + UI.P(6);
            cmbRange.Location = new Point(x, UI.P(18)); x += cmbRange.Width + UI.P(12);
            btnStart.Location = new Point(x, UI.P(17)); x += btnStart.Width + UI.P(8);
            btnStop.Location = new Point(x, UI.P(17)); x += btnStop.Width + UI.P(14);
            lblStatus.Location = new Point(x, UI.P(24));

            int yTop = topH + UI.P(16);
            lblNote.SetBounds(UI.P(18), yTop, leftW - UI.P(36), UI.P(150));
            lblCount.Location = new Point(UI.P(18), yTop + UI.P(160));
            lblHint.Location = new Point(UI.P(18), yTop + UI.P(186));

            int lx = UI.P(18) + leftW;
            lstResults.SetBounds(lx, yTop, W - lx - UI.P(18), H - yTop - logH - UI.P(16) - footH - UI.P(10));

            lblLog.Location = new Point(UI.P(18), H - footH - logH - UI.P(8));
            txtLog.SetBounds(UI.P(18), H - footH - logH + UI.P(12), W - UI.P(36), logH - UI.P(26));
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPanels();
        }

        private void StartScan()
        {
            if (scanning) return;
            string ip = txtIp.Text.Trim();
            IPAddress a;
            if (!IPAddress.TryParse(ip, out a)) { AppendLog("目标 IP 无效：" + ip); return; }
            int from, to;
            if (cmbRange.SelectedIndex == 1) { from = 1; to = 65535; } else { from = 1000; to = 9999; }

            cancelTok = new CancelToken();
            scanning = true;
            btnStart.Enabled = false;
            btnStop.Enabled = true;
            lstResults.Items.Clear();
            lblCount.Text = "0 个开放端口";
            lblStatus.Text = "扫描中…";
            lblStatus.ForeColor = UI.Accent;
            int opened = 0;

            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                try
                {
                    PortScanner.Scan(ip, from, to, 128, 500,
                        delegate(int port) { Interlocked.Increment(ref opened); AddResultSafe(port); },
                        delegate(string m) { AppendLogSafe(m); },
                        cancelTok);
                }
                catch { }
                BeginInvokeSafe(delegate()
                {
                    scanning = false;
                    btnStart.Enabled = true;
                    btnStop.Enabled = false;
                    lblStatus.Text = "扫描完成";
                    lblStatus.ForeColor = UI.Green;
                    lblCount.Text = lstResults.Items.Count + " 个开放端口";
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        private void AddResultSafe(int port)
        {
            BeginInvokeSafe(delegate()
            {
                ListViewItem it = new ListViewItem(port.ToString());
                it.SubItems.Add("开放/可能");
                it.SubItems.Add(PortScanner.PortNote(port));
                lstResults.Items.Add(it);
                lblCount.Text = lstResults.Items.Count + " 个开放端口";
                if (lstResults.Items.Count > 0) lstResults.EnsureVisible(lstResults.Items.Count - 1);
            });
        }

        private void BeginInvokeSafe(Action a)
        {
            try
            {
                if (IsDisposed) return;
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch { }
        }

        private void AppendLogSafe(string m) { BeginInvokeSafe(delegate() { AppendLog(m); }); }

        private void AppendLog(string s)
        {
            if (IsDisposed) return;
            try { txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n"); }
            catch { }
        }
    }
}
