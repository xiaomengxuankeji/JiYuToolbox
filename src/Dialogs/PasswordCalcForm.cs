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
    internal class PasswordCalcForm : Form
    {
        public PasswordCalcForm()
        {
            Text = "机房助手动态密码";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = UI.Bg;
            ForeColor = UI.Text;
            ClientSize = new Size(UI.P(540), UI.P(330));
            Font = UI.SubFont;

            DateTime d = DateTime.Now;
            string machine = Environment.MachineName ?? "";
            char last = machine.Length > 0 ? machine[machine.Length - 1] : 'A';
            long n = 16L * (d.Year * 91 + d.Month * 13 + d.Day * 57);

            Label head = new Label();
            head.Text = "计算机名：" + machine + "    日期：" + d.ToString("yyyy-MM-dd");
            head.Font = UI.SubFont;
            head.ForeColor = UI.Muted;
            head.AutoSize = true;
            head.Location = new Point(UI.P(18), UI.P(14));
            Controls.Add(head);

            AddRow("v9.x ~ v10.0", "8" + n, 0);
            AddRow("v10.0 ~ v11.0", "8" + (n + 11), 1);
            AddRow("v11.0 ~ v11.06", ((long)d.Year * 789 + d.Month * 123 + d.Day * 456 + 111).ToString(), 2);
            AddRow("v11.06 ~ v12.0", ToBase7(d.Month * 159 + d.Day * 357 + (int)last * 258), 3);

            FlatButton close = new FlatButton();
            close.Text = "关闭";
            close.Primary = true;
            close.Size = new Size(UI.P(90), UI.P(30));
            close.Location = new Point(UI.P(432), UI.P(284));
            close.Clicked += delegate { Close(); };
            Controls.Add(close);
        }

        void AddRow(string title, string value, int idx)
        {
            int y = UI.P(48) + idx * UI.P(56);
            Label l = new Label();
            l.Text = title;
            l.Font = UI.SubFont;
            l.ForeColor = UI.Text;
            l.AutoSize = true;
            l.Location = new Point(UI.P(18), y + UI.P(8));
            Controls.Add(l);

            TextBox t = new TextBox();
            t.Text = value;
            t.ReadOnly = true;
            t.Font = UI.MonoFont;
            t.BackColor = UI.InputBg;
            t.ForeColor = UI.InputText;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Location = new Point(UI.P(160), y);
            t.Size = new Size(UI.P(360), UI.P(26));
            Controls.Add(t);
        }

        static string ToBase7(long v)
        {
            if (v <= 0) return "0";
            StringBuilder sb = new StringBuilder();
            while (v > 0) { sb.Insert(0, (char)('0' + (int)(v % 7))); v /= 7; }
            return sb.ToString();
        }
    }
}
