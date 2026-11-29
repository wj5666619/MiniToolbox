using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Text;

namespace ShutdownTool
{
    // v19.19 外观设置：两套皮肤缩略预览 + 主题包 + 界面缩放滑杆
    // v19.6 加「主题包」：皮肤 + 音色一次切换（强调色本来就随皮肤色相走，不用另设）
    class AppearanceForm : Form
    {
        int pickSkin = UiKit.SkinIdx;          // 预览里点中的那套（未应用）
        int pickPack = Sfx.Pack;
        int pickScale = (int)Math.Round(Ui2.UiScale * 100);
        bool wasSkinChanged, wasScaleChanged, wasPackChanged;

        // v19.19 主题包：只留两套，名字 / 说明 / 皮肤索引 / 音色索引
        static readonly string[] PK_NAME = { "静谧便当", "纸感手绘" };
        static readonly string[] PK_SUB = { "暖墨绿 · 安静", "米白纸 · 暖墨" };
        static readonly int[] PK_SKIN = { 0, 1 };
        static readonly int[] PK_PACK = { 1, 2 };

        static readonly Color[] P_BG =
        {
            Color.FromArgb(14, 21, 17), Color.FromArgb(245, 239, 226)
        };
        static readonly Color[] P_CARD =
        {
            Color.FromArgb(31, 42, 36), Color.FromArgb(255, 252, 243)
        };
        static readonly Color[] P_ACC =
        {
            Color.FromArgb(63, 183, 154), Color.FromArgb(196, 145, 62)
        };
        static string T(string zh, string en) { return Lang.T(zh, en); }

        public AppearanceForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(652, 546);
            BackColor = UiKit.Paper ? UiKit.PaperBg : UiKit.A(14, 19, 16);
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9F);

            Panel bar = new Panel();
            bar.BackColor = UiKit.Paper ? Color.FromArgb(46, 39, 30) : UiKit.A(22, 30, 26);
            bar.Location = new Point(0, 0);
            bar.Size = new Size(652, 44);
            Controls.Add(bar);

            Label ti = new Label();
            ti.Text = T("外观与缩放", "Appearance & scale");
            ti.ForeColor = UiKit.Paper ? Color.FromArgb(247, 241, 228) : Color.FromArgb(236, 242, 236);
            ti.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            ti.BackColor = Color.Transparent;
            ti.Location = new Point(18, 12);
            ti.AutoSize = true;
            bar.Controls.Add(ti);

            Button x = new Button();
            x.Text = "✕";
            x.FlatStyle = FlatStyle.Standard;
            x.FlatAppearance.BorderSize = 0;
            x.BackColor = UiKit.Paper ? Color.FromArgb(46, 39, 30) : UiKit.A(22, 30, 26);
            x.ForeColor = UiKit.Paper ? Color.FromArgb(196, 183, 160) : UiKit.A(150, 168, 158);
            x.Location = new Point(610, 9);
            x.Size = new Size(32, 26);
            x.TabStop = false;
            x.Click += delegate { Close(); };
            bar.Controls.Add(x);

