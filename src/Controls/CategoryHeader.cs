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
    internal class CategoryHeader : Control
    {
        public string Title;
        public string Count;
        public CategoryHeader()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = UI.P(30);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (GraphicsPath gp = UI.Rounded(new Rectangle(0, UI.P(7), UI.P(3), Height - UI.P(14)), UI.P(2)))
            using (SolidBrush b = new SolidBrush(UI.Accent))
                g.FillPath(b, gp);
            TextRenderer.DrawText(g, Title, UI.CatFontBold,
                new Rectangle(UI.P(13), 0, Width - UI.P(120), Height), UI.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (!string.IsNullOrEmpty(Count))
            {
                TextRenderer.DrawText(g, Count, UI.TagFont,
                    new Rectangle(UI.P(120), 0, Width - UI.P(130), Height), UI.Faint,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            using (Pen p = new Pen(UI.LineSoft)) g.DrawLine(p, UI.P(13), Height - 1, Width - UI.P(6), Height - 1);
        }
    }
}
