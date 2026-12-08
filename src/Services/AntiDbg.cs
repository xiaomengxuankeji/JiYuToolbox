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
    internal static class AntiDbg
    {
        private static readonly string[] WatchList = new string[]
        {
            "dnSpy", "ILSpy", "de4dot", "ProcessHacker", "x64dbg", "x32dbg",
            "OllyDbg", "CheatEngine", "HTTPDebugger", "Fiddler"
        };

        public static void Kick()
        {
            try
            {
                bool dbg = false;
                if (Native.CheckRemoteDebuggerPresent(Native.GetCurrentProcess(), ref dbg) && dbg)
                    Thread.Sleep(1800);
                if (Environment.GetEnvironmentVariable("DNSPY_UNVERIFIABLE_MSIL") != null)
                    Thread.Sleep(1200);
                new Thread(delegate()
                {
                    for (; ; )
                    {
                        try
                        {
                            foreach (Process p in Process.GetProcesses())
                            {
                                string n = p.ProcessName;
                                for (int i = 0; i < WatchList.Length; i++)
                                    if (n.StartsWith(WatchList[i], StringComparison.OrdinalIgnoreCase))
                                    {
                                        Thread.Sleep(2500);
                                        break;
                                    }
                            }
                        }
                        catch { }
                        Thread.Sleep(8000);
                    }
                }) { IsBackground = true }.Start();
            }
            catch { }
        }
    }
}
