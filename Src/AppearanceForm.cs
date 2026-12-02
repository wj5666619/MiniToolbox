using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Text;

namespace ShutdownTool
{
    // v19.30 外观中心：三套材质主题横向画廊 + 缩放。
    // 黑色琉璃 / 白色琉璃 / 云母，窗口本体与预览卡走当前 ThemeProfile。
    class AppearanceForm : Form
    {
        int pickSkin = UiKit.SkinIdx;
        int pickScale = (int)Math.Round(Ui2.UiScale * 100);
        bool wasSkinChanged, wasScaleChanged;
        readonly ThemeCard[] cards = new ThemeCard[UiKit.THEMES.Length];
        Label currentLbl;
        ScaleSlider slider;

        static string T(string zh, string en) { return Lang.T(zh, en); }

        public AppearanceForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(984, 660);
            BackColor = UiKit.Current.BgTop;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Font = new Font("Microsoft YaHei UI", 9F);
            KeyPreview = true;

            currentLbl = new Label();
            currentLbl.AutoSize = true;
            currentLbl.BackColor = Color.Transparent;
            currentLbl.Font = new Font("Microsoft YaHei UI", 8.5F);
            currentLbl.Location = new Point(640, 16);
            currentLbl.Size = new Size(292, 24);
            currentLbl.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(currentLbl);

            Label x = new Label();
            x.Text = "✕";
            x.ForeColor = Color.FromArgb(210, 255, 255, 255);
            x.BackColor = Color.Transparent;
            x.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            x.TextAlign = ContentAlignment.MiddleCenter;
            x.Location = new Point(944, 8);
            x.Size = new Size(30, 28);
            x.Cursor = Cursors.Hand;
            x.Click += delegate { Close(); };
            Controls.Add(x);

            BuildCards();
            for (int i = 0; i < cards.Length; i++) cards[i].Selected = (i == pickSkin);

            Label capScale = new Label();
            capScale.Text = T("界面缩放 · 95–115%", "UI scale · 95–115%");
            capScale.ForeColor = UiKit.Current.Ink2;
            capScale.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            capScale.BackColor = Color.Transparent;
            capScale.Location = new Point(38, 424);
            capScale.AutoSize = true;
            Controls.Add(capScale);

            slider = new ScaleSlider();
            slider.Minimum = 95;
            slider.Maximum = 115;
            slider.Value = Math.Max(95, Math.Min(115, pickScale));
            slider.Location = new Point(38, 450);
            slider.Size = new Size(360, 28);
            slider.ValueChanged += delegate
            {
                pickScale = slider.Value;
                wasScaleChanged = (pickScale != (int)Math.Round(Ui2.UiScale * 100));
                Invalidate();
            };
            Controls.Add(slider);

            Label pct = new Label();
            pct.Text = pickScale + "%";
            pct.ForeColor = UiKit.Current.Accent;
            pct.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
            pct.BackColor = Color.Transparent;
            pct.Location = new Point(410, 451);
            pct.Size = new Size(70, 26);
            Controls.Add(pct);
            slider.ValueChanged += delegate { pct.Text = pickScale + "%"; };

            Button sysBtn = new RoundBtn(UiKit.Current.Surface, UiKit.Current.Ink);
            sysBtn.Text = T("跟随系统 DPI", "Match system DPI");
            sysBtn.Font = new Font("Microsoft YaHei UI", 8.5F);
            sysBtn.Location = new Point(490, 448);
            sysBtn.Size = new Size(128, 30);
            sysBtn.Click += delegate
            {
                int dpiPct = SystemDpiPercent();
                slider.Value = Math.Max(95, Math.Min(115, dpiPct));
                Sfx.Click();
            };
            Controls.Add(sysBtn);

            Label sysTip = new Label();
            sysTip.Text = T("当前系统 " + SystemDpiPercent() + "%；超过 115% 会按 115% 渲染，避免卡片溢出。",
                              "System " + SystemDpiPercent() + "% — capped at 115% to prevent card clipping.");
            sysTip.ForeColor = UiKit.Current.Ink3;
            sysTip.Font = new Font("Microsoft YaHei UI", 8F);
            sysTip.BackColor = Color.Transparent;
            sysTip.Location = new Point(38, 488);
            sysTip.Size = new Size(620, 20);
            Controls.Add(sysTip);

