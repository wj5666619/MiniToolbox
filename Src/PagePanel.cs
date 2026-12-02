using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text;
using System.Media;
using Microsoft.Win32;
using System.Reflection;
using System.Collections.Generic;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Accessibility;

namespace ShutdownTool
{
    class PagePanel : Panel
    {
        public static Image Wall;
        public static bool WallOn;
        // v17.9：内置动态壁纸。0=关 1=极光 2=星尘 3=流光；WallAlpha 是背景可见度(0-100)
        public static int WallStyle;
        public static int WallAlpha = 55;
        public static double WallT;
        // v17.9：可导入的动态壁纸。视频/GIF 导入时先抽成 jpg 帧序列，这里按时间推进播放
        public static string[] DynFrames;
        public static double DynFps = 12;
        public static double DynTime;
        static Image dynImg;
        static int dynIdx = -1;
        static float[] wx, wy, wr;   // 星尘用的确定性随机表

        static void InitStars()
        {
            if (wx != null) return;
            wx = new float[120]; wy = new float[120]; wr = new float[120];
            for (int i = 0; i < wx.Length; i++)
            {
                wx[i] = (float)((i * 37.7 % 100.0) / 100.0);
                wy[i] = (float)((i * 61.3 % 100.0) / 100.0);
                wr[i] = (float)((i * 13.1 % 100.0) / 100.0);
            }
        }

