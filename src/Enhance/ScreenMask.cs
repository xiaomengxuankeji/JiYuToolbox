using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiYuToolbox
{
    internal static class ScreenMask
    {
        static Thread th;
        static MaskForm form;
        static volatile bool running;

        public static void Start(Action<string> log)
        {
            if (running) return;
            running = true;
            th = new Thread(Run);
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
            if (log != null) log("[截屏伪装] 已开启，Ctrl+Alt+Q 退出");
        }

        public static void Stop()
        {
            if (!running) return;
            running = false;
            try { if (form != null && form.IsHandleCreated) form.BeginInvoke(new Action(delegate() { form.Close(); })); } catch { }
            form = null;
        }

        static void Run()
        {
            try
            {
                form = new MaskForm();
                Application.Run(form);
            }
            catch { }
            finally { running = false; }
        }

        class MaskForm : Form
        {
            System.Windows.Forms.Timer clock;
            public MaskForm()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                Bounds = SystemInformation.VirtualScreen;
                ShowInTaskbar = false;
                TopMost = true;
                BackColor = Color.FromArgb(10, 16, 28);
                DoubleBuffered = true;
                KeyPreview = true;

                Label x = new Label();
                x.Text = "×";
                x.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold);
                x.ForeColor = Color.FromArgb(220, 225, 235);
                x.BackColor = Color.Transparent;
                x.AutoSize = false;
                x.Size = new Size(32, 32);
                x.TextAlign = ContentAlignment.MiddleCenter;
                x.Location = new Point(Width - 48, 8);
                x.Cursor = Cursors.Hand;
                x.Click += delegate { Close(); };
                Controls.Add(x);

                clock = new System.Windows.Forms.Timer();
                clock.Interval = 1000;
                clock.Tick += delegate { Invalidate(); };
                clock.Start();
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000;
                    return cp;
                }
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                try { RegisterHotKey(Handle, 1, 0x0002 | 0x0001, 0x51); } catch { }
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                try { clock.Stop(); } catch { }
                try { UnregisterHotKey(Handle, 1); } catch { }
                base.OnFormClosed(e);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x0312) { try { Close(); } catch { } return; }
                base.WndProc(ref m);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = ClientRectangle;
                using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(16, 42, 86), Color.FromArgb(10, 78, 104), 35f))
                    g.FillRectangle(b, r);

                for (int i = 0; i < 6; i++)
                {
                    int x = 28, y = 40 + i * 92;
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(60, 255, 255, 255)))
                        g.FillRectangle(sb, x, y, 48, 48);
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(200, 235, 240, 250)))
                        g.FillRectangle(sb, x + 10, y + 10, 28, 28);
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(210, 235, 240, 250)))
                        g.DrawString("桌面", UI.SubFont, sb, x, y + 52);
                }

                int tbH = 44;
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(210, 20, 24, 32)))
                    g.FillRectangle(sb, 0, r.Height - tbH, r.Width, tbH);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(230, 240, 244, 250)))
                    g.DrawString("开始", UI.SubFont, sb, 16, r.Height - tbH + 12);
                string tm = DateTime.Now.ToString("HH:mm  yyyy/MM/dd");
                SizeF sz = g.MeasureString(tm, UI.SubFont);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(230, 240, 244, 250)))
                    g.DrawString(tm, UI.SubFont, sb, r.Width - sz.Width - 18, r.Height - tbH + 12);

                using (SolidBrush sb = new SolidBrush(Color.FromArgb(110, 230, 235, 245)))
                    g.DrawString("Ctrl+Alt+Q 退出伪装", UI.SubFont, sb, r.Width - 170, 12);
            }
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
