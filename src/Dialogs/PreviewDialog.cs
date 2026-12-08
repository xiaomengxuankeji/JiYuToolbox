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
    internal class PreviewDialog : Form
    {
        public PreviewDialog(string ip, string path)
        {
            Text = "学生截图 - " + ip;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoScroll = true;
            Font = UI.HintFont;

            Image img = null;
            try { img = Image.FromFile(path); } catch { }
            if (img == null)
            {
                ClientSize = new Size(UI.P(360), UI.P(160));
                Label l = new Label();
                l.Text = "无法加载截图文件：\n" + path;
                l.Font = UI.HintFont;
                l.ForeColor = UI.Muted;
                l.AutoSize = true;
                l.Location = new Point(UI.P(20), UI.P(20));
                Controls.Add(l);
                return;
            }

            int iw = img.Width, ih = img.Height;
            Text = "学生截图 - " + ip + "  (" + iw + "x" + ih + ")";

            Image displayImg = img;
            if (iw < 480 || ih < 360)
            {
                double scale = Math.Max(480.0 / iw, 360.0 / ih);
                int nw = Math.Max(480, (int)Math.Round(iw * scale));
                int nh = Math.Max(360, (int)Math.Round(ih * scale));
                try
                {
                    var bmp = new Bitmap(nw, nh, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                        g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                        g.DrawImage(img, 0, 0, nw, nh);
                    }
                    displayImg = bmp;
                }
                catch { displayImg = img; }
            }

            PictureBox pb = new PictureBox();
            pb.Image = displayImg;
            pb.SizeMode = PictureBoxSizeMode.Zoom;
            pb.BackColor = UI.InputBg;

            int dw = displayImg.Width, dh = displayImg.Height;
            int maxW = Math.Min(dw, Screen.PrimaryScreen.WorkingArea.Width - UI.P(80));
            int maxH = Math.Min(dh, Screen.PrimaryScreen.WorkingArea.Height - UI.P(120));
            pb.Size = new Size(Math.Max(UI.P(480), maxW), Math.Max(UI.P(360), maxH));
            pb.Location = new Point(0, 0);
            Controls.Add(pb);
            ClientSize = new Size(pb.Width, pb.Height);

            pb.DoubleClick += delegate
            {
                try { System.Diagnostics.Process.Start(path); } catch { }
            };
            Label hint = new Label();
            hint.Text = "双击查看原图 · 滚轮缩放";
            hint.Font = UI.SubFont;
            hint.ForeColor = UI.Muted;
            hint.AutoSize = true;
            hint.Location = new Point(UI.P(8), pb.Height - UI.P(22));
            Controls.Add(hint);
            hint.BringToFront();

            pb.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                int d = e.Delta > 0 ? UI.P(40) : -UI.P(40);
                pb.Size = new Size(Math.Max(UI.P(160), pb.Width + d), Math.Max(UI.P(120), pb.Height + d));
                ClientSize = new Size(pb.Width, pb.Height);
                hint.Location = new Point(UI.P(8), pb.Height - UI.P(22));
            };
        }
    }
}
