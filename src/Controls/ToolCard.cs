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
    internal class ToolCard : Control
    {
        public ToolItem Item;
        private bool hover;
        public event EventHandler Launched;
        public ToolCard(ToolItem item)
        {
            Item = item;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(UI.P(200), UI.P(118));
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                try
                {
                    string targetPath = Item.Path;
                    if (!File.Exists(targetPath) && Item.Rel != null && Bundle.HasBundle())
                    {
                        string targetDir = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                            Directory.CreateDirectory(targetDir);
                        bool extracted = Bundle.ExtractEntry(Item.Rel, targetDir, null);
                        if (!extracted)
                        {
                            MessageBox.Show("无法从内置资源提取文件：\n" + Item.Rel, "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }
                    }
                    ProcessStartInfo psi = new ProcessStartInfo(targetPath);
                    psi.WorkingDirectory = Path.GetDirectoryName(targetPath);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("运行失败：\n" + ex.Message, "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                if (Launched != null) Launched(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);

            if (hover)
            {
                Rectangle sh = new Rectangle(0, UI.P(2), Width - 1, Height - 1);
                using (GraphicsPath sp = UI.Rounded(sh, UI.CornerRadius))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
                    g.FillPath(sb, sp);
            }
            Color bg = hover ? UI.PanelHover : UI.Panel;
            using (GraphicsPath gp = UI.Rounded(r, UI.CornerRadius))
            {
                using (LinearGradientBrush b = UI.VGrad(r, bg, hover ? UI.Blend(bg, UI.AccentGlow, 0.35f) : Color.FromArgb(21, 24, 30)))
                    g.FillPath(b, gp);
                using (Pen p = new Pen(hover ? UI.Accent : UI.Line, hover ? 1.6f : 1f))
                    g.DrawPath(p, gp);
            }

            if (hover)
            {
                using (GraphicsPath gp = UI.Rounded(new Rectangle(0, UI.P(16), UI.P(3), Height - UI.P(32)), UI.P(2)))
                using (SolidBrush b = new SolidBrush(UI.Accent))
                    g.FillPath(b, gp);
            }

            if (!string.IsNullOrEmpty(Item.Tag))
            {
                Size ts = TextRenderer.MeasureText(g, Item.Tag, UI.TagFont);
                Rectangle tr = new Rectangle(Width - ts.Width - UI.P(18), UI.P(11), ts.Width + UI.P(12), ts.Height + UI.P(4));
                using (GraphicsPath gp = UI.Rounded(tr, UI.P(4)))
                using (SolidBrush tb = new SolidBrush(hover ? UI.AccentSoft : Color.FromArgb(255, 40, 44, 54)))
                    g.FillPath(tb, gp);
                TextRenderer.DrawText(g, Item.Tag, UI.TagFont, tr, hover ? UI.AccentBright : UI.AccentDim,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            TextRenderer.DrawText(g, Item.Name, UI.NameFont,
                new Rectangle(UI.P(14), UI.P(13), Width - UI.P(48), UI.P(24)), hover ? UI.Text : UI.Text,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            string desc = string.IsNullOrEmpty(Item.Desc) ? "（无描述）" : Item.Desc;
            TextRenderer.DrawText(g, desc, UI.DescFont,
                new Rectangle(UI.P(14), UI.P(41), Width - UI.P(28), UI.P(42)), hover ? UI.Muted : Color.FromArgb(132, 140, 150),
                TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, hover ? "单击运行  ▸" : "单击运行", UI.HintFont,
                new Rectangle(UI.P(14), Height - UI.P(23), Width - UI.P(28), UI.P(16)),
                hover ? UI.Accent : UI.Faint,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }
}
