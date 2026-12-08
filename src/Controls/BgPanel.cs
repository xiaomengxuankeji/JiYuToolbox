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
    internal class BgPanel : Panel
    {
        public Image BgImage;
        public BgPanel()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {

            if (BgImage != null && ClientRectangle.Width > 0 && ClientRectangle.Height > 0)
            {
                Rectangle clip = e.ClipRectangle;
                if (clip.Width <= 0 || clip.Height <= 0) clip = ClientRectangle;
                float kx = (float)BgImage.Width / ClientRectangle.Width;
                float ky = (float)BgImage.Height / ClientRectangle.Height;
                Rectangle src = new Rectangle(
                    (int)(clip.X * kx), (int)(clip.Y * ky),
                    (int)Math.Ceiling(clip.Width * kx), (int)Math.Ceiling(clip.Height * ky));
                if (src.Width > 0 && src.Height > 0)
                {
                    try { e.Graphics.DrawImage(BgImage, clip, src, GraphicsUnit.Pixel); return; }
                    catch { }
                }
            }

            base.OnPaintBackground(e);
        }
    }
}
