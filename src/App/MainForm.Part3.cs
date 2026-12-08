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
        private void ExtractAll()
        {
            if (!Bundle.HasBundle())
            {
                MessageBox.Show(this, "当前程序未内置资源包（可能为非打包版本）。", "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                FolderBrowserDialog dlg = new FolderBrowserDialog();
                dlg.Description = "选择释放目标目录（将还原全部内置工具文件）";
                dlg.SelectedPath = AppDomain.CurrentDomain.BaseDirectory;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string target = dlg.SelectedPath;
                Cursor = Cursors.WaitCursor;
                Application.DoEvents();
                int n = 0;
                try { n = Bundle.Extract(target, m => { }); }
                finally { Cursor = Cursors.Default; }
                MessageBox.Show(this, "解压完成！\n已释放 " + n + " 个文件到：\n" + target, "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Cursor = Cursors.Default;
                MessageBox.Show(this, "解压失败：" + ex.Message, "极域工具箱", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BuildCategoryList()
        {
            categories.Clear();
            HashSet<string> seen = new HashSet<string>();
            foreach (ToolItem t in allTools)
            {
                if (!seen.Contains(t.Category)) { seen.Add(t.Category); categories.Add(t.Category); }
            }
            List<string> ordered = new List<string>();
            string[] prio = new string[] { "推荐工具", "主目录工具", "备用工具", "端口扫描", "我的世界", "Mythland" };
            foreach (string p in prio)
                if (seen.Contains(p)) { ordered.Add(p); seen.Remove(p); }
            List<string> rest = new List<string>(seen);
            rest.Sort(StringComparer.Ordinal);
            ordered.AddRange(rest);
            categories = ordered;
        }

        private void BuildCategoryButtons()
        {
            foreach (CategoryButton cb in catButtons) { cb.Clicked -= null; sidebar.Controls.Remove(cb); }
            catButtons.Clear();
            int y = UI.P(428);
            AddCatButton("全部", "全部", "", ref y);
            foreach (string c in categories)
                AddCatButton(c, c, CategoryTag(c), ref y);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (btnMax != null && WindowState == FormWindowState.Maximized)
                btnMax.ButtonKind = TitleBarButton.Kind.Restore;
            CheckLabConnection();
            Init51LA();
        }

        private WebBrowser web51;

        private void Init51LA()
        {
            try
            {
                if (web51 != null) return;

                SetIeEmulation();
                web51 = new WebBrowser();
                web51.Visible = false;
                web51.ScriptErrorsSuppressed = true;
                Controls.Add(web51);
                string html = "<!DOCTYPE html><html><head><meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">"
                    + "<script>try{var _u=String(navigator.userAgent), _m=_u.match(/Windows NT [\\d.]+/), _os=_m?_m[0]:\"Windows NT 10.0\", _ua=\"Mozilla/5.0 (\"+_os+\"; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36 Edg/120.0.0.0\", _n=navigator; if(Object.defineProperty){Object.defineProperty(_n,\"userAgent\",{get:function(){return _ua;}});Object.defineProperty(_n,\"appVersion\",{get:function(){return \"5.0 (\"+_os+\"; Win64; x64)\";}});Object.defineProperty(_n,\"platform\",{get:function(){return \"Win32\";}});}}catch(e){}</script>"
                    + "<script>!function(p){\"use strict\";!function(t){var s=window,e=document,i=p,c=\"\".concat(\"https:\"===e.location.protocol?\"https://\":\"http://\",\"sdk.51.la/js-sdk-pro.min.js\"),n=e.createElement(\"script\"),r=e.getElementsByTagName(\"script\")[0];n.type=\"text/javascript\",n.setAttribute(\"charset\",\"UTF-8\"),n.async=!0,n.src=c,n.id=\"LA_COLLECT\",i.d=n;var o=function(){s.LA.ids.push(i)};s.LA?s.LA.ids&&o():(s.LA=p,s.LA.ids=[],o()),r.parentNode.insertBefore(n,r)}()}({id:\"3KkEpLxmzacRhipz\",ck:\"3KkEpLxmzacRhipz\",autoTrack:true,hashMode:true,screenRecord:true});</script>"
                    + "<script>!(function(c,i,e,b){var h=i.createElement(\"script\");var f=i.getElementsByTagName(\"script\")[0];h.type=\"text/javascript\";h.crossorigin=true;h.onload=function(){new c[b][\"Monitor\"]().init({id:\"3KlOuZC0Fi3bgsEF\",sendSuspicious:true,sendSpaPv:true});};f.parentNode.insertBefore(h,f);h.src=e;})(window,document,\"https://sdk.51.la/perf/js-sdk-perf.min.js\",\"LingQue\");</script>"
                    + "</head><body></body></html>";
                web51.DocumentText = html;
            }
            catch { }
        }

        private static void SetIeEmulation()
        {
            try
            {
                string exe = AppDomain.CurrentDomain.FriendlyName;
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION"))
                {
                    k.SetValue(exe, 11001, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private void CheckLabConnection()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = LabTelemetry.Probe();
                if (!ok) return;
                if (LabTelemetry.HasChoice()) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        string msg = "已连接实验室环境。\r\n\r\n是否同意将已安装软件名称列表和系统信息" +
                            "（系统版本 / CPU 核心数 / 内存 / 架构 / .NET 版本）发送至实验室服务器？\r\n\r\n" +
                            "不收集：用户名、个人文件、聊天记录、浏览记录、IP 地址等隐私数据。\r\n\r\n" +
                            "选择后将记住，下次启动不再询问（可在「实验室回传」页重新手动发送）。";
                        DialogResult r = MessageBox.Show(msg, "实验室连接",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                        bool agree = (r == DialogResult.Yes);
                        LabTelemetry.SaveChoice(agree);
                        if (agree) LabTelemetry.SendCollectedAsync();
                    }));
                }
                catch { }
            });
        }

        private void SetView(string mode)
        {
            viewMode = mode;
            bool tools = mode == "tools";

            contentPanel.Visible = false;
            if (flow != null) flow.Visible = tools;
            teacherPanel.Visible = mode == "teacher";
            scanPanel.Visible = mode == "scan";
            sysPanel.Visible = mode == "sys";
            dzjsPanel.Visible = mode == "dzjs";
            protectionPanel.Visible = mode == "protection";
            telemetryPanel.Visible = mode == "telemetry";
            if (injectPanel != null) injectPanel.Visible = mode == "inject";
            if (enhancePanel != null) enhancePanel.Visible = mode == "enhance";
            foreach (CategoryButton b in catButtons) b.Selected = (b.Key == currentCategory && tools);
            btnTeacher.Selected = mode == "teacher";
            btnScan.Selected = mode == "scan";
            btnSys.Selected = mode == "sys";
            btnDzjs.Selected = mode == "dzjs";
            btnProtection.Selected = mode == "protection";
            btnTelemetry.Selected = mode == "telemetry";
            if (btnInject != null) btnInject.Selected = mode == "inject";
            if (btnEnhance != null) btnEnhance.Selected = mode == "enhance";
            if (tools) RebuildGrid();
        }

        private void AddCatButton(string text, string key, string tag, ref int y)
        {
            CategoryButton cb = new CategoryButton();
            cb.Text = text;
            cb.TagText = tag;
            cb.Key = key;
            cb.Height = UI.P(36);
            cb.Location = new Point(0, y);
            cb.Width = UI.P(180);
            cb.Selected = (key == currentCategory);
            cb.Clicked += delegate
            {
                currentCategory = cb.Key;
                foreach (CategoryButton b in catButtons) b.Selected = (b.Key == currentCategory);
                SetView("tools");
            };
            catButtons.Add(cb);
            sidebar.Controls.Add(cb);
            y += UI.P(36);
        }

        private string CategoryTag(string cat)
        {
            if (cat == "推荐工具") return "推荐";
            if (cat == "备用工具") return "备用";
            if (cat == "端口扫描") return "教程";
            if (cat == "我的世界") return "游戏";
            if (cat == "Mythland") return "反控";
            return "";
        }

        private void RebuildGrid()
        {
            flow.SuspendLayout();
            while (flow.Controls.Count > 0)
            {
                Control c = flow.Controls[0];
                flow.Controls.RemoveAt(0);
                try { c.Dispose(); } catch { }
            }

            List<ToolItem> shown = new List<ToolItem>();
            string q = searchText.ToLowerInvariant();
            foreach (ToolItem t in allTools)
            {
                if (currentCategory != "全部" && t.Category != currentCategory) continue;
                if (q.Length > 0)
                {
                    string hay = (t.Name + " " + t.Desc).ToLowerInvariant();
                    if (!hay.Contains(q)) continue;
                }
                shown.Add(t);
            }

            string lastCat = null;
            foreach (ToolItem t in shown)
            {
                if (t.Category != lastCat)
                {
                    lastCat = t.Category;
                    int catCount = 0;
                    foreach (ToolItem tt in shown) if (tt.Category == t.Category) catCount++;
                    CategoryHeader head = new CategoryHeader();
                    head.Title = t.Category;
                    head.Count = catCount + " 个工具";
                    head.AutoSize = false;
                    head.Size = new Size(UI.P(860), UI.P(30));
                    head.Margin = new Padding(0, UI.P(8), 0, UI.P(4));
                    flow.Controls.Add(head);
                    flow.SetFlowBreak(head, true);
                }
                ToolCard card = new ToolCard(t);
                card.Margin = new Padding(0, 0, UI.P(14), UI.P(14));
                flow.Controls.Add(card);
            }

            if (shown.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "没有匹配的工具";
                empty.Font = UI.CatFont;
                empty.ForeColor = UI.Muted;
                empty.AutoSize = true;
                empty.Padding = new Padding(UI.P(20), UI.P(40), 0, 0);
                flow.Controls.Add(empty);
            }

            int count = shown.Count;
            lblCount.Text = "共 " + count + " 个工具";
            flow.ResumeLayout(false);

            flow.AutoScrollPosition = new Point(0, 0);
            flow.PerformLayout();
            if (contentPanel != null) contentPanel.PerformLayout();
        }

        private void ResizeFlow()
        {
            if (flow != null) flow.PerformLayout();
            if (contentPanel != null) contentPanel.PerformLayout();
        }

        private void ToggleMaximize()
        {
            if (WindowState == FormWindowState.Maximized)
            {
                WindowState = FormWindowState.Normal;
                if (btnMax != null) btnMax.ButtonKind = TitleBarButton.Kind.Max;
            }
            else
            {
                try { MaximizedBounds = Screen.FromControl(this).WorkingArea; } catch { }
                WindowState = FormWindowState.Maximized;
                if (btnMax != null) btnMax.ButtonKind = TitleBarButton.Kind.Restore;
            }
            LayoutRoot();
        }

        private void LayoutRoot()
        {
            int hdrH = UI.P(58), barH = UI.P(52), ftrH = UI.P(42);
            int cw = Width, ch = Height;
            if (cw < 200 || ch < 120) return;

            if (dragPanel != null) dragPanel.Bounds = new Rectangle(0, 0, cw - UI.P(138), hdrH);
            if (btnMin != null)
            {
                btnMin.Location = new Point(cw - UI.P(138), 0);
                btnMax.Location = new Point(cw - UI.P(92), 0);
                btnClose.Location = new Point(cw - UI.P(46), 0);
            }
            if (bar != null)
            {
                bar.Bounds = new Rectangle(0, hdrH, cw, barH);
                if (bExtract != null)
                {
                    bExtract.Location = new Point(cw - UI.P(24) - UI.P(82) - UI.P(10) - UI.P(72) * 3 - UI.P(10) * 2, UI.P(12));
                    bThanks.Location = new Point(cw - UI.P(24) - UI.P(72) * (5 - 2) - UI.P(10) * (4 - 2), UI.P(12));
                    bIntro.Location = new Point(cw - UI.P(24) - UI.P(72) * (5 - 3) - UI.P(10) * (4 - 3), UI.P(12));
                    bInfo.Location = new Point(cw - UI.P(24) - UI.P(72) * (5 - 4) - UI.P(10) * (4 - 4), UI.P(12));
                }
            }
            if (sidebar != null)
                sidebar.Bounds = new Rectangle(0, hdrH + barH, UI.P(180), ch - hdrH - barH - ftrH);
            if (contentPanel != null)
            {
                contentPanel.Bounds = new Rectangle(UI.P(180), hdrH + barH, cw - UI.P(180), ch - hdrH - barH - ftrH);
                if (flow != null) flow.Bounds = contentPanel.Bounds;
                if (teacherPanel != null) teacherPanel.Bounds = contentPanel.Bounds;
                if (scanPanel != null) scanPanel.Bounds = contentPanel.Bounds;
                if (sysPanel != null) sysPanel.Bounds = contentPanel.Bounds;
                if (dzjsPanel != null) dzjsPanel.Bounds = contentPanel.Bounds;
                if (protectionPanel != null) protectionPanel.Bounds = contentPanel.Bounds;
                if (telemetryPanel != null) telemetryPanel.Bounds = contentPanel.Bounds;
                if (injectPanel != null) injectPanel.Bounds = contentPanel.Bounds;
            }
            if (footer != null)
            {
                footer.Bounds = new Rectangle(0, ch - ftrH, cw, ftrH);
                if (bWeb != null)
                {
                    bWeb.Location = new Point(cw - UI.P(24) - UI.P(86) * 2 - UI.P(10), UI.P(8));
                    bContact.Location = new Point(cw - UI.P(24) - UI.P(86), UI.P(8));
                }
            }
            if (flow != null && contentPanel != null) ResizeFlow();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);

            if (bgImage != null)
            {
                Rectangle rc = e.ClipRectangle;
                using (LinearGradientBrush b = new LinearGradientBrush(
                    new Rectangle(0, 0, Width, Height),
                    Color.FromArgb(175, 6, 8, 12), Color.FromArgb(105, 6, 8, 12), 90f))
                    e.Graphics.FillRectangle(b, rc);
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int HTCLIENT = 1, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12,
                HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15,
                HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (WindowState == FormWindowState.Maximized) return;
                if (m.Result.ToInt32() != HTCLIENT) return;
                int x = (short)(m.LParam.ToInt32() & 0xFFFF);
                int y = (short)((m.LParam.ToInt32() >> 16) & 0xFFFF);
                Point pt = PointToClient(new Point(x, y));
                int edge = UI.P(6);
                if (edge < 4) edge = 4;
                bool left = pt.X < edge, right = pt.X >= Width - edge;
                bool top = pt.Y < edge, bottom = pt.Y >= Height - edge;
                int ht = HTCLIENT;
                if (top && left) ht = HTTOPLEFT;
                else if (top && right) ht = HTTOPRIGHT;
                else if (bottom && left) ht = HTBOTTOMLEFT;
                else if (bottom && right) ht = HTBOTTOMRIGHT;
                else if (left) ht = HTLEFT;
                else if (right) ht = HTRIGHT;
                else if (top) ht = HTTOP;
                else if (bottom) ht = HTBOTTOM;
                if (ht != HTCLIENT) m.Result = new IntPtr(ht);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutRoot();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { if (teacherPage != null) teacherPage.Shutdown(); } catch { }
            try { if (scanPage != null) scanPage.Shutdown(); } catch { }
            try { if (sysPage != null) sysPage.Shutdown(); } catch { }
            try { if (protectionPage != null) protectionPage.Shutdown(); } catch { }
            try { if (enhancePage != null) enhancePage.Shutdown(); } catch { }
            base.OnFormClosing(e);
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch { }
        }

        private ContextMenuStrip BuildContactMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            m.BackColor = UI.Panel;
            m.ForeColor = UI.Text;
            m.Font = UI.F("Microsoft YaHei UI", 9, FontStyle.Regular);
            m.Renderer = new ToolStripProfessionalRenderer(new DarkColorTable());
            m.Padding = new Padding(UI.P(4));

            ToolStripMenuItem miBili = new ToolStripMenuItem("B站主页");
            miBili.Click += delegate { OpenUrl("https://space.bilibili.com/3546739235621793"); };
            ToolStripMenuItem miKs = new ToolStripMenuItem("快手主页");
            miKs.Click += delegate { OpenUrl("https://www.kuaishou.com/profile/3xa88be8mg3z6zq"); };
            ToolStripMenuItem miQq = new ToolStripMenuItem("官方Q群");
            miQq.Click += delegate { OpenUrl("https://qm.qq.com/q/e8mRuHk0I8"); };
            ToolStripMenuItem miMail = new ToolStripMenuItem("邮箱");
            miMail.Click += delegate { OpenUrl("mailto:3838451843@qq.com"); };

            m.Items.Add(miBili);
            m.Items.Add(miKs);
            m.Items.Add(miQq);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(miMail);
            return m;
        }

        private static string FriendlyCategory(string dirName)
        {
            if (dirName == "主目录工具") return "主目录工具";
            string d = dirName.Replace("【", "").Replace("】", "");
            if (d.StartsWith("推荐")) return "推荐工具";
            if (d.StartsWith("备用")) return "备用工具";
            if (d.Contains("端口扫描")) return "端口扫描";
            if (d.Contains("我的世界")) return "我的世界";
            return d;
        }

        private static List<ToolItem> ScanTools()
        {

            if (Bundle.HasBundle())
            {
                List<ToolItem> l = ScanToolsFromBundle();
                if (l.Count > 0) return l;
            }

            List<ToolItem> list = new List<ToolItem>();
            HashSet<string> seen = new HashSet<string>();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string builtin = Path.Combine(baseDir, BuiltinDirName);
            if (Directory.Exists(builtin)) ScanRoot(builtin, list, seen);
            ScanIntentionalDirs(baseDir, list, seen);

            string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JiYuToolbox", BuiltinDirName);
            if (Directory.Exists(fallback)) ScanRoot(fallback, list, seen);
            return list;
        }
    }
}
