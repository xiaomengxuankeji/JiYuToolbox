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
    internal class RoundPanel : Control
    {
        public int Radius = UI.CornerRadius;
        public bool DrawBorder;
        public Color BorderColor = UI.Line;
        public Color FillColor = UI.Panel;
        public bool FillGradient;
        public Color GradTop = UI.Panel;
        public Color GradBottom = UI.PanelHover;

        public RoundPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath gp = UI.Rounded(r, Radius))
            {
                if (FillGradient)
                {
                    using (LinearGradientBrush b = UI.VGrad(r, GradTop, GradBottom))
                        e.Graphics.FillPath(b, gp);
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(FillColor))
                        e.Graphics.FillPath(b, gp);
                }
                if (DrawBorder)
                {
                    using (Pen p = new Pen(BorderColor))
                        e.Graphics.DrawPath(p, gp);
                }
            }
            base.OnPaint(e);
        }
        public static GraphicsPath Rounded(Rectangle r, int rad)
        {
            GraphicsPath gp = new GraphicsPath();
            int d = rad * 2;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }
    }
}
