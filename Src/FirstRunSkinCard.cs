using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.29 首次引导主题卡：卡面本身就是一套琉璃液态主题的迷你界面。
    // 只保留黑色琉璃 / 白色琉璃两套，按卡片尺寸自适应排版。
    class SkinCard : RoundBtn
    {
        readonly int skin;
        readonly ThemeProfile p;
        readonly string title;

        public SkinCard(Color bg, Color fg, int skinIndex, string cardTitle, string cardDesc)
            : base(bg, fg)
        {
            skin = Math.Max(0, Math.Min(UiKit.THEMES.Length - 1, skinIndex));
            p = UiKit.THEMES[skin];
            title = cardTitle ?? p.Zh;
            Text = "";
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int topH = 24;
            int sideW = Math.Max(18, Width / 9);
            int footerH = 42;
            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 10))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(rc, p.BgTop, p.BgBottom, 90f))
                    g.FillPath(bg, path);
                g.SetClip(path);

                // 琉璃折射光 / 云母碎晶
                Orb(g, Width - 40, topH + 34, Math.Max(48, Width / 4), p.AuraA, p.Light ? 34 : 44);
                Orb(g, 20, Height - footerH, Math.Max(40, Width / 5), p.AuraB, p.Light ? 24 : 32);
                UiKit.MaterialTexture(g, rc, p, 1f);

                // 顶栏
                using (LinearGradientBrush hd = new LinearGradientBrush(
                    new Rectangle(0, 0, Width, topH), p.HeadTop, p.HeadBottom, 90f))
                    g.FillRectangle(hd, 0, 0, Width, topH);
                using (SolidBrush ac = new SolidBrush(Color.FromArgb(190, p.Accent)))
                    g.FillRectangle(ac, 0, topH - 1, Width, 1);
                using (SolidBrush dot = new SolidBrush(p.Accent))
                    g.FillEllipse(dot, 8, 7, 9, 9);
                using (Font hf = new Font(Ui2.FamilyName, 7.5F, FontStyle.Bold))
                    TextRenderer.DrawText(g, p.Zh, hf, new Point(22, 5), Color.White, TextFormatFlags.NoPrefix);

                // 侧栏
                using (LinearGradientBrush side = new LinearGradientBrush(
                    new Rectangle(0, topH, sideW, Height - topH), p.SideTop, p.SideBottom, 90f))
                    g.FillRectangle(side, 0, topH, sideW, Height - topH);
                using (Pen accentLine = new Pen(Color.FromArgb(150, p.Accent), 1f))
                    g.DrawLine(accentLine, sideW - 1, topH, sideW - 1, Height);
                for (int i = 0; i < 4; i++)
                {
                    int y = topH + (Height - topH - footerH) * (i + 1) / 5;
                    using (SolidBrush sb = new SolidBrush(i == 0 ? p.Accent : Color.FromArgb(85, p.Ink)))
                        g.FillEllipse(sb, sideW / 2 - 3, y, 6, 6);
                }

                // 主画布：顶部标题条 + 两张玻璃小卡
                int cx = sideW + 9;
                int cw = Width - cx - 9;
                int cy = topH + 9;
                int ch = Height - footerH - cy - 9;
                using (GraphicsPath cp = UiKit.RoundedPath(new Rectangle(cx, cy, cw, Math.Min(28, ch / 2)), 5))
                {
                    using (LinearGradientBrush cb = new LinearGradientBrush(
                        new Rectangle(cx, cy, cw, Math.Min(28, ch / 2)), p.Surface, p.SurfaceAlt, 90f))
                        g.FillPath(cb, cp);
                    using (Pen edge = new Pen(Color.FromArgb(120, p.Border), 1f))
                        g.DrawPath(edge, cp);
                }
                using (SolidBrush ab = new SolidBrush(p.Accent))
                    g.FillRectangle(ab, cx + 6, cy + 6, 24, 3);

                int miniY = cy + Math.Min(28, ch / 2) + 8;
                int miniH = Math.Max(24, Height - footerH - miniY - 8);
                int gap = 7;
                Rectangle c1 = new Rectangle(cx, miniY, (cw - gap) / 2, miniH);
                Rectangle c2 = new Rectangle(c1.Right + gap, miniY, cw - c1.Width - gap, miniH);
                DrawMini(g, c1);
                DrawMini(g, c2);

                // 底部名称带
                using (LinearGradientBrush fb = new LinearGradientBrush(
                    new Rectangle(0, Height - footerH, Width, footerH),
                    Color.FromArgb(238, p.BgTop), Color.FromArgb(230, p.BgBottom), 90f))
                    g.FillRectangle(fb, 0, Height - footerH, Width, footerH);
                using (Pen edge2 = new Pen(Color.FromArgb(150, p.Border), 1f))
                    g.DrawLine(edge2, 0, Height - footerH, Width, Height - footerH);
                g.ResetClip();

                using (Font tf = new Font(Ui2.FamilyName, 9F, FontStyle.Bold))
                    TextRenderer.DrawText(g, title, tf, new Rectangle(9, Height - footerH + 5, Width - 18, 18),
                        p.Ink, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                using (Font mf = new Font(Ui2.FamilyName, 6.8F))
                    TextRenderer.DrawText(g, Lang.T(p.ModeZh + " · " + p.PatternZh, p.ModeEn + " · " + p.PatternEn),
                        mf, new Rectangle(9, Height - 19, Width - 18, 14),
                        p.Ink3, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                Color edgeColor = Mark ? p.Accent : Color.FromArgb(200, p.Border);
                using (Pen bp = new Pen(edgeColor, Mark ? 2.2f : 1f))
                    g.DrawPath(bp, path);
                if (Mark)
                {
                    using (SolidBrush c = new SolidBrush(p.Accent))
                        g.FillEllipse(c, Width - 24, 5, 16, 16);
                    using (Font ck = new Font("Segoe UI", 8F, FontStyle.Bold))
                        TextRenderer.DrawText(g, "✓", ck, new Rectangle(Width - 24, 5, 16, 16), p.AccentInk,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }

        void DrawMini(Graphics g, Rectangle r)
        {
            using (GraphicsPath path = UiKit.RoundedPath(r, 6))
            {
                using (LinearGradientBrush b = new LinearGradientBrush(r,
                    UiKit.Lighten(p.Surface, p.Light ? 0 : 8), p.SurfaceAlt, 90f))
                    g.FillPath(b, path);
                using (Pen e = new Pen(Color.FromArgb(150, p.Border), 1f))
                    g.DrawPath(e, path);
                using (Pen hi = new Pen(Color.FromArgb(p.Light ? 80 : 36, 255, 255, 255), 1f))
                    g.DrawLine(hi, r.X + 4, r.Y + 1, r.Right - 4, r.Y + 1);
            }
            using (SolidBrush a = new SolidBrush(p.Accent))
                g.FillRectangle(a, r.X + 5, r.Y + 6, 12, 2);
            using (SolidBrush l = new SolidBrush(Color.FromArgb(190, p.Ink3)))
            {
                g.FillRectangle(l, r.X + 5, r.Y + 13, r.Width - 10, 2);
                g.FillRectangle(l, r.X + 5, r.Y + 18, (r.Width - 10) * 2 / 3, 2);
                g.FillRectangle(l, r.X + 5, r.Y + 23, (r.Width - 10) / 2, 2);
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
}
