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
    internal partial class EnhancePage : Control
    {
        private Panel topBar, footBar;
        private FlowLayoutPanel body;
        private TextBox txtLog;
        private Label lblTitle, lblNote, lblLogTitle;
        private readonly int topH = UI.P(58), footH = UI.P(36), logH = UI.P(120);

        private FlatButton btnShutdown, btnMask, btnForcer, btnForcerMode;
        private FlatButton btnSweep, btnSweepLoop, btnUnlock, btnBoss, btnTakeover, btnResumeAll, btnSvcStop, btnSvcRestore;
        private FlatButton btnShield, btnTop, btnHotkey, btnKillAssistant, btnPwdCalc, btnBattle, btnBattleRestore, btnBlock;
        private Label stShutdown, stMask, stForcer, stSweep, stUnlock, stBoss, stSvc;
        private FlatButton btnFingerprint, btnBackup, btnRestoreCfg, btnScanStart, btnCleanStart;
        private FlatButton btnSniff, btnFirewall, btnDriver, btnUninstall, btnMsg, btnOpen;
        private Label stShield, stTop, stHotkey, stAssistant, stBattle;
        private Label stFingerprint, stConfig, stStartup, stSniff, stUninstall, stMsg;
        private bool maskOn, shutdownOn, forcerOn, sweepLoopOn, shieldOn, topOn, hotkeyOn, blockOn;
        private bool sniffOn, firewallOn, driverOn, msgBlockOn, openBlockOn;

        public EnhancePage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            Build();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        public void Shutdown()
        {
            try { ScreenMask.Stop(); } catch { }
            try { ShutdownGuard.Stop(); } catch { }
            try { WindowForcer.Stop(); } catch { }
            try { JiYuWindowSweeper.StopLoop(); } catch { }
            try { HotkeyHub.Stop(); } catch { }
            try { ProcCtl.StopWatch(); } catch { }
            try { JiYuSniffer.Stop(); } catch { }
            try { WinDivertHook.Stop(); } catch { }
        }

        private void AppendLog(string msg)
        {
            if (IsDisposed) return;
            string ts = DateTime.Now.ToString("HH:mm:ss");
            try { BeginInvoke(new Action(delegate() { if (txtLog != null && !txtLog.IsDisposed) txtLog.AppendText("[" + ts + "] " + msg + "\r\n"); })); } catch { }
        }

        private Panel MakeCard()
        {
            EnhanceCard p = new EnhanceCard();
            p.Height = UI.P(132);
            p.Margin = new Padding(0, 0, 0, UI.P(8));
            return p;
        }

        private FlatButton AddToggleCard(string title, string desc, string startText, EventHandler onClick, out Label status)
        {
            Panel card = MakeCard();
            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(10));
            lbl.AutoSize = true;
            card.Controls.Add(lbl);

            Label d = new Label();
            d.Text = desc;
            d.Font = UI.SubFont;
            d.ForeColor = UI.Muted;
            d.Location = new Point(UI.P(14), UI.P(36));
            d.AutoSize = false;
            d.Size = new Size(UI.P(700), UI.P(36));
            card.Controls.Add(d);

            FlatButton b = new FlatButton();
            b.Text = startText;
            b.Primary = true;
            b.Size = new Size(UI.P(120), UI.P(32));
            b.Location = new Point(UI.P(14), UI.P(80));
            b.Clicked += onClick;
            card.Controls.Add(b);

            Label s = new Label();
            s.Text = "未开启";
            s.Font = UI.SubFont;
            s.ForeColor = UI.Muted;
            s.Location = new Point(UI.P(146), UI.P(87));
            s.AutoSize = true;
            card.Controls.Add(s);
            status = s;

            body.Controls.Add(card);
            return b;
        }

        private Panel AddActionCard(string title, string desc, out Label status)
        {
            Panel card = MakeCard();
            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = UI.NameFont;
            lbl.ForeColor = UI.Text;
            lbl.Location = new Point(UI.P(14), UI.P(10));
            lbl.AutoSize = true;
            card.Controls.Add(lbl);

            Label d = new Label();
            d.Text = desc;
            d.Font = UI.SubFont;
            d.ForeColor = UI.Muted;
            d.Location = new Point(UI.P(14), UI.P(36));
            d.AutoSize = false;
            d.Size = new Size(UI.P(700), UI.P(36));
            card.Controls.Add(d);

            Label s = new Label();
            s.Text = "就绪";
            s.Font = UI.SubFont;
            s.ForeColor = UI.Muted;
            s.AutoSize = true;
            s.Location = new Point(UI.P(254), UI.P(87));
            card.Controls.Add(s);
            status = s;

            body.Controls.Add(card);
            return card;
        }

        private FlatButton AddCardButton(Panel card, string text, int x, EventHandler h, bool danger)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Danger = danger;
            b.Primary = !danger;
            b.Size = new Size(UI.P(110), UI.P(32));
            b.Location = new Point(UI.P(x), UI.P(80));
            b.Clicked += h;
            card.Controls.Add(b);
            return b;
        }

        private void Build()
        {
            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            topBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                Graphics pg = pe.Graphics;
                pg.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle tr = topBar.ClientRectangle;
                using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, tr.Width), Math.Max(1, tr.Height)), UI.Panel, UI.HeaderBg, 90f))
                    pg.FillRectangle(lb, tr);
                using (Pen p = new Pen(UI.LineSoft)) pg.DrawLine(p, 0, tr.Height - 1, tr.Width, tr.Height - 1);
                int aw = Math.Max(1, UI.P(180));
                using (LinearGradientBrush ab = new LinearGradientBrush(new Rectangle(0, tr.Height - UI.P(2), aw, Math.Max(1, UI.P(2))), UI.Accent, Color.FromArgb(0, UI.Accent), 0f))
                    pg.FillRectangle(ab, new Rectangle(0, tr.Height - UI.P(2), aw, Math.Max(1, UI.P(2))));
            };
            Controls.Add(topBar);

            lblTitle = new Label();
            lblTitle.Text = "增强中心";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Text;
            lblTitle.AutoSize = true;
            topBar.Controls.Add(lblTitle);

            lblNote = new Label();
            lblNote.Text = "拦截关机 · 截屏伪装 · 强制窗口化 · 窗口清场 · 锁屏解除 · 注入反制 · 服务封停";
            lblNote.Font = UI.SubFont;
            lblNote.ForeColor = UI.Muted;
            lblNote.AutoSize = true;
            lblNote.Location = new Point(UI.P(140), UI.P(22));
            topBar.Controls.Add(lblNote);

            body = new FlowLayoutPanel();
            body.FlowDirection = FlowDirection.TopDown;
            body.WrapContents = false;
            body.AutoScroll = true;
            body.BackColor = UI.Bg;
            body.Padding = new Padding(UI.P(18), UI.P(16), UI.P(18), UI.P(8));
            Controls.Add(body);

            btnShutdown = AddToggleCard("拦截关机 / 重启",
                "屏蔽系统关机消息（WM_QUERYENDSESSION），并自动结束极域安装目录下的 Shutdown.exe，防止教师端远程关机/重启。",
                "开启拦截", delegate { ToggleShutdown(); }, out stShutdown);

            btnMask = AddToggleCard("截屏伪装（假桌面）",
                "在桌面最上层铺一张仿 Windows 桌面，教师端截屏/屏幕监控只能看到这张假画面。Ctrl+Alt+Q 可快速退出。",
                "开启伪装", delegate { ToggleMask(); }, out stMask);

            btnForcer = AddToggleCard("强制窗口化",
                "把覆盖整块屏幕的全屏窗口改成窗口模式；默认只处理极域学生端窗口，可切换为处理全部全屏程序。",
                "开启窗口化", delegate { ToggleForcer(); }, out stForcer);

            Panel forcerCard = (Panel)body.Controls[body.Controls.Count - 1];
            btnForcerMode = new FlatButton();
            btnForcerMode.Text = WindowForcer.OnlyJiYu ? "模式：仅极域" : "模式：全部程序";
            btnForcerMode.Size = new Size(UI.P(128), UI.P(32));
            btnForcerMode.Location = new Point(UI.P(146), UI.P(80));
            btnForcerMode.Clicked += delegate
            {
                WindowForcer.OnlyJiYu = !WindowForcer.OnlyJiYu;
                btnForcerMode.Text = WindowForcer.OnlyJiYu ? "模式：仅极域" : "模式：全部程序";
                if (forcerOn) { WindowForcer.Stop(); WindowForcer.Start(AppendLog); }
                AppendLog("[窗口化] 模式切换为：" + (WindowForcer.OnlyJiYu ? "仅极域进程" : "全部全屏程序"));
            };
            forcerCard.Controls.Add(btnForcerMode);
            stForcer.Location = new Point(UI.P(286), UI.P(87));

            Panel pc = MakeCard();
            Label t4 = new Label();
            t4.Text = "极域进程控制";
            t4.Font = UI.NameFont;
            t4.ForeColor = UI.Text;
            t4.Location = new Point(UI.P(14), UI.P(10));
            t4.AutoSize = true;
            pc.Controls.Add(t4);
            Label d4 = new Label();
            d4.Text = "挂起后极域学生端暂停响应（不上报、不截屏、不锁屏），恢复后继续；强杀会退出学生端。";
            d4.Font = UI.SubFont;
            d4.ForeColor = UI.Muted;
            d4.Location = new Point(UI.P(14), UI.P(36));
            d4.AutoSize = false;
            d4.Size = new Size(UI.P(700), UI.P(36));
            pc.Controls.Add(d4);

            FlatButton bSus = new FlatButton();
            bSus.Text = "挂起极域";
            bSus.Primary = true;
            bSus.Size = new Size(UI.P(104), UI.P(32));
            bSus.Location = new Point(UI.P(14), UI.P(80));
            bSus.Clicked += delegate { ProcCtl.SuspendJiYu(AppendLog); };
            pc.Controls.Add(bSus);

            FlatButton bRes = new FlatButton();
            bRes.Text = "恢复极域";
            bRes.Size = new Size(UI.P(104), UI.P(32));
            bRes.Location = new Point(UI.P(126), UI.P(80));
            bRes.Clicked += delegate { ProcCtl.ResumeJiYu(AppendLog); };
            pc.Controls.Add(bRes);

            FlatButton bKill = new FlatButton();
            bKill.Text = "强杀极域";
            bKill.Size = new Size(UI.P(104), UI.P(32));
            bKill.Location = new Point(UI.P(238), UI.P(80));
            bKill.Clicked += delegate { ProcCtl.KillJiYu(AppendLog); };
            pc.Controls.Add(bKill);
            body.Controls.Add(pc);

            Panel c5 = AddActionCard("极域窗口清场",
                "枚举极域全部顶层窗口并隐藏/关闭；广播窗口、锁屏窗口、工具栏一出现就被清掉。",
                out stSweep);
            stSweep.Location = new Point(UI.P(254), UI.P(87));
            btnSweep = AddCardButton(c5, "立即清场", 14, delegate { SweepOnce(); }, false);
            btnSweepLoop = AddCardButton(c5, "持续清场", 132, delegate { ToggleSweepLoop(); }, false);

            Panel c6 = AddActionCard("锁屏 / 黑屏解除",
                "强制解除系统键鼠阻断（BlockInput），并隐藏极域锁屏全屏窗口，立即恢复桌面操作。",
                out stUnlock);
            stUnlock.Location = new Point(UI.P(132), UI.P(87));
            btnUnlock = AddCardButton(c6, "立即解除", 14, delegate { DoUnlock(); }, false);

            Panel c7 = AddActionCard("注入级反制（注入中心联动）",
                "对极域进程执行反制：隐藏窗口 + 冻结进程；接管会额外解除限制窗口并做模块审计。",
                out stBoss);
            stBoss.Location = new Point(UI.P(368), UI.P(87));
            btnBoss = AddCardButton(c7, "一键反制", 14, delegate { BossAll(); }, true);
            btnTakeover = AddCardButton(c7, "一键接管", 132, delegate { AutoAll(); }, false);
            btnResumeAll = AddCardButton(c7, "恢复进程", 250, delegate { ResumeAll(); }, false);

            Panel c8 = AddActionCard("极域服务封停",
                "扫描并停止极域相关服务（Mythware / TopDomain / JiYu 等），阻止自启动与重连，可一键恢复。",
                out stSvc);
            stSvc.Location = new Point(UI.P(254), UI.P(87));
            btnSvcStop = AddCardButton(c8, "停止服务", 14, delegate { StopServices(); }, true);
            btnSvcRestore = AddCardButton(c8, "恢复服务", 132, delegate { RestoreServices(); }, false);

            Panel c9 = AddActionCard("防截屏隐身",
                "对本工具箱窗口设置 WDA_EXCLUDEFROMCAPTURE，教师端录屏/截屏里看不到本窗口（Win10 2004+ 生效）。",
                out stShield);
            stShield.Location = new Point(UI.P(132), UI.P(87));
            btnShield = AddCardButton(c9, "开启隐身", 14, delegate { ToggleShield(); }, false);

            Panel c10 = AddActionCard("窗口置顶 / 全局快捷键",
                "置顶后不被黑屏窗口遮挡；快捷键 Alt+W 最小化焦点窗口、Alt+C 结束焦点进程、Alt+B 唤回本程序。",
                out stHotkey);
            stHotkey.Location = new Point(UI.P(254), UI.P(87));
            btnTop = AddCardButton(c10, "窗口置顶", 14, delegate { ToggleTop(); }, false);
            btnHotkey = AddCardButton(c10, "快捷键", 132, delegate { ToggleHotkey(); }, false);
            stTop = new Label();
            stTop.Text = "";
            stTop.Font = UI.SubFont;
            stTop.ForeColor = UI.Muted;
            stTop.AutoSize = true;
            stTop.Location = new Point(UI.P(380), UI.P(87));
            c10.Controls.Add(stTop);

            Panel c11 = AddActionCard("学生机房管理助手",
                "识别并结束“学生机房管理助手”进程；动态密码可计算机房助手的临时密码。",
                out stAssistant);
            stAssistant.Location = new Point(UI.P(254), UI.P(87));
            btnKillAssistant = AddCardButton(c11, "杀助手进程", 14, delegate { KillAssistant(); }, true);
            btnPwdCalc = AddCardButton(c11, "动态密码", 132, delegate { ShowPasswordCalc(); }, false);

            Panel c12 = AddActionCard("一键掀桌 / 阻断重连",
                "掀桌 = 挂起极域 + 清空窗口 + 解除键鼠锁；阻断重连 = 新出现的极域进程立刻结束。",
                out stBattle);
            stBattle.Location = new Point(UI.P(380), UI.P(87));
            btnBattle = AddCardButton(c12, "一键掀桌", 14, delegate { Battle(); }, true);
            btnBattleRestore = AddCardButton(c12, "一键还原", 132, delegate { BattleRestore(); }, false);
            btnBlock = AddCardButton(c12, "阻断重连", 250, delegate { ToggleBlock(); }, false);

            Panel c13 = AddActionCard("极域指纹识别",
                "扫描本机极域进程与安装目录，读取主程序版本、架构与网络过滤驱动，判断该用哪套协议。",
                out stFingerprint);
            stFingerprint.Location = new Point(UI.P(132), UI.P(87));
            btnFingerprint = AddCardButton(c13, "识别极域", 14, delegate { ScanFingerprint(); }, false);

            Panel c14 = AddActionCard("极域配置备份 / 还原",
                "导出 TopDomain / Mythware 注册表配置到 .reg，改坏了可一键还原（需管理员权限）。",
                out stConfig);
            stConfig.Location = new Point(UI.P(254), UI.P(87));
            btnBackup = AddCardButton(c14, "备份配置", 14, delegate { BackupConfig(); }, false);
            btnRestoreCfg = AddCardButton(c14, "还原配置", 132, delegate { RestoreConfig(); }, false);

            Panel c15 = AddActionCard("极域自启项清理",
                "扫描 Run / RunOnce 中指向极域的启动项，清理前自动备份注册表，防止重连与自启。",
                out stStartup);
            stStartup.Location = new Point(UI.P(254), UI.P(87));
            btnScanStart = AddCardButton(c15, "扫描自启", 14, delegate { ScanStartup(); }, false);
            btnCleanStart = AddCardButton(c15, "清理自启", 132, delegate { CleanStartup(); }, true);

            Panel c16 = AddActionCard("信道监听 / 命令防火墙",
                "监听极域组播识别教师端；开启防火墙后自动反制关机/锁屏。驱动钩子用 WinDivert 在内核层直接丢弃危险命令包。",
                out stSniff);
            stSniff.Location = new Point(UI.P(368), UI.P(87));
            btnSniff = AddCardButton(c16, "开始监听", 14, delegate { ToggleSniff(); }, false);
            btnFirewall = AddCardButton(c16, "命令防火墙", 132, delegate { ToggleFirewall(); }, true);
            btnDriver = AddCardButton(c16, "驱动钩子", 250, delegate { ToggleDriver(); }, true);

            Panel c17 = AddActionCard("极域卸载（不可逆）",
                "停止并删除 mythware / topdomain / jiyu / veclassroom / vems 服务，清自启、杀进程。安装文件保留，重装极域可恢复。",
                out stUninstall);
            stUninstall.Location = new Point(UI.P(132), UI.P(87));
            btnUninstall = AddCardButton(c17, "卸载极域服务", 14, delegate { UninstallJiYu(); }, true);

            Panel c18 = AddActionCard("公告 / 网页 / 程序屏蔽",
                "驱动钩子开启后生效：丢掉公告、打开网页/文件、运行程序、文件限制这几类命令，学生端收不到。",
                out stMsg);
            stMsg.Location = new Point(UI.P(254), UI.P(87));
            btnMsg = AddCardButton(c18, "屏蔽公告", 14, delegate { ToggleMsgBlock(); }, false);
            btnOpen = AddCardButton(c18, "屏蔽网页/程序", 132, delegate { ToggleOpenBlock(); }, false);

            lblLogTitle = new Label();
            lblLogTitle.Text = "运行日志";
            lblLogTitle.Font = UI.CatFontBold;
            lblLogTitle.ForeColor = UI.Text;
            lblLogTitle.AutoSize = true;
            lblLogTitle.Location = new Point(UI.P(18), Height - logH - footH - UI.P(8));
            Controls.Add(lblLogTitle);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = UI.LogBg;
            txtLog.ForeColor = UI.InputText;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = UI.MonoFont;
            txtLog.Location = new Point(UI.P(18), Height - logH - footH + UI.P(12));
            txtLog.Size = new Size(Width - UI.P(36), logH - UI.P(26));
            Controls.Add(txtLog);

            footBar = new Panel();
            footBar.BackColor = UI.HeaderBg;
            footBar.Bounds = new Rectangle(0, Height - footH, Width, footH);
            Controls.Add(footBar);
            Label decl = new Label();
            decl.Text = "增强中心用于课堂环境自保与测试 · 请勿用于非法用途";
            decl.Font = UI.SubFont;
            decl.ForeColor = UI.Muted;
            decl.Location = new Point(UI.P(18), UI.P(11));
            decl.AutoSize = true;
            footBar.Controls.Add(decl);
        }

        private void ToggleShutdown()
        {
            try
            {
                if (!shutdownOn) { ShutdownGuard.Start(AppendLog); shutdownOn = true; }
                else { ShutdownGuard.Stop(); shutdownOn = false; }
            }
            catch (Exception e) { AppendLog("[拦截关机] 操作失败：" + e.Message); }
            btnShutdown.Text = shutdownOn ? "关闭拦截" : "开启拦截";
            stShutdown.Text = shutdownOn ? "已开启" : "未开启";
            stShutdown.ForeColor = shutdownOn ? UI.Green : UI.Muted;
        }

        private void ToggleMask()
        {
            try
            {
                if (!maskOn) { ScreenMask.Start(AppendLog); maskOn = true; }
                else { ScreenMask.Stop(); maskOn = false; }
            }
            catch (Exception e) { AppendLog("[截屏伪装] 操作失败：" + e.Message); }
            btnMask.Text = maskOn ? "关闭伪装" : "开启伪装";
            stMask.Text = maskOn ? "伪装中（Ctrl+Alt+Q 退出）" : "未开启";
            stMask.ForeColor = maskOn ? UI.Amber : UI.Muted;
        }

        private void ToggleForcer()
        {
            try
            {
                if (!forcerOn) { WindowForcer.Start(AppendLog); forcerOn = true; }
                else { WindowForcer.Stop(); forcerOn = false; }
            }
            catch (Exception e) { AppendLog("[窗口化] 操作失败：" + e.Message); }
            btnForcer.Text = forcerOn ? "关闭窗口化" : "开启窗口化";
            stForcer.Text = forcerOn ? "运行中" : "未开启";
            stForcer.ForeColor = forcerOn ? UI.Green : UI.Muted;
        }

        private void SweepOnce()
        {
            try
            {
                AppendLog("[清场] " + JiYuWindowSweeper.SweepOnce(true));
                stSweep.Text = "已执行一次清场";
                stSweep.ForeColor = UI.Green;
            }
            catch (Exception e) { AppendLog("[清场] 失败：" + e.Message); }
        }

        private void ToggleSweepLoop()
        {
            try
            {
                if (!sweepLoopOn)
                {
                    JiYuWindowSweeper.StartLoop(AppendLog);
                    sweepLoopOn = true;
                    btnSweepLoop.Text = "停止清场";
                    stSweep.Text = "持续清场中";
                    stSweep.ForeColor = UI.Green;
                }
                else
                {
                    JiYuWindowSweeper.StopLoop();
                    sweepLoopOn = false;
                    btnSweepLoop.Text = "持续清场";
                    stSweep.Text = "已停止";
                    stSweep.ForeColor = UI.Muted;
                }
            }
            catch (Exception e) { AppendLog("[清场] 操作失败：" + e.Message); }
        }
    }
}
