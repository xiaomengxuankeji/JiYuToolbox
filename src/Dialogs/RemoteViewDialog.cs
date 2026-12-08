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
    internal class RemoteViewDialog : Form
    {
        private readonly TeacherSimCore sim;
        private readonly string ip;
        private readonly bool startControl;
        private PictureBox screen;
        private Label lblStatus;
        private FlatButton btnCtrl;
        private bool controlActive;
        private bool pendingControl;
        private bool closing;
        private bool gotTcpFrame;
        private System.Windows.Forms.Timer fallbackTimer;
        private int frameW, frameH;

        public RemoteViewDialog(TeacherSimCore sim, string ip, bool startControl)
        {
            this.sim = sim;
            this.ip = ip;
            this.startControl = startControl;
            this.pendingControl = startControl;
            Text = "远程查看 - " + ip;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            ClientSize = new Size(UI.P(720), UI.P(480));
            MinimumSize = new Size(UI.P(360), UI.P(240));

            lblStatus = new Label();
            lblStatus.Text = "连接中…";
            lblStatus.Font = UI.HintFont;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.Location = new Point(UI.P(10), UI.P(8));
            lblStatus.AutoSize = true;
            Controls.Add(lblStatus);

            btnCtrl = new FlatButton();
            btnCtrl.Text = startControl ? "远程控制中" : "进入远程控制";
            btnCtrl.Size = new Size(UI.P(120), UI.P(26));
            btnCtrl.Location = new Point(ClientSize.Width - UI.P(130), UI.P(6));
            btnCtrl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCtrl.Clicked += delegate { ToggleControl(); };
            Controls.Add(btnCtrl);

            screen = new PictureBox();
            screen.BackColor = Color.FromArgb(8, 10, 13);
            screen.SizeMode = PictureBoxSizeMode.Zoom;
            screen.Location = new Point(UI.P(8), UI.P(38));
            screen.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            screen.TabStop = true;

            screen.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (controlActive && screen.ClientRectangle.Contains(e.Location)) SendMouse(0x0200, e);
            };
            screen.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (!controlActive || !screen.ClientRectangle.Contains(e.Location)) return;
                uint msg = (uint)(e.Button == MouseButtons.Left ? 0x0201 : e.Button == MouseButtons.Right ? 0x0204 : 0x0207);
                SendMouse(msg, e);
            };
            screen.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (!controlActive || !screen.ClientRectangle.Contains(e.Location)) return;
                uint msg = (uint)(e.Button == MouseButtons.Left ? 0x0202 : e.Button == MouseButtons.Right ? 0x0205 : 0x0208);
                SendMouse(msg, e);
            };
            screen.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                if (controlActive) sim.SendRemoteMouse(ip, 0x020A, MapX(e.X), MapY(e.Y), (uint)e.Delta);
            };
            Controls.Add(screen);
            screen.BringToFront();

            sim.OnRemoteFrame += OnFrame;
            sim.OnRemoteViewState += OnViewState;
            sim.OnRemoteControlState += OnCtrlState;

            sim.OnMonitorFrame += OnFallbackFrame;
            FormClosed += delegate
            {
                closing = true;
                sim.OnRemoteFrame -= OnFrame;
                sim.OnRemoteViewState -= OnViewState;
                sim.OnRemoteControlState -= OnCtrlState;
                sim.OnMonitorFrame -= OnFallbackFrame;
                if (fallbackTimer != null) { fallbackTimer.Stop(); fallbackTimer.Dispose(); fallbackTimer = null; }
                sim.StopLivePreview(ip);
                if (controlActive) sim.StopRemoteControl(ip);
                sim.StopRemoteView(ip);
            };
            Shown += delegate
            {
                sim.StartRemoteView(ip);

                fallbackTimer = new System.Windows.Forms.Timer();
                fallbackTimer.Interval = 1500;
                fallbackTimer.Tick += delegate
                {
                    if (closing || IsDisposed) { fallbackTimer.Stop(); return; }
                    if (gotTcpFrame) { fallbackTimer.Stop(); sim.StopLivePreview(ip); return; }
                    sim.StartLivePreview(ip, 640, 480, 3);
                };
                fallbackTimer.Start();
            };
        }

        private void ToggleControl()
        {
            if (!controlActive)
            {
                if (sim.StartRemoteControl(ip))
                {
                    controlActive = true;
                    btnCtrl.Text = "停止远程控制";
                    lblStatus.Text = "远程控制中 · " + ip + "（点击学生屏幕操作）";
                    screen.Focus();
                }
                else
                {
                    lblStatus.Text = "远程控制启动失败，请稍后重试 · " + ip;
                }
            }
            else
            {
                sim.StopRemoteControl(ip);
                controlActive = false;
                btnCtrl.Text = "进入远程控制";
                lblStatus.Text = "远程查看 · " + ip;
            }
        }

        private void OnFrame(string sip, byte[] jpeg, int w, int h)
        {
            if (closing || IsDisposed || sip != ip) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, byte[], int, int>(OnFrame), sip, jpeg, w, h); return; }
                gotTcpFrame = true;
                frameW = w; frameH = h;
                using (var ms = new MemoryStream(jpeg))
                using (var img = Image.FromStream(ms))
                {
                    var old = screen.Image;
                    screen.Image = new Bitmap(img);
                    if (old != null) old.Dispose();
                }
                lblStatus.Text = (controlActive ? "远程控制中" : "远程查看") + " · " + ip + " · " + w + "x" + h;
            }
            catch { }
        }

        private void OnFallbackFrame(string sip, byte[] jpeg)
        {
            if (closing || IsDisposed || sip != ip || gotTcpFrame) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, byte[]>(OnFallbackFrame), sip, jpeg); return; }
                using (var ms = new MemoryStream(jpeg))
                using (var img = Image.FromStream(ms))
                {
                    var old = screen.Image;
                    screen.Image = new Bitmap(img);
                    if (old != null) old.Dispose();
                    frameW = img.Width; frameH = img.Height;
                }
                lblStatus.Text = (controlActive ? "远程控制中" : "远程查看") + " · " + ip + " · 缩略图通道";
            }
            catch { }
        }

        private void OnViewState(string sip, bool connected)
        {
            if (closing || IsDisposed || sip != ip) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, bool>(OnViewState), sip, connected); return; }
                if (!connected) { lblStatus.Text = "连接已断开 · " + ip; return; }
                lblStatus.Text = "远程查看 · " + ip;

                if (pendingControl && !controlActive)
                {
                    pendingControl = false;
                    ToggleControl();
                }
            }
            catch { }
        }

        private void OnCtrlState(string sip, bool active)
        {
            if (closing || IsDisposed || sip != ip) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, bool>(OnCtrlState), sip, active); return; }
                if (!active && controlActive)
                {
                    controlActive = false;
                    btnCtrl.Text = "进入远程控制";
                }
            }
            catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (controlActive && screen.ClientRectangle.Contains(e.Location))
                SendMouse(0x0200, e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!controlActive || !screen.ClientRectangle.Contains(e.Location)) return;
            uint msg = (uint)(e.Button == MouseButtons.Left ? 0x0201 : e.Button == MouseButtons.Right ? 0x0204 : 0x0207);
            SendMouse(msg, e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!controlActive || !screen.ClientRectangle.Contains(e.Location)) return;
            uint msg = (uint)(e.Button == MouseButtons.Left ? 0x0202 : e.Button == MouseButtons.Right ? 0x0205 : 0x0208);
            SendMouse(msg, e);
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (controlActive && screen.ClientRectangle.Contains(e.Location))
                sim.SendRemoteMouse(ip, 0x020A, MapX(e.X), MapY(e.Y), (uint)e.Delta);
        }
        private void SendMouse(uint msg, MouseEventArgs e)
        {
            sim.SendRemoteMouse(ip, msg, MapX(e.X), MapY(e.Y));
        }
        private int MapX(int x) { return screen.Width <= 0 ? 0 : (int)((long)x * 65535 / screen.Width); }
        private int MapY(int y) { return screen.Height <= 0 ? 0 : (int)((long)y * 65535 / screen.Height); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (controlActive)
            {
                Keys k = keyData & Keys.KeyCode;
                bool ext = (k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down
                    || k == Keys.Insert || k == Keys.Delete || k == Keys.Home || k == Keys.End
                    || k == Keys.PageUp || k == Keys.PageDown);
                if (msg.Msg == 0x0100) sim.SendRemoteKey(ip, (ushort)k, false, ext);
                else if (msg.Msg == 0x0101) sim.SendRemoteKey(ip, (ushort)k, true, ext);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (controlActive)
            {
                bool ext = (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down
                    || e.KeyCode == Keys.Insert || e.KeyCode == Keys.Delete || e.KeyCode == Keys.Home || e.KeyCode == Keys.End
                    || e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown);
                sim.SendRemoteKey(ip, (ushort)e.KeyCode, false, ext);
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (controlActive)
            {
                bool ext = (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down
                    || e.KeyCode == Keys.Insert || e.KeyCode == Keys.Delete || e.KeyCode == Keys.Home || e.KeyCode == Keys.End
                    || e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown);
                sim.SendRemoteKey(ip, (ushort)e.KeyCode, true, ext);
                e.Handled = true;
                return;
            }
            base.OnKeyUp(e);
        }
    }
}
