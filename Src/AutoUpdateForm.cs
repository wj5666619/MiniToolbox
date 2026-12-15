using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.44.0：自动更新设置面板。改动即时落盘，关闭窗口不需要“保存”。
    class AutoUpdateForm : Form
    {
        bool en;
        ToggleSwitch toggle;
        ComboBox cbFreq;
        Label btnStable, btnBeta, lblLast, lblSaved;

        string T(string zh, string en2) { return Lang.T(zh, en2); }

        public AutoUpdateForm(bool langEn)
        {
            en = langEn;
            AutoUpdateCfg.Load();
            FormBorderStyle = FormBorderStyle.None;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(700, 510);
            BackColor = UiKit.Paper ? UiKit.PaperBg : UiKit.A(20, 24, 31);
            Font = new Font("Microsoft YaHei UI", 9F);
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;

            Panel bar = new Panel();
            bar.BackColor = UiKit.A(26, 30, 38);
            bar.Location = new Point(0, 0);
            bar.Size = new Size(700, 48);
            Controls.Add(bar);

            Label title = new Label();
            title.Text = T("自动更新", "Automatic updates");
            title.ForeColor = UiKit.A(234, 238, 246);
            title.Font = new Font("Microsoft YaHei UI", 11.5F, FontStyle.Bold);
            title.BackColor = Color.Transparent;
            title.Location = new Point(24, 13);
            title.AutoSize = true;
            bar.Controls.Add(title);

            Label close = new Label();
            close.Text = "×";
            close.TextAlign = ContentAlignment.MiddleCenter;
            close.ForeColor = UiKit.A(150, 158, 172);
            close.BackColor = Color.Transparent;
            close.Font = new Font("Segoe UI", 13F);
            close.Cursor = Cursors.Hand;
            close.Location = new Point(656, 10);
            close.Size = new Size(30, 28);
            close.Click += delegate { Close(); };
            bar.Controls.Add(close);

            Point drag = Point.Empty;
            bar.MouseDown += delegate(object s, MouseEventArgs e) { drag = e.Location; };
            bar.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && drag != Point.Empty)
                    Location = new Point(Location.X + e.X - drag.X, Location.Y + e.Y - drag.Y);
            };
            bar.MouseUp += delegate { drag = Point.Empty; };

            Panel card = new Panel();
            card.Location = new Point(22, 66);
            card.Size = new Size(656, 360);
            card.BackColor = UiKit.A(26, 30, 38);
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using (GraphicsPath p = UiKit.RoundedPath(r, 12))
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(r, UiKit.A(40, 46, 58), UiKit.A(25, 29, 37), 78f))
                        g.FillPath(b, p);
                    using (Pen pen = new Pen(UiKit.AA(46, 255, 255, 255), 1f))
                        g.DrawPath(pen, p);
                }
            };
            Controls.Add(card);

            int ly = 24;
            AddLabel(card, T("自动检查更新", "Check for updates automatically"),
                T("启动后在后台静默比对版本，有新版本只提示，不打断使用。", "Runs quietly in the background; only notifies when a new version exists."), ly);

            toggle = new ToggleSwitch();
            toggle.On = AutoUpdateCfg.AutoEnabled;
            toggle.Location = new Point(574, ly);
            toggle.Size = new Size(46, 26);
            toggle.Changed += delegate
            {
                AutoUpdateCfg.SetAuto(toggle.On);
                cbFreq.Enabled = toggle.On;
                SaveHint();
            };
            card.Controls.Add(toggle);

            ly += 78;
            Divider(card, ly - 14);
            AddLabel(card, T("检查频率", "Check frequency"),
                T("“每次启动”会在每次打开程序时检查；其余频率按上次检查时间计算。", "Startup checks on every launch; other options use the last check time."), ly);

            string[] items = { T("每次启动", "Every launch"), T("每天", "Daily"), T("每 3 天", "Every 3 days"), T("每周", "Weekly") };
            cbFreq = V71Ui.Combo(items, 478, ly - 2, 158);
            cbFreq.Enabled = toggle.On;
            cbFreq.SelectedIndex = FreqIndex(AutoUpdateCfg.Frequency);
            cbFreq.SelectedIndexChanged += delegate
            {
                AutoUpdateCfg.SetFrequency(FreqKey(cbFreq.SelectedIndex));
                SaveHint();
            };
            card.Controls.Add(cbFreq);

            ly += 78;
            Divider(card, ly - 14);
            AddLabel(card, T("更新通道", "Update channel"),
                T("测试版没有独立清单时自动回退正式版；正式版只接收稳定构建。", "Beta falls back to stable when no beta manifest exists."), ly);

            btnStable = ChannelButton(card, T("正式版", "Stable"), 468, ly - 3, false);
            btnBeta = ChannelButton(card, T("测试版", "Beta"), 566, ly - 3, true);
            RefreshChannel();

            ly += 78;
            Divider(card, ly - 14);
            AddTitle(card, T("上次检查时间", "Last checked"), ly);

            lblLast = new Label();
            lblLast.Text = AutoUpdateCfg.LastText();
            lblLast.ForeColor = UiKit.A(176, 188, 206);
            lblLast.Font = new Font("Microsoft YaHei UI", 9F);
            lblLast.BackColor = Color.Transparent;
            lblLast.Location = new Point(24, ly + 26);
            lblLast.AutoSize = true;
            card.Controls.Add(lblLast);

            RoundBtn check = new RoundBtn(UiKit.A(44, 52, 66), UiKit.A(226, 232, 240));
            check.Text = T("立即检查", "Check now");
            check.Font = new Font("Microsoft YaHei UI", 8.5F);
            check.Location = new Point(530, ly + 18);
            check.Size = new Size(100, 28);
            check.Click += delegate
            {
                AutoUpdateCfg.Save();
                using (UpdateForm uf = new UpdateForm(en))
                {
                    uf.autoRun = true;
                    // v20.8.3：更新界面是独立弹窗窗口，直接弹在这层上面
                    try { uf.ShowDialog(this); }
                    catch (Exception ex2) { Diag.Swallow("AutoUpdateForm.cs:showdlg", ex2); }
                }
                lblLast.Text = AutoUpdateCfg.LastText();
            };
            card.Controls.Add(check);

            Label note = new Label();
            note.Text = T("设置保存在程序目录的「更新设置.txt」，更新覆盖 exe 时保留；删除该文件即恢复默认。",
                "Saved to 更新设置.txt next to the executable; deleting it restores defaults.");
            note.ForeColor = UiKit.Paper ? UiKit.Ink : UiKit.A(112, 124, 142);
            note.Font = new Font("Microsoft YaHei UI", 8.5F);
            note.BackColor = Color.Transparent;
            note.Location = new Point(24, 444);
            note.Size = new Size(570, 20);
            Controls.Add(note);

            lblSaved = new Label();
            lblSaved.Text = "";
            lblSaved.ForeColor = UiKit.A(92, 226, 178);
            lblSaved.Font = new Font("Microsoft YaHei UI", 8.5F);
            lblSaved.BackColor = Color.Transparent;
            lblSaved.Location = new Point(24, 472);
            lblSaved.AutoSize = true;
            Controls.Add(lblSaved);

            Label ok = new Label();
            ok.Text = T("完成", "Done");
            ok.ForeColor = UiKit.A(226, 232, 240);
            ok.BackColor = UiKit.A(44, 52, 66);
            ok.Font = new Font("Microsoft YaHei UI", 8.5F);
            ok.TextAlign = ContentAlignment.MiddleCenter;
            ok.Cursor = Cursors.Hand;
            ok.Location = new Point(610, 462);
            ok.Size = new Size(72, 30);
            ok.Click += delegate { Close(); };
            Controls.Add(ok);
        }

        static int FreqIndex(string key)
        {
            if (key == "daily") return 1;
            if (key == "3days") return 2;
            if (key == "weekly") return 3;
            return 0;
        }

        static string FreqKey(int index)
        {
            if (index == 1) return "daily";
            if (index == 2) return "3days";
            if (index == 3) return "weekly";
            return "startup";
        }

        void AddTitle(Control parent, string title, int y)
        {
            Label t = new Label();
            t.Text = title;
            t.ForeColor = UiKit.A(226, 232, 240);
            t.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            t.BackColor = Color.Transparent;
            t.Location = new Point(24, y);
            t.AutoSize = true;
            parent.Controls.Add(t);
        }

        void AddLabel(Control parent, string title, string desc, int y)
        {
            AddTitle(parent, title, y);
            Label d = new Label();
            d.Text = desc;
            d.ForeColor = UiKit.A(128, 140, 158);
            d.Font = new Font("Microsoft YaHei UI", 8.5F);
            d.BackColor = Color.Transparent;
            d.Location = new Point(24, y + 26);
            d.Size = new Size(470, 18);
            d.AutoEllipsis = true;
            parent.Controls.Add(d);
        }

        static void Divider(Control parent, int y)
        {
            Panel line = new Panel();
            line.BackColor = UiKit.A(44, 50, 62);
            line.Location = new Point(22, y);
            line.Size = new Size(536, 1);
            parent.Controls.Add(line);
        }

        Label ChannelButton(Control parent, string text, int x, int y, bool beta)
        {
            Label b = new Label();
            b.Text = text;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.Font = new Font("Microsoft YaHei UI", 8.5F);
            b.Cursor = Cursors.Hand;
            b.Location = new Point(x, y);
            b.Size = new Size(88, 28);
            b.Click += delegate
            {
                AutoUpdateCfg.SetChannel(beta ? "beta" : "stable");
                RefreshChannel();
                SaveHint();
            };
            parent.Controls.Add(b);
            return b;
        }

        void RefreshChannel()
        {
            bool beta = AutoUpdateCfg.Channel == "beta";
            btnStable.BackColor = beta ? UiKit.A(38, 44, 55) : UiKit.A(72, 96, 180);
            btnStable.ForeColor = beta ? UiKit.A(150, 162, 182) : Color.White;
            btnBeta.BackColor = beta ? UiKit.A(88, 70, 160) : UiKit.A(38, 44, 55);
            btnBeta.ForeColor = beta ? Color.White : UiKit.A(150, 162, 182);
        }

        void SaveHint()
        {
            if (lblSaved != null) lblSaved.Text = T("已保存", "Saved");
        }
    }

    // 深色胶囊开关：轨道 + 圆形滑块，只处理鼠标点击，不引入额外依赖。
    class ToggleSwitch : Control
    {
        bool on;
        public event EventHandler Changed;

        public bool On
        {
            get { return on; }
            set { on = value; Invalidate(); }
        }

        public ToggleSwitch()
        {
            Size = new Size(46, 26);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override void OnClick(EventArgs e)
        {
            on = !on;
            Invalidate();
            if (Changed != null) Changed(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle track = new Rectangle(0, 3, Width - 1, Height - 7);
            using (GraphicsPath p = UiKit.RoundedPath(track, track.Height / 2))
            {
                using (SolidBrush b = new SolidBrush(on ? UiKit.A(112, 92, 232) : UiKit.A(54, 60, 74)))
                    g.FillPath(b, p);
                using (Pen pen = new Pen(on ? UiKit.A(152, 132, 255) : UiKit.A(78, 86, 104), 1f))
                    g.DrawPath(pen, p);
            }
            int d = Height - 10;
            int x = on ? Width - d - 5 : 5;
            using (SolidBrush b = new SolidBrush(on ? Color.White : UiKit.A(190, 198, 212)))
                g.FillEllipse(b, x, 5, d, d);
        }
    }
}
