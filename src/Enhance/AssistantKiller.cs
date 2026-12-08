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
    internal static class AssistantKiller
    {
        static readonly string[] Keys = { "机房助手", "机房管理", "classassistant", "studentassistant", "jifanghelper", "jfhelper" };

        public static int Kill(Action<string> log)
        {
            int n = 0;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string name = (p.ProcessName ?? "").ToLowerInvariant();
                    string title = "";
                    try { title = (p.MainWindowTitle ?? "").ToLowerInvariant(); } catch { }
                    string all = name + "|" + title;
                    bool hit = false;
                    foreach (string k in Keys) if (all.Contains(k)) { hit = true; break; }
                    if (!hit) continue;
                    p.Kill();
                    n++;
                    if (log != null) log("[助手] 已结束：" + p.ProcessName + " (" + p.Id + ")");
                }
                catch { }
            }
            if (log != null) log("[助手] 处理完成，共 " + n + " 个");
            return n;
        }
    }
}
