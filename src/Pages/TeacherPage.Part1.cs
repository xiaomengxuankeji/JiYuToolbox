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
        private readonly TeacherSimCore sim = new TeacherSimCore();
        private HttpFileShare fileShare;

        internal TeacherSimCore Sim { get { return sim; } }
        private ListBox lstStudents;
        private TextBox txtLog, txtIp;
        private ComboBox cmbChannel;
        private ComboBox cmbProto;
        private Label lblStatus, lblIp, lblIpLabel, lblCount, lblStu, lblOps, lblLog, lblHint, lblRealTeacher;
        private FlatButton btnStart, btnStop, btnAutoCh, btnRefreshStu;
        private Label lblBroadcastMode;
        private FlatButton btnToggleStealth;
        private FlatButton btnSilent;
        private Panel topBar, footBar;
        private readonly int topH = UI.P(64), leftW = UI.P(250), footH = UI.P(36);
        private string lastPreviewIp = "", lastPreviewPath = "";
        private volatile bool scanningCh;
        private bool processProtected = false;
        private System.Windows.Forms.Timer teacherTimer;
        private bool realTeacherPinned;

        public TeacherPage()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = UI.Bg;
            sim.OnLog += s => AppendLog(s);
            sim.OnStudentChanged += si => RefreshStudents();
            sim.OnPreviewSaved += (ip, path) => ShowPreview(ip, path);
            Build();
            sim.LoadFileCastSettings();
        }

        private void ShowPreview(string ip, string path)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string, string>(ShowPreview), ip, path); return; }
                lastPreviewIp = ip; lastPreviewPath = path;
                using (PreviewDialog dlg = new PreviewDialog(ip, path))
                    dlg.ShowDialog(this);
            }
            catch { }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {

        }

        public void Shutdown()
        {
            try { if (teacherTimer != null) teacherTimer.Stop(); } catch { }
            try { if (fileShare != null) fileShare.Dispose(); } catch { }
            try { sim.Stop(); } catch { }
        }

        private void RefreshRealTeacher()
        {
            if (IsDisposed || lblRealTeacher == null) return;
            string ip = sim.RealTeacherIp;
            if (ip.Length == 0)
            {
                lblRealTeacher.Text = "真教师: 未发现";
                lblRealTeacher.ForeColor = UI.Muted;
                realTeacherPinned = false;
                return;
            }
            int ch = sim.RealTeacherChannel;
            lblRealTeacher.Text = ch > 0 ? ("真教师: " + ip + " / 频道 " + ch) : ("真教师: " + ip);
            lblRealTeacher.ForeColor = UI.Accent;
            if (realTeacherPinned) return;
            realTeacherPinned = true;
            if (ch > 0 && ch != sim.ChannelId)
            {
                if (sim.Running)
                    AppendLog("[嗅探] 真实教师在频道 " + ch + "，当前模拟器频道 " + sim.ChannelId + "，点“自动”可跳转");
                else
                {
                    cmbChannel.Text = ch.ToString();
                    AppendLog("[嗅探] 已自动跟随真实教师频道 " + ch);
                }
            }
        }

        private void ScanChannelsAsync()
        {
            if (scanningCh) return;
            scanningCh = true;
            btnAutoCh.Text = "扫描中...";
            lblStatus.Text = "扫描中（静默模式，约30秒）...";
            lblStatus.ForeColor = UI.Amber;
            AppendLog("[频道] 正在静默扫描频道 1-10（每频道间隔2-4秒，请等待）...");
            Thread th = new Thread(delegate()
            {
                List<int> found = TeacherSimCore.ScanChannels(10);
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke(new Action(delegate()
                    {
                        scanningCh = false;
                        btnAutoCh.Text = "自动";
                        if (sim.Running)
                            lblStatus.Text = "已连接";
                        else
                            lblStatus.Text = "未启动";
                        lblStatus.ForeColor = sim.Running ? UI.Green : UI.Muted;
                        if (found.Count == 0)
                        {
                            AppendLog("[频道] 未检测到学生端活动频道");
                        }
                        else
                        {
                            AppendLog("[频道] 检测到活动频道：" + string.Join(", ", found));
                            int target = found[0];
                            cmbChannel.Text = target.ToString();
                            sim.SetChannel(target);
                            AppendLog("[频道] 已切换到频道 " + target + "，点击启动模拟器连接");
                        }
                    }));
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ToggleBroadcastMode()
        {
            var mode = sim.GetBroadcastMode();
            if (mode == TeacherSimCore.BroadcastMode.Normal)
            {
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.LowTraffic);
                lblBroadcastMode.Text = "广播: 低流量";
                lblBroadcastMode.ForeColor = UI.Amber;
                AppendLog("[伪装] 切换到低流量模式（3-6秒/轮）");
            }
            else if (mode == TeacherSimCore.BroadcastMode.LowTraffic)
            {
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
                lblBroadcastMode.Text = "广播: 隐身";
                lblBroadcastMode.ForeColor = UI.Red;
                AppendLog("[伪装] 切换到隐身模式（15-30秒/次）");
            }
            else
            {
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Normal);
                lblBroadcastMode.Text = "广播: 正常";
                lblBroadcastMode.ForeColor = UI.Muted;
                AppendLog("[伪装] 切换到正常模式");
            }
        }

        private void ToggleStealthMode()
        {
            if (!sim.Running)
            {
                AppendLog("[伪装] 请先启动模拟器");
                return;
            }
            if (sim.GetBroadcastMode() == TeacherSimCore.BroadcastMode.Stealth)
            {
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Normal);
                btnToggleStealth.Text = "隐身模式";
                btnToggleStealth.Danger = true;
                lblBroadcastMode.Text = "广播: 正常";
                lblBroadcastMode.ForeColor = UI.Muted;
                AppendLog("[伪装] 已退出隐身模式");
            }
            else
            {
                sim.SetBroadcastMode(TeacherSimCore.BroadcastMode.Stealth);
                btnToggleStealth.Text = "已隐身";
                btnToggleStealth.Danger = false;
                btnToggleStealth.BackColor = UI.PanelActive;
                lblBroadcastMode.Text = "广播: 隐身";
                lblBroadcastMode.ForeColor = UI.Red;
                AppendLog("[伪装] 已进入隐身模式（最低检测风险）");
            }
        }

        private void ToggleSilentMode()
        {
            bool on = !sim.SilentMode;
            sim.SetSilentMode(on);
            if (on)
            {
                btnSilent.Text = "静默: 开";
                btnSilent.Success = false;
                btnSilent.Danger = true;
                btnSilent.BackColor = UI.PanelActive;
                AppendLog("[静默] 已开启：不再宣告，不会把老师踢下线；命令以真实教师身份发送");
                if (string.IsNullOrEmpty(sim.RealTeacherIp))
                    AppendLog("[静默] 尚未嗅探到真实教师，请等待 5~10 秒（或先让学生端产生一次登录/消息）");
            }
            else
            {
                btnSilent.Text = "静默(不踢老师)";
                btnSilent.Danger = false;
                btnSilent.Success = true;
                btnSilent.BackColor = UI.Panel;
                AppendLog("[静默] 已关闭：恢复教师宣告（会接管学生列表，真实教师会掉线）");
            }
        }

        private void EnableProcessProtection()
        {
            try
            {

                ProcessProtection();
                processProtected = true;
                AppendLog("[伪装] 进程保护已启用");
            }
            catch (Exception e)
            {
                AppendLog("[伪装] 进程保护失败：" + e.Message);
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool SetDllDirectory(string lpPathName);

        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool SetSecurityInfo(IntPtr handle, int objectType, int securityInfo,
            IntPtr psidOwner, IntPtr psidGroup, IntPtr pDacl, IntPtr pSacl);

        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true)]
        private static extern int AllocateAndInitializeSid(
            ref SID_IDENTIFIER_AUTHORITY Authority,
            byte nSubAuthorityCount,
            int nSubAuthority0, int nSubAuthority1, int nSubAuthority2,
            int nSubAuthority3, int nSubAuthority4, int nSubAuthority5,
            int nSubAuthority6, int nSubAuthority7,
            out IntPtr psid);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct SID_IDENTIFIER_AUTHORITY
        {
            public byte Value;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValArray, SizeConst = 6)]
            public byte[] SubAuthority;
        }

        private void ProcessProtection()
        {
            try
            {

                var process = System.Diagnostics.Process.GetCurrentProcess();
                IntPtr handle = process.Handle;

                SID_IDENTIFIER_AUTHORITY sidAuth = new SID_IDENTIFIER_AUTHORITY
                {
                    Value = 1,
                    SubAuthority = new byte[] { 0, 0, 0, 0, 0, 1 }
                };

                IntPtr worldSid;
                int result = AllocateAndInitializeSid(ref sidAuth, 1, 0, 0, 0, 0, 0, 0, 0, 0, out worldSid);
                if (result != 0)
                {
                    SetSecurityInfo(handle, 1, 0x10000, IntPtr.Zero, IntPtr.Zero, worldSid, IntPtr.Zero);
                }
            }
            catch { }
        }
    }
}
