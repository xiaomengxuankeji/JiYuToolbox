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
    internal static class LockBreaker
    {
        [DllImport("user32.dll")] static extern bool BlockInput(bool fBlockIt);
        [DllImport("user32.dll")] static extern int ShowCursor(bool bShow);

        public static string Release()
        {
            bool ok = false;
            try { ok = BlockInput(false); } catch { }
            try { for (int i = 0; i < 20 && ShowCursor(true) < 0; i++) { } } catch { }
            string r = "";
            try { r = JiYuWindowSweeper.SweepOnce(true); } catch { }
            return "键鼠阻断已解除" + (ok ? "（BlockInput=false）" : "") + "；" + r;
        }
    }
}
