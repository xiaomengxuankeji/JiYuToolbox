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
        private void DoUnlock()
        {
            try
            {
                AppendLog("[解锁] " + LockBreaker.Release());
                stUnlock.Text = "已解除";
                stUnlock.ForeColor = UI.Green;
            }
            catch (Exception e) { AppendLog("[解锁] 失败：" + e.Message); }
        }

        private void BossAll()
        {
            int n = 0;
            foreach (Process p in ProcCtl.Targets())
            {
                string r = InjectCore.Execute(new string[] { "boss", p.Id.ToString() });
                AppendLog("[反制] " + p.ProcessName + " (" + p.Id + ")：" + FirstLine(r));
                n++;
            }
            AppendLog("[反制] 完成，共处理 " + n + " 个极域进程");
            stBoss.Text = "已反制 " + n + " 个";
            stBoss.ForeColor = n > 0 ? UI.Amber : UI.Muted;
        }

        private void AutoAll()
        {
            int n = 0;
            foreach (Process p in ProcCtl.Targets())
            {
                string r = InjectCore.Execute(new string[] { "auto", p.Id.ToString() });
                AppendLog("[接管] " + p.ProcessName + " (" + p.Id + ")：" + FirstLine(r));
                n++;
            }
            AppendLog("[接管] 完成，共处理 " + n + " 个极域进程");
            stBoss.Text = "已接管 " + n + " 个";
            stBoss.ForeColor = n > 0 ? UI.Green : UI.Muted;
        }

        private void ResumeAll()
        {
            int n = 0;
            foreach (Process p in ProcCtl.Targets())
            {
                string r = InjectCore.Execute(new string[] { "resume", p.Id.ToString() });
                AppendLog("[恢复] " + p.ProcessName + " (" + p.Id + ")：" + FirstLine(r));
                n++;
            }
            AppendLog("[恢复] 完成，共恢复 " + n + " 个极域进程");
            stBoss.Text = "已恢复 " + n + " 个";
            stBoss.ForeColor = n > 0 ? UI.Green : UI.Muted;
        }

        private void StopServices()
        {
            string r = JiYuServiceCtl.StopAll(AppendLog);
            stSvc.Text = r;
            stSvc.ForeColor = UI.Amber;
        }

        private void RestoreServices()
        {
            string r = JiYuServiceCtl.RestoreAll(AppendLog);
            stSvc.Text = r;
            stSvc.ForeColor = UI.Green;
        }

        private static string FirstLine(string s)
        {
            if (s == null) return "";
            int i = s.IndexOf('\n');
            return i < 0 ? s.Trim() : s.Substring(0, i).Trim();
        }

        private void ToggleShield()
        {
            Form f = FindForm();
            if (!shieldOn)
            {
                bool ok = CaptureShield.Apply(f);
                shieldOn = ok;
                btnShield.Text = ok ? "关闭隐身" : "开启隐身";
                stShield.Text = ok ? "隐身中" : "设置失败（系统版本过低）";
                stShield.ForeColor = ok ? UI.Green : UI.Red;
                AppendLog("[隐身] " + (ok ? "已对主窗口开启防截屏（WDA_EXCLUDEFROMCAPTURE）" : "设置失败，需要 Win10 2004 及以上"));
            }
            else
            {
                CaptureShield.Clear(f);
                shieldOn = false;
                btnShield.Text = "开启隐身";
                stShield.Text = "已关闭";
                stShield.ForeColor = UI.Muted;
                AppendLog("[隐身] 已关闭防截屏");
            }
        }

        private void ToggleTop()
        {
            Form f = FindForm();
            if (f == null) return;
            topOn = !topOn;
            f.TopMost = topOn;
            btnTop.Text = topOn ? "取消置顶" : "窗口置顶";
            stTop.Text = topOn ? "已置顶" : "";
            stTop.ForeColor = topOn ? UI.Green : UI.Muted;
            AppendLog("[置顶] " + (topOn ? "窗口已置顶" : "已取消置顶"));
        }

        private void ToggleHotkey()
        {
            if (!hotkeyOn)
            {
                bool ok = HotkeyHub.Start(AppendLog);
                hotkeyOn = ok;
                btnHotkey.Text = ok ? "关闭快捷键" : "快捷键";
                stHotkey.Text = ok ? "Alt+W / Alt+C / Alt+B 已启用" : "注册失败";
                stHotkey.ForeColor = ok ? UI.Green : UI.Red;
            }
            else
            {
                HotkeyHub.Stop();
                hotkeyOn = false;
                btnHotkey.Text = "快捷键";
                stHotkey.Text = "已关闭";
                stHotkey.ForeColor = UI.Muted;
            }
        }

        private void KillAssistant()
        {
            int n = AssistantKiller.Kill(AppendLog);
            stAssistant.Text = n > 0 ? "已结束 " + n + " 个" : "未发现助手进程";
            stAssistant.ForeColor = n > 0 ? UI.Green : UI.Muted;
        }

        private void ShowPasswordCalc()
        {
            try
            {
                using (PasswordCalcForm dlg = new PasswordCalcForm())
                    dlg.ShowDialog(FindForm());
            }
            catch (Exception e) { AppendLog("[密码] 打开计算器失败：" + e.Message); }
        }

        private void Battle()
        {
            AppendLog("=== 一键掀桌 ===");
            ProcCtl.SuspendJiYu(AppendLog);
            AppendLog("[掀桌] " + JiYuWindowSweeper.SweepOnce(true));
            AppendLog("[掀桌] " + LockBreaker.Release());
            Form f = FindForm();
            if (f != null) { f.TopMost = true; topOn = true; btnTop.Text = "取消置顶"; stTop.Text = "已置顶"; stTop.ForeColor = UI.Green; }
            stBattle.Text = "已掀桌";
            stBattle.ForeColor = UI.Amber;
            AppendLog("=== 掀桌完成，极域已挂起，可用“一键还原”恢复 ===");
        }

        private void BattleRestore()
        {
            AppendLog("=== 一键还原 ===");
            ProcCtl.ResumeJiYu(AppendLog);
            if (sweepLoopOn) { JiYuWindowSweeper.StopLoop(); sweepLoopOn = false; btnSweepLoop.Text = "持续清场"; }
            stBattle.Text = "已还原";
            stBattle.ForeColor = UI.Green;
        }

        private void ToggleBlock()
        {
            if (!blockOn)
            {
                ProcCtl.StartWatch(AppendLog);
                blockOn = true;
                btnBlock.Text = "停止阻断";
                stBattle.Text = "阻断重连中";
                stBattle.ForeColor = UI.Red;
            }
            else
            {
                ProcCtl.StopWatch();
                blockOn = false;
                btnBlock.Text = "阻断重连";
                stBattle.Text = "已停止阻断";
                stBattle.ForeColor = UI.Muted;
            }
        }

        private void ScanFingerprint()
        {
            try
            {
                AppendLog(JiYuFingerprint.Scan());
                stFingerprint.Text = "已识别，详见日志";
                stFingerprint.ForeColor = UI.Green;
            }
            catch (Exception e) { AppendLog("[指纹] 失败：" + e.Message); }
        }

        private void BackupConfig()
        {
            try
            {
                string f = JiYuConfig.Backup(AppendLog);
                stConfig.Text = f != null ? "已备份" : "备份失败";
                stConfig.ForeColor = f != null ? UI.Green : UI.Red;
            }
            catch (Exception e) { AppendLog("[配置] 备份失败：" + e.Message); }
        }

        private void RestoreConfig()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "选择极域配置备份 .reg";
                d.Filter = "注册表备份 (*.reg)|*.reg|所有文件 (*.*)|*.*";
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    JiYuConfig.Restore(d.FileName, AppendLog);
                    stConfig.Text = "已还原";
                    stConfig.ForeColor = UI.Green;
                }
                catch (Exception e) { AppendLog("[配置] 还原失败：" + e.Message); }
            }
        }

        private void ScanStartup()
        {
            try
            {
                string r = StartupCleaner.Scan();
                AppendLog("[自启] " + r);
                stStartup.Text = "扫描完成，详见日志";
                stStartup.ForeColor = UI.Green;
            }
            catch (Exception e) { AppendLog("[自启] 扫描失败：" + e.Message); }
        }

        private void CleanStartup()
        {
            try
            {
                int n = StartupCleaner.Clean(AppendLog);
                stStartup.Text = n > 0 ? "已清理 " + n + " 项" : "无可清理项";
                stStartup.ForeColor = n > 0 ? UI.Green : UI.Muted;
            }
            catch (Exception e) { AppendLog("[自启] 清理失败：" + e.Message); }
        }

        private void ToggleSniff()
        {
            try
            {
                if (!sniffOn)
                {
                    JiYuSniffer.Start(AppendLog);
                    sniffOn = true;
                    btnSniff.Text = "停止监听";
                    stSniff.Text = "监听中";
                    stSniff.ForeColor = UI.Green;
                }
                else
                {
                    JiYuSniffer.Stop();
                    sniffOn = false;
                    btnSniff.Text = "开始监听";
                    stSniff.Text = "已停止";
                    stSniff.ForeColor = UI.Muted;
                }
            }
            catch (Exception e) { AppendLog("[监听] 操作失败：" + e.Message); }
        }

        private void ToggleFirewall()
        {
            firewallOn = !firewallOn;
            JiYuSniffer.Firewall = firewallOn;
            btnFirewall.Text = firewallOn ? "防火墙开启" : "命令防火墙";
            AppendLog("[防火墙] " + (firewallOn ? "已开启：检测到关机/重启/锁屏命令自动反制" : "已关闭"));
            stSniff.Text = firewallOn ? "防火墙已开启" : (sniffOn ? "监听中" : "已停止");
            stSniff.ForeColor = firewallOn ? UI.Amber : (sniffOn ? UI.Green : UI.Muted);
        }

        private void ToggleDriver()
        {
            try
            {
                if (!driverOn)
                {
                    bool ok = WinDivertHook.Start(AppendLog);
                    driverOn = ok;
                    btnDriver.Text = ok ? "关闭钩子" : "驱动钩子";
                    if (ok) AppendLog("[钩子] 驱动级钩子已启动；再开启“命令防火墙”后生效");
                    stSniff.Text = ok ? "驱动钩子运行中" : "驱动钩子启动失败";
                    stSniff.ForeColor = ok ? UI.Amber : UI.Red;
                }
                else
                {
                    WinDivertHook.Stop();
                    driverOn = false;
                    btnDriver.Text = "驱动钩子";
                    stSniff.Text = "驱动钩子已关闭";
                    stSniff.ForeColor = UI.Muted;
                }
            }
            catch (Exception e) { AppendLog("[钩子] 操作失败：" + e.Message); }
        }

        private void UninstallJiYu()
        {
            if (MessageBox.Show(FindForm(),
                "确定要停止并删除本机全部极域服务？\r\n\r\n这会让学生端彻底离线，只能重装极域才能恢复。\r\n安装文件不会删除。",
                "高危操作", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try
            {
                AppendLog("[卸载] " + JiYuServiceCtl.DeleteAll(AppendLog));
                try { StartupCleaner.Clean(AppendLog); } catch { }
                try { ProcCtl.KillJiYu(AppendLog); } catch { }
                try { JiYuWindowSweeper.SweepOnce(true); } catch { }
                stUninstall.Text = "服务已删除";
                stUninstall.ForeColor = UI.Red;
            }
            catch (Exception e) { AppendLog("[卸载] 失败：" + e.Message); }
        }

        private void ToggleMsgBlock()
        {
            msgBlockOn = !msgBlockOn;
            WinDivertHook.BlockAnnounce = msgBlockOn;
            btnMsg.Text = msgBlockOn ? "公告已屏蔽" : "屏蔽公告";
            AppendLog("[屏蔽] 公告过滤：" + (msgBlockOn ? "开（需驱动钩子已启用）" : "关"));
            stMsg.Text = msgBlockOn ? "公告过滤已开" : (openBlockOn ? "网页过滤已开" : "未开启");
            stMsg.ForeColor = (msgBlockOn || openBlockOn) ? UI.Amber : UI.Muted;
        }

        private void ToggleOpenBlock()
        {
            openBlockOn = !openBlockOn;
            WinDivertHook.BlockOpen = openBlockOn;
            btnOpen.Text = openBlockOn ? "网页已屏蔽" : "屏蔽网页/程序";
            AppendLog("[屏蔽] 网页/程序/文件过滤：" + (openBlockOn ? "开（需驱动钩子已启用）" : "关"));
            stMsg.Text = openBlockOn ? "网页过滤已开" : (msgBlockOn ? "公告过滤已开" : "未开启");
            stMsg.ForeColor = (msgBlockOn || openBlockOn) ? UI.Amber : UI.Muted;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPanels();
        }

        private void LayoutPanels()
        {
            int W = Width, H = Height;
            if (W < 300 || H < 200) return;
            topBar.Bounds = new Rectangle(0, 0, W, topH);
            footBar.Bounds = new Rectangle(0, H - footH, W, footH);
            foreach (Control c in footBar.Controls)
                if (c is Label) c.Location = new Point(UI.P(18), UI.P(11));
            lblTitle.Location = new Point(UI.P(18), UI.P(8));
            lblNote.Location = new Point(UI.P(140), UI.P(22));

            int bodyTop = topH + UI.P(4);
            int bodyH = H - bodyTop - logH - UI.P(16) - footH - UI.P(10);
            body.SetBounds(UI.P(18), bodyTop, W - UI.P(36), bodyH);
            int cardW = Math.Max(UI.P(200), body.Width - body.Padding.Left - body.Padding.Right);
            foreach (Control c in body.Controls)
            {
                c.Width = cardW;
                foreach (Control inner in c.Controls)
                    if (inner is Label && inner.AutoSize == false)
                        inner.Width = cardW - UI.P(28);
            }
            lblLogTitle.Location = new Point(UI.P(18), H - footH - logH - UI.P(8));
            txtLog.SetBounds(UI.P(18), H - footH - logH + UI.P(12), W - UI.P(36), logH - UI.P(26));
        }
    }
}
