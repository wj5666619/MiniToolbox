using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v20.0 首次引导主题卡：缩到 106×100，卡面本身就是一套主题的迷你界面。
    // 不再区分「纸感 / 便当」，10 套主题统一用 ThemeProfile 绘制。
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

            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 8))
            {
                using (LinearGradientBrush bg = new LinearGradientBrush(rc, p.BgTop, p.BgBottom, 90f))
                    g.FillPath(bg, path);
                g.SetClip(path);
                // 顶栏
                using (LinearGradientBrush hd = new LinearGradientBrush(
                    new Rectangle(0, 0, Width, 16), p.HeadTop, p.HeadBottom, 90f))
                    g.FillRectangle(hd, 0, 0, Width, 16);
                using (SolidBrush ac = new SolidBrush(Color.FromArgb(160, p.Accent)))
                    g.FillRectangle(ac, 0, 15, Width, 1);
                // 侧栏
                using (SolidBrush side = new SolidBrush(p.SideTop))
                    g.FillRectangle(side, 0, 16, 15, Height - 16);
                using (SolidBrush s1 = new SolidBrush(p.Accent))
                    g.FillEllipse(s1, 5, 23, 5, 5);
                // 两张迷你卡
                Rectangle a = new Rectangle(20, 22, 36, 25);
                Rectangle b = new Rectangle(60, 22, 38, 25);
                DrawMini(g, a);
                DrawMini(g, b);
                // 强调条
                using (SolidBrush ac = new SolidBrush(p.Accent))
                    g.FillRectangle(ac, 20, 53, 24, 2);
                // 底部名称带
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(230, p.SurfaceAlt)))
                    g.FillRectangle(fb, 0, Height - 32, Width, 32);
                using (Pen edge = new Pen(Color.FromArgb(150, p.Border), 1f))
                    g.DrawLine(edge, 0, Height - 32, Width, Height - 32);
                g.ResetClip();

                using (Font tf = new Font(Ui2.FamilyName, 8F, FontStyle.Bold))
                    TextRenderer.DrawText(g, title, tf, new Rectangle(4, Height - 30, Width - 8, 15),
                        p.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                using (Font mf = new Font(Ui2.FamilyName, 6.5F))
                    TextRenderer.DrawText(g, Lang.T(p.ModeZh + " · " + p.PatternZh, p.ModeEn + " · " + p.En),
                        mf, new Rectangle(4, Height - 16, Width - 8, 13),
                        p.Ink3, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                Color edgeColor = Mark ? p.Accent : Color.FromArgb(210, p.Border);
                using (Pen bp = new Pen(edgeColor, Mark ? 2.2f : 1f))
                    g.DrawPath(bp, path);
                if (Mark)
                {
                    using (SolidBrush c = new SolidBrush(p.Accent))
                        g.FillEllipse(c, Width - 18, 3, 13, 13);
                    using (Font ck = new Font("Segoe UI", 7F, FontStyle.Bold))
                        TextRenderer.DrawText(g, "✓", ck, new Rectangle(Width - 18, 3, 13, 13), p.AccentInk,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }

        void DrawMini(Graphics g, Rectangle r)
        {
            using (GraphicsPath path = UiKit.RoundedPath(r, 4))
            {
                using (SolidBrush b = new SolidBrush(p.Surface))
                    g.FillPath(b, path);
                using (Pen e = new Pen(Color.FromArgb(150, p.Border), 1f))
                    g.DrawPath(e, path);
            }
            using (SolidBrush a = new SolidBrush(p.Accent))
                g.FillRectangle(a, r.X + 4, r.Y + 5, 9, 2);
            using (SolidBrush l = new SolidBrush(Color.FromArgb(190, p.Ink3)))
            {
                g.FillRectangle(l, r.X + 4, r.Y + 11, r.Width - 8, 2);
                g.FillRectangle(l, r.X + 4, r.Y + 15, (r.Width - 8) * 2 / 3, 2);
                g.FillRectangle(l, r.X + 4, r.Y + 19, (r.Width - 8) / 2, 2);
            }
        }
    }
}


