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
    internal class FlatButton : Control
    {
        private bool hover, pressed;
        public bool Danger;
        public bool Success;
        public bool Primary;
        public event EventHandler Clicked;
        public FlatButton()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = UI.P(28);
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); if (Clicked != null) Clicked(this, EventArgs.Empty); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            Color edge = UI.Line, tc = UI.Muted, tint = UI.Accent;
            int soft = 0;
            if (Danger) { edge = UI.Red; tc = hover ? Color.FromArgb(255, 250, 130, 140) : Color.FromArgb(232, 233, 90, 100); tint = UI.Red; soft = 30; }
            else if (Success) { edge = UI.Green; tc = hover ? Color.FromArgb(255, 155, 220, 170) : Color.FromArgb(220, 122, 200, 142); tint = UI.Green; soft = 30; }
            else if (Primary) { edge = UI.Accent; tc = hover ? UI.AccentBright : UI.Accent; tint = UI.Accent; soft = 32; }
            else { edge = hover ? UI.Line : UI.LineSoft; tc = hover ? UI.Text : UI.Muted; tint = UI.PanelHover; }

            using (GraphicsPath gp = UI.Rounded(r, UI.P(7)))
            {
                int a = pressed ? soft + 42 : (hover ? soft + 24 : soft);
                if (a > 0)
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(a, tint), Color.FromArgb(Math.Max(0, a - 14), tint), 90f))
                        g.FillPath(b, gp);
                }
                if (hover || pressed)
                {
                    using (Pen glow = new Pen(Color.FromArgb(pressed ? 70 : 55, edge), 1.6f))
                        g.DrawPath(glow, gp);
                }
                using (Pen p = new Pen(edge)) g.DrawPath(p, gp);
                TextRenderer.DrawText(g, Text, UI.HintFont, r, tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
