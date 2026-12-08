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
    internal class PauseConfirmForm : Form
    {

        public readonly Dictionary<string, bool> Categories = new Dictionary<string, bool>();
        public bool DisableTasks = true;
        public bool BlockFirewall = true;
        public bool CleanRunKeys = true;

        public PauseConfirmForm()
        {
            Text = "暂停管控软件";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            Font = UI.HintFont;

            Size = new Size(UI.P(560), UI.P(596));

            var lblTitle = new Label();
            lblTitle.Text = "即将执行破坏性操作：结束进程、禁用服务、封锁端口及自启动项。";
            lblTitle.Font = UI.CatFontBold;
            lblTitle.ForeColor = UI.Red;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(UI.P(16), UI.P(12));
            Controls.Add(lblTitle);

            var lblSub = new Label();
            lblSub.Text = "请勾选要处理的目标，未勾选的不会被操作。";
            lblSub.Font = UI.SubFont;
            lblSub.ForeColor = UI.Muted;
            lblSub.AutoSize = true;
            lblSub.Location = new Point(UI.P(16), UI.P(38));
            Controls.Add(lblSub);

            var grp = new GroupBox();
            grp.Text = "管控软件（将结束其进程并禁用相关服务）";
            grp.Font = UI.SubFont;
            grp.ForeColor = UI.Text;
            grp.BackColor = UI.Panel;
            grp.Location = new Point(UI.P(16), UI.P(60));

            grp.AutoSize = true;
            grp.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Controls.Add(grp);

            string[] itemKeys   = { "jiyu", "lenovo", "idv", "seewo", "other" };
            string[] itemLabels = {
                "极域课堂管理系统",
                "联想智能云教室",
                "联想 IDV 云桌面",
                "希沃管控软件",
                "其他管控软件"
            };
            string[] itemDetails = {
                "StudentMain/JYService/JYGuard/Mythware/jfglzs 等",
                "DeploymentAgent/XYNTService/PortControl64/WFBSMlogon 等",
                "ebClnt/ebmaintain",
                "TeachingSystem/SeewoService/EasiNote5/EasiAgent 等",
                "网维大师/红蜘蛛/TopDomain/凌波/Veyon 等"
            };
            bool[]    itemDefaults = { true, false, false, false, false };

            int y = UI.P(22);
            int cbH = UI.P(34);
            for (int i = 0; i < itemKeys.Length; i++)
            {
                var cb = new CheckBox();
                cb.Text = itemLabels[i] + "  [" + itemDetails[i] + "]";
                cb.Font = UI.HintFont;
                cb.BackColor = UI.Panel;
                cb.ForeColor = UI.Text;
                cb.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
                cb.FlatStyle = FlatStyle.Flat;
                cb.AutoSize = false;
                cb.Size = new Size(UI.P(512), cbH);
                cb.Location = new Point(UI.P(8), y);
                cb.Checked = itemDefaults[i];
                grp.Controls.Add(cb);
                Categories[itemKeys[i]] = cb.Checked;
                string capturedKey = itemKeys[i];
                cb.CheckedChanged += (s, e) => { Categories[capturedKey] = ((CheckBox)s).Checked; };
                y += cbH + UI.P(6);
            }

            var grp2 = new GroupBox();
            grp2.Text = "辅助操作（可选）";
            grp2.Font = UI.SubFont;
            grp2.ForeColor = UI.Text;
            grp2.BackColor = UI.Panel;
            grp2.Location = new Point(UI.P(16), UI.P(308));

            grp2.AutoSize = true;
            grp2.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Controls.Add(grp2);

            int cb2H = UI.P(32);
            var cbTasks = new CheckBox();
            cbTasks.Text = "禁用相关计划任务（schtasks /change /disable）";
            cbTasks.Font = UI.HintFont;
            cbTasks.BackColor = UI.Panel;
            cbTasks.ForeColor = UI.Text;
            cbTasks.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
            cbTasks.FlatStyle = FlatStyle.Flat;
            cbTasks.AutoSize = false;
            cbTasks.Size = new Size(UI.P(512), cb2H);
            cbTasks.Location = new Point(UI.P(8), UI.P(10));
            cbTasks.Checked = true;
            grp2.Controls.Add(cbTasks);

            var cbFW = new CheckBox();
            cbFW.Text = "封锁管控通信端口（netsh advfirewall）";
            cbFW.Font = UI.HintFont;
            cbFW.BackColor = UI.Panel;
            cbFW.ForeColor = UI.Text;
            cbFW.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
            cbFW.FlatStyle = FlatStyle.Flat;
            cbFW.AutoSize = false;
            cbFW.Size = new Size(UI.P(512), cb2H);
            cbFW.Location = new Point(UI.P(8), UI.P(10) + cb2H + UI.P(4));
            cbFW.Checked = true;
            grp2.Controls.Add(cbFW);

            var cbRun = new CheckBox();
            cbRun.Text = "清除开机自启动项（注册表 Run/RunOnce）";
            cbRun.Font = UI.HintFont;
            cbRun.BackColor = UI.Panel;
            cbRun.ForeColor = UI.Text;
            cbRun.CheckAlign = System.Drawing.ContentAlignment.MiddleLeft;
            cbRun.FlatStyle = FlatStyle.Flat;
            cbRun.AutoSize = false;
            cbRun.Size = new Size(UI.P(512), cb2H);
            cbRun.Location = new Point(UI.P(8), UI.P(10) + (cb2H + UI.P(4)) * 2);
            cbRun.Checked = true;
            grp2.Controls.Add(cbRun);

            FlatButton ok = new FlatButton();
            ok.Text = "确认执行";
            ok.Primary = true;
            ok.Size = new Size(UI.P(100), UI.P(32));
            ok.Location = new Point(UI.P(278), UI.P(470));
            ok.Clicked += delegate { DialogResult = DialogResult.OK; };
            Controls.Add(ok);

            FlatButton cancel = new FlatButton();
            cancel.Text = "取消";
            cancel.Size = new Size(UI.P(100), UI.P(32));
            cancel.Location = new Point(UI.P(388), UI.P(470));
            cancel.Clicked += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            Shown += delegate
            {
                int by = grp2.Bottom + UI.P(14);
                ok.Location = new Point(UI.P(278), by);
                cancel.Location = new Point(UI.P(388), by);
                int needH = by + ok.Height + UI.P(28);
                if (ClientSize.Height < needH)
                {
                    ClientSize = new Size(ClientSize.Width, needH);
                    ok.Location = new Point(UI.P(278), by);
                    cancel.Location = new Point(UI.P(388), by);
                }
            };
        }
    }
}