            Button apply = new RoundBtn(UiKit.Current.Accent, UiKit.Current.AccentInk);
            apply.Text = T("应用并重启", "Apply & restart");
            apply.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            apply.Location = new Point(722, 592);
            apply.Size = new Size(132, 38);
            apply.Click += delegate { Apply(true); };
            Controls.Add(apply);

            Button cancel = new RoundBtn(UiKit.Current.SurfaceAlt, UiKit.Current.Ink);
            cancel.Text = T("关闭", "Close");
            cancel.Font = new Font("Microsoft YaHei UI", 9F);
            cancel.Location = new Point(862, 592);
            cancel.Size = new Size(92, 38);
            cancel.Click += delegate { Apply(false); };
            Controls.Add(cancel);

            KeyDown += delegate (object s2, KeyEventArgs e2)
            {
                if (e2.KeyCode == Keys.Escape) Close();
                else if (e2.KeyCode == Keys.Left) SelectTheme(Math.Max(0, pickSkin - 1));
                else if (e2.KeyCode == Keys.Right) SelectTheme(Math.Min(cards.Length - 1, pickSkin + 1));
            };
            SyncFlags();
            UpdateCurrentLabel();
        }

        void BuildCards()
        {
            int startX = 38, startY = 136, gapX = 14;
            int n = cards.Length;
            int cw = (ClientSize.Width - startX * 2 - gapX * (n - 1)) / n;
            int ch = 258;
            for (int i = 0; i < n; i++)
            {
                ThemeCard c = new ThemeCard(i, UiKit.THEMES[i]);
                c.Location = new Point(startX + i * (cw + gapX), startY);
                c.Size = new Size(cw, ch);
                c.Cursor = Cursors.Hand;
                c.TabStop = true;
                c.Picked += delegate { SelectTheme(c.Index); };
                cards[i] = c;
                Controls.Add(c);
            }
        }

        void SelectTheme(int idx)
        {
            if (idx < 0 || idx >= cards.Length) return;
            pickSkin = idx;
            for (int i = 0; i < cards.Length; i++) cards[i].Selected = (i == idx);
            SyncFlags();
            Sfx.Click();
            UpdateCurrentLabel();
            Invalidate(true);
        }

        void UpdateCurrentLabel()
        {
            if (currentLbl == null) return;
            ThemeProfile p = UiKit.THEMES[pickSkin];
            currentLbl.Text = T("当前 " + p.Zh + " · " + p.ModeZh, "Selected " + p.En + " · " + p.ModeEn);
            currentLbl.ForeColor = UiKit.Current.Accent;
        }

