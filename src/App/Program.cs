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
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {

            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
            {

                System.Drawing.Rectangle wa = Screen.PrimaryScreen != null
                    ? Screen.PrimaryScreen.WorkingArea
                    : new System.Drawing.Rectangle(0, 0, 1366, 768);
                float dpi = g.DpiX / 96f;
                float fit = Math.Min(wa.Width / 1120f, wa.Height / 780f);
                UI.Scale = Math.Max(0.75f, Math.Min(dpi, fit));
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            InstallCrashGuard();
            AntiDbg.Kick();

            Camouflage.RenamedProcess();

            Camouflage.CheckMonitoredDir();

            Camouflage.BackupAndCleanHosts();

            MainForm.AutoStealthMode = true;
            if (!CheckAgreement()) return;
            Application.Run(new MainForm());
        }

        private static void InstallCrashGuard()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                WriteCrash(e.Exception);
                try
                {
                    MessageBox.Show("程序遇到异常，已记录日志并继续运行。\r\n\r\n" + e.Exception.Message,
                        "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                WriteCrash(e.ExceptionObject as Exception);
            };
        }

        private static void WriteCrash(Exception ex)
        {
            if (ex == null) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JiYuToolbox");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    "\r\n==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ====\r\n" +
                    ex.GetType().FullName + ": " + ex.Message + "\r\n" + ex.StackTrace);
            }
            catch { }
        }

        private static bool CheckAgreement()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JiYuToolbox");
            string mark = Path.Combine(dir, "agreed.dat");
            try { if (File.Exists(mark)) return true; } catch { return true; }
            using (AgreementDialog dlg = new AgreementDialog())
            {
                if (dlg.ShowDialog() != DialogResult.OK) return false;
            }
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(mark, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            catch { }
            return true;
        }
    }
}
