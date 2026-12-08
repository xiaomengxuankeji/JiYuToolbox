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
    internal class EnhanceCard : Panel
    {
        public EnhanceCard()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.SideBg;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath gp = UI.Rounded(r, UI.P(10)))
            {
                using (SolidBrush b = new SolidBrush(UI.SideBg)) g.FillPath(b, gp);
                using (Pen p = new Pen(UI.LineSoft)) g.DrawPath(p, gp);
            }
            using (GraphicsPath gp2 = UI.Rounded(new Rectangle(UI.P(1), UI.P(12), UI.P(3), Math.Max(1, Height - UI.P(24))), UI.P(2)))
            using (SolidBrush sb = new SolidBrush(UI.Accent))
                g.FillPath(sb, gp2);
        }
    }
}
