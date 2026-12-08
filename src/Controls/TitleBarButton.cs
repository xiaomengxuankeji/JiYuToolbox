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
    internal class TitleBarButton : Control
    {
        public enum Kind { Min, Max, Restore, Close }
        private Kind kind;
        private bool hover;
        public event EventHandler Clicked;
        public Kind ButtonKind
        {
            get { return kind; }
            set { if (kind != value) { kind = value; Invalidate(); } }
        }
        public TitleBarButton(Kind k)
        {
            kind = k;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
            Size = new Size(UI.P(46), UI.P(58));
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Clicked != null) Clicked(this, EventArgs.Empty);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool close = (kind == Kind.Close);
            Rectangle rr = new Rectangle(UI.P(7), UI.P(12), Width - UI.P(14), Height - UI.P(24));
            if (hover)
            {
                using (GraphicsPath gp = UI.Rounded(rr, UI.CornerSmall))
                using (SolidBrush b = new SolidBrush(close ? UI.Red : UI.PanelActive))
                    g.FillPath(b, gp);
            }
            int c = hover ? 255 : 175;
            using (Pen p = new Pen(Color.FromArgb(c, 240, 241, 243), 1.5f))
            {
                float cx = Width / 2f, cy = Height / 2f;
                if (kind == Kind.Close)
                {
                    float r = 6f;
                    g.DrawLine(p, cx - r, cy - r, cx + r, cy + r);
                    g.DrawLine(p, cx - r, cy + r, cx + r, cy - r);
                }
                else if (kind == Kind.Min)
                {
                    g.DrawLine(p, cx - 8f, cy + 5f, cx + 8f, cy + 5f);
                }
                else if (kind == Kind.Max)
                {
                    g.DrawRectangle(p, cx - 7f, cy - 5f, 14f, 11f);
                    g.DrawLine(p, cx - 7f, cy - 1f, cx + 7f, cy - 1f);
                }
                else
                {
                    g.DrawRectangle(p, cx - 8f, cy - 4f, 12f, 10f);
                    g.DrawLine(p, cx - 8f, cy, cx + 4f, cy);
                    g.DrawRectangle(p, cx - 4f, cy + 2f, 12f, 10f);
                }
            }
        }
    }
}
