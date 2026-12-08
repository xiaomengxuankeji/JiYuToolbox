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
    internal class CategoryButton : Control
    {
        private bool selected;
        public bool Selected
        {
            get { return selected; }
            set { if (selected != value) { selected = value; Invalidate(); } }
        }
        public string TagText;
        public string Key;
        private bool hover;
        public event EventHandler Clicked;
        public CategoryButton()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = UI.P(42);
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (Clicked != null) Clicked(this, EventArgs.Empty); } base.OnMouseDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rr = new Rectangle(UI.P(8), UI.P(3), Width - UI.P(16), Height - UI.P(6));
            Color bg = Selected ? UI.PanelActive : (hover ? UI.SideHover : Color.Transparent);
            if (bg.A > 0)
            {
                using (GraphicsPath gp = UI.Rounded(rr, UI.CornerSmall))
                using (SolidBrush b = new SolidBrush(bg))
                    g.FillPath(b, gp);
            }

            if (Selected)
            {
                using (GraphicsPath gp = UI.Rounded(new Rectangle(UI.P(8), UI.P(10), UI.P(3), Height - UI.P(20)), UI.P(2)))
                using (SolidBrush b = new SolidBrush(UI.Accent))
                    g.FillPath(b, gp);
            }
            Color tc = Selected ? UI.AccentBright : (hover ? UI.Text : UI.Muted);
            TextRenderer.DrawText(g, Text, Selected ? UI.CatFontBold : UI.CatFont,
                new Rectangle(UI.P(22), 0, Width - UI.P(48), Height), tc,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(TagText))
            {
                Size ts = TextRenderer.MeasureText(g, TagText, UI.TagFont);
                Rectangle tr = new Rectangle(Width - ts.Width - UI.P(18), (Height - ts.Height) / 2, ts.Width + UI.P(8), ts.Height + UI.P(4));
                using (GraphicsPath gp = UI.Rounded(tr, UI.P(3)))
                using (SolidBrush tb = new SolidBrush(Selected ? UI.AccentSoft : Color.FromArgb(255, 38, 43, 52)))
                    g.FillPath(tb, gp);
                TextRenderer.DrawText(g, TagText, UI.TagFont, tr, Selected ? UI.AccentBright : UI.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