        void SyncFlags()
        {
            wasSkinChanged = (pickSkin != UiKit.SkinIdx);
            wasScaleChanged = (slider != null && pickScale != (int)Math.Round(Ui2.UiScale * 100));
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
                if (wasSkinChanged) UiKit.ApplySkin(pickSkin, true);
                if (wasScaleChanged) Ui2.SaveUiScale(pickScale);
                Diag.Info("外观应用：主题 " + pickSkin + " " + UiKit.THEMES[pickSkin].Zh + " / 缩放 " + pickScale + "% / 重启=" + restart);
                if (wasSkinChanged || wasScaleChanged) Sfx.Ok(); else Sfx.Click();
            }
            catch (Exception dg259_1) { Diag.Swallow("AppearanceForm.cs:259", dg259_1); }
            if (restart && (wasSkinChanged || wasScaleChanged))
            {
                try { Application.Restart(); return; } catch (Exception dg262_1) { Diag.Swallow("AppearanceForm.cs:262", dg262_1); }
            }
            Close();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle rc = ClientRectangle;
            ThemeProfile tp = UiKit.Current;
            using (LinearGradientBrush bg = new LinearGradientBrush(rc, tp.BgTop, tp.BgBottom, 90f))
                e.Graphics.FillRectangle(bg, rc);
            PagePanel.PaintPattern(e.Graphics, rc, tp);
            UiKit.Orb(e.Graphics, rc.Width * 0.78f, rc.Height * 0.72f, Math.Max(170, rc.Width / 4.6f),
                tp.AuraA, tp.Light ? 44 : 58);
            UiKit.Orb(e.Graphics, rc.Width * 0.28f, rc.Height * 0.9f, Math.Max(150, rc.Width / 5.4f),
                tp.AuraB, tp.Light ? 38 : 50);
            using (LinearGradientBrush hb = new LinearGradientBrush(
                new Rectangle(0, 0, rc.Width, 52), tp.HeadTop, tp.HeadBottom, 90f))
                e.Graphics.FillRectangle(hb, 0, 0, rc.Width, 52);
            using (Pen line = new Pen(Color.FromArgb(120, tp.Accent), 2f))
                e.Graphics.DrawLine(line, 0, 51, rc.Width, 51);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            ThemeProfile tp = UiKit.Current;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (Font tf = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold))
            using (Brush tb = new SolidBrush(Color.White))
                g.DrawString(T("界面主题", "Interface themes"), tf, tb, 24, 12);
            using (Font sf = new Font("Microsoft YaHei UI", 8F))
            using (Brush sb = new SolidBrush(Color.FromArgb(190, 255, 255, 255)))
                g.DrawString(T("3 套材质主题 · 黑色琉璃 / 白色琉璃 / 云母", "3 material themes — black glass, white glass and mica"), sf, sb, 150, 31);

            using (Font hf = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold))
                TextRenderer.DrawText(g, T("选一套材质，先看缩略界面，再应用。",
                                            "Pick a material, preview the mini interface, then apply."),
                    hf, new Point(38, 70), tp.Ink, TextFormatFlags.NoPrefix);
            using (Font sub = new Font("Microsoft YaHei UI", 8.5F))
                TextRenderer.DrawText(g, T("点击卡片即可预览；左右方向键切换。应用并重启后全程序生效。",
                                            "Click a card to select. Left/right arrows switch. Apply & restart to apply everywhere."),
                    sub, new Point(38, 96), tp.Ink2, TextFormatFlags.NoPrefix);

            using (Font cnt = new Font("Microsoft YaHei UI", 8F))
                TextRenderer.DrawText(g, "THEME GALLERY / " + UiKit.THEMES.Length.ToString("00"), cnt, new Point(38, 118),
                    tp.Ink3, TextFormatFlags.NoPrefix);
            using (Pen pl = new Pen(Color.FromArgb(90, tp.Border), 1f))
                g.DrawLine(pl, 38, 128, ClientSize.Width - 38, 128);
        }

        // 主题卡：一张真正的小界面，而不是色板。选中边框、悬停、键盘都可操作。
        class ThemeCard : Control
        {
            public readonly int Index;
            readonly ThemeProfile P;
            bool hot, selected;
            public event EventHandler Picked;

            public bool Selected
            {
                get { return selected; }
                set { if (selected == value) return; selected = value; Invalidate(); }
            }

            public ThemeCard(int index, ThemeProfile p)
            {
                Index = index;
                P = p;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                BackColor = p.BgTop;
            }

            protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                Focus();
                if (e.Button == MouseButtons.Left && Picked != null) Picked(this, EventArgs.Empty);
            }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
                {
                    e.Handled = true;
                    if (Picked != null) Picked(this, EventArgs.Empty);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = UiKit.RoundedPath(r, 10))
                {
                    using (LinearGradientBrush bg = new LinearGradientBrush(r, P.BgTop, P.BgBottom, 90f))
                        g.FillPath(bg, path);
                    g.SetClip(path);

                    if (P.Glass)
                    {
                        // 预览卡同样叠真实材质：云母碎晶，不靠换色冒充。
                        Orb(g, Width - 86, 76, 180, P.AuraA, P.Light ? 34 : 46);
                        Orb(g, Width - 18, Height - 64, 130, P.AuraB, P.Light ? 26 : 38);
                        UiKit.MaterialTexture(g, r, P, 1f);
                    }

                    // 顶栏
                    using (LinearGradientBrush hd = new LinearGradientBrush(
                        new Rectangle(0, 0, Width, 30), P.HeadTop, P.HeadBottom, 90f))
                        g.FillRectangle(hd, 0, 0, Width, 30);
                    using (SolidBrush ac = new SolidBrush(Color.FromArgb(180, P.Accent)))
                        g.FillRectangle(ac, 0, 29, Width, 1);
                    using (Font hf = new Font("Microsoft YaHei UI", 7.5F, FontStyle.Bold))
                        TextRenderer.DrawText(g, "栖岚匣", hf, new Point(30, 8), Color.White, TextFormatFlags.NoPrefix);
                    using (SolidBrush dot = new SolidBrush(P.Accent))
                        g.FillEllipse(dot, 12, 10, 10, 10);

                    // 侧栏
                    using (SolidBrush side = new SolidBrush(P.SideTop))
                        g.FillRectangle(side, 0, 30, 26, Height - 30);
                    using (Pen accentLine = new Pen(Color.FromArgb(160, P.Accent), 1.5f))
                        g.DrawLine(accentLine, 25, 30, 25, Height);
                    for (int i = 0; i < 4; i++)
                    {
                        int y = 45 + i * 17;
                        using (SolidBrush sb = new SolidBrush(i == 0 ? P.Accent : Color.FromArgb(90, P.Ink)))
                            g.FillEllipse(sb, 9, y, 8, 8);
                    }

                    // 主画布
                    Rectangle content = new Rectangle(34, 40, Width - 46, Height - 86);
                    using (SolidBrush cb = new SolidBrush(P.Light ? P.BgBottom : P.BgTop))
                        g.FillRectangle(cb, content);
                    using (GraphicsPath cp = UiKit.RoundedPath(new Rectangle(content.X, content.Y, content.Width, 26), 5))
                    using (SolidBrush hb = new SolidBrush(P.Surface))
                        g.FillPath(hb, cp);
                    using (SolidBrush ab = new SolidBrush(P.Accent))
                        g.FillRectangle(ab, content.X + 6, content.Y + 7, 30, 3);
                    using (Pen edge = new Pen(Color.FromArgb(120, P.Border), 1f))
                        g.DrawRectangle(edge, content.X, content.Y, content.Width - 1, 26);

                    // 两张小卡
                    Rectangle c1 = new Rectangle(content.X, content.Y + 34, (content.Width - 8) / 2, 34);
                    Rectangle c2 = new Rectangle(c1.Right + 8, c1.Y, content.Width - c1.Width - 8, 34);
                    DrawMiniCard(g, c1);
                    DrawMiniCard(g, c2);

                    Rectangle hero = new Rectangle(content.X, c1.Bottom + 8,
                        content.Width, Math.Max(40, content.Bottom - c1.Bottom - 8));
                    DrawHeroCard(g, hero);

                    // 底部信息
                    int fy = Height - 48;
                    using (SolidBrush fb = new SolidBrush(Color.FromArgb(150, P.BgTop)))
                        g.FillRectangle(fb, 0, fy, Width, 48);
                    using (Font nf = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
                        TextRenderer.DrawText(g, P.Zh, nf, new Point(10, fy + 7), P.Ink, TextFormatFlags.NoPrefix);
                    using (Font ef = new Font("Microsoft YaHei UI", 7F))
                        TextRenderer.DrawText(g, P.En.ToUpperInvariant(), ef, new Point(10, fy + 27), P.Ink3, TextFormatFlags.NoPrefix);
                    string mode = Lang.T(P.ModeZh, P.ModeEn);
                    using (Font mf = new Font("Microsoft YaHei UI", 7F, FontStyle.Bold))
                    {
                        int mw = TextRenderer.MeasureText(mode, mf).Width + 12;
                        Rectangle mr = new Rectangle(Width - mw - 8, fy + 9, mw, 18);
                        using (GraphicsPath mp = UiKit.RoundedPath(mr, 9))
                        using (SolidBrush mb = new SolidBrush(Color.FromArgb(36, P.Accent)))
                        {
                            g.FillPath(mb, mp);
                            using (Pen mpn = new Pen(Color.FromArgb(130, P.Accent), 1f)) g.DrawPath(mpn, mp);
                        }
                        TextRenderer.DrawText(g, mode, mf, mr, P.Accent,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }

                    g.ResetClip();
                    Color edgeColor = selected ? P.Accent : (hot ? UiKit.Lighten(P.Border, 18) : Color.FromArgb(210, P.Border));
                    using (Pen bp = new Pen(edgeColor, selected ? 2.2f : (hot ? 1.4f : 1f)))
                        g.DrawPath(bp, path);

                    if (selected)
                    {
                        using (SolidBrush chk = new SolidBrush(P.Accent))
                            g.FillEllipse(chk, Width - 28, 8, 18, 18);
                        using (Font ck = new Font("Segoe UI", 9F, FontStyle.Bold))
                            TextRenderer.DrawText(g, "✓", ck, new Rectangle(Width - 28, 8, 18, 18), P.AccentInk,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
            }

            void DrawMiniCard(Graphics g, Rectangle r)            {
                using (GraphicsPath p = UiKit.RoundedPath(r, 4))
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(r,
                        UiKit.Lighten(P.Surface, P.Light ? 0 : 8), P.SurfaceAlt, 90f))
                        g.FillPath(b, p);
                    using (Pen e = new Pen(Color.FromArgb(150, P.Border), 1f))
                        g.DrawPath(e, p);
                }
                using (SolidBrush a = new SolidBrush(P.Accent))
                    g.FillRectangle(a, r.X + 6, r.Y + 6, 14, 3);
                using (SolidBrush line = new SolidBrush(Color.FromArgb(190, P.Ink3)))
                {
                    g.FillRectangle(line, r.X + 6, r.Y + 14, r.Width - 14, 2);
                    g.FillRectangle(line, r.X + 6, r.Y + 19, (r.Width - 14) * 2 / 3, 2);
                    g.FillRectangle(line, r.X + 6, r.Y + 24, (r.Width - 14) / 2, 2);
                }
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(180, P.Accent)))
                    g.FillEllipse(dot, r.Right - 14, r.Y + 7, 7, 7);
                using (Pen hi = new Pen(Color.FromArgb(P.Light ? 80 : 34, 255, 255, 255), 1f))
                    g.DrawLine(hi, r.X + 4, r.Y + 1, r.Right - 4, r.Y + 1);
            }

            void DrawHeroCard(Graphics g, Rectangle r)
            {
                using (GraphicsPath path = UiKit.RoundedPath(r, 7))
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(r,
                        UiKit.Lighten(P.Surface, P.Light ? 0 : 8),
                        UiKit.Blend(P.SurfaceAlt, P.BgBottom, P.Light ? 0.04f : 0.12f), 100f))
                        g.FillPath(b, path);
                    g.SetClip(path);
                    Orb(g, r.Right - 46, r.Y + 26, 62, P.AuraA, P.Light ? 52 : 64);
                    Orb(g, r.Right - 12, r.Bottom - 8, 48, P.AuraB, P.Light ? 42 : 52);
                    using (SolidBrush a = new SolidBrush(P.Accent))
                        g.FillRectangle(a, r.X + 10, r.Y + 9, 20, 2);
                    using (Font hf = new Font(Ui2.FamilyName, 8.5F, FontStyle.Bold))
                        TextRenderer.DrawText(g, P.Zh, hf, new Point(r.X + 10, r.Y + 14), P.Ink, TextFormatFlags.NoPrefix);
                    string val = P.Light ? "98.6" : "12.4";
                    string unit = P.Light ? "CLARITY" : "GB / FREE";
                    int vw;
                    using (Font vf = new Font("Segoe UI", 15F, FontStyle.Bold))
                    {
                        TextRenderer.DrawText(g, val, vf, new Point(r.X + 10, r.Y + 31), P.Ink, TextFormatFlags.NoPrefix);
                        vw = TextRenderer.MeasureText(val, vf).Width;
                    }
                    using (Font uf = new Font("Segoe UI", 6.8F))
                        TextRenderer.DrawText(g, unit, uf, new Point(r.X + 10 + vw + 6, r.Y + 41), P.Ink3, TextFormatFlags.NoPrefix);

                    // 迷你折线
                    int chartY = r.Bottom - 18;
                    int x0 = r.X + 10, x1 = r.Right - 64;
                    using (Pen ln = new Pen(Color.FromArgb(P.Light ? 48 : 38, P.Border), 1f))
                        g.DrawLine(ln, x0, chartY, x1, chartY);
                    PointF[] pts = new PointF[7];
                    for (int i = 0; i < 7; i++)
                        pts[i] = new PointF(x0 + (x1 - x0) * i / 6f, chartY - 4 - (i % 3) * 4 - (i == 5 ? 5 : 0));
                    using (Pen line = new Pen(P.Accent, 1.4f)) g.DrawLines(line, pts);
                    using (SolidBrush dot = new SolidBrush(P.Accent)) g.FillEllipse(dot, pts[6].X - 2, pts[6].Y - 2, 4, 4);

                    // 两条玻璃胶囊
                    using (Pen pill = new Pen(Color.FromArgb(P.Light ? 70 : 48, P.AuraA), 1f))
                    {
                        Rectangle p1 = new Rectangle(r.Right - 54, r.Y + 10, 42, 10);
                        Rectangle p2 = new Rectangle(r.Right - 48, r.Y + 25, 36, 10);
                        using (GraphicsPath gp1 = UiKit.RoundedPath(p1, 5)) g.DrawPath(pill, gp1);
                        using (GraphicsPath gp2 = UiKit.RoundedPath(p2, 5)) g.DrawPath(pill, gp2);
                    }
                    g.ResetClip();
                    using (Pen edge = new Pen(Color.FromArgb(150, P.Border), 1f)) g.DrawPath(edge, path);
                }
            }

            static void Orb(Graphics g, float cx, float cy, float rr, Color c, int alpha)
            {
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddEllipse(cx - rr, cy - rr, rr * 2, rr * 2);
                    using (PathGradientBrush pg = new PathGradientBrush(p))
                    {
                        pg.CenterColor = Color.FromArgb(alpha, c);
                        pg.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                        pg.CenterPoint = new PointF(cx - rr * 0.25f, cy - rr * 0.3f);
                        g.FillPath(pg, p);
                    }
                }
            }
        }

        // 自绘滑轨：颜色随当前主题，且不会出现系统白轨。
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
                Height = 28;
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
                ThemeProfile tp = UiKit.Current;
                int x0 = Pad, x1 = Width - Pad, y = Height / 2;
                using (Pen p = new Pen(tp.Border, 3f)) g.DrawLine(p, x0, y, x1, y);
                int tx = ThumbX();
                using (Pen p = new Pen(tp.Accent, 3f)) g.DrawLine(p, x0, y, tx, y);
                for (int i = 0; i <= 4; i++)
                {
                    int gx = x0 + (x1 - x0) * i / 4;
                    using (Pen p = new Pen(tp.Ink3, 1f)) g.DrawLine(p, gx, y + 6, gx, y + 9);
                }
                using (SolidBrush b = new SolidBrush(tp.Accent)) g.FillEllipse(b, tx - 7, y - 7, 14, 14);
                using (Pen p = new Pen(tp.Surface, 1.4f)) g.DrawEllipse(p, tx - 4, y - 4, 8, 8);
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

        // 无边框窗口拖动：只认顶部 52px 标题条
        Point dragPoint = Point.Empty;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Y < 52) dragPoint = e.Location;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragPoint != Point.Empty && e.Button == MouseButtons.Left)
                Location = new Point(Location.X + e.X - dragPoint.X, Location.Y + e.Y - dragPoint.Y);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragPoint = Point.Empty;
        }
    }
}




