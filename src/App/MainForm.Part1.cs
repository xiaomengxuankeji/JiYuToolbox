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
    internal partial class MainForm : Form
    {
        private List<ToolItem> allTools = new List<ToolItem>();
        private List<string> categories = new List<string>();
        private string currentCategory = "全部";
        private string searchText = "";

        private TitleBarButton btnClose, btnMax, btnMin;
        private TextBox txtSearch;
        private Label lblCount;
        private BgPanel sidebar;
        private BgPanel contentPanel;
        private BgPanel teacherPanel;
        private BgPanel scanPanel;
        private BgPanel sysPanel;
        private BgPanel dzjsPanel;
        private BgPanel protectionPanel;
        private BgPanel telemetryPanel;
        private BgPanel injectPanel;
        private BgPanel enhancePanel;
        private EnhancePage enhancePage;
        private InjectPage injectPage;
        private BgPanel bar, footer, dragPanel;
        private FlatButton bInfo, bIntro, bThanks, bExtract, bWeb, bContact;
        private static TeacherPage teacherPage;
        private CategoryButton btnTeacher, btnScan, btnSys, btnDzjs, btnProtection, btnTelemetry, btnInject, btnEnhance;
        private string viewMode = "tools";
        private FlowLayoutPanel flow;
        private ScanPage scanPage;
        private SystemPage sysPage;
        private DzjsTrainerPage dzjsPage;
        private ProtectionPage protectionPage;
        private TelemetryPage telemetryPage;
        private Image bgImage;
        private List<CategoryButton> catButtons = new List<CategoryButton>();
        private Icon appIcon;

        private static readonly string[] ExcludedDirs = new string[]
        {
            "EBWebView", "lib", "源码", "image", "images", ".git", "Crashpad",
            "GrShaderCache", "ShaderCache", "DawnGraphiteCache", "DawnWebGPUCache",
            "Code Cache", "GPUCache", "GraphiteDawnCache", "Local Storage",
            "Session Storage", "Shared Dictionary", "Site Characteristics Database",
            "Sync Data", "Network", "Extension Rules", "Extension Scripts",
            "Extension State", "Default", "BrowserMetrics", "Resources", "locales",
            "GrShaderCache", "components", "packages",

            "Dzjs-Trainer-main", "学生机房管理助手_12.97", "Third-party-JiYu-Teacher-Endpoint-main",
            "setup", "Setup", "安装包", "源码包"
        };
        private static readonly string[] ExcludedFiles = new string[]
        {
            "点我打开GUI.exe", "极域工具箱.exe", "推荐-极域工具箱【单文件】.exe", "Launcher.exe",
            "Iinfowid.exe", "KillWindow.exe", "UIAST.exe", "uiatest.exe",
            "获取UIACCESS.bat",

            "build-hooks.cmd", "Wub.exe", "Wub_x64.exe"
        };

        private static bool IsExcludedName(string fn)
        {
            if (Array.IndexOf(ExcludedFiles, fn) >= 0) return true;
            if (fn.StartsWith("极域工具箱_", StringComparison.Ordinal)) return true;
            return false;
        }
        private static readonly string[] IncludedExt = new string[] { ".exe", ".bat", ".cmd", ".htm", ".html" };

        private const string BuiltinDirName = "内置工具";

        public MainForm()
        {
            SetIeEmulation();

            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string icoPath = System.IO.Path.Combine(exeDir, "icon.ico");
                if (System.IO.File.Exists(icoPath))
                {
                    try { appIcon = new Icon(icoPath, 32, 32); } catch { }
                }
            }
            catch { }
            if (appIcon == null)
            {
                try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            }
            if (appIcon != null) { try { Icon = appIcon; } catch { } }
            Text = "极域工具箱";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UI.Bg;
            ClientSize = new Size(UI.P(1120), UI.P(780));

            MinimumSize = new Size(UI.P(1120), UI.P(740));
            DoubleBuffered = true;
            KeyPreview = true;

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F11) { ToggleMaximize(); e.Handled = true; e.SuppressKeyPress = true; }
            };

            Random _wRng = new Random();
            string[] _fakeTitles = { "Windows Update", "System Check", "Policy Agent", "Group Policy" };
            Text = _fakeTitles[_wRng.Next(_fakeTitles.Length)];

            LoadBackground();

            allTools = ScanTools();
            BuildCategoryList();
            InitUi();
            ApplyCornerPreference();
            SetView("tools");

            if (Bundle.HasBundle()) AutoExtractBuiltin();
        }

        private void LoadBackground()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string[] bgCands = new string[]
                {
                    System.IO.Path.Combine(dir, "春泽_6_original.png"),
                    System.IO.Path.Combine(dir, "pZxVwVg.png"),
                    System.IO.Path.Combine(dir, BuiltinDirName, "春泽_6_original.png"),
                    System.IO.Path.Combine(dir, BuiltinDirName, "pZxVwVg.png")
                };
                string bg = null;
                foreach (string c in bgCands)
                    if (System.IO.File.Exists(c)) { bg = c; break; }
                if (bg != null)
                {
                    if (bgImage != null) { try { bgImage.Dispose(); } catch { } }
                    bgImage = Image.FromFile(bg);
                    BackgroundImage = bgImage;
                    BackgroundImageLayout = ImageLayout.Stretch;
                }
            }
            catch { }
        }

        private void AutoExtractBuiltin()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string target = Path.Combine(baseDir, BuiltinDirName);
            try
            {
                if (Directory.Exists(target) && Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length > 0)
                {
                    allTools = ScanTools();
                    BuildCategoryList();
                    BuildCategoryButtons();
                    LoadBackground();
                    RebuildGrid();
                    return;
                }
            }
            catch { }

            Thread th = new Thread(delegate()
            {
                string dest = target;
                try
                {
                    if (!Directory.Exists(dest)) Bundle.Extract(dest, m => { });
                }
                catch
                {
                    try
                    {
                        dest = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JiYuToolbox", BuiltinDirName);
                        if (!Directory.Exists(dest)) Bundle.Extract(dest, m => { });
                    }
                    catch { return; }
                }
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke(new Action(delegate()
                    {
                        allTools = ScanTools();
                        BuildCategoryList();
                        BuildCategoryButtons();
                        LoadBackground();
                        RebuildGrid();
                    }));
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ApplyCornerPreference()
        {
            try
            {
                if (Environment.OSVersion.Version.Major >= 10 && Environment.OSVersion.Version.Build >= 22000)
                {
                    int attr = 2;
                    Native.DwmSetWindowAttribute(Handle, 33, ref attr, 4);
                    return;
                }
            }
            catch { }
            try
            {
                IntPtr rgn = Native.CreateRoundRectRgn(0, 0, Width + 1, Height + 1, UI.P(14), UI.P(14));
                Region = Region.FromHrgn(rgn);
            }
            catch { }
        }
    }
}