            Point dp = Point.Empty;
            bar.MouseDown += delegate (object s, MouseEventArgs e) { dp = e.Location; };
            bar.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && dp != Point.Empty)
                    Location = new Point(Location.X + e.X - dp.X, Location.Y + e.Y - dp.Y);
            };
            bar.MouseUp += delegate { dp = Point.Empty; };

            // ---------- 主题包 ----------
            Label capP = new Label();
            capP.Text = T("两种性格（皮肤 + 音色一次切换，选完点「应用并重启」）", "Two personalities — skin + sound tone");
            capP.ForeColor = UiKit.Paper ? Color.FromArgb(112, 99, 80) : UiKit.A(146, 162, 152);
            capP.Font = new Font("Microsoft YaHei UI", 8.5F);
            capP.BackColor = Color.Transparent;
            capP.Location = new Point(20, 56);
            capP.AutoSize = true;
            Controls.Add(capP);

            // 主题包两块直接画在窗体上，避免子 Panel 在纸感底色上被重复刷掉
            Paint += delegate (object s2, PaintEventArgs e2)
            {
                DrawPack(e2.Graphics, new Rectangle(20, 80, 298, 66), 0, pickSkin == 0);
                DrawPack(e2.Graphics, new Rectangle(334, 80, 298, 66), 1, pickSkin == 1);
            };
            MouseClick += delegate (object s2, MouseEventArgs e2)
            {
                if (e2.Y < 80 || e2.Y > 146) return;
                int pi = e2.X < 326 ? 0 : 1;
                if (e2.X < 20 || e2.X > 632) return;
                pickSkin = PK_SKIN[pi];
                pickPack = PK_PACK[pi];
                SyncFlags();
                Sfx.Click();
                Invalidate(true);
            };
            Cursor = Cursors.Default;

            // ---------- 皮肤 ----------
            Label cap1 = new Label();
            cap1.Text = T("界面风格（也可以单独换皮肤）", "Style — click to preview");
            cap1.ForeColor = UiKit.Paper ? Color.FromArgb(112, 99, 80) : UiKit.A(146, 162, 152);
            cap1.Font = new Font("Microsoft YaHei UI", 8.5F);
            cap1.BackColor = Color.Transparent;
            cap1.Location = new Point(20, 164);
            cap1.AutoSize = true;
            Controls.Add(cap1);

            Panel[] cards = new Panel[UiKit.SKIN_NAMES.Length];
            for (int i = 0; i < UiKit.SKIN_NAMES.Length; i++)
            {
                int idx = i;
                int col = i % 2, row = i / 2;
                Panel pc = new Panel();
                pc.Location = new Point(20 + col * 314, 186 + row * 160);
                pc.Size = new Size(298, 146);
                pc.Cursor = Cursors.Hand;
                pc.BackColor = P_BG[idx];
                pc.Paint += delegate (object s2, PaintEventArgs e2) { DrawThumb(e2.Graphics, (Control)s2, idx, pickSkin == idx); };
                pc.Click += delegate { pickSkin = idx; SyncFlags(); Sfx.Click(); Invalidate(true); };
                Controls.Add(pc);
                pc.BringToFront();
                cards[i] = pc;

                Label ln = new Label();
                ln.Text = UiKit.SKIN_NAMES[i];
                ln.ForeColor = idx == 1 ? UiKit.Ink : Color.FromArgb(222, 237, 229);
                ln.BackColor = Color.Transparent;
                ln.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
                ln.Location = new Point(10, 3);
                ln.AutoSize = false;
                ln.Cursor = Cursors.Hand;
                ln.Size = new Size(176, 18);
                ln.Click += delegate { pickSkin = idx; SyncFlags(); Sfx.Click(); Invalidate(true); };
                pc.Controls.Add(ln);
            }

            // ---------- 缩放 ----------
            Label cap2 = new Label();
            cap2.Text = T("界面缩放（改完需要重启一次才生效）", "UI scale — takes effect after restart");
            cap2.ForeColor = UiKit.Paper ? Color.FromArgb(112, 99, 80) : UiKit.A(146, 162, 152);
            cap2.Font = new Font("Microsoft YaHei UI", 8.5F);
            cap2.BackColor = Color.Transparent;
            cap2.Location = new Point(20, 360);
            cap2.AutoSize = true;
            Controls.Add(cap2);

            ScaleSlider tb = new ScaleSlider();
            tb.Minimum = 95;
            tb.Maximum = 115;
            tb.Value = Math.Max(95, Math.Min(115, pickScale));
            tb.Location = new Point(20, 384);
            tb.Size = new Size(296, 26);
            Controls.Add(tb);

            Label pct = new Label();
            pct.Text = pickScale + "%";
            pct.ForeColor = UiKit.Paper ? P_ACC[1] : P_ACC[0];
            pct.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            pct.BackColor = Color.Transparent;
            pct.Location = new Point(326, 386);
            pct.Size = new Size(70, 24);
            Controls.Add(pct);

            Button sysBtn = new RoundBtn(UiKit.Paper ? Color.FromArgb(232, 223, 207) : UiKit.A(40, 48, 62), UiKit.Paper ? UiKit.Ink : UiKit.A(230, 236, 244));
            sysBtn.Text = T("跟随系统 DPI", "Match system DPI");
            sysBtn.Font = new Font("Microsoft YaHei UI", 8.5F);
            sysBtn.Location = new Point(400, 382);
            sysBtn.Size = new Size(112, 30);
            sysBtn.Click += delegate
            {
                int dpiPct = SystemDpiPercent();
                tb.Value = Math.Max(95, Math.Min(115, dpiPct));
                Sfx.Click();
            };
            Controls.Add(sysBtn);

            Label sysTip = new Label();
            sysTip.Text = T("当前系统：" + SystemDpiPercent() + "%（超过 115% 会按 115% 渲染，避免卡片溢出）", "System: " + SystemDpiPercent() + "%");
            sysTip.ForeColor = UiKit.A(120, 130, 146);
            sysTip.Font = new Font("Microsoft YaHei UI", 8F);
            sysTip.BackColor = Color.Transparent;
            sysTip.Location = new Point(20, 422);
            sysTip.Size = new Size(560, 18);
            Controls.Add(sysTip);

            tb.ValueChanged += delegate
            {
                pickScale = tb.Value;
                pct.Text = tb.Value + "%";
                wasScaleChanged = (tb.Value != (int)Math.Round(Ui2.UiScale * 100));
            };

            Button apply = new RoundBtn(UiKit.Paper ? P_ACC[1] : P_ACC[0], UiKit.Ink);
            apply.Text = T("应用并重启", "Apply & restart");
            apply.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            apply.Location = new Point(404, 488);
            apply.Size = new Size(124, 34);
            apply.Click += delegate { Apply(true); };
            Controls.Add(apply);

            Button cancel = new RoundBtn(UiKit.Paper ? Color.FromArgb(238, 231, 217) : UiKit.A(40, 48, 62), UiKit.Paper ? UiKit.Ink : UiKit.A(226, 232, 240));
            cancel.Text = T("关闭", "Close");
            cancel.Font = new Font("Microsoft YaHei UI", 9F);
            cancel.Location = new Point(532, 488);
            cancel.Size = new Size(94, 34);
            cancel.Click += delegate { Apply(false); };
            Controls.Add(cancel);

            KeyDown += delegate (object s2, KeyEventArgs e2) { if (e2.KeyCode == Keys.Escape) Close(); };
            SyncFlags();
        }

        void SyncFlags()
        {
            wasSkinChanged = (pickSkin != UiKit.SkinIdx);
            wasPackChanged = (pickPack != Sfx.Pack);
        }

        static int SystemDpiPercent()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return (int)Math.Round(g.DpiX / 96f * 100);
            }
            catch { return 100; }
        }

        void Apply(bool restart)
        {
            try
            {
                if (wasPackChanged) Sfx.SetPack(pickPack);
                if (wasSkinChanged) UiKit.ApplySkin(pickSkin, true);
                if (wasScaleChanged) Ui2.SaveUiScale(pickScale);
                string pkn = "自定义";
                for (int i = 0; i < PK_PACK.Length; i++) if (PK_PACK[i] == pickPack) { pkn = PK_NAME[i]; break; }
                Diag.Info("外观应用：主题包 " + pkn + " / 皮肤 " + pickSkin + " / 缩放 " + pickScale + "% / 重启=" + restart);
                if (wasSkinChanged || wasScaleChanged || wasPackChanged)
                    Sfx.Ok();
                else
                    Sfx.Click();
            }
            catch (Exception dg259_1) { Diag.Swallow("AppearanceForm.cs:259", dg259_1); }
            if (restart && (wasSkinChanged || wasScaleChanged))
            {
                try { Application.Restart(); return; } catch (Exception dg262_1) { Diag.Swallow("AppearanceForm.cs:262", dg262_1); }
            }
            Close();
        }

        // 主题包小卡：肤色块 + 声波三条 + 名字与配置
        void DrawPack(Graphics g, Rectangle r, int idx, bool selected)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int sk = PK_SKIN[idx];
            int w = r.Width, h = r.Height;
            Rectangle rr = new Rectangle(r.X, r.Y, w - 1, h - 1);
            using (GraphicsPath pa = UiKit.RoundedPath(rr, 6))
            using (SolidBrush b = new SolidBrush(P_BG[sk]))
            {
                g.FillPath(b, pa);
                using (Pen p = new Pen(selected ? P_ACC[sk] : UiKit.A(48, 56, 70), selected ? 2f : 1f))
                    g.DrawPath(p, pa);
            }
            bool paper = sk == 1;
            using (SolidBrush b = new SolidBrush(selected ? P_ACC[sk] : Color.FromArgb(110, P_ACC[sk])))
                g.FillRectangle(b, r.X + 10, r.Y + 14, 3, h - 28);
            using (Font f1 = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
                TextRenderer.DrawText(g, PK_NAME[idx], f1, new Point(r.X + 22, r.Y + 10),
                    paper ? UiKit.Ink : UiKit.A(232, 240, 234));
            using (Font f2 = new Font("Microsoft YaHei UI", 8F))
                TextRenderer.DrawText(g, PK_SUB[idx], f2, new Point(r.X + 22, r.Y + 32),
                    paper ? Color.FromArgb(110, 30, 27, 22) : UiKit.A(146, 162, 152));
            if (selected)
            {
                using (Font f3 = new Font("Segoe UI", 9F, FontStyle.Bold))
                    TextRenderer.DrawText(g, "✓", f3, new Point(r.Right - 28, r.Y + 10), paper ? UiKit.Ink : P_ACC[sk]);
            }
        }

        // 缩略预览：底色 + 一块卡片 + 强调色条 + 两条"文字"，做成小界面而不是色板
        void DrawThumb(Graphics g, Control c, int idx, bool selected)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
            using (GraphicsPath pa = UiKit.RoundedPath(r, 6))
            {
                using (SolidBrush b = new SolidBrush(P_BG[idx]))
                    g.FillPath(b, pa);
                using (Pen p = new Pen(selected ? P_ACC[idx] : Color.FromArgb(48, 206, 220, 210), selected ? 2f : 1f))
                    g.DrawPath(p, pa);
            }

            bool paper = idx == 1;
            // 左侧竖栏
            using (SolidBrush sb = new SolidBrush(selected ? P_ACC[idx] : Color.FromArgb(70, P_ACC[idx])))
                g.FillRectangle(sb, 0, 0, 4, c.Height);

            // 卡片区
            Rectangle cr = new Rectangle(14, 30, c.Width - 28, c.Height - 46);
            using (GraphicsPath cp = UiKit.RoundedPath(cr, paper ? 3 : 7))
            {
                using (SolidBrush b = new SolidBrush(P_CARD[idx]))
                    g.FillPath(b, cp);
                using (Pen p = new Pen(paper
                    ? Color.FromArgb(190, 24, 22, 20)
                    : Color.FromArgb(52, 222, 238, 227), 1f))
                    g.DrawPath(p, cp);
            }

            if (paper)
            {
                // 手账：淡横线 + 左侧红棕页边线
                using (Pen rl = new Pen(Color.FromArgb(30, 150, 134, 105), 1f))
                    for (int y = cr.Y + 28; y < cr.Bottom - 12; y += 18)
                        g.DrawLine(rl, cr.X + 12, y, cr.Right - 12, y);
                using (Pen ml = new Pen(Color.FromArgb(90, 170, 96, 66), 1f))
                    g.DrawLine(ml, cr.X + 34, cr.Y + 3, cr.X + 34, cr.Bottom - 3);
            }
            else
            {
                // 便当：两条分格线 + 一颗青玉圆点
                using (Pen sp = new Pen(Color.FromArgb(36, 226, 240, 230), 1f))
                {
                    g.DrawLine(sp, cr.X + cr.Width / 3, cr.Y + 36, cr.X + cr.Width / 3, cr.Bottom - 8);
                    g.DrawLine(sp, cr.X + cr.Width * 2 / 3, cr.Y + 36, cr.X + cr.Width * 2 / 3, cr.Bottom - 8);
                }
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(80, 63, 183, 154)))
                    g.FillEllipse(dot, cr.Right - 28, cr.Y + 10, 10, 10);
            }

            // 顶条 + 两条假文字
            using (SolidBrush b = new SolidBrush(P_ACC[idx]))
            {
                g.FillRectangle(b, 24, 40, 44, 4);
                g.FillRectangle(b, 24, 54, c.Width - 70, 2);
                g.FillRectangle(b, 24, 62, (c.Width - 70) * 2 / 3, 2);
            }
            using (SolidBrush b = new SolidBrush(paper ? Color.FromArgb(32, 30, 25) : Color.FromArgb(150, 166, 156)))
                g.FillRectangle(b, 24, c.Height - 26, 60, 3);

            using (Font f = new Font("Microsoft YaHei UI", 8F))
                TextRenderer.DrawText(g, "Aa", f, new Point(c.Width - 30, c.Height - 30),
                    paper ? UiKit.Ink : UiKit.A(216, 232, 222));

            if (selected)
            {
                using (Font f2 = new Font("Segoe UI", 10F, FontStyle.Bold))
                    TextRenderer.DrawText(g, "✓", f2, new Point(c.Width - 22, 4), P_ACC[idx]);
            }
        }
        // v19.19：原生 TrackBar 在深色外观里是一整条系统白轨，和两套皮肤都不搭。
        // 这里自绘一条 95–115% 的滑轨：便当青玉 / 纸感黄铜，和窗口其余控件同一套语言。
        class ScaleSlider : Control
        {
            int _min = 95, _max = 115, _val = 100;
            bool drag;
            public event EventHandler ValueChanged;
            public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
            public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }
            public int Value
            {
                get { return _val; }
                set
                {
                    int v = Math.Max(_min, Math.Min(_max, value));
                    if (v == _val) return;
                    _val = v;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
            public ScaleSlider()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Height = 26;
                TabStop = false;
                Cursor = Cursors.Hand;
            }
            int Pad { get { return 10; } }
            int ThumbX()
            {
                if (_max <= _min) return Pad;
                double t = (double)(_val - _min) / (_max - _min);
                return Pad + (int)Math.Round(t * Math.Max(1, Width - Pad * 2));
            }
            void SetFromX(int x)
            {
                double t = (double)(x - Pad) / Math.Max(1, Width - Pad * 2);
                if (t < 0) t = 0;
                if (t > 1) t = 1;
                Value = _min + (int)Math.Round(t * (_max - _min));
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool paper = UiKit.Paper;
                Color track = paper ? Color.FromArgb(203, 192, 171) : Color.FromArgb(44, 58, 50);
                Color fill = paper ? Color.FromArgb(196, 145, 62) : Color.FromArgb(63, 183, 154);
                int x0 = Pad, x1 = Width - Pad, y = Height / 2;
                using (Pen p = new Pen(track, 3f)) g.DrawLine(p, x0, y, x1, y);
                int tx = ThumbX();
                using (Pen p = new Pen(fill, 3f)) g.DrawLine(p, x0, y, tx, y);
                for (int i = 0; i <= 4; i++)
                {
                    int gx = x0 + (x1 - x0) * i / 4;
                    using (Pen p = new Pen(paper ? Color.FromArgb(170, 155, 128) : Color.FromArgb(82, 102, 92), 1f))
                        g.DrawLine(p, gx, y + 5, gx, y + 8);
                }
                using (SolidBrush b = new SolidBrush(fill)) g.FillEllipse(b, tx - 6, y - 6, 12, 12);
                using (Pen p = new Pen(paper ? Color.FromArgb(255, 252, 243) : Color.FromArgb(232, 246, 238), 1.5f))
                    g.DrawEllipse(p, tx - 4, y - 4, 8, 8);
            }
            protected override void OnMouseDown(MouseEventArgs e) { drag = true; SetFromX(e.X); Focus(); base.OnMouseDown(e); }
            protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFromX(e.X); base.OnMouseMove(e); }
            protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                Value += e.Delta > 0 ? 1 : -1;
                base.OnMouseWheel(e);
            }
        }
    }
}