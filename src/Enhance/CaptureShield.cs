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
    internal static class CaptureShield
    {
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        public static bool Apply(Form f)
        {
            if (f == null || !f.IsHandleCreated) return false;
            try
            {
                if (SetWindowDisplayAffinity(f.Handle, 0x00000011)) return true;
                return SetWindowDisplayAffinity(f.Handle, 0x00000001);
            }
            catch { return false; }
        }

        public static void Clear(Form f)
        {
            if (f == null || !f.IsHandleCreated) return;
            try { SetWindowDisplayAffinity(f.Handle, 0x00000000); } catch { }
        }
    }
}
