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
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutPanels();
        }

        private void ReflowOpButtons(int ox, int oy, int maxW)
        {
            int bw = UI.P(100), bh = UI.P(32), gap = UI.P(8);
            int col = Math.Max(1, (maxW + gap) / (bw + gap));
            int idx = 0;
            foreach (Control c in Controls)
            {
                if (c is FlatButton && c.Tag != null && (int)c.Tag == 1)
                {
                    c.Size = new Size(bw, bh);
                    c.Location = new Point(ox + (idx % col) * (bw + gap), oy + (idx / col) * (bh + gap));
                    idx++;
                }
            }
        }

        private int GetOpButtonsBottom(int oy)
        {
            int bw = UI.P(100), bh = UI.P(32), gap = UI.P(8);
            int ox = UI.P(18) + leftW + UI.P(28);
            int maxW = Width - ox - UI.P(18);
            int col = Math.Max(1, (maxW + gap) / (bw + gap));
            int count = 0;
            foreach (Control c in Controls)
                if (c is FlatButton && c.Tag != null && (int)c.Tag == 1) count++;
            int rows = (count + col - 1) / col;
            return oy + rows * (bh + gap);
        }

        private void AddOpButton(string text, bool danger, int bw, int bh, int gap, Action act, bool success = false)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Size = new Size(bw, bh);
            b.Danger = danger;
            b.Success = success;
            b.Tag = 1;
            b.Clicked += delegate { try { act(); } catch (Exception ex) { AppendLog("[错误] " + ex.Message); } };
            Controls.Add(b);
        }

        private void DoAll(Action<TeacherSimCore, string> act)
        {
            var ips = TargetIps();
            if (ips.Count == 0) { AppendLog("[提示] 当前没有在线学生"); return; }
            foreach (string ip in ips) act(sim, ip);
        }

        private List<string> TargetIps()
        {
            var ips = new List<string>();
            if (lstStudents.SelectedItems.Count > 0)
            {

                foreach (object it in lstStudents.SelectedItems) ips.Add(IpOf(it));
            }
            else
            {
                foreach (StudentInfo s in sim.SnapshotStudents())
                    if (s.LoggedIn) ips.Add(s.Ip);
            }
            return ips;
        }

        private static string IpOf(object item)
        {
            string s = item == null ? "" : item.ToString();
            int sp = s.IndexOf(' ');
            return sp > 0 ? s.Substring(0, sp) : s;
        }

        private void DrawStudentRow(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            string raw = lstStudents.Items[e.Index].ToString();
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool loggedIn = raw.IndexOf("[未登录]", StringComparison.Ordinal) < 0;
            string body = raw.Replace("  [未登录]", "").Trim();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle row = new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height - 1);
            using (SolidBrush bg = new SolidBrush(selected ? UI.PanelActive : UI.InputBg))
                g.FillRectangle(bg, row);
            if (selected)
            {
                using (SolidBrush acc = new SolidBrush(UI.Accent))
                    g.FillRectangle(acc, new Rectangle(row.X, row.Y, UI.P(3), row.Height));
            }

            Rectangle dot = new Rectangle(row.X + UI.P(12), row.Y + row.Height / 2 - UI.P(3), UI.P(6), UI.P(6));
            using (SolidBrush db = new SolidBrush(loggedIn ? UI.Green : UI.Faint))
                g.FillEllipse(db, dot);

            int sp = body.IndexOf(' ');
            string ipText = sp > 0 ? body.Substring(0, sp) : body;
            string nameText = sp > 0 ? body.Substring(sp + 1).Trim() : "";

            int tx = dot.Right + UI.P(9);
            Size iw = TextRenderer.MeasureText(g, ipText, UI.HintFont);
            TextRenderer.DrawText(g, ipText, UI.HintFont,
                new Rectangle(tx, row.Y, iw.Width + UI.P(4), row.Height),
                selected ? UI.Text : UI.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            if (nameText.Length > 0)
                TextRenderer.DrawText(g, nameText, UI.HintFont,
                    new Rectangle(tx + iw.Width + UI.P(10), row.Y, row.Right - tx - iw.Width - UI.P(20), row.Height),
                    loggedIn ? UI.Muted : UI.Faint,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (!loggedIn)
                TextRenderer.DrawText(g, "未登录", UI.TagFont,
                    new Rectangle(row.Right - UI.P(58), row.Y, UI.P(50), row.Height),
                    UI.Faint, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        }

        private string Prompt(string title, string label, string def)
        {
            using (PromptDialog dlg = new PromptDialog(title, label, def))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) return dlg.Result;
            }
            return null;
        }

        private void AppendLog(string s)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLog), s); return; }
                txtLog.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\r\n");
                if (txtLog.Lines.Length > 400)
                {
                    List<string> lines = new List<string>(txtLog.Lines);
                    lines.RemoveRange(0, lines.Count - 400);
                    txtLog.Lines = lines.ToArray();
                }
            }
            catch { }
        }

        private void RefreshStudents()
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action(RefreshStudents)); return; }
                var sel = new HashSet<string>();
                foreach (object it in lstStudents.SelectedItems) sel.Add(IpOf(it));
                List<StudentInfo> list = sim.SnapshotStudents();
                lstStudents.BeginUpdate();
                lstStudents.Items.Clear();
                foreach (StudentInfo s in list) lstStudents.Items.Add(s.Display);
                for (int i = 0; i < lstStudents.Items.Count; i++)
                    if (sel.Contains(IpOf(lstStudents.Items[i]))) lstStudents.SetSelected(i, true);
                lstStudents.EndUpdate();
                int notLoggedIn = 0;
                foreach (StudentInfo s in list) if (!s.LoggedIn) notLoggedIn++;
                lblCount.Text = notLoggedIn > 0 ? ("在线 " + list.Count + " 台，未登录 " + notLoggedIn + " 台（检查频道是否一致）") : ("在线 " + list.Count + " 台");
                bool on = sim.Running;
                lblStatus.Text = on ? "运行中" : "未启动";
                lblStatus.ForeColor = on ? UI.Green : UI.Muted;
            }
            catch { }
        }

        internal string PickStudent(string title, string prompt)
        {
            var form = new Form();
            form.Text = title;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.StartPosition = FormStartPosition.CenterParent;
            form.BackColor = UI.Panel;
            form.ForeColor = UI.Text;
            form.ClientSize = new Size(UI.P(320), UI.P(360));
            form.MaximizeBox = false;
            form.MinimizeBox = false;

            var lbl = new Label();
            lbl.Text = prompt;
            lbl.Font = UI.HintFont;
            lbl.ForeColor = UI.Muted;
            lbl.Location = new Point(UI.P(14), UI.P(12));
            lbl.AutoSize = true;
            form.Controls.Add(lbl);

            var lb = new ListBox();
            lb.Font = UI.HintFont;
            lb.BackColor = UI.InputBg;
            lb.ForeColor = UI.Text;
            lb.BorderStyle = BorderStyle.FixedSingle;
            lb.Location = new Point(UI.P(14), UI.P(38));
            lb.Size = new Size(UI.P(292), UI.P(270));
            form.Controls.Add(lb);

            var ok = new FlatButton();
            ok.Text = "确定";
            ok.Size = new Size(UI.P(80), UI.P(30));
            ok.Location = new Point(UI.P(226), UI.P(318));
            form.Controls.Add(ok);

            string result = null;
            ok.Clicked += delegate { if (lb.SelectedIndex >= 0) { result = (string)lb.SelectedItem; form.Close(); } };
            form.FormClosed += delegate { if (result == null && lb.SelectedIndex >= 0) result = (string)lb.SelectedItem; };

            foreach (var s in sim.SnapshotStudents())
                lb.Items.Add(s.Display);
            if (lb.Items.Count > 0) lb.SelectedIndex = 0;
            form.ShowDialog();
            if (result == null) return null;
            int sp = result.IndexOf("  ");
            return sp > 0 ? result.Substring(0, sp) : result;
        }
    }
}
