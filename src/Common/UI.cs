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
    internal static class UI
    {

        public static Color Bg = Color.FromArgb(16, 18, 23);
        public static Color HeaderBg = Color.FromArgb(20, 23, 29);
        public static Color Panel = Color.FromArgb(24, 28, 35);
        public static Color PanelHover = Color.FromArgb(31, 36, 45);
        public static Color PanelActive = Color.FromArgb(38, 44, 54);
        public static Color SideBg = Color.FromArgb(18, 21, 27);
        public static Color SideHover = Color.FromArgb(26, 30, 38);
        public static Color Line = Color.FromArgb(42, 48, 58);
        public static Color LineSoft = Color.FromArgb(30, 35, 43);
        public static Color Text = Color.FromArgb(236, 240, 244);
        public static Color Muted = Color.FromArgb(150, 158, 168);
        public static Color Faint = Color.FromArgb(96, 103, 114);

        public static Color Accent = Color.FromArgb(240, 179, 86);
        public static Color AccentBright = Color.FromArgb(255, 198, 106);
        public static Color AccentDim = Color.FromArgb(196, 141, 64);
        public static Color AccentSoft = Color.FromArgb(66, 56, 40);
        public static Color AccentGlow = Color.FromArgb(52, 44, 32);

        public static Color Green = Color.FromArgb(122, 200, 142);
        public static Color GreenSoft = Color.FromArgb(38, 58, 44);
        public static Color Red = Color.FromArgb(233, 66, 84);
        public static Color RedSoft = Color.FromArgb(62, 34, 40);
        public static Color Amber = Color.FromArgb(255, 193, 7);
        public static Color Blue = Color.FromArgb(96, 165, 250);

        public static Color InputBg = Color.FromArgb(13, 16, 20);
        public static Color LogBg = Color.FromArgb(10, 12, 16);
        public static Color InputText = Color.FromArgb(226, 230, 236);

        public static int CornerRadius = 10;
        public static int CornerSmall = 6;

        public static float Scale = 1f;

        public static int P(float v) { return (int)Math.Round(v * Scale); }

        public static Color Blend(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static GraphicsPath Rounded(Rectangle r, int rad)
        {
            GraphicsPath gp = new GraphicsPath();
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            gp.AddArc(r.X, r.Y, d, d, 180, 90);
            gp.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            gp.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            gp.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            gp.CloseFigure();
            return gp;
        }

        public static LinearGradientBrush VGrad(Rectangle r, Color top, Color bottom)
        {
            LinearGradientBrush b = new LinearGradientBrush(r, top, bottom, 90f);
            return b;
        }

        private static Dictionary<string, Font> fontCache = new Dictionary<string, Font>();
        public static Font F(string name, float size, FontStyle style)
        {

            float px = size * (96f / 72f) * Scale;
            string key = name + "|" + px.ToString("0.0") + "|" + ((int)style);
            Font f;
            if (!fontCache.TryGetValue(key, out f))
            {
                string[] names = new string[] { name, "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun" };
                foreach (string n in names)
                {
                    try { f = new Font(n, px, style, GraphicsUnit.Pixel); break; }
                    catch { }
                }
                if (f == null) f = new Font(FontFamily.GenericSansSerif, px, style, GraphicsUnit.Pixel);
                fontCache[key] = f;
            }
            return f;
        }

        public static Font TitleFont { get { return F("Microsoft YaHei UI", 15f, FontStyle.Bold); } }
        public static Font SubFont { get { return F("Microsoft YaHei UI", 8.5f, FontStyle.Regular); } }
        public static Font CatFont { get { return F("Microsoft YaHei UI", 10f, FontStyle.Regular); } }
        public static Font CatFontBold { get { return F("Microsoft YaHei UI", 10f, FontStyle.Bold); } }
        public static Font NameFont { get { return F("Microsoft YaHei UI", 10.5f, FontStyle.Bold); } }
        public static Font DescFont { get { return F("Microsoft YaHei UI", 8.5f, FontStyle.Regular); } }
        public static Font TagFont { get { return F("Microsoft YaHei UI", 8f, FontStyle.Bold); } }
        public static Font HintFont { get { return F("Microsoft YaHei UI", 8f, FontStyle.Regular); } }
        public static Font MonoFont { get { return F("Consolas", 9f, FontStyle.Regular); } }
    }
}
