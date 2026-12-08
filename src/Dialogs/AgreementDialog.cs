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
    internal class AgreementDialog : Form
    {
        public AgreementDialog()
        {
            Text = "使用声明";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            ClientSize = new Size(UI.P(520), UI.P(400));
            Font = UI.HintFont;

            Label title = new Label();
            title.Text = "使用声明";
            title.Font = UI.CatFontBold;
            title.ForeColor = UI.Text;
            title.AutoSize = true;
            title.Location = new Point(UI.P(18), UI.P(14));
            Controls.Add(title);

            TextBox body = new TextBox();
            body.Multiline = true;
            body.ReadOnly = true;
            body.ScrollBars = ScrollBars.Vertical;
            body.BackColor = UI.InputBg;
            body.ForeColor = UI.Text;
            body.BorderStyle = BorderStyle.FixedSingle;
            body.Font = UI.HintFont;
            body.Location = new Point(UI.P(18), UI.P(46));
            body.Size = new Size(UI.P(484), UI.P(286));
            body.Text =
                "本软件为极域电子教室教师端模拟工具，仅供教学环境中的功能测试使用。\r\n\r\n" +
                "使用前请仔细阅读并确认：\r\n\r\n" +
                "1. 授权确认\r\n" +
                "   使用本工具前，请确保你已获得教学管理负责人的明确授权。\r\n\r\n" +
                "2. 网络行为提示\r\n" +
                "   本工具启动后会向局域网广播教师端宣告数据包（OONC/NANC/CANC/ANNO），\r\n" +
                "   并可能与学生端建立远程查看/控制的数据连接。\r\n" +
                "   这些数据包可能被机房管理端（机房管理助手、极域服务端等）记录，\r\n" +
                "   并显示为异常状态或触发告警。\r\n\r\n" +
                "3. 责任声明\r\n" +
                "   使用本工具产生的一切网络记录、管理端告警及相应后果，由使用者本人承担。\r\n\r\n" +
                "点击“我同意，继续使用”即表示你已阅读并理解上述内容，\r\n" +
                "自愿在知情前提下使用本工具；点击“不同意，退出”将关闭本软件。";
            Controls.Add(body);

            FlatButton agree = new FlatButton();
            agree.Text = "我同意，继续使用";
            agree.Primary = true;
            agree.Size = new Size(UI.P(170), UI.P(32));
            agree.Location = new Point(UI.P(204), UI.P(352));
            agree.Clicked += delegate { DialogResult = DialogResult.OK; };
            Controls.Add(agree);

            FlatButton decline = new FlatButton();
            decline.Text = "不同意，退出";
            decline.Size = new Size(UI.P(120), UI.P(32));
            decline.Location = new Point(UI.P(382), UI.P(352));
            decline.Clicked += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(decline);

            AcceptButton = null;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; }
            };
        }
    }
}
