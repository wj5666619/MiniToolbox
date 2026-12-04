using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>只读兼容信息窗：给 Win10 / Win11 用户和排障用，不改任何系统设置。</summary>
    class CompatForm : Form
    {
        readonly TextBox box;
        Point dragPt = Point.Empty;

        public CompatForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(660, 500);
            BackColor = UiKit.A(16, 20, 27);
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Text = Lang.T("系统兼容 · 栖岚匣", "Compatibility · PerchMist");
            Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiKit.AA(80, 150, 230, 255), 1f))
                    e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            };
            MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) dragPt = e.Location; };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && !dragPt.IsEmpty)
                    Location = new Point(Location.X + e.X - dragPt.X, Location.Y + e.Y - dragPt.Y);
            };
            MouseUp += delegate { dragPt = Point.Empty; };

            Label cap = new Label();
            cap.Text = Lang.T("Windows 10 / 11 兼容", "Windows 10 / 11 compatibility");
            cap.ForeColor = UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White;
            cap.Font = new Font(Ui2.FamilyName, 16F, FontStyle.Bold);
            cap.BackColor = Color.Transparent;
            cap.Location = new Point(28, 20);
            cap.AutoSize = true;
            Controls.Add(cap);

            Label sub = new Label();
            sub.Text = Lang.T("只读信息：系统版本、兼容层、OCR 语言包；不写注册表，不改设置。",
                "Read-only: OS build, compatibility layer and OCR languages; no registry or settings changes.");
            sub.ForeColor = UiKit.Paper ? Color.FromArgb(96, 87, 72) : UiKit.A(140, 152, 170);
            sub.Font = new Font(Ui2.FamilyName, 8.6F);
            sub.BackColor = Color.Transparent;
            sub.Location = new Point(30, 52);
            sub.Size = new Size(590, 20);
            Controls.Add(sub);

            int closeY = 18;
            RoundBtn close = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            close.Text = "✕";
            close.Font = new Font(Ui2.FamilyName, 8.5F, FontStyle.Bold);
            close.Size = new Size(30, 26);
            close.Location = new Point(ClientSize.Width - 46, closeY);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            Panel frame = new Panel();
            frame.Location = new Point(28, 84);
            frame.Size = new Size(604, 336);
            frame.BackColor = UiKit.AA(60, 130, 200, 255);
            frame.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiKit.AA(55, 125, 195, 255), 1f))
                    e.Graphics.DrawRectangle(p, 0, 0, frame.Width - 1, frame.Height - 1);
            };
            Controls.Add(frame);

            box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.WordWrap = false;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = UiKit.Paper ? UiKit.Current.SurfaceAlt : UiKit.A(20, 25, 34);
            box.ForeColor = UiKit.Paper ? Color.FromArgb(45, 40, 32) : UiKit.A(210, 222, 238);
            box.Font = new Font("Consolas", 9.2F);
            box.Location = new Point(12, 12);
            box.Size = new Size(580, 312);
            box.Text = SystemCompat.Report();
            frame.Controls.Add(box);

            RoundBtn copy = new RoundBtn(UiKit.A(30, 120, 106), Color.White);
            copy.Text = Lang.T("复制报告", "Copy report");
            copy.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            copy.Size = new Size(112, 34);
            copy.Location = new Point(28, 440);
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(SystemCompat.Report());
                    copy.Text = Lang.T("已复制", "Copied");
                }
                catch (Exception dg) { Diag.Swallow("CompatForm.cs:copy", dg); }
            };
            Controls.Add(copy);

            RoundBtn lang = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            lang.Text = Lang.T("OCR 语言设置", "OCR language");
            lang.Font = new Font(Ui2.FamilyName, 8.6F);
            lang.Size = new Size(130, 34);
            lang.Location = new Point(152, 440);
            lang.Click += delegate
            {
                if (!SystemCompat.OpenOcrLanguageSettings())
                    MessageBox.Show(Lang.T("无法打开系统语言设置，请手动打开「设置 → 时间和语言 → 语言和区域」。",
                        "Could not open Settings; open Settings → Time & Language → Language & Region manually."),
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            Controls.Add(lang);

            RoundBtn done = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            done.Text = Lang.T("关闭", "Close");
            done.Font = new Font(Ui2.FamilyName, 9F);
            done.Size = new Size(112, 34);
            done.Location = new Point(ClientSize.Width - 140, 440);
            done.Click += delegate { Close(); };
            Controls.Add(done);
        }
    }
}
