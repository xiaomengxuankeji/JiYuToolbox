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
    internal class FileCastSettingsDialog : Form
    {
        private readonly TeacherSimCore sim;
        private readonly TextBox txtGroup, txtSession, txtPort, txtPacket, txtSpeed;

        public FileCastSettingsDialog(TeacherSimCore sim)
        {
            this.sim = sim;
            Text = "分发设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            ClientSize = new Size(UI.P(430), UI.P(318));
            Font = UI.HintFont;

            txtGroup = AddRow("组播组 IP", sim.FileCastGroup, 14);
            txtSession = AddRow("会话组 IP", sim.FileCastSession, 50);
            txtPort = AddRow("端口", sim.FileCastPort.ToString(), 86);
            txtPacket = AddRow("包大小（字节）", sim.FileCastPacket.ToString(), 122);
            txtSpeed = AddRow("限速", sim.FileCastSpeed.ToString(), 158);

            Label hint = new Label();
            hint.Text = "默认值对应第 2 会话频道（sid=2/ch=10）：225.2.0.11 / 225.2.0.12:6054\r\n现场频道不同时，按抓包得到的组播地址、端口和包大小填写。";
            hint.Font = UI.SubFont;
            hint.ForeColor = UI.Muted;
            hint.AutoSize = true;
            hint.Location = new Point(UI.P(16), UI.P(198));
            Controls.Add(hint);

            FlatButton ok = new FlatButton();
            ok.Text = "保存";
            ok.Primary = true;
            ok.Size = new Size(UI.P(80), UI.P(30));
            ok.Location = new Point(UI.P(246), UI.P(270));
            ok.Clicked += delegate { Apply(); };
            Controls.Add(ok);

            FlatButton cancel = new FlatButton();
            cancel.Text = "取消";
            cancel.Size = new Size(UI.P(80), UI.P(30));
            cancel.Location = new Point(UI.P(334), UI.P(270));
            cancel.Clicked += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);
        }

        private TextBox AddRow(string label, string value, int y)
        {
            Label l = new Label();
            l.Text = label;
            l.Font = UI.HintFont;
            l.ForeColor = UI.Text;
            l.AutoSize = true;
            l.Location = new Point(UI.P(16), UI.P(y + 6));
            Controls.Add(l);

            TextBox t = new TextBox();
            t.Font = UI.HintFont;
            t.BackColor = UI.InputBg;
            t.ForeColor = UI.Text;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Location = new Point(UI.P(160), UI.P(y));
            t.Size = new Size(UI.P(250), UI.P(26));
            t.Text = value;
            Controls.Add(t);
            return t;
        }

        private void Apply()
        {
            int port, packet, speed;
            if (!int.TryParse(txtPort.Text.Trim(), out port) ||
                !int.TryParse(txtPacket.Text.Trim(), out packet) ||
                !int.TryParse(txtSpeed.Text.Trim(), out speed))
            {
                MessageBox.Show(this, "端口、包大小、限速必须是整数。", "参数无效", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string err;
            if (!sim.ConfigureFileCast(txtGroup.Text, txtSession.Text, port, packet, speed, out err))
            {
                MessageBox.Show(this, err, "参数无效", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
        }
    }
}
