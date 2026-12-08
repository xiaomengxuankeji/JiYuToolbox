using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace JiYuToolbox
{
    internal partial class InjectPage : Control
    {
        private Panel topBar, logPanel, footBar;
        private FlowLayoutPanel body;
        private TextBox txtLog;
        private ListBox lstProc;
        private CheckBox chkVeOnly;
        private Label lblTarget, lblStatus;
        private TextBox txtDll, txtApcDll, txtDll2, txtFunc, txtA1, txtA2, txtA3, txtA4;
        private ComboBox cmbModule;
        private List<Panel> cards = new List<Panel>();
        private List<ProcEntry> procs = new List<ProcEntry>();
        private bool refreshing = false;

        private class ProcEntry
        {
            public int Pid;
            public string Name;
            public bool Ve;
            public string Text;
            public override string ToString() { return Text; }
        }

        private static readonly string[] VeNames = {
            "studentmain","gatesrv","masterhelper","dispcaphelper","tdchalk","prochelper64",
            "vemsagent","vemsclntdriver","vemsdiskclient","vemspnpserver","vemsstatus",
            "vemstools","vemsimgtool","offlineuploader","clientsnapshot","watermarkmfc",
            "printerpnpsvc","disableprinter","driverredirect","vemsinfo",
            "fclient","imgclient","winvnc","statushelper","uploader","arpinfo","tdovrset",
            "topdomain","mythware","veclassroom","vesystem"
        };

        public InjectPage()
        {
            BackColor = UI.Bg;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            BuildTop();
            BuildLog();
            BuildFoot();
            BuildBody();
            UpdateTargetInfo();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && !refreshing) RefreshProcs(false);
        }

        private void BuildTop()
        {
            topBar = new Panel();
            topBar.BackColor = UI.Bg;
            Controls.Add(topBar);

            Label t = new Label();
            t.Text = "注入中心";
            t.Font = UI.TitleFont;
            t.ForeColor = UI.Text;
            t.AutoSize = true;
            t.Location = new Point(0, 4);
            topBar.Controls.Add(t);

            Label d = new Label();
            d.Text = "真注入：远程线程 / APC / 远程函数调用 / 远程卸载 / 冻结 / 窗口处置，全部回报真实结果";
            d.Font = UI.HintFont;
            d.ForeColor = UI.Muted;
            d.AutoSize = true;
            d.Location = new Point(0, 34);
            topBar.Controls.Add(d);

            lblStatus = new Label();
            lblStatus.Font = UI.HintFont;
            lblStatus.ForeColor = UI.Green;
            lblStatus.AutoSize = true;
            lblStatus.Text = "就绪";
            topBar.Controls.Add(lblStatus);

            FlatButton b = new FlatButton();
            b.Text = "刷新目标";
            b.Size = new Size(UI.P(86), UI.P(26));
            b.Primary = true;
            b.Clicked += delegate { RefreshProcs(true); };
            topBar.Controls.Add(b);
            topBar.Tag = b;
        }

        private void BuildLog()
        {
            logPanel = new Panel();
            logPanel.BackColor = UI.Panel;
            Controls.Add(logPanel);

            Label t = new Label();
            t.Text = "运行日志";
            t.Font = UI.HintFont;
            t.ForeColor = UI.Muted;
            t.AutoSize = true;
            t.Location = new Point(UI.P(14), UI.P(6));
            logPanel.Controls.Add(t);

            FlatButton c = new FlatButton();
            c.Text = "清空";
            c.Size = new Size(UI.P(56), UI.P(22));
            c.Clicked += delegate { txtLog.Text = ""; };
            c.Tag = "clear";
            logPanel.Controls.Add(c);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = UI.LogBg;
            txtLog.ForeColor = UI.InputText;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = UI.MonoFont;
            logPanel.Controls.Add(txtLog);
        }

        private void BuildFoot()
        {
            footBar = new Panel();
            footBar.BackColor = UI.Bg;
            Controls.Add(footBar);

            Label tip = new Label();
            tip.Text = "提示：注入需要管理员权限；32 位目标自动切换内置助手执行；模块审计可验证注入是否真的落地";
            tip.Font = UI.HintFont;
            tip.ForeColor = UI.Faint;
            tip.AutoSize = true;
            tip.Location = new Point(0, UI.P(8));
            footBar.Controls.Add(tip);
        }

        private void BuildBody()
        {
            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;
            body.BackColor = UI.Bg;
            Controls.Add(body);

            Panel c1 = Card(UI.P(348), "1 · 选择目标进程", "自动识别极域电子教室 / 云桌面进程；注入前自动检测位数、权限与可写性");
            chkVeOnly = new CheckBox();
            chkVeOnly.Text = "只显示极域相关进程";
            chkVeOnly.Font = UI.HintFont;
            chkVeOnly.ForeColor = UI.Muted;
            chkVeOnly.AutoSize = true;
            chkVeOnly.Checked = true;
            chkVeOnly.Location = new Point(UI.P(14), UI.P(62));
            chkVeOnly.CheckedChanged += delegate { RefreshProcs(false); };
            c1.Controls.Add(chkVeOnly);

            lstProc = new ListBox();
            lstProc.Font = UI.HintFont;
            lstProc.BackColor = UI.InputBg;
            lstProc.ForeColor = UI.Text;
            lstProc.BorderStyle = BorderStyle.FixedSingle;
            lstProc.IntegralHeight = false;
            lstProc.Location = new Point(UI.P(14), UI.P(90));
            lstProc.Size = new Size(UI.P(340), UI.P(196));
            lstProc.SelectedIndexChanged += delegate { OnProcChanged(); };
            c1.Controls.Add(lstProc);

            lblTarget = new Label();
            lblTarget.Font = UI.HintFont;
            lblTarget.ForeColor = UI.Muted;
            lblTarget.Location = new Point(UI.P(368), UI.P(90));
            lblTarget.Size = new Size(UI.P(430), UI.P(196));
            c1.Controls.Add(lblTarget);

            FlatButton f1 = Btn("冻结进程", 14, 254, 88, delegate { DoFreeze(); });
            f1.Success = true;
            c1.Controls.Add(f1);
            FlatButton f2 = Btn("恢复进程", 108, 254, 88, delegate { DoResume(); });
            c1.Controls.Add(f2);
            FlatButton f3 = Btn("隐藏窗口", 202, 254, 88, delegate { DoHide(); });
            c1.Controls.Add(f3);
            FlatButton f4 = Btn("关闭窗口", 296, 254, 88, delegate { DoClose(); });
            f4.Danger = true;
            c1.Controls.Add(f4);
            FlatButton f5 = Btn("列出窗口", 390, 254, 88, delegate { DoWindows(); });
            c1.Controls.Add(f5);

            FlatButton q1 = Btn("一键接管本机", 14, 292, 116, delegate { DoAutoChain(); });
            q1.Success = true;
            c1.Controls.Add(q1);
            FlatButton q2 = Btn("一键反制教师端", 140, 292, 128, delegate { DoBossChain(); });
            q2.Danger = true;
            c1.Controls.Add(q2);
            FlatButton q3 = Btn("刷新进程列表", 278, 292, 110, delegate { RefreshProcs(true); });
            c1.Controls.Add(q3);
            cards.Add(c1);

            Panel c2 = Card(UI.P(146), "2 · 标准 DLL 注入", "CreateRemoteThread + LoadLibraryW；完成后自动做模块审计，确认 DLL 是否真的进入目标");
            txtDll = Input(c2, 14, 78, 430, "选择要注入的 DLL 路径…");
            FlatButton b21 = Btn("浏览", 448, 78, 56, delegate { PickDll(true); });
            c2.Controls.Add(b21);
            FlatButton b22 = Btn("注入", 510, 78, 80, delegate { DoInject(); });
            b22.Primary = true;
            c2.Controls.Add(b22);
            FlatButton b23 = Btn("系统 DLL 演示", 596, 78, 118, delegate { DoInjectDemo(); });
            c2.Controls.Add(b23);
            cards.Add(c2);

            Panel c3 = Card(UI.P(132), "3 · APC 隐蔽注入", "QueueUserAPC 排队注入，不新建线程；目标线程进入可警报等待时执行（成功率取决于线程状态）");
            txtApcDll = Input(c3, 14, 78, 430, "选择要注入的 DLL 路径…");
            FlatButton b31 = Btn("浏览", 448, 78, 56, delegate { PickDll(false); });
            c3.Controls.Add(b31);
            FlatButton b32 = Btn("排队注入", 510, 78, 96, delegate { DoApc(); });
            c3.Controls.Add(b32);
            cards.Add(c3);

            Panel c4 = Card(UI.P(216), "4 · 远程线程函数调用", "在目标进程里直接调用任意已加载 DLL 的导出函数，最多 4 个参数；参数写 s:文本 表示远程字符串");
            txtDll2 = Input(c4, 14, 78, 150, "kernel32.dll");
            txtDll2.Text = "kernel32.dll";
            txtFunc = Input(c4, 170, 78, 160, "Sleep");
            txtFunc.Text = "Sleep";
            Label l1 = new Label();
            l1.Text = "DLL 名 / 函数名";
            l1.Font = UI.HintFont;
            l1.ForeColor = UI.Faint;
            l1.AutoSize = true;
            l1.Location = new Point(UI.P(340), UI.P(84));
            c4.Controls.Add(l1);

            txtA1 = Input(c4, 14, 110, 98, "参数1");
            txtA2 = Input(c4, 118, 110, 98, "参数2");
            txtA3 = Input(c4, 222, 110, 98, "参数3");
            txtA4 = Input(c4, 326, 110, 98, "参数4");
            txtA1.Text = "8000";

            FlatButton b41 = Btn("弹窗演示", 14, 146, 92, delegate { DoMsgBoxDemo(); });
            c4.Controls.Add(b41);
            FlatButton b42 = Btn("Sleep 演示", 112, 146, 92, delegate { DoSleepDemo(); });
            c4.Controls.Add(b42);
            FlatButton b43 = Btn("执行调用", 210, 146, 88, delegate { DoCall(); });
            b43.Primary = true;
            c4.Controls.Add(b43);

            Label l2 = new Label();
            l2.Text = "示例：user32.dll / MessageBoxW / s:注入成功 / s:极域工具箱 / 0";
            l2.Font = UI.HintFont;
            l2.ForeColor = UI.Faint;
            l2.AutoSize = true;
            l2.Location = new Point(UI.P(14), UI.P(180));
            c4.Controls.Add(l2);
            cards.Add(c4);

            Panel c5 = Card(UI.P(146), "5 · 模块审计与远程卸载", "枚举目标已加载模块；对选定模块远程调用 FreeLibrary（加载计数 >1 时可能无法真正卸载）");
            cmbModule = new ComboBox();
            cmbModule.Font = UI.HintFont;
            cmbModule.BackColor = UI.InputBg;
            cmbModule.ForeColor = UI.Text;
            cmbModule.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbModule.Location = new Point(UI.P(14), UI.P(78));
            cmbModule.Size = new Size(UI.P(340), UI.P(26));
            c5.Controls.Add(cmbModule);
            FlatButton b51 = Btn("刷新模块", 358, 78, 84, delegate { RefreshModules(); });
            c5.Controls.Add(b51);
            FlatButton b52 = Btn("卸载", 448, 78, 72, delegate { DoUnload(); });
            b52.Danger = true;
            c5.Controls.Add(b52);
            FlatButton b53 = Btn("完整审计", 526, 78, 92, delegate { DoAudit(); });
            c5.Controls.Add(b53);
            cards.Add(c5);

            Panel c6 = Card(UI.P(126), "6 · 结果怎么读", "成功 / 失败 均为真实 API 返回；跨位数自动由 32 位助手执行；失败会带回错误码与原因，不伪装成功");
            Label l3 = new Label();
            l3.Text = "· DLL 注入成功标志：LoadLibraryW 返回非 0 句柄，且模块审计能看到该 DLL\r\n"
                + "· 远程调用成功标志：目标进程中新建线程并返回退出码\r\n"
                + "· 冻结：NtSuspendProcess，进程不退出，可随时恢复";
            l3.Font = UI.HintFont;
            l3.ForeColor = UI.Muted;
            l3.AutoSize = true;
            l3.Location = new Point(UI.P(14), UI.P(60));
            c6.Controls.Add(l3);
            cards.Add(c6);
        }

        private Panel Card(int h, string title, string desc)
        {
            Panel p = new Panel();
            p.BackColor = UI.Panel;
            p.Height = h;
            p.Width = UI.P(640);

            Label t = new Label();
            t.Text = title;
            t.Font = UI.NameFont;
            t.ForeColor = UI.Text;
            t.AutoSize = true;
            t.Location = new Point(UI.P(14), UI.P(8));
            p.Controls.Add(t);

            Label d = new Label();
            d.Text = desc;
            d.Font = UI.HintFont;
            d.ForeColor = UI.Faint;
            d.AutoSize = true;
            d.Location = new Point(UI.P(14), UI.P(36));
            p.Controls.Add(d);

            body.Controls.Add(p);
            return p;
        }

        private FlatButton Btn(string text, int x, int y, int w, EventHandler h)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Size = new Size(UI.P(w), UI.P(26));
            b.Location = new Point(UI.P(x), UI.P(y));
            b.Clicked += h;
            return b;
        }

        private TextBox Input(Panel parent, int x, int y, int w, string hint)
        {
            TextBox t = new TextBox();
            t.Font = UI.HintFont;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = UI.InputBg;
            t.ForeColor = UI.Text;
            t.Location = new Point(UI.P(x), UI.P(y));
            t.Size = new Size(UI.P(w), UI.P(26));
            parent.Controls.Add(t);
            return t;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutAll();
        }

        private void LayoutAll()
        {
            if (topBar == null) return;
            int w = Width, h = Height;
            topBar.SetBounds(0, 0, w, UI.P(60));
            footBar.SetBounds(0, h - UI.P(32), w, UI.P(32));
            int logH = UI.P(132);
            logPanel.SetBounds(0, footBar.Top - logH, w, logH);
            body.SetBounds(0, topBar.Height, w, Math.Max(0, logPanel.Top - topBar.Height - UI.P(4)));
            body.Padding = new Padding(UI.P(14), UI.P(6), UI.P(14), UI.P(6));

            if (topBar.Tag is FlatButton)
            {
                FlatButton b = (FlatButton)topBar.Tag;
                b.Location = new Point(w - b.Width - UI.P(14), UI.P(14));
                lblStatus.Location = new Point(Math.Max(UI.P(10), w - b.Width - UI.P(200)), UI.P(18));
            }
            if (logPanel.Tag is FlatButton)
            {
                FlatButton c = (FlatButton)logPanel.Tag;
                c.Location = new Point(w - c.Width - UI.P(14), UI.P(4));
                txtLog.SetBounds(UI.P(14), UI.P(26), Math.Max(0, w - UI.P(28)), Math.Max(0, logH - UI.P(36)));
            }
            else
            {
                foreach (Control c in logPanel.Controls)
                {
                    if (c is FlatButton)
                    {
                        c.Location = new Point(w - c.Width - UI.P(14), UI.P(4));
                        txtLog.SetBounds(UI.P(14), UI.P(26), Math.Max(0, w - UI.P(28)), Math.Max(0, logH - UI.P(36)));
                        break;
                    }
                }
            }
            int cardW = Math.Max(UI.P(400), body.ClientSize.Width - UI.P(30));
            for (int i = 0; i < cards.Count; i++)
                cards[i].Width = cardW;
        }

        private void RefreshProcs(bool log)
        {
            if (refreshing) return;
            refreshing = true;
            int keep = SelectedPid();
            try
            {
                List<ProcEntry> list = new List<ProcEntry>();
                Process[] all = Process.GetProcesses();
                for (int i = 0; i < all.Length; i++)
                {
                    Process p = all[i];
                    try
                    {
                        string n = p.ProcessName;
                        if (chkVeOnly.Checked && !IsVe(n)) continue;
                        ProcEntry e = new ProcEntry();
                        e.Pid = p.Id;
                        e.Name = n + ".exe";
                        e.Ve = IsVe(n);
                        long mem = 0;
                        try { mem = p.WorkingSet64 / 1024; } catch { }
                        e.Text = e.Name + "    PID " + p.Id + "    " + (mem > 0 ? (mem / 1024) + " MB" : "");
                        list.Add(e);
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
                list.Sort(delegate(ProcEntry a, ProcEntry b)
                {
                    if (a.Ve != b.Ve) return a.Ve ? -1 : 1;
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });
                procs = list;
                lstProc.BeginUpdate();
                lstProc.Items.Clear();
                for (int i = 0; i < list.Count; i++) lstProc.Items.Add(list[i]);
                if (keep > 0)
                {
                    for (int i = 0; i < list.Count; i++)
                        if (list[i].Pid == keep) { lstProc.SelectedIndex = i; break; }
                }
                lstProc.EndUpdate();
                lblStatus.Text = "已扫描 " + list.Count + " 个进程";
                lblStatus.ForeColor = UI.Green;
                if (log) Append("已刷新进程列表，共 " + list.Count + " 个" + (chkVeOnly.Checked ? "（仅极域相关）" : ""));
            }
            catch (Exception ex) { Append("扫描进程失败：" + ex.Message); }
            finally { refreshing = false; }
            OnProcChanged();
        }

        private static bool IsVe(string name)
        {
            string n = name.ToLowerInvariant();
            for (int i = 0; i < VeNames.Length; i++)
                if (n.IndexOf(VeNames[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        private int SelectedPid()
        {
            if (lstProc == null) return 0;
            ProcEntry e = lstProc.SelectedItem as ProcEntry;
            return e == null ? 0 : e.Pid;
        }

        private void OnProcChanged()
        {
            UpdateTargetInfo();
            RefreshModules();
        }
    }
}
