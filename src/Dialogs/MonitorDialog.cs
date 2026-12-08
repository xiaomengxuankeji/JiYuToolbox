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
    internal class MonitorDialog : Form
    {
        private readonly TeacherSimCore sim;
        private FlowLayoutPanel grid;
        private readonly Dictionary<string, PictureBox> cells = new Dictionary<string, PictureBox>();
        private Label lblStatus;
        private bool closing;

        public MonitorDialog(TeacherSimCore sim)
        {
            this.sim = sim;
            Text = "屏幕监视";
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = UI.HintFont;
            ClientSize = new Size(UI.P(1040), UI.P(660));

            Panel top = new Panel();
            top.BackColor = UI.HeaderBg;
            top.Dock = DockStyle.Top;
            top.Height = UI.P(42);
            Controls.Add(top);

            lblStatus = new Label();
            lblStatus.Text = "监视中...";
            lblStatus.Font = UI.CatFontBold;
            lblStatus.ForeColor = UI.Green;
            lblStatus.AutoSize = true;
            lblStatus.Location = new Point(UI.P(14), UI.P(11));
            top.Controls.Add(lblStatus);

            Label lblTip = new Label();
            lblTip.Text = "实时刷新学生屏幕 · 关闭窗口即停止监视";
            lblTip.Font = UI.SubFont;
            lblTip.ForeColor = UI.Muted;
            lblTip.AutoSize = true;
            lblTip.Location = new Point(UI.P(14) + lblStatus.Width + UI.P(16), UI.P(13));
            top.Controls.Add(lblTip);

            FlatButton btnStop = new FlatButton();
            btnStop.Text = "停止监视";
            btnStop.Danger = true;
            btnStop.Size = new Size(UI.P(96), UI.P(28));
            btnStop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnStop.Location = new Point(ClientSize.Width - UI.P(110), UI.P(7));
            btnStop.Clicked += delegate { Close(); };
            top.Controls.Add(btnStop);

            grid = new FlowLayoutPanel();
            grid.AutoScroll = true;
            grid.FlowDirection = FlowDirection.LeftToRight;
            grid.WrapContents = true;
            grid.Dock = DockStyle.Fill;
            grid.BackColor = UI.InputBg;
            Controls.Add(grid);
            grid.BringToFront();

            sim.OnMonitorFrame += OnFrame;
            sim.OnStudentChanged += OnStudentsChanged;

            Shown += delegate { sim.StartMonitoring(); };
            FormClosed += delegate
            {
                closing = true;
                sim.OnMonitorFrame -= OnFrame;
                sim.OnStudentChanged -= OnStudentsChanged;
                sim.StopMonitoring();
            };

            BuildGrid();
        }

        private void OnFrame(string ip, byte[] jpeg)
        {
            if (closing || IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, byte[]>(OnFrame), ip, jpeg); return; }
                PictureBox pb;
                if (cells.TryGetValue(ip, out pb))
                {
                    using (var ms = new MemoryStream(jpeg))
                    using (var img = Image.FromStream(ms))
                    {
                        var old = pb.Image;
                        pb.Image = new Bitmap(img);
                        if (old != null) old.Dispose();
                    }
                }
            }
            catch { }
        }

        private void OnStudentsChanged(StudentInfo s)
        {
            if (closing || IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<StudentInfo>(OnStudentsChanged), s); return; }
                BuildGrid();
            }
            catch { }
        }

        private void BuildGrid()
        {
            if (IsDisposed) return;
            var list = sim.SnapshotStudents();
            var ips = new HashSet<string>();
            foreach (var s in list) ips.Add(s.Ip);

            var toRemove = new List<string>();
            foreach (var kv in cells)
                if (!ips.Contains(kv.Key)) toRemove.Add(kv.Key);
            foreach (var ip in toRemove)
            {
                Panel cell = (Panel)cells[ip].Parent;
                grid.Controls.Remove(cell);
                cell.Dispose();
                cells.Remove(ip);
            }

            foreach (var s in list)
            {
                if (cells.ContainsKey(s.Ip)) continue;
                Panel cell = new Panel();
                cell.Size = new Size(UI.P(184), UI.P(152));
                cell.BackColor = UI.SideBg;
                cell.Margin = new Padding(UI.P(6));

                PictureBox pb = new PictureBox();
                pb.Size = new Size(UI.P(172), UI.P(128));
                pb.Location = new Point(UI.P(6), UI.P(6));
                pb.SizeMode = PictureBoxSizeMode.Zoom;
                pb.BackColor = Color.Black;
                cell.Controls.Add(pb);

                Label lb = new Label();
                lb.Text = s.Ip;
                lb.Font = UI.SubFont;
                lb.ForeColor = UI.Muted;
                lb.AutoSize = true;
                lb.Location = new Point(UI.P(6), UI.P(136));
                cell.Controls.Add(lb);

                grid.Controls.Add(cell);
                cells[s.Ip] = pb;
            }

            lblStatus.Text = "监视中 · " + list.Count + " 台";
        }
    }
}