        // 动效层：低透明度的极光块 / 星尘 / 流光，画在页面底色之上、卡片之下
        public static void PaintAnim(Graphics g, Rectangle rc)
        {
            int st = WallStyle;
            if (st <= 0 || rc.Width < 60 || rc.Height < 60) return;
            double t = WallT;
            int vis = WallAlpha;
            if (vis < 5) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (st == 1)
            {
                Color[] cols = new Color[] { UiKit.Current.Accent, UiKit.Blend(UiKit.Current.Accent, UiKit.Current.Ink, 0.45f), UiKit.Current.AccentSoft };
                for (int i = 0; i < 3; i++)
                {
                    double ph = t * 0.30 + i * 2.2;
                    int cx = (int)(rc.Width * (0.5 + 0.36 * Math.Sin(ph)));
                    int cy = (int)(rc.Height * (0.5 + 0.30 * Math.Cos(ph * 0.8 + i)));
                    int rad = (int)(Math.Min(rc.Width, rc.Height) * (0.42 + 0.10 * Math.Sin(ph * 0.7 + i)));
                    if (rad < 20) continue;
                    Rectangle er = new Rectangle(cx - rad, cy - rad, rad * 2, rad * 2);
                    using (GraphicsPath pth = new GraphicsPath())
                    {
                        pth.AddEllipse(er);
                        using (PathGradientBrush pg = new PathGradientBrush(pth))
                        {
                            pg.CenterPoint = new PointF((float)cx, (float)cy);
                            pg.CenterColor = Color.FromArgb((int)(vis * 1.15), cols[i]);
                            pg.SurroundColors = new Color[] { Color.FromArgb(0, cols[i]) };
                            g.FillPath(pg, pth);
                        }
                    }
                }
            }
            else if (st == 2)
            {
                InitStars();
                for (int i = 0; i < wx.Length; i++)
                {
                    int x = (int)(wx[i] * rc.Width);
                    double yy = wy[i] * (rc.Height + 60);
                    yy = (yy - t * (6 + (i % 5) * 5));
                    yy = ((yy % (rc.Height + 60)) + (rc.Height + 60)) % (rc.Height + 60);
                    int y = (int)yy - 30;
                    int sz = 1 + (int)(wr[i] * 2.2);
                    int alpha = (int)(vis * 1.2 * (0.45 + 0.55 * Math.Sin(t * 1.7 + i)));
                    if (alpha < 4) continue;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(Math.Min(190, alpha), UiKit.Current.Accent.R, UiKit.Current.Accent.G, UiKit.Current.Accent.B)))
                        g.FillEllipse(b, x, y, sz, sz);
                }
            }
            else if (st == 3)
            {
                int bw = Math.Max(120, rc.Width / 6);
                double speed = 46;
                for (int i = 0; i < 5; i++)
                {
                    int x = (int)((t * speed + i * (rc.Width + bw) / 4.0) % (rc.Width + bw * 2)) - bw * 2;
                    int c1 = (int)(vis * 1.1), c0 = (int)(vis * 0.75);
                    using (LinearGradientBrush lb = new LinearGradientBrush(
                        new Rectangle(x, -20, bw * 2, rc.Height + 40),
                        Color.FromArgb(c0, UiKit.Current.Accent.R, UiKit.Current.Accent.G, UiKit.Current.Accent.B), Color.FromArgb(c1, UiKit.Current.AccentSoft.R, UiKit.Current.AccentSoft.G, UiKit.Current.AccentSoft.B), 0f))
                    {
                        ColorBlend cb = new ColorBlend(3);
                        cb.Colors = new Color[] { Color.FromArgb(0, UiKit.Current.Accent.R, UiKit.Current.Accent.G, UiKit.Current.Accent.B), Color.FromArgb(c0, UiKit.Current.Accent.R, UiKit.Current.Accent.G, UiKit.Current.Accent.B), Color.FromArgb(0, UiKit.Current.AccentSoft.R, UiKit.Current.AccentSoft.G, UiKit.Current.AccentSoft.B) };
                        cb.Positions = new float[] { 0f, 0.5f, 1f };
                        lb.InterpolationColors = cb;
                        g.FillRectangle(lb, x, 0, bw * 2, rc.Height);
                    }
                }
            }
        }

        public PagePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.SupportsTransparentBackColor, true);   // v16.0：让直属 Label 真正透出自绘底色
            BackColor = Color.Transparent;
            AutoScroll = true;   // v19.16：高 DPI / 小屏下页面内容超出时，底部提示可滚动到
        }

        // 需要整页滚轮的长页面可聚焦，滚轮消息才会落在页面而不是外壳。
        public void EnableWheelFocus()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        // v19.17：自定义壁纸统一压深。左侧栏 BgPanel 一直是 205 的暗色遮罩，
        // 主内容区原来只按 WallAlpha 给 120 左右，白墙/白衣服会直接透成“白色块”。
        // 这里把主内容区也拉到同一量级，并叠一层主题冷色，保证所有页面同一套观感。
        static int WallScrimAlpha()
        {
            int a = WallAlpha;
            if (a < 0) a = 0;
            if (a > 100) a = 100;
            return Math.Max(118, 198 - a * 78 / 100);   // 10%→190，55%→155，85%→132，95%→124：壁纸真实可见，底部再压深保证正文可读
        }

        static void PaintWallVeil(Graphics g, Rectangle rc)
        {
            if (rc.Width <= 0 || rc.Height <= 0) return;
            int top = WallScrimAlpha() - 2;
            int bottom = Math.Min(255, WallScrimAlpha() + 3);
            Color veil = UiKit.Current.BgBottom;
            using (LinearGradientBrush b = new LinearGradientBrush(rc,
                Color.FromArgb(top, veil), Color.FromArgb(bottom, veil), 90f))
                g.FillRectangle(b, rc);
            using (Brush t = new SolidBrush(Color.FromArgb(22, UiKit.Current.Accent)))
                g.FillRectangle(t, rc);
        }

        // v17.9：动态壁纸帧按时间取图，只保留当前这一张，内存不会随帧数膨胀
        public static void PaintDyn(Graphics g, Rectangle rc)
        {
            if (DynFrames == null || DynFrames.Length == 0 || rc.Width <= 0 || rc.Height <= 0) return;
            try
            {
                int idx = (int)(DynTime * DynFps);
                idx %= DynFrames.Length;
                if (idx < 0) idx = 0;
                if (idx != dynIdx || dynImg == null)
                {
                    try { if (dynImg != null) dynImg.Dispose(); } catch (Exception dg141_1) { Diag.Swallow("PagePanel.cs:141", dg141_1); }
                    dynImg = null;
                    try { dynImg = Image.FromFile(DynFrames[idx]); } catch (Exception dg143_1) { Diag.Swallow("PagePanel.cs:143", dg143_1); }
                    dynIdx = idx;
                }
                if (dynImg == null) return;
                float s = Math.Max((float)rc.Width / dynImg.Width, (float)rc.Height / dynImg.Height);
                int w = (int)(dynImg.Width * s), h = (int)(dynImg.Height * s);
                g.DrawImage(dynImg, rc.X + (rc.Width - w) / 2, rc.Y + (rc.Height - h) / 2, w, h);
                PaintWallVeil(g, rc);
            }
            catch (Exception dg154_1) { Diag.Swallow("PagePanel.cs:154", dg154_1); }
        }

        // v8.5：渐变改成纯纵向（42° → 90°），这样"页面某一点的颜色"可以被精确算出来。
        // 页面直属 Label 一律按自己所在高度取同一个色当底色，灰底块就从根上消失了。
        public static Color BgAt(int y, int h)
        {
            if (h < 1) h = 1;
            double t = (double)y / h;
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            ThemeProfile tp = UiKit.Current;
            return UiKit.Blend(tp.BgTop, tp.BgBottom, (float)t);
        }

        // 静态壁纸（含强度遮罩）合成到一张位图缓存里，尺寸/图片/强度/皮肤任一变化才重做。
        // 这样面板打开、切页、悬停重绘时都只是 BitBlt，不会再出现"先黑底再贴图"的闪一下。
        static Image bgCacheImg;
        static int bgcW, bgcH, bgcAlpha, bgcHash, bgcSkin;
        static bool bgcOn;

        void PaintStaticBg(Graphics g, Rectangle rc)
        {
            int hsh = (Wall == null) ? 0 : Wall.GetHashCode();
            if (bgCacheImg == null || bgcW != rc.Width || bgcH != rc.Height || bgcAlpha != WallAlpha
                || bgcHash != hsh || bgcSkin != UiKit.SkinIdx || bgcOn != WallOn)
            {
                try { if (bgCacheImg != null) bgCacheImg.Dispose(); } catch (Exception dg184_1) { Diag.Swallow("PagePanel.cs:184", dg184_1); }
                bgCacheImg = null;
                Bitmap bmp = new Bitmap(Math.Max(1, rc.Width), Math.Max(1, rc.Height));
                using (Graphics bgg = Graphics.FromImage(bmp))
                {
                    using (System.Drawing.Drawing2D.LinearGradientBrush gb = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new Rectangle(0, 0, rc.Width, rc.Height), UiKit.A(24, 31, 27), UiKit.A(10, 14, 12), 90f))
                        bgg.FillRectangle(gb, 0, 0, rc.Width, rc.Height);
                    if (Wall != null)
                    {
                        float sc = Math.Max((float)rc.Width / Wall.Width, (float)rc.Height / Wall.Height);
                        int w = (int)(Wall.Width * sc), h = (int)(Wall.Height * sc);
                        bgg.DrawImage(Wall, (rc.Width - w) / 2, (rc.Height - h) / 2, w, h);
                        PaintWallVeil(bgg, new Rectangle(0, 0, rc.Width, rc.Height));
                    }
                }
                bgCacheImg = bmp;
                bgcW = rc.Width; bgcH = rc.Height; bgcAlpha = WallAlpha; bgcHash = hsh;
                bgcSkin = UiKit.SkinIdx; bgcOn = WallOn;
            }
            if (bgCacheImg != null) g.DrawImageUnscaled(bgCacheImg, rc.X, rc.Y);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle rc = ClientRectangle;
            if (Environment.GetEnvironmentVariable("TB_PROBE") == "1") { using (Brush mb = new SolidBrush(Color.Magenta)) e.Graphics.FillRectangle(mb, rc); return; }
            if (rc.Width <= 0 || rc.Height <= 0) return;

            ThemeProfile tp = UiKit.Current;
            using (LinearGradientBrush gb = new LinearGradientBrush(rc, tp.BgTop, tp.BgBottom, 90f))
                e.Graphics.FillRectangle(gb, rc);

            if (DynFrames != null && DynFrames.Length > 0)
            {
                PaintDyn(e.Graphics, rc);
            }
            else if (WallOn && Wall != null)
            {
                try { PaintStaticBg(e.Graphics, rc); }
                catch (Exception dg252_1) { Diag.Swallow("PagePanel.cs:252", dg252_1); }
            }
            if (DynFrames == null || DynFrames.Length == 0)
                try { PaintAnim(e.Graphics, rc); } catch (Exception dg255_1) { Diag.Swallow("PagePanel.cs:255", dg255_1); }

            // 壁纸只在顶部露脸，下面压回当前主题底色，保证文字读得清
            if (WallOn || (DynFrames != null && DynFrames.Length > 0))
            {
                int fadeY = rc.Height * 42 / 100;
                if (fadeY < rc.Height - 1)
                {
                    Color solid = Color.FromArgb(238, tp.BgBottom);
                    using (LinearGradientBrush fb = new LinearGradientBrush(
                        new Rectangle(rc.X, fadeY, rc.Width, rc.Height - fadeY),
                        Color.FromArgb(0, tp.BgBottom), solid, 90f))
                        e.Graphics.FillRectangle(fb, rc.X, fadeY, rc.Width, rc.Height - fadeY);
                }
            }

            PaintPattern(e.Graphics, rc, tp);

            // 右上角一层主题柔光，让大片留白有质感但不抢内容
            Rectangle glow = new Rectangle(rc.Right - Math.Min(460, rc.Width), 0, Math.Min(460, rc.Width), Math.Min(270, rc.Height));
            using (LinearGradientBrush bg = new LinearGradientBrush(
                glow, Color.FromArgb(0, tp.Accent), Color.FromArgb(tp.Light ? 13 : 22, tp.Accent), 135f))
                e.Graphics.FillRectangle(bg, glow);

            DrawPageAccent(e.Graphics, rc);
        }

        public static void PaintPattern(Graphics g, Rectangle rc, ThemeProfile tp)
        {
            if (tp.Pattern <= 0) return;
            if (tp.Pattern == 6) // 琉璃液态：大范围折射光 + 斜向玻璃高光 + 极细焦散
            {
                PaintLiquidGlass(g, rc, tp);
                return;
            }
            if (tp.Pattern == 8) // 云母：暖灰片岩 + 斜向解理层 + 碎晶颗粒
            {
                PaintMica(g, rc, tp);
                return;
            }
            int alpha = tp.Light ? 11 : 7;
            Color line = Color.FromArgb(alpha, tp.Ink);
            if (tp.Pattern == 1) // 方格
            {
                using (Pen p = new Pen(line, 1f))
                {
                    for (int x = 0; x < rc.Width; x += 40) g.DrawLine(p, x, 0, x, rc.Height);
                    for (int y = 0; y < rc.Height; y += 40) g.DrawLine(p, 0, y, rc.Width, y);
                }
            }
            else if (tp.Pattern == 2) // 点阵
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(tp.Light ? 18 : 12, tp.Ink)))
                    for (int x = 18; x < rc.Width; x += 32)
                        for (int y = 18; y < rc.Height; y += 32)
                            g.FillEllipse(b, x, y, 2, 2);
            }
            else if (tp.Pattern == 3) // 斜细线
            {
                using (Pen p = new Pen(Color.FromArgb(tp.Light ? 9 : 6, tp.Ink), 1f))
                {
                    for (int x = -rc.Height; x < rc.Width; x += 18)
                        g.DrawLine(p, x, 0, x + rc.Height, rc.Height);
                }
            }
            else if (tp.Pattern == 4) // 纸张横线
            {
                using (Pen p = new Pen(Color.FromArgb(tp.Light ? 15 : 8, tp.Ink), 1f))
                    for (int y = 30; y < rc.Height; y += 30) g.DrawLine(p, 0, y, rc.Width, y);
                using (Pen v = new Pen(Color.FromArgb(tp.Light ? 18 : 8, tp.Accent), 1f))
                    g.DrawLine(v, 44, 0, 44, rc.Height);
            }
            else if (tp.Pattern == 5) // 扫描线
            {
                using (Pen p = new Pen(Color.FromArgb(tp.Light ? 8 : 5, tp.Ink), 1f))
                    for (int y = 0; y < rc.Height; y += 4) g.DrawLine(p, 0, y, rc.Width, y);
            }
        }

        // v19.30 云母：暖灰片岩靠斜向解理层与碎晶颗粒，光感更哑、更矿物。
        static void PaintMica(Graphics g, Rectangle rc, ThemeProfile tp)
        {
            try
            {
                if (rc.Width < 40 || rc.Height < 40) return;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                SoftOrb(g, rc.Right - rc.Width / 10, rc.Top + rc.Height / 8,
                        Math.Max(170, rc.Width / 4), tp.AuraA, tp.Light ? 24 : 20);
                SoftOrb(g, rc.Left + rc.Width / 8, rc.Bottom - rc.Height / 7,
                        Math.Max(170, rc.Width / 4.4f), tp.AuraB, tp.Light ? 22 : 18);

                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(rc.Left + rc.Width / 2f, rc.Top + rc.Height / 2f);
                    g.RotateTransform(-17f);
                    int layerH = Math.Max(34, rc.Height / 9);
                    for (int i = -2; i <= 2; i++)
                    {
                        Rectangle layer = new Rectangle(-rc.Width, i * layerH, rc.Width * 2, layerH);
                        Color lc = (i & 1) == 0 ? tp.AuraA : tp.AuraB;
                        using (LinearGradientBrush lb = new LinearGradientBrush(layer,
                            Color.FromArgb(0, lc), Color.FromArgb(0, lc), 90f))
                        {
                            // 层内两端淡出，避免相邻片岩层之间出现硬边亮线。
                            ColorBlend cb = new ColorBlend(3);
                            cb.Colors = new Color[] {
                                Color.FromArgb(0, lc),
                                Color.FromArgb(tp.Light ? 9 : 8, lc),
                                Color.FromArgb(0, lc)
                            };
                            cb.Positions = new float[] { 0f, 0.5f, 1f };
                            lb.InterpolationColors = cb;
                            g.FillRectangle(lb, layer);
                        }
                    }
                }
                finally { g.Restore(st); }

                UiKit.MaterialTexture(g, rc, tp, 1f);
            }
            catch (Exception dgMica) { Diag.Swallow("PagePanel.cs:mica", dgMica); }
        }

        // v19.29 琉璃液态底纹：不画可见纹理，只铺大块低透明折射光。
        // 黑色琉璃偏冷蓝/淡紫，白色琉璃偏月光蓝/珠粉，保持页面留白仍然干净。
        static void PaintLiquidGlass(Graphics g, Rectangle rc, ThemeProfile tp)
        {
            try
            {
                if (rc.Width < 40 || rc.Height < 40) return;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                int a1 = tp.Light ? 30 : 38;
                int a2 = tp.Light ? 24 : 30;
                SoftOrb(g, rc.Right - rc.Width / 9, rc.Top + rc.Height / 12,
                        Math.Max(170, rc.Width / 4), tp.AuraA, a1);
                SoftOrb(g, rc.Left + rc.Width / 10, rc.Bottom - rc.Height / 10,
                        Math.Max(190, rc.Width / 4), tp.AuraB, a2);
                SoftOrb(g, rc.Left + rc.Width / 2, rc.Top + rc.Height / 3,
                        Math.Max(150, rc.Width / 6), tp.AuraA, tp.Light ? 14 : 18);

                // 斜向一条很薄的玻璃反光，模拟液态表面掠过的一层高光。
                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(rc.Left + rc.Width / 2, rc.Top + rc.Height / 4);
                    g.RotateTransform(-16f);
                    Rectangle band = new Rectangle(-rc.Width / 2, 0, rc.Width, Math.Max(60, rc.Height / 7));
                    using (LinearGradientBrush sh = new LinearGradientBrush(band,
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(tp.Light ? 20 : 12, 255, 255, 255), 90f))
                        g.FillRectangle(sh, band);
                    using (Pen edge = new Pen(Color.FromArgb(tp.Light ? 28 : 20, 255, 255, 255), 1f))
                        g.DrawLine(edge, band.Left, band.Bottom, band.Right, band.Bottom);
                }
                finally { g.Restore(st); }

                // 两条焦散曲线，只在强调色上取极低透明度，不干扰正文。
                using (Pen c1 = new Pen(Color.FromArgb(tp.Light ? 14 : 10, tp.AuraA), 1.2f))
                using (Pen c2 = new Pen(Color.FromArgb(tp.Light ? 10 : 8, tp.AuraB), 1f))
                {
                    for (int i = 0; i < 2; i++)
                    {
                        int yy = rc.Top + rc.Height * (i == 0 ? 2 : 5) / 8;
                        using (GraphicsPath pth = new GraphicsPath())
                        {
                            pth.AddBezier(rc.Left - 20, yy,
                                rc.Left + rc.Width / 3, yy - 26,
                                rc.Left + rc.Width * 2 / 3, yy + 30,
                                rc.Right + 20, yy - 10);
                            g.DrawPath(i == 0 ? c1 : c2, pth);
                        }
                    }
                }
            }
            catch (Exception dgGlassPattern) { Diag.Swallow("PagePanel.cs:liquidglass", dgGlassPattern); }
        }

        static void SoftOrb(Graphics g, float cx, float cy, float r, Color c, int alpha)
        {
            if (r <= 1) return;
            using (GraphicsPath pth = new GraphicsPath())
            {
                pth.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                using (PathGradientBrush pg = new PathGradientBrush(pth))
                {
                    pg.CenterColor = Color.FromArgb(alpha, c);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    pg.CenterPoint = new PointF(cx - r * 0.22f, cy - r * 0.28f);
                    g.FillPath(pg, pth);
                }
            }
        }

        // v19.16：所有页面统一的标题锚点——左侧 3px 强调短竖条，给绝对布局的十页一个共同节奏
        void DrawPageAccent(Graphics g, Rectangle rc)
        {
            try
            {
                if (rc.Width < 60 || rc.Height < 70) return;
                Color ac = DesignTokens.Accent;
                if (UiKit.Paper)
                {
                    using (Pen ink = new Pen(DesignTokens.Ink, 3f))
                        g.DrawLine(ink, 18, 28, 18, 52);
                    using (Pen accent = new Pen(ac, 1.8f))
                        g.DrawLine(accent, 24, 33, 24, 47);
                }
                else
                {
                    using (Pen p = new Pen(ac, 3f))
                        g.DrawLine(p, 18, 29, 18, 51);
                    using (Pen p2 = new Pen(Color.FromArgb(120, ac.R, ac.G, ac.B), 1f))
                        g.DrawLine(p2, 22, 40, 27, 40);
                }
            }
            catch { }
        }
    }
}



