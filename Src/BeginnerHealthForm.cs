using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.24：只读一键体检的窗体。所有检查在后台线程执行，只读系统状态。
    class BeginnerHealthForm : Form
    {
        readonly int focus;
        readonly DateTime openedAt = DateTime.Now;   // 防连线：刚弹出的 300ms 内不接「去处理」，避免卡片点击的抬手误触
        readonly Panel scorePanel;
        readonly Panel body;
        readonly Label lblScan;
        readonly RoundBtn btnAgain;
        readonly RoundBtn btnClose;
        HealthReport report;
        Thread worker;
        bool closing;
        int score, ok, warn, bad;
        string scoreSummary = "";

        public string GoSlot = "";

        public BeginnerHealthForm(int focus)
        {
            this.focus = focus;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(680, 590);
            BackColor = UiKit.A(16, 20, 27);
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Text = Lang.T("一键体检 · 小工具箱", "Check-up · MiniToolbox");

            Label cap = new Label();
            cap.Text = Lang.T("一键体检", "One-click check-up");
            cap.ForeColor = UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White;
            cap.Font = new Font(Ui2.FamilyName, 17F, FontStyle.Bold);
            cap.BackColor = Color.Transparent;
            cap.Location = new Point(30, 22);
            cap.AutoSize = true;
            Controls.Add(cap);

            Label sub = new Label();
            sub.Text = Lang.T("只读检查：不清理、不改设置、不下载。先看清问题，再自己决定要不要处理。",
                "Read-only: no cleaning, no settings changes, no downloads. See the problem, then decide.");
            sub.ForeColor = UiKit.Paper ? Color.FromArgb(96, 87, 72) : UiKit.A(140, 152, 170);
            sub.Font = new Font(Ui2.FamilyName, 8.8F);
            sub.BackColor = Color.Transparent;
            sub.Location = new Point(32, 56);
            sub.Size = new Size(600, 20);
            Controls.Add(sub);

            btnClose = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            btnClose.Text = "✕";
            btnClose.Font = new Font(Ui2.FamilyName, 8.5F, FontStyle.Bold);
            btnClose.Size = new Size(30, 26);
            btnClose.Location = new Point(ClientSize.Width - 44, 18);
            btnClose.Click += delegate { Close(); };
            Controls.Add(btnClose);

            scorePanel = new Panel();
            scorePanel.BackColor = Color.Transparent;
            scorePanel.Location = new Point(30, 86);
            scorePanel.Size = new Size(620, 92);
            scorePanel.Paint += delegate(object s, PaintEventArgs e) { PaintScore(e.Graphics); };
            Controls.Add(scorePanel);

            body = new Panel();
            body.BackColor = UiKit.Paper ? Color.FromArgb(246, 240, 226) : UiKit.A(20, 25, 34);
            body.Location = new Point(30, 194);
            body.Size = new Size(620, 312);
            body.AutoScroll = true;
            body.Name = "healthBody";
            body.HandleCreated += delegate
            {
                try { DarkScrollBar.Attach(body); DarkScrollBar.HideHorz(body); }
                catch (Exception dgBhBody) { Diag.Swallow("BeginnerHealthForm.cs:scroll", dgBhBody); }
            };
            Controls.Add(body);

            lblScan = new Label();
            lblScan.Text = Lang.T("准备检查…", "Preparing…");
            lblScan.ForeColor = UiKit.Paper ? Color.FromArgb(96, 87, 72) : UiKit.A(146, 162, 182);
            lblScan.Font = new Font(Ui2.FamilyName, 8.5F);
            lblScan.BackColor = Color.Transparent;
            lblScan.Location = new Point(32, 518);
            lblScan.Size = new Size(500, 18);
            Controls.Add(lblScan);

            Label foot = new Label();
            foot.Text = Lang.T("全部检查只读；结果只保存在本窗口，关闭即丢弃。",
                "Everything is read-only; the report is discarded when this window closes.");
            foot.ForeColor = UiKit.Paper ? Color.FromArgb(120, 108, 90) : UiKit.A(110, 126, 146);
            foot.Font = new Font(Ui2.FamilyName, 8F);
            foot.BackColor = Color.Transparent;
            foot.Location = new Point(32, 538);
            foot.Size = new Size(420, 16);
            Controls.Add(foot);

            btnAgain = new RoundBtn(UiKit.A(30, 120, 106), Color.White);
            btnAgain.Text = Lang.T("重新检测", "Run again");
            btnAgain.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            btnAgain.Size = new Size(108, 34);
            btnAgain.Location = new Point(30, 552);
            btnAgain.Click += delegate { BeginScan(); };
            Controls.Add(btnAgain);

            RoundBtn close2 = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            close2.Text = Lang.T("关闭", "Close");
            close2.Font = new Font(Ui2.FamilyName, 9F);
            close2.Size = new Size(108, 34);
            close2.Location = new Point(ClientSize.Width - 138, 552);
            close2.Click += delegate { Close(); };
            Controls.Add(close2);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && e.Y < 72) DragWindow();
            };
            FormClosing += delegate
            {
                closing = true;
                try { if (worker != null && worker.IsAlive) worker.Abort(); } catch (Exception dgBh1) { Diag.Swallow("BeginnerHealthForm.cs:closing", dgBh1); }
            };
            Shown += delegate { BeginScan(); };
            Paint += delegate(object s, PaintEventArgs e) { PaintShell(e.Graphics); };
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int SendMessage(IntPtr hWnd, int wMsg, int wParam, int lParam);

        void DragWindow()
        {
            try { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); }
            catch (Exception dgBh2) { Diag.Swallow("BeginnerHealthForm.cs:drag", dgBh2); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                using (GraphicsPath p = UiKit.RoundedPath(new Rectangle(0, 0, Width, Height), 18))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception dgBh3) { Diag.Swallow("BeginnerHealthForm.cs:region", dgBh3); }
        }

        void PaintShell(Graphics g)
        {
            Rectangle rc = ClientRectangle;
            using (LinearGradientBrush br = new LinearGradientBrush(
                rc, UiKit.Paper ? UiKit.PaperBg : UiKit.A(24, 30, 40),
                UiKit.Paper ? Color.FromArgb(232, 222, 203) : UiKit.A(14, 18, 24), 90f))
                g.FillRectangle(br, rc);
            using (Pen edge = new Pen(UiKit.Paper ? Color.FromArgb(203, 192, 171) : UiKit.A(70, 88, 112), 1f))
                g.DrawRectangle(edge, 0, 0, rc.Width - 1, rc.Height - 1);
            using (SolidBrush ac = new SolidBrush(UiKit.Paper ? Color.FromArgb(196, 145, 62) : UiKit.A(52, 200, 176)))
                g.FillRectangle(ac, 30, 78, 56, 3);
            using (Font f = new Font(Ui2.FamilyName, 8F))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(120, 108, 90) : UiKit.A(104, 120, 140)))
            {
                StringFormat sf = new StringFormat(StringFormatFlags.NoWrap);
                sf.Alignment = StringAlignment.Far;
                g.DrawString(Lang.T("本次重点：", "Focus: ") + BeginnerHealth.FocusName(focus), f, b,
                    new RectangleF(380, 70, 270, 16), sf);
                sf.Dispose();
            }
        }

        void PaintScore(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rc = new Rectangle(0, 0, scorePanel.Width - 1, scorePanel.Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 12))
            {
                if (UiKit.Paper)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(rc,
                        Color.FromArgb(255, 252, 243), Color.FromArgb(246, 240, 226), 90F))
                        g.FillPath(br, path);
                }
                else
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(rc,
                        UiKit.A(55, 64, 82), UiKit.A(33, 39, 51), 90F))
                        g.FillPath(br, path);
                }
                using (Pen pp = new Pen(UiKit.Paper ? Color.FromArgb(255, 190, 177, 151) : UiKit.AA(48, 255, 255, 255), 1f))
                    g.DrawPath(pp, path);
                using (SolidBrush ac = new SolidBrush(ScoreColor()))
                    g.FillRectangle(ac, 0, 0, 4, rc.Height);
            }

            Color col = ScoreColor();
            using (Font f = new Font(Ui2.FamilyName, 31F, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(col))
                g.DrawString(score.ToString(), f, b, new PointF(20f, 14f));
            using (Font f = new Font(Ui2.FamilyName, 8.5F))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(112, 100, 84) : UiKit.A(140, 156, 176)))
                g.DrawString("/ 100", f, b, new PointF(92f, 58f));

            string summary = scoreSummary;
            if (summary.Length == 0) summary = Lang.T("正在读取系统状态…", "Reading system status…");
            using (Font f = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White))
                g.DrawString(summary, f, b, new PointF(130f, 16f));
            string detail = Lang.T("正常 ", "OK ") + ok + Lang.T(" · 注意 ", " · Warn ") + warn + Lang.T(" · 建议处理 ", " · Fix ") + bad;
            using (Font f = new Font("Microsoft YaHei UI", 8.5F))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(94, 84, 69) : UiKit.A(150, 164, 184)))
                g.DrawString(detail, f, b, new PointF(132f, 46f));
            using (Font f = new Font("Microsoft YaHei UI", 8F))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(120, 108, 90) : UiKit.A(110, 126, 146)))
                g.DrawString(Lang.T("所有项目只读；发现异常时，右侧「去处理」才会打开对应页面。",
                    "All read-only; “Open” only navigates to the matching page."), f, b, new PointF(132f, 66f));

            string tag = Lang.T("只读", "READ ONLY");
            Rectangle tr = new Rectangle(scorePanel.Width - 92, 14, 72, 22);
            using (GraphicsPath tp = UiKit.RoundedPath(tr, 11))
            {
                using (SolidBrush tb = new SolidBrush(UiKit.Paper ? Color.FromArgb(236, 226, 207) : UiKit.A(34, 43, 56)))
                    g.FillPath(tb, tp);
                using (Pen tp2 = new Pen(UiKit.Paper ? Color.FromArgb(190, 177, 151) : UiKit.AA(70, 255, 255, 255), 1f))
                    g.DrawPath(tp2, tp);
            }
            using (Font f = new Font(Ui2.FamilyName, 7.5F, FontStyle.Bold))
                TextRenderer.DrawText(g, tag, f, tr,
                    UiKit.Paper ? Color.FromArgb(110, 92, 62) : UiKit.A(130, 210, 190),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        Color ScoreColor()
        {
            if (score >= 85) return UiKit.Paper ? Color.FromArgb(24, 128, 108) : UiKit.A(52, 200, 176);
            if (score >= 65) return UiKit.Paper ? Color.FromArgb(176, 112, 28) : UiKit.A(240, 168, 90);
            return UiKit.Paper ? Color.FromArgb(176, 60, 52) : UiKit.A(240, 96, 96);
        }

        void BeginScan()
        {
            if (closing) return;
            if (worker != null && worker.IsAlive) return;
            btnAgain.Enabled = false;
            score = 0; ok = warn = bad = 0;
            scoreSummary = Lang.T("正在读取系统状态…", "Reading system status…");
            lblScan.Text = Lang.T("正在检查：系统与内存…", "Checking: system and memory…");
            scorePanel.Invalidate();
            while (body.Controls.Count > 0)
            {
                Control c = body.Controls[0];
                body.Controls.RemoveAt(0);
                try { c.Dispose(); } catch { }
            }
            try
            {
                worker = new Thread(delegate()
                {
                    HealthReport r = null;
                    try
                    {
                        r = BeginnerHealth.Run(focus, delegate(string step)
                        {
                            SafeStatus(Lang.T("正在检查：", "Checking: ") + step + "…");
                        });
                    }
                    catch (Exception ex)
                    {
                        try { Diag.Warn("体检线程异常：" + ex.Message); } catch { }
                    }
                    SafeReport(r);
                });
                worker.IsBackground = true;
                worker.Start();
            }
            catch (Exception dgBh4)
            {
                btnAgain.Enabled = true;
                lblScan.Text = Lang.T("体检启动失败，已记录日志。", "Could not start the check; logged.");
                Diag.Warn("体检启动失败：" + dgBh4.Message);
            }
        }

        void SafeStatus(string text)
        {
            if (closing) return;
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)delegate
                {
                    if (!closing && !IsDisposed) lblScan.Text = text;
                });
            }
            catch (Exception dgBh5) { Diag.Swallow("BeginnerHealthForm.cs:status", dgBh5); }
        }

        void SafeReport(HealthReport r)
        {
            if (closing) return;
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)delegate
                {
                    if (closing || IsDisposed) return;
                    ApplyReport(r);
                });
            }
            catch (Exception dgBh6) { Diag.Swallow("BeginnerHealthForm.cs:report", dgBh6); }
        }

        void ApplyReport(HealthReport r)
        {
            report = r;
            btnAgain.Enabled = true;
            if (r == null)
            {
                scoreSummary = Lang.T("检查没有完成", "The check did not finish");
                lblScan.Text = Lang.T("读取失败，请稍后重试；可到「关于」导出的日志里查原因。",
                    "Read failed; retry later, or check the log exported from About.");
                scorePanel.Invalidate();
                return;
            }
            score = r.Score; ok = r.Ok; warn = r.Warn; bad = r.Bad;
            if (bad > 0)
                scoreSummary = Lang.T("发现 " + bad + " 项优先处理", bad + " item(s) need attention");
            else if (warn > 0)
                scoreSummary = Lang.T("整体可用，" + warn + " 项建议看看", "Usable, " + warn + " item(s) to review");
            else
                scoreSummary = Lang.T("状态不错，没有发现明显问题", "Looks good; no obvious issues");
            lblScan.Text = Lang.T("检查完成 · 只读，未改动任何设置", "Done · read-only, nothing changed");
            scorePanel.Invalidate();

            body.SuspendLayout();
            while (body.Controls.Count > 0)
            {
                Control c = body.Controls[0];
                body.Controls.RemoveAt(0);
                try { c.Dispose(); } catch { }
            }
            for (int i = 0; i < r.Items.Count; i++)
            {
                HealthCheckRow row = new HealthCheckRow(r.Items[i], body.ClientSize.Width - 40);
                row.Location = new Point(4, 4 + i * 84);
                row.ActionClick += delegate(string action)
                {
                    if (action.Length == 0) return;
                    if ((DateTime.Now - openedAt).TotalMilliseconds < 300) return;
                    GoSlot = action;
                    Close();
                };
                body.Controls.Add(row);
            }
            body.ResumeLayout();
            try { body.AutoScrollPosition = new Point(0, 0); } catch { }
        }
    }

    // 单条体检结果：自绘卡片，只有存在对应页面时才出现「去处理」。
    class HealthCheckRow : Panel
    {
        readonly HealthItem item;
        bool hover;
        public event Action<string> ActionClick;

        public HealthCheckRow(HealthItem item, int width)
        {
            this.item = item;
            BackColor = Color.Transparent;
            Size = new Size(width < 420 ? 420 : width, 76);
            Cursor = item != null && item.Action != null && item.Action.Length > 0 ? Cursors.Hand : Cursors.Default;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            MouseEnter += delegate { hover = true; Invalidate(); };
            MouseLeave += delegate { hover = false; Invalidate(); };
            Click += delegate
            {
                if (item == null || item.Action == null || item.Action.Length == 0) return;
                if (ActionClick != null) ActionClick(item.Action);
            };
            string tip = item == null ? "" : item.Title + "\r\n" + item.Detail + "\r\n" + item.Hint;
            ToolTip tt = new ToolTip();
            tt.BackColor = UiKit.Paper ? Color.FromArgb(255, 252, 243) : UiKit.A(20, 25, 34);
            tt.ForeColor = UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White;
            tt.SetToolTip(this, tip);
            tt.ShowAlways = true;
            tt.SetToolTip(this, tip);
        }

        Color SevColor()
        {
            if (item == null || item.Sev == 0) return UiKit.Paper ? Color.FromArgb(24, 128, 108) : UiKit.A(52, 200, 176);
            if (item.Sev == 1) return UiKit.Paper ? Color.FromArgb(176, 112, 28) : UiKit.A(240, 168, 90);
            return UiKit.Paper ? Color.FromArgb(176, 60, 52) : UiKit.A(240, 96, 96);
        }

        string SevText()
        {
            if (item == null || item.Sev == 0) return Lang.T("正常", "OK");
            if (item.Sev == 1) return Lang.T("注意", "Review");
            return Lang.T("建议处理", "Fix");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (item == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 10))
            {
                Color top = UiKit.Paper
                    ? (hover ? Color.FromArgb(255, 252, 243) : Color.FromArgb(250, 245, 233))
                    : (hover ? UiKit.A(58, 68, 87) : UiKit.A(43, 50, 65));
                Color bot = UiKit.Paper
                    ? (hover ? Color.FromArgb(247, 241, 228) : Color.FromArgb(242, 235, 220))
                    : (hover ? UiKit.A(39, 46, 60) : UiKit.A(30, 35, 46));
                using (LinearGradientBrush br = new LinearGradientBrush(rc, top, bot, 90F))
                    g.FillPath(br, path);
                using (Pen pp = new Pen(UiKit.Paper ? Color.FromArgb(210, 198, 176) : UiKit.AA(54, 255, 255, 255), 1f))
                    g.DrawPath(pp, path);
                using (SolidBrush ac = new SolidBrush(SevColor()))
                    g.FillRectangle(ac, 0, 0, 4, rc.Height);
            }

            Color sev = SevColor();
            using (SolidBrush db = new SolidBrush(sev))
                g.FillEllipse(db, 16, 24, 8, 8);
            using (Font f = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White))
                g.DrawString(item.Title, f, b, new PointF(34f, 9f));

            Rectangle sevR = new Rectangle(Width - 78, 10, 64, 20);
            using (GraphicsPath sp = UiKit.RoundedPath(sevR, 10))
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(UiKit.Paper ? 30 : 34, sev)))
                    g.FillPath(sb, sp);
                using (Pen pen = new Pen(Color.FromArgb(UiKit.Paper ? 150 : 120, sev), 1f))
                    g.DrawPath(pen, sp);
            }
            using (Font f = new Font(Ui2.FamilyName, 7.5F, FontStyle.Bold))
                TextRenderer.DrawText(g, SevText(), f, sevR,
                    UiKit.Paper ? UiKit.Darken(sev, 40) : UiKit.Lighten(sev, 30),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int textW = Width - 160;
            using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                using (Font f = new Font("Microsoft YaHei UI", 8.2F))
                using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(82, 73, 60) : UiKit.A(164, 178, 198)))
                    g.DrawString(item.Detail, f, b, new RectangleF(34f, 32f, textW, 18f), sf);
                using (Font f = new Font("Microsoft YaHei UI", 7.8F))
                using (SolidBrush b = new SolidBrush(UiKit.Paper ? Color.FromArgb(112, 100, 84) : UiKit.A(120, 136, 156)))
                    g.DrawString(item.Hint, f, b, new RectangleF(34f, 52f, Width - 150f, 16f), sf);
            }

            if (item.Action != null && item.Action.Length > 0)
            {
                Rectangle ar = new Rectangle(Width - 92, 42, 78, 24);
                using (GraphicsPath ap = UiKit.RoundedPath(ar, 12))
                {
                    using (SolidBrush ab = new SolidBrush(UiKit.Paper ? Color.FromArgb(244, 237, 222) : UiKit.A(31, 45, 50)))
                        g.FillPath(ab, ap);
                    using (Pen pen = new Pen(Color.FromArgb(UiKit.Paper ? 170 : 110, sev), 1f))
                        g.DrawPath(pen, ap);
                }
                using (Font f = new Font(Ui2.FamilyName, 7.8F, FontStyle.Bold))
                    TextRenderer.DrawText(g, Lang.T("去处理 ›", "Open ›"), f, ar,
                        UiKit.Paper ? UiKit.Darken(sev, 40) : UiKit.Lighten(sev, 25),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}
