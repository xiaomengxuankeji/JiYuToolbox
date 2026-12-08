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
    internal partial class TeacherPage : Control
    {
        private void Build()
        {

            topBar = new Panel();
            topBar.BackColor = UI.HeaderBg;
            topBar.Bounds = new Rectangle(0, 0, Width, topH);
            Controls.Add(topBar);

            lblStatus = new Label();
            lblStatus.Text = "未启动";
            lblStatus.Font = UI.CatFontBold;
            lblStatus.ForeColor = UI.Muted;
            lblStatus.AutoSize = true;
            topBar.Controls.Add(lblStatus);

            btnStart = new FlatButton();
            btnStart.Text = "启动模拟器";
            btnStart.Success = true;
            btnStart.Size = new Size(UI.P(96), UI.P(30));
            btnStart.Clicked += delegate
            {
                string ip = txtIp.Text.Trim();
                if (ip.Length > 0) sim.SetLocalIp(ip);

                if (ip.Length > 0 && !TeacherSimCore.HasLocalIp(ip))
                {
                    AppendLog("[网段] 本机未配置 " + ip + "，尝试添加辅助IP（需管理员权限）...");
                    if (TeacherSimCore.AddSecondaryIp(ip))
                        AppendLog("[网段] 辅助IP " + ip + " 添加成功，可接收该网段学生连接");
                    else
                        AppendLog("[网段] 辅助IP添加失败：请以管理员身份运行，或手动给网卡添加IP " + ip);
                }
                sim.Start();
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
            };
            topBar.Controls.Add(btnStart);

            btnStop = new FlatButton();
            btnStop.Text = "停止";
            btnStop.Danger = true;
            btnStop.Size = new Size(UI.P(64), UI.P(30));
            btnStop.Clicked += delegate { sim.Stop(); };
            topBar.Controls.Add(btnStop);

            lblIpLabel = new Label();
            lblIpLabel.Text = "频道";
            lblIpLabel.Font = UI.HintFont;
            lblIpLabel.ForeColor = UI.Muted;
            lblIpLabel.AutoSize = true;
            topBar.Controls.Add(lblIpLabel);

            cmbChannel = new ComboBox();
            cmbChannel.Font = UI.HintFont;
            cmbChannel.BackColor = UI.InputBg;
            cmbChannel.ForeColor = UI.Text;
            cmbChannel.DropDownStyle = ComboBoxStyle.DropDown;
            cmbChannel.Size = new Size(UI.P(64), UI.P(28));
            for (int i = 1; i <= 16; i++) cmbChannel.Items.Add(i.ToString());
            cmbChannel.Text = sim.ChannelId.ToString();

            cmbChannel.TextChanged += delegate
            {
                int ch;
                if (int.TryParse(cmbChannel.Text.Trim(), out ch))
                    sim.SetChannel(ch);
            };
            topBar.Controls.Add(cmbChannel);

            btnAutoCh = new FlatButton();
            btnAutoCh.Text = "自动";
            btnAutoCh.Size = new Size(UI.P(52), UI.P(26));
            btnAutoCh.Clicked += delegate { ScanChannelsAsync(); };
            topBar.Controls.Add(btnAutoCh);

            cmbProto = new ComboBox();
            cmbProto.Font = UI.HintFont;
            cmbProto.BackColor = UI.InputBg;
            cmbProto.ForeColor = UI.Text;
            cmbProto.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbProto.Size = new Size(UI.P(110), UI.P(28));
            cmbProto.Items.Add("协议: 自动（全版本）");
            cmbProto.Items.Add("协议: 2015");
            cmbProto.Items.Add("协议: 2017 / V6.0");
            cmbProto.Items.Add("协议: 2021");
            cmbProto.Items.Add("协议: 2022");
            cmbProto.Items.Add("协议: 2023");
            cmbProto.Items.Add("协议: 2024");
            cmbProto.Items.Add("协议: 2025");
            cmbProto.SelectedIndex = 0;
            cmbProto.SelectedIndexChanged += delegate
            {
                TeacherSimCore.ProtocolMode m = TeacherSimCore.ProtocolMode.Auto;
                switch (cmbProto.SelectedIndex)
                {
                    case 1: m = TeacherSimCore.ProtocolMode.V2015; break;
                    case 2: m = TeacherSimCore.ProtocolMode.V6; break;
                    case 3: m = TeacherSimCore.ProtocolMode.V2021; break;
                    case 4: m = TeacherSimCore.ProtocolMode.V2022; break;
                    case 5: m = TeacherSimCore.ProtocolMode.V2023; break;
                    case 6: m = TeacherSimCore.ProtocolMode.V2024; break;
                    case 7: m = TeacherSimCore.ProtocolMode.V2025; break;
                }
                sim.SetProtocolMode(m);
            };
            topBar.Controls.Add(cmbProto);

            lblBroadcastMode = new Label();
            lblBroadcastMode.Text = "广播: 隐身";
            lblBroadcastMode.Font = UI.HintFont;
            lblBroadcastMode.ForeColor = UI.Red;
            lblBroadcastMode.AutoSize = true;
            lblBroadcastMode.Cursor = Cursors.Hand;
            lblBroadcastMode.Visible = false;
            lblBroadcastMode.Click += delegate { ToggleBroadcastMode(); };
            topBar.Controls.Add(lblBroadcastMode);

            btnToggleStealth = new FlatButton();
            btnToggleStealth.Text = "隐身模式";
            btnToggleStealth.Size = new Size(UI.P(72), UI.P(26));
            btnToggleStealth.Danger = true;
            btnToggleStealth.Clicked += delegate { ToggleStealthMode(); };
            topBar.Controls.Add(btnToggleStealth);

            btnSilent = new FlatButton();
            btnSilent.Text = "静默(不踢老师)";
            btnSilent.Size = new Size(UI.P(104), UI.P(26));
            btnSilent.Success = true;
            btnSilent.Clicked += delegate { ToggleSilentMode(); };
            topBar.Controls.Add(btnSilent);

            EnableProcessProtection();

            txtIp = new TextBox();
            txtIp.Text = sim.LocalIp;
            txtIp.Font = UI.HintFont;
            txtIp.BorderStyle = BorderStyle.FixedSingle;
            txtIp.BackColor = UI.InputBg;
            txtIp.ForeColor = UI.Text;
            txtIp.Size = new Size(UI.P(118), UI.P(26));
            topBar.Controls.Add(txtIp);

            lblIp = new Label();
            lblIp.Font = UI.HintFont;
            lblIp.ForeColor = UI.Muted;
            lblIp.AutoSize = true;
            lblIp.Text = "IP";
            topBar.Controls.Add(lblIp);

            lblRealTeacher = new Label();
            lblRealTeacher.Font = UI.HintFont;
            lblRealTeacher.ForeColor = UI.Muted;
            lblRealTeacher.AutoSize = false;
            lblRealTeacher.Size = new Size(UI.P(240), UI.P(20));
            lblRealTeacher.TextAlign = ContentAlignment.MiddleRight;
            lblRealTeacher.Text = "真教师: 未发现";
            Controls.Add(lblRealTeacher);

            Label lblCredit = new Label();
            lblCredit.Font = UI.SubFont;
            lblCredit.ForeColor = UI.Alpha(UI.Accent, 190);
            lblCredit.AutoSize = true;
            lblCredit.Cursor = Cursors.Hand;
            lblCredit.Text = "基于 yunsjxh/Third-party-JiYu-Teacher-Endpoint (MIT) 实现";
            lblCredit.Click += delegate
            {
                try { Process.Start("https://github.com/yunsjxh/Third-party-JiYu-Teacher-Endpoint"); } catch { }
            };
            topBar.Controls.Add(lblCredit);

            lblStu = new Label();
            lblStu.Text = "学生列表";
            lblStu.Font = UI.CatFontBold;
            lblStu.ForeColor = UI.Text;
            lblStu.AutoSize = true;
            Controls.Add(lblStu);

            lblCount = new Label();
            lblCount.Font = UI.HintFont;
            lblCount.ForeColor = UI.Muted;
            lblCount.AutoSize = true;
            Controls.Add(lblCount);

            lstStudents = new ListBox();
            lstStudents.Font = UI.HintFont;
            lstStudents.BackColor = UI.InputBg;
            lstStudents.ForeColor = UI.Text;
            lstStudents.BorderStyle = BorderStyle.None;
            lstStudents.IntegralHeight = false;
            lstStudents.SelectionMode = SelectionMode.MultiExtended;
            lstStudents.DrawMode = DrawMode.OwnerDrawFixed;
            lstStudents.ItemHeight = UI.P(26);
            lstStudents.DrawItem += DrawStudentRow;
            Controls.Add(lstStudents);

            btnRefreshStu = new FlatButton();
            btnRefreshStu.Text = "刷新学生";
            btnRefreshStu.Size = new Size(UI.P(76), UI.P(24));
            btnRefreshStu.Clicked += delegate
            {
                sim.RescanStudents();
                RefreshStudents();
            };
            Controls.Add(btnRefreshStu);

            lblHint = new Label();
            lblHint.Font = UI.SubFont;
            lblHint.ForeColor = UI.Muted;
            lblHint.AutoSize = true;
            lblHint.Text = "按住 Ctrl 多选；不选则对全部已登录学生执行。选中单个学生时，即使其仍在真教师课堂，也会按真实教师身份“定点反打”，不会断开教师。";
            Controls.Add(lblHint);

            lblOps = new Label();
            lblOps.Text = "一键操作";
            lblOps.Font = UI.CatFontBold;
            lblOps.ForeColor = UI.Text;
            lblOps.AutoSize = true;
            Controls.Add(lblOps);

            int bw = UI.P(100), bh = UI.P(32), gap = UI.P(8);
            AddOpButton("黑屏 10秒", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendBlackscreen(ip, true, 10, "")); });
            AddOpButton("永久黑屏", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendBlackscreen(ip, true, 0, "")); });
            AddOpButton("解锁", false, bw, bh, gap, delegate { DoAll((s, ip) => s.SendUnlock(ip)); }, success: true);
            AddOpButton("重启", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendShutdown(ip, true, 0, false, "")); });
            AddOpButton("关机", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendShutdown(ip, false, 0, false, "")); });
            AddOpButton("请求信息", false, bw, bh, gap, delegate { DoAll((s, ip) => s.RequestInfo(ip, 0)); });
            AddOpButton("请求缩略图", false, bw, bh, gap, delegate { DoAll((s, ip) => s.RequestPreview(ip)); });
            AddOpButton("停止截图", false, bw, bh, gap, delegate { DoAll((s, ip) => s.StopPreview(ip)); }, success: true);
            AddOpButton("屏幕监视", false, bw, bh, gap, delegate
            {
                if (sim.SnapshotStudents().Count == 0) { AppendLog("[提示] 当前没有在线学生，无法启动监视"); return; }
                using (MonitorDialog dlg = new MonitorDialog(sim)) dlg.ShowDialog(this);
            });
            AddOpButton("屏幕广播", true, bw, bh, gap, delegate
            {
                if (sim.SnapshotStudents().Count == 0) { AppendLog("[提示] 当前没有在线学生，无法开始屏幕广播"); return; }

                DoAll((s, ip) => s.StartScreenBroadcast(ip, "225.2.1.1", 5030));
            });
            AddOpButton("停止广播", false, bw, bh, gap, delegate
            {
                DoAll((s, ip) => s.StopScreenBroadcast(ip));
            }, success: true);
            AddOpButton("远程查看", false, bw, bh, gap, delegate
            {
                if (sim.SnapshotStudents().Count == 0) { AppendLog("[提示] 当前没有在线学生，无法远程查看"); return; }
                string ip = PickStudent("远程查看", "选择要查看的学生：");
                if (ip == null) return;
                using (RemoteViewDialog dlg = new RemoteViewDialog(sim, ip, false)) dlg.ShowDialog(this);
            });
            AddOpButton("远程控制", false, bw, bh, gap, delegate
            {
                if (sim.SnapshotStudents().Count == 0) { AppendLog("[提示] 当前没有在线学生，无法远程控制"); return; }
                string ip = PickStudent("远程控制", "选择要控制的学生：");
                if (ip == null) return;
                using (RemoteViewDialog dlg = new RemoteViewDialog(sim, ip, true)) dlg.ShowDialog(this);
            });
            AddOpButton("查看截图", false, bw, bh, gap, delegate
            {
                if (lastPreviewPath.Length == 0) { AppendLog("[提示] 暂无截图，请先点击“请求缩略图”"); return; }
                using (PreviewDialog dlg = new PreviewDialog(lastPreviewIp, lastPreviewPath))
                    dlg.ShowDialog(this);
            });
            AddOpButton("发送聊天", false, bw, bh, gap, delegate
            {
                string t = Prompt("发送聊天", "输入消息内容：", "");
                if (t != null) DoAll((s, ip) => s.SendChat(ip, t));
            });
            AddOpButton("打开网页", false, bw, bh, gap, delegate
            {
                string u = Prompt("打开网页", "输入网址或文件路径：", "https://");
                if (u != null) DoAll((s, ip) => s.SendOpenUrl(ip, u));
            });
            AddOpButton("文件分发", false, bw, bh, gap, delegate
            {

                if (sim.SnapshotStudents().Count == 0) { AppendLog("[提示] 当前没有在线学生，无法分发文件"); return; }
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Title = "选择要发给学生的文件";
                    dlg.Filter = "所有文件 (*.*)|*.*";
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    string msg;
                    if (sim.StartNativeFileCast(dlg.FileName, out msg))
                    {
                        AppendLog("[分发] " + msg + "：" + Path.GetFileName(dlg.FileName));
                        AppendLog("[分发] 使用极域原生可靠组播，学生端会自动落盘");
                        AppendLog("[分发] 发送完成后点“停止分发”");
                    }
                    else AppendLog("[错误] " + msg);
                }
            });
            AddOpButton("停止分发", false, bw, bh, gap, delegate
            {
                sim.StopNativeFileCast();
                if (fileShare != null) { fileShare.Dispose(); fileShare = null; }
            });
            AddOpButton("分发设置", false, bw, bh, gap, delegate
            {
                using (FileCastSettingsDialog dlg = new FileCastSettingsDialog(sim))
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        AppendLog("[分发] 当前频道：" + sim.FileCastSummary);
            });
            AddOpButton("远程运行", false, bw, bh, gap, delegate
            {
                string p = Prompt("远程运行", "输入程序完整路径：", "");
                if (p != null) DoAll((s, ip) => s.SendRunProgram(ip, p, "", 0));
            });
            AddOpButton("结束进程", false, bw, bh, gap, delegate
            {
                string p = Prompt("结束进程", "输入进程 PID：", "");
                uint pid; if (p != null && uint.TryParse(p.Trim(), out pid)) DoAll((s, ip) => s.KillProcess(ip, pid, 1));
            });
            AddOpButton("关闭窗口", false, bw, bh, gap, delegate
            {
                string p = Prompt("关闭窗口", "输入窗口句柄 hwnd（十进制）：", "");
                uint hw; if (p != null && uint.TryParse(p.Trim(), out hw)) DoAll((s, ip) => s.CloseApp(ip, hw, 1));
            });
            AddOpButton("关闭所有程序", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendCloseAllPrograms(ip)); });
            AddOpButton("退出学生端", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendExitStudent(ip)); });
            AddOpButton("修改显示名", false, bw, bh, gap, delegate
            {
                string n = Prompt("修改显示名", "输入新的显示名称：", "");
                if (n != null && n.Length > 0) DoAll((s, ip) => s.SendRenameStudent(ip, n));
            });
            AddOpButton("锁定屏幕", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendLockScreen(ip, false)); });
            AddOpButton("解锁屏幕", false, bw, bh, gap, delegate { DoAll((s, ip) => s.SendLockScreen(ip, true)); }, success: true);
            AddOpButton("发送 Ctrl+Alt+Del", true, bw, bh, gap, delegate { DoAll((s, ip) => s.SendCtrlAltDel(ip)); });
            AddOpButton("接管课堂", true, bw, bh, gap, delegate
            {

                new Thread(delegate()
                {
                    int n = sim.TakeOverClassroom();
                    if (n == 0) sim.StartReplayTakeover(3, 40, 500);
                }) { IsBackground = true }.Start();
            });
            AddOpButton("强制下课", true, bw, bh, gap, delegate
            {

                bool admin = new System.Security.Principal.WindowsPrincipal(
                    System.Security.Principal.WindowsIdentity.GetCurrent())
                    .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                if (!admin)
                {
                    if (MessageBox.Show("强制下课需要伪造源 IP，必须以管理员身份运行。\r\n是否立即以管理员身份重启？",
                        "需要管理员权限", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo(Application.ExecutablePath)
                            { Verb = "runas", UseShellExecute = true });
                            Application.Exit();
                        }
                        catch { }
                    }
                    return;
                }
                new Thread(delegate()
                {

                    if (sim.RealTeacherIp.Length == 0)
                    {
                        AppendLog("[下课] 尚未获取教师端 IP，正在自动嗅探（最多 10 秒）...");
                        if (!sim.WaitForRealTeacher(10))
                        {
                            AppendLog("[下课] 未发现教师端：请先启动模拟器，并确认真实教师端已开启、与本机同网段");
                            return;
                        }
                    }
                    sim.ForceEndClass(4);
                }) { IsBackground = true }.Start();
            });

            lblLog = new Label();
            lblLog.Text = "运行日志";
            lblLog.Font = UI.CatFontBold;
            lblLog.ForeColor = UI.Text;
            lblLog.AutoSize = true;
            Controls.Add(lblLog);

            txtLog = new TextBox();
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.BackColor = UI.LogBg;
            txtLog.ForeColor = UI.InputText;
            txtLog.BorderStyle = BorderStyle.None;
            txtLog.Font = UI.MonoFont;
            Controls.Add(txtLog);

            footBar = new Panel();
            footBar.BackColor = UI.HeaderBg;
            Controls.Add(footBar);
            Label lblDecl = new Label();
            lblDecl.Text = "协议实现基于开源项目 Third-party-JiYu-Teacher-Endpoint（作者 yunsjxh，MIT 协议）· 仅供学习测试，请勿用于违法用途";
            lblDecl.Font = UI.SubFont;
            lblDecl.ForeColor = UI.Muted;
            lblDecl.AutoSize = true;
            footBar.Controls.Add(lblDecl);

            teacherTimer = new System.Windows.Forms.Timer();
            teacherTimer.Interval = 1000;
            teacherTimer.Tick += delegate { RefreshRealTeacher(); };
            teacherTimer.Start();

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

            int x = UI.P(18);
            lblStatus.Location = new Point(x, UI.P(22)); x += lblStatus.Width + UI.P(14);
            btnStart.Location = new Point(x, UI.P(17)); x += btnStart.Width + UI.P(8);
            btnStop.Location = new Point(x, UI.P(17)); x += btnStop.Width + UI.P(18);
            lblIpLabel.Location = new Point(x, UI.P(23)); x += lblIpLabel.Width + UI.P(6);
            cmbChannel.Location = new Point(x, UI.P(16)); x += cmbChannel.Width + UI.P(6);
            btnAutoCh.Location = new Point(x, UI.P(17)); x += btnAutoCh.Width + UI.P(8);
            cmbProto.Location = new Point(x, UI.P(16)); x += cmbProto.Width + UI.P(10);
            lblBroadcastMode.Location = new Point(x, UI.P(22));
            if (lblBroadcastMode.Visible) x += lblBroadcastMode.Width + UI.P(14);
            btnToggleStealth.Location = new Point(x, UI.P(17)); x += btnToggleStealth.Width + UI.P(8);
            btnSilent.Location = new Point(x, UI.P(17)); x += btnSilent.Width + UI.P(14);
            lblIp.Location = new Point(x, UI.P(23)); x += lblIp.Width + UI.P(6);
            txtIp.Location = new Point(x, UI.P(17)); x += txtIp.Width + UI.P(18);
            foreach (Control c in topBar.Controls)
                if (c is Label && c.Cursor == Cursors.Hand)
                {
                    c.Location = new Point(W - c.Width - UI.P(18), UI.P(22));
                    break;
                }

            int yTop = topH + UI.P(16);
            lblStu.Location = new Point(UI.P(18), yTop);
            btnRefreshStu.Location = new Point(UI.P(18) + lblStu.Width + UI.P(8), yTop + UI.P(1));
            lblCount.Location = new Point(btnRefreshStu.Right + UI.P(10), yTop + UI.P(3));
            lstStudents.Bounds = new Rectangle(UI.P(18), yTop + UI.P(26), leftW, H - yTop - UI.P(26) - footH - UI.P(52));
            lblHint.Location = new Point(UI.P(18), lstStudents.Bottom + UI.P(8));

            int ox = UI.P(18) + leftW + UI.P(28);
            lblOps.Location = new Point(ox, yTop);
            lblRealTeacher.Location = new Point(W - lblRealTeacher.Width - UI.P(18), yTop + UI.P(3));
            ReflowOpButtons(ox, yTop + UI.P(26), W - ox - UI.P(18));

            int opBottom = GetOpButtonsBottom(yTop + UI.P(26));
            lblLog.Location = new Point(ox, opBottom + UI.P(6));
            txtLog.Bounds = new Rectangle(ox, opBottom + UI.P(30), W - ox - UI.P(18), H - (opBottom + UI.P(30)) - footH - UI.P(16));
        }
    }
}
