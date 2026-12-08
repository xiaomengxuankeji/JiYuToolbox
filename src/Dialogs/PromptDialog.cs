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
    internal class PromptDialog : Form
    {
        public string Result = "";
        private TextBox txt;
        public PromptDialog(string title, string label, string def)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = UI.Panel;
            ForeColor = UI.Text;
            ClientSize = new Size(UI.P(380), UI.P(132));
            Font = UI.HintFont;

            Label l = new Label();
            l.Text = label;
            l.Font = UI.HintFont;
            l.ForeColor = UI.Text;
            l.AutoSize = true;
            l.Location = new Point(UI.P(16), UI.P(14));
            Controls.Add(l);

            txt = new TextBox();
            txt.Font = UI.HintFont;
            txt.BackColor = UI.InputBg;
            txt.ForeColor = UI.Text;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Location = new Point(UI.P(16), UI.P(38));
            txt.Size = new Size(UI.P(348), UI.P(28));
            txt.Text = def;
            txt.SelectAll();
            Controls.Add(txt);

            FlatButton ok = new FlatButton();
            ok.Text = "确定";
            ok.Primary = true;
            ok.Size = new Size(UI.P(80), UI.P(30));
            ok.Location = new Point(UI.P(206), UI.P(84));
            ok.Clicked += delegate { Result = txt.Text; DialogResult = DialogResult.OK; };
            Controls.Add(ok);

            FlatButton cancel = new FlatButton();
            cancel.Text = "取消";
            cancel.Size = new Size(UI.P(80), UI.P(30));
            cancel.Location = new Point(UI.P(294), UI.P(84));
            cancel.Clicked += delegate { DialogResult = DialogResult.Cancel; };
            Controls.Add(cancel);

            Shown += delegate { txt.Focus(); };
            txt.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { Result = txt.Text; DialogResult = DialogResult.OK; }
                else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; }
            };
        }
    }
}
