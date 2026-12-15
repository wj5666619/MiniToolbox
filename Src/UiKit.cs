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
    static class UiKit
    {
        // v10.0：把系统标题栏染成深色（Win10 1809+ / Win11 用 20，老版本退回 19）。
        // 不加这个，弹窗上面就顶着一条白条，跟深色界面完全不是一套东西。
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static void DarkCaption(Form f)
        {
            try
            {
                if (f == null) return;
                IntPtr h = f.Handle;
                if (h == IntPtr.Zero) return;
                int on = Paper ? 0 : 1;
                int r = DwmSetWindowAttribute(h, 20, ref on, 4);
                if (r != 0 && !Paper) DwmSetWindowAttribute(h, 19, ref on, 4);
            }
            catch (Exception dg41_1) { Diag.Swallow("UiKit.cs:41", dg41_1); }
        }
        /// <summary>全程序唯一的版本号来源，改这里即可（侧栏、启动画面、更新公告、更新包清单同步）。</summary>
        public const string VER = "20.7.2";

        static Icon appIcon;
        /// <summary>应用图标统一从嵌入的 MiniToolbox.ico 读取，避免 Windows 图标缓存或外部 ico 影响窗口/托盘。</summary>
        public static Icon AppIcon()
        {
            if (appIcon != null) return appIcon;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShutdownTool.AppIcon.ico"))
                    if (s != null) appIcon = new Icon(s);
            }
            catch (Exception dgIcon) { Diag.Swallow("UiKit.cs:icon", dgIcon); }
            if (appIcon == null)
            {
                try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                catch (Exception dgIcon2) { Diag.Swallow("UiKit.cs:icon2", dgIcon2); }
            }
            return appIcon;
        }

        static Bitmap appMark;
        /// <summary>页头品牌标：优先用 128px 品牌 PNG；ICO 的 256px 是 PNG 压缩帧，GDI+ 直接读会花屏。</summary>
        public static Bitmap AppMark()
        {
            if (appMark != null) return appMark;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShutdownTool.AppMark.png"))
                    if (s != null) using (Bitmap tmp = new Bitmap(s)) appMark = new Bitmap(tmp);
            }
            catch (Exception dgMark) { Diag.Swallow("UiKit.cs:mark", dgMark); }
            if (appMark == null)
            {
                try { Icon ai = AppIcon(); if (ai != null) appMark = ai.ToBitmap(); }
                catch (Exception dgMark2) { Diag.Swallow("UiKit.cs:mark2", dgMark2); }
            }
            return appMark;
        }

        public static GraphicsPath RoundedPath(Rectangle rc, int r)
        {
            int rs = (int)Math.Round(r * SkinRadScale);
            if (rs < 2) rs = 2;
            if (rs > 40) rs = 40;
            r = rs;
            GraphicsPath p = new GraphicsPath();
            int d = r * 2;
            p.AddArc(rc.X, rc.Y, d, d, 180, 90);
            p.AddArc(rc.Right - d, rc.Y, d, d, 270, 90);
            p.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90);
            p.AddArc(rc.X, rc.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>v19.29 液态琉璃面：底色渐变 + 内部折射光斑 + 斜向高光 + 双色玻璃边。</summary>
        public static void PaintLiquidGlass(Graphics g, Rectangle rc, int radius, Color baseTop, Color baseBottom, int strength)
        {
            if (rc.Width < 4 || rc.Height < 4) return;
            ThemeProfile tp = Current;
            int s = Math.Max(0, Math.Min(100, strength));
            float k = s / 100f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedPath(rc, radius))
            {
                // 卡片内的落影：只在底缘内侧压一层，让玻璃片从背景上浮起来。
                using (GraphicsPath sp = RoundedPath(new Rectangle(rc.X + 3, rc.Y + 3, Math.Max(2, rc.Width - 6), Math.Max(2, rc.Height - 6)), radius))
                using (PathGradientBrush sh = new PathGradientBrush(sp))
                {
                    sh.CenterColor = Color.FromArgb((int)((tp.Light ? 22 : 34) * k), 0, 0, 0);
                    sh.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                    sh.FocusScales = new PointF(0.92f, 0.86f);
                    g.FillPath(sh, sp);
                }
                using (LinearGradientBrush br = new LinearGradientBrush(rc,
                    tp.Light ? baseTop : Blend(baseTop, tp.AuraA, 0.11f * k),
                    tp.Light ? baseBottom : Blend(baseBottom, tp.BgBottom, 0.22f * k), 90f))
                    g.FillPath(br, path);

                g.SetClip(path);
                // 三颗低透明折射光斑：右上冷光、左下暖光、中心乳白高光。
                Orb(g, rc.Right - rc.Width / 5f, rc.Top + rc.Height / 5f, Math.Max(60, rc.Width / 3.4f),
                    tp.AuraA, (int)((tp.Light ? 48 : 62) * k));
                Orb(g, rc.Left + rc.Width / 6f, rc.Bottom - rc.Height / 4f, Math.Max(58, rc.Width / 3.8f),
                    tp.AuraB, (int)((tp.Light ? 42 : 52) * k));
                Orb(g, rc.Left + rc.Width / 2f, rc.Top + rc.Height / 3f, Math.Max(40, rc.Width / 5.6f),
                    Color.White, (int)((tp.Light ? 26 : 22) * k));

                // v19.30：云母不是换色，而是在玻璃面上叠真实材质颗粒。
                MaterialTexture(g, rc, tp, k);

                // 斜向一层很薄的液体高光，边缘再用 1px 亮线收口。
                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(rc.Left + rc.Width / 2f, rc.Top);
                    g.RotateTransform(-19f);
                    Rectangle band = new Rectangle(-rc.Width, -8, rc.Width * 2, Math.Max(26, rc.Height / 4));
                    using (LinearGradientBrush sh2 = new LinearGradientBrush(band,
                        Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb((int)((tp.Light ? 30 : 24) * k), 255, 255, 255), 90f))
                        g.FillRectangle(sh2, band);
                    using (Pen edge = new Pen(Color.FromArgb((int)((tp.Light ? 46 : 40) * k), 255, 255, 255), 1f))
                        g.DrawLine(edge, band.Left, band.Bottom - 2, band.Right, band.Bottom - 2);
                }
                finally { g.Restore(st); }

                // 两条焦散曲线，像液体表面掠过的折射纹。
                using (Pen c1 = new Pen(Color.FromArgb((int)((tp.Light ? 18 : 20) * k), tp.AuraA), 1.2f))
                using (Pen c2 = new Pen(Color.FromArgb((int)((tp.Light ? 14 : 16) * k), tp.AuraB), 1f))
                {
                    using (GraphicsPath q1 = new GraphicsPath())
                    {
                        q1.AddBezier(rc.Left - 10, rc.Top + rc.Height * 0.62f,
                            rc.Left + rc.Width * 0.32f, rc.Top + rc.Height * 0.40f,
                            rc.Left + rc.Width * 0.66f, rc.Top + rc.Height * 0.86f,
                            rc.Right + 10, rc.Top + rc.Height * 0.56f);
                        g.DrawPath(c1, q1);
                    }
                    using (GraphicsPath q2 = new GraphicsPath())
                    {
                        q2.AddBezier(rc.Left - 8, rc.Top + rc.Height * 0.24f,
                            rc.Left + rc.Width * 0.38f, rc.Top + rc.Height * 0.52f,
                            rc.Left + rc.Width * 0.72f, rc.Top + rc.Height * 0.18f,
                            rc.Right + 8, rc.Top + rc.Height * 0.44f);
                        g.DrawPath(c2, q2);
                    }
                }
                g.ResetClip();

                // 底缘内侧压一道很薄的暗部，玻璃片才有厚度，不会像一张贴纸。
                int dsh = Math.Max(4, Math.Min(10, rc.Height / 10));
                using (GraphicsPath dpath = RoundedPath(rc, radius))
                {
                    g.SetClip(dpath);
                    Rectangle dr = new Rectangle(rc.X, rc.Bottom - dsh, rc.Width, dsh);
                    using (LinearGradientBrush dsb = new LinearGradientBrush(dr,
                        Color.FromArgb(0, 0, 0, 0), Color.FromArgb((int)((tp.Light ? 16 : 30) * k), 0, 0, 0), 90f))
                        g.FillRectangle(dsb, dr);
                    g.ResetClip();
                }

                // 双色玻璃边 + 内侧上亮下暗的厚度线。
                using (LinearGradientBrush rim = new LinearGradientBrush(
                    new Rectangle(rc.X, rc.Y, Math.Max(2, rc.Width), 2),
                    Color.FromArgb((int)((tp.Light ? 208 : 164) * k), tp.AuraA),
                    Color.FromArgb((int)((tp.Light ? 160 : 122) * k), tp.AuraB), 0f))
                using (Pen rp = new Pen(rim, 1.2f))
                    g.DrawPath(rp, path);
                using (Pen topHi = new Pen(Color.FromArgb((int)((tp.Light ? 128 : 106) * k), 255, 255, 255), 1f))
                {
                    int inset = Math.Max(3, radius / 2);
                    g.DrawLine(topHi, rc.X + inset, rc.Y + 1, rc.Right - inset, rc.Y + 1);
                }
                using (Pen bottomSh = new Pen(Color.FromArgb((int)((tp.Light ? 46 : 32) * k), tp.AuraB), 1f))
                {
                    int inset = Math.Max(5, radius / 2 + 2);
                    g.DrawLine(bottomSh, rc.X + inset, rc.Bottom - 2, rc.Right - inset, rc.Bottom - 2);
                }
            }
        }

        /// <summary>v19.30 材质颗粒：云母用片岩碎晶；固定伪随机，重绘不闪。</summary>
        public static void MaterialTexture(Graphics g, Rectangle rc, ThemeProfile tp, float k)
        {
            if (tp.Pattern != 8) return;
            if (rc.Width < 12 || rc.Height < 12) return;
            int w = rc.Width, h = rc.Height;
            int count = Math.Max(70, Math.Min(240, (w * h) / 1100));
            Color lightGrain = Color.FromArgb((int)((tp.Light ? 18 : 10) * k), 255, 250, 238);
            Color darkGrain = Color.FromArgb((int)((tp.Light ? 10 : 9) * k), 54, 48, 37);
            using (SolidBrush b1 = new SolidBrush(lightGrain))
            using (SolidBrush b2 = new SolidBrush(darkGrain))
            {
                for (int i = 0; i < count; i++)
                {
                    int x = rc.Left + (i * 73 + 19 + (i / 7) * 31) % w;
                    int y = rc.Top + (i * 41 + (i * i) * 13 + 7) % h;
                    g.FillRectangle((i & 1) == 0 ? b1 : b2, x, y, 2, 1);
                    if (i % 9 == 0) g.FillRectangle(b2, x + 2, y + 1, 1, 1);
                }
            }
            // 云母：几道极淡的解理细线，顺着斜向片层走。
            using (Pen micaLine = new Pen(Color.FromArgb((int)((tp.Light ? 13 : 9) * k), tp.Ink), 0.7f))
            {
                for (int j = 0; j < 3; j++)
                {
                    int yy = rc.Top + h * (j + 1) / 4;
                    g.DrawLine(micaLine, rc.Left, yy, rc.Right, yy - h / 22);
                }
            }
        }

        public static void Orb(Graphics g, float cx, float cy, float r, Color c, int alpha)
        {
            if (r <= 1 || alpha <= 1) return;
            using (GraphicsPath pth = new GraphicsPath())
            {
                pth.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                using (PathGradientBrush pg = new PathGradientBrush(pth))
                {
                    pg.CenterColor = Color.FromArgb(alpha, c);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    pg.CenterPoint = new PointF(cx - r * 0.22f, cy - r * 0.30f);
                    g.FillPath(pg, pth);
                }
            }
        }

        // ============ 强调色 ============
        // v19.16 移除主题色切换：不再单独保存/选择强调色，强调色随界面风格色相走。
        public static double ThemeHue = 33.0;
        static readonly Dictionary<int, Color> acCache = new Dictionary<int, Color>();

        public static readonly ThemeProfile[] THEMES = ThemeProfile.Build();
        public static readonly string[] SKIN_NAMES = BuildNames();

        static string[] BuildNames()
        {
            string[] n = new string[THEMES.Length];
            for (int i = 0; i < THEMES.Length; i++) n[i] = THEMES[i].Zh;
            return n;
        }

        public static Color ThemeColor
        {
            get { return Current.Accent; }
        }

        // ============ v19.30 主题：三套材质 ============
        // 0 黑色琉璃 / 1 白色琉璃 / 2 云母。旧 0–9 主题已全部删除，仅保留安全迁移。
        public static int SkinIdx = 0;
        public static bool LaunchSkinOverride;
        public static readonly string SKIN_FILE = "皮肤.txt";

        public static ThemeProfile Current
        {
            get { return THEMES[Math.Max(0, Math.Min(THEMES.Length - 1, SkinIdx))]; }
        }

        public static bool Paper { get { return Current.Light; } }
        public static Color Ink { get { return Current.Ink; } }
        public static Color PaperBg { get { return Current.BgTop; } }
        public static Color PaperCard { get { return Current.Surface; } }
        public static Color PaperLine { get { return Current.Border; } }

        public static string SkinName { get { return Current.Zh; } }

        public static float SkinRadScale
        {
            get { return Current.RadiusScale; }
        }

        public static void LoadSkin(string baseDir)
        {
            if (LaunchSkinOverride) return;   // /skinN 调试启动时不要被磁盘里的旧设置覆盖
            try
            {
                string f = Path.Combine(baseDir, SKIN_FILE);
                if (!File.Exists(f)) return;
                SetSkin(File.ReadAllText(f).Trim(), false);
            }
            catch (Exception dg126_1) { Diag.Swallow("UiKit.cs:126", dg126_1); }
        }

        // 旧主题名/编号安全迁移：旧浅色（冰川白 / 纸白）落到白色琉璃，
        // 其余旧深色统一落到黑色琉璃；不能让旧用户重启后无感掉进黑色。
        static int LegacySkin(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            string raw = name.Trim();
            int num;
            if (int.TryParse(raw, out num))
            {
                // 纯数字只认 0/1；旧 2–7 深色统一回落黑色琉璃，8/9 回落白色琉璃。
                // 云母的配置一定带第一行主题名，不会被这里误判。
                if (num >= 0 && num <= 1) return num;
                return (num == 8 || num == 9) ? 1 : 0;
            }
            for (int i = 0; i < THEMES.Length; i++)
            {
                if (raw == THEMES[i].Zh || raw == THEMES[i].En) return i;
            }
            // v20：主题改名后仍要接住旧配置，否则旧「白色琉璃」会被误判成深色。
            if (raw.IndexOf("黑色琉璃", StringComparison.Ordinal) >= 0
                || raw.IndexOf("Liquid Obsidian", StringComparison.OrdinalIgnoreCase) >= 0)
                return 0;
            if (raw.IndexOf("白色琉璃", StringComparison.Ordinal) >= 0
                || raw.IndexOf("Liquid Pearl", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;
            if (raw.IndexOf("云母", StringComparison.Ordinal) >= 0
                || raw.IndexOf("Mica", StringComparison.OrdinalIgnoreCase) >= 0)
                return 2;
            if (raw.IndexOf("冰川白", StringComparison.Ordinal) >= 0
                || raw.IndexOf("纸白", StringComparison.Ordinal) >= 0
                || raw.IndexOf("Glacier", StringComparison.OrdinalIgnoreCase) >= 0
                || raw.IndexOf("Paper", StringComparison.OrdinalIgnoreCase) >= 0)
                return 1;
            return 0;
        }

        public static void SetSkin(string name, bool save)
        {
            string raw = (name ?? "").Trim();
            if (raw.Length == 0) return;
            // v20.0：ApplySkin 写入的是「主题名 + 换行 + 编号」，旧解析只认纯名/纯数字，
            // 导致重启后所有非 0 主题回落到曜石黑。这里先按行取编号，再退回名称。
            string[] lines = raw.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            // 旧文件是「旧主题名 + 换行 + 旧编号」，编号 0/1 恰好与新主题撞车：
            // 必须先用第一行主题名做迁移，再退回编号，否则旧「深潜蓝 / 1」会被误判成白色琉璃。
            int byName = LegacySkin(lines.Length > 0 ? lines[0] : raw);
            if (byName >= 0)
            {
                ApplySkin(byName, save);
                return;
            }
            if (lines.Length >= 2)
            {
                int lastNum;
                if (int.TryParse(lines[lines.Length - 1].Trim(), out lastNum)
                    && lastNum >= 0 && lastNum < THEMES.Length)
                {
                    ApplySkin(lastNum, save);
                    return;
                }
            }
            int si = LegacySkin(raw);
            if (si >= 0) ApplySkin(si, save);
        }

        public static void ApplySkin(int idx, bool save)
        {
            if (idx < 0 || idx >= THEMES.Length) idx = (idx == 8 || idx == 9) ? 1 : 0;
            SkinIdx = idx;
            ThemeHue = Current.AccentHue;
            acCache.Clear();
            if (save)
            {
                try { File.WriteAllText(Path.Combine(Application.StartupPath, SKIN_FILE), Current.Zh + Environment.NewLine + idx, new UTF8Encoding(false)); }
                catch (Exception dg143_1) { Diag.Swallow("UiKit.cs:143", dg143_1); }
            }
        }

        public static Color A(int r, int g, int b) { return AMap(r, g, b); }

        // 兼容旧调用：文字不再翻墨，按主题映射处理。
        public static Color Txt(Color c)
        {
            return c;
        }

        // 浅色主题专用的兼容映射：旧纸感分支里的固定纸色也要跟着主题走。
        public static Color LightC(int r, int g, int b)
        {
            if (!Paper) return A(r, g, b);
            double h, s, l;
            RgbToHsl(r, g, b, out h, out s, out l);
            ThemeProfile p = Current;
            if (s >= 0.22 && l >= 0.20 && l < 0.62)
                return HslToColor(p.AccentHue, Math.Max(0.42, s * 0.85), 0.46);
            if (l >= 0.90) return p.Surface;
            if (l >= 0.78) return p.SurfaceAlt;
            if (l >= 0.62) return p.Border;
            if (l >= 0.45) return p.Ink3;
            if (l >= 0.30) return p.Ink2;
            if (l >= 0.18) return p.BorderSoft;
            return p.Ink;
        }

        public static Color AA(int a, int r, int g, int b)
        {
            Color c = AMap(r, g, b);
            // 浅色主题：原来是"半透明白字"，在纸面上要加深 alpha，避免淡到看不见
            if (Paper && r >= 225 && g >= 225 && b >= 225 && a > 0 && a < 255)
                a = Math.Min(255, (int)(a * 1.55) + 12);
            return Color.FromArgb(a < 0 ? 0 : (a > 255 ? 255 : a), c.R, c.G, c.B);
        }

        static Color NeutralMap(double l)
        {
            ThemeProfile p = Current;
            if (p.Light)
            {
                if (l < 0.20) return p.SurfaceAlt;
                if (l < 0.34) return p.Border;
                if (l < 0.52) return p.Ink3;
                if (l < 0.72) return p.Ink2;
                return p.Ink;
            }
            if (l < 0.10) return p.BgBottom;
            if (l < 0.18) return Blend(p.BgBottom, p.BgTop, (float)((l - 0.10) / 0.08));
            if (l < 0.30) return p.MapSurface(l);
            if (l < 0.42) return p.Border;
            if (l < 0.56) return p.Ink3;
            if (l < 0.74) return p.Ink2;
            return p.Ink;
        }

        static Color AMap(int r, int g, int b)
        {
            r = r < 0 ? 0 : (r > 255 ? 255 : r);
            g = g < 0 ? 0 : (g > 255 ? 255 : g);
            b = b < 0 ? 0 : (b > 255 ? 255 : b);
            int key = (SkinIdx << 24) | (r << 16) | (g << 8) | b;
            Color hit;
            if (acCache.TryGetValue(key, out hit)) return hit;
            double h, sa, l;
            RgbToHsl(r, g, b, out h, out sa, out l);
            ThemeProfile p = Current;
            Color res;

            // 彩色：保留功能色相（蓝/紫/红/黄仍然分得清），只把旧青色系拉到当前主题强调色。
            if (sa >= 0.35 && l >= 0.30)
            {
                double hh = h;
                if (h >= 145 && h <= 212) hh = p.AccentHue;
                double ss = p.Light ? Math.Max(0.48, Math.Min(1.0, sa * 0.78))
                                    : Math.Max(0.42, Math.Min(1.0, sa * 0.88));
                double ll = p.Light ? Math.Max(0.30, Math.Min(0.55, l * 0.80))
                                    : Math.Max(0.38, Math.Min(0.70, l));
                res = HslToColor(hh, ss, ll);
            }
            else if (sa >= 0.34 && l >= 0.13 && l < 0.30)
            {
                // 深色强调底：保留一点主题色的温度，避免整块变成死灰。
                res = Blend(p.SurfaceAlt, p.AccentSoft, 0.36f);
            }
            else
            {
                res = NeutralMap(l);
            }

            if (acCache.Count > 12000) acCache.Clear();
            acCache[key] = res;
            return res;
        }

        static void RgbToHsl(int r, int g, int b, out double h, out double s, out double l)
        {
            double rr = r / 255.0, gg = g / 255.0, bb = b / 255.0;
            double mx = Math.Max(rr, Math.Max(gg, bb)), mn = Math.Min(rr, Math.Min(gg, bb));
            l = (mx + mn) / 2.0;
            if (mx == mn) { h = 0; s = 0; return; }
            double d = mx - mn;
            s = l > 0.5 ? d / (2.0 - mx - mn) : d / (mx + mn);
            if (mx == rr) h = (gg - bb) / d + (gg < bb ? 6.0 : 0.0);
            else if (mx == gg) h = (bb - rr) / d + 2.0;
            else h = (rr - gg) / d + 4.0;
            h = h * 60.0;
            if (h < 0) h += 360.0;
        }

        public static Color HslToColor(double h, double s, double l)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            if (s <= 0) { int gv = (int)Math.Round(l * 255); return Color.FromArgb(255, gv, gv, gv); }
            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            double m = l - c / 2;
            double r1 = 0, g1 = 0, b1 = 0;
            if (h < 60) { r1 = c; g1 = x; }
            else if (h < 120) { r1 = x; g1 = c; }
            else if (h < 180) { g1 = c; b1 = x; }
            else if (h < 240) { g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; b1 = c; }
            else { r1 = c; b1 = x; }
            int R = (int)Math.Round((r1 + m) * 255), G = (int)Math.Round((g1 + m) * 255), B = (int)Math.Round((b1 + m) * 255);
            R = R < 0 ? 0 : (R > 255 ? 255 : R); G = G < 0 ? 0 : (G > 255 ? 255 : G); B = B < 0 ? 0 : (B > 255 ? 255 : B);
            return Color.FromArgb(255, R, G, B);
        }
        /// <summary>v19.29：自绘玻璃底板。Panel 的透明子控件只会读取父级的 OnPaintBackground，
        /// 不会读取父级 Paint 事件里补画的玻璃面；把液面写进背景绘制，透明标签才不会在卡上压出白砖。</summary>
        public class LiquidPanel : Panel
        {
            public int GlassRadius = 12;
            public int GlassStrength = 96;
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                try
                {
                    Rectangle rc = ClientRectangle;
                    if (rc.Width < 12 || rc.Height < 12) { base.OnPaintBackground(e); return; }
                    ThemeProfile tp = Current;
                    Color gtop = tp.Light ? Blend(tp.Surface, tp.AuraA, 0.24f) : Blend(tp.Surface, tp.AuraA, 0.22f);
                    Color gbot = tp.Light ? Blend(tp.SurfaceAlt, tp.AuraB, 0.16f) : Blend(tp.SurfaceAlt, tp.BgBottom, 0.46f);
                    PaintLiquidGlass(e.Graphics, rc, GlassRadius, gtop, gbot, GlassStrength);
                }
                catch (Exception dgGlassPanel) { Diag.Swallow("UiKit.cs:glasspanel", dgGlassPanel); base.OnPaintBackground(e); }
            }
        }

        /// <summary>v8.1：给卡片装一条统一的圆角描边（12 圆角 + 顶部一道微弱高光），
        /// 只画边框不填底，卡片原有的底色与子控件一概不动。</summary>
        /// <remarks>v15.1：改成"先铺一层与工作台同样的玻璃渐变，再描边"。这四张卡原来只用平涂 C_BUBBLE，
        /// 和旁边走 DrawGlassCard 的渐变卡并排时明显发平、发暗；填充画在子控件之前，不会盖住任何东西。</remarks>
        public static void CardBorder(Control c, int radius) { CardBorder(c, radius, Color.Empty); }

        // v15.2：第三参 accent 非空时在卡片顶端画一条 3px 主题色渐变细条（左浓右淡），用来标记"这张卡属于哪个功能"
        public static void CardBorder(Control c, int radius, Color accent)
        {
            if (c == null) return;
            c.Paint += delegate (object s1, PaintEventArgs e1)
            {
                try
                {
                    Graphics g = e1.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle rc = new Rectangle(0, 0, c.ClientSize.Width - 1, c.ClientSize.Height - 1);
                    if (rc.Width < 12 || rc.Height < 12) return;
                    using (GraphicsPath path = RoundedPath(rc, radius))
                    {
                        g.SetClip(path);
                        ThemeProfile gp = Current;
                        if (gp != null && gp.Glass)
                        {
                            // v20：强度从 96 收到 72，保留玻璃的“厚度”，去掉会盖住文字的炫光。
                            Color gtop = gp.Light
                                ? Blend(gp.Surface, gp.AuraA, 0.16f)
                                : Blend(gp.Surface, gp.AuraA, 0.14f);
                            Color gbot = gp.Light
                                ? Blend(gp.SurfaceAlt, gp.AuraB, 0.10f)
                                : Blend(gp.SurfaceAlt, gp.BgBottom, 0.54f);
                            PaintLiquidGlass(g, rc, radius, gtop, gbot, 72);
                        }
                        else if (Paper)
                        {
                            // 浅色回退：平涂纸面，避免渐变与标签实底出现色差接缝
                            using (SolidBrush pbr = new SolidBrush(DesignTokens.Surface))
                                g.FillRectangle(pbr, rc);
                        }
                        else
                        using (LinearGradientBrush br = new LinearGradientBrush(rc,
                            UiKit.Lighten(DesignTokens.Surface, 9), DesignTokens.SurfaceAlt, 90f))
                            g.FillRectangle(br, rc);
                        if (!Paper && !(gp != null && gp.Glass))
                        {
                        Rectangle hr2 = new Rectangle(rc.X, rc.Y, rc.Width, Math.Max(6, rc.Height / 2));
                        using (LinearGradientBrush hl2 = new LinearGradientBrush(hr2,
                            UiKit.AA(16, 255, 255, 255), UiKit.AA(0, 255, 255, 255), 90f))
                            g.FillRectangle(hl2, hr2);
                        }
                        g.ResetClip();
                        if (gp == null || !gp.Glass)
                        {
                            Color bpColor = Paper ? DesignTokens.Border : DesignTokens.BorderSoft;
                            float bpW = Paper ? 1.2f : 1f;
                            using (Pen bp = new Pen(bpColor, bpW))
                                g.DrawPath(bp, path);
                        }
                        else
                        {
                            // v20：玻璃卡也需要一圈 1px 收边，否则相邻卡片在深色底上会“融”在一起。
                            using (Pen bp = new Pen(Color.FromArgb(gp.Light ? 88 : 72, gp.BorderSoft), 1f))
                                g.DrawPath(bp, path);
                        }
                    }
                    if (accent.A > 0)
                    {
                        using (GraphicsPath ap2 = RoundedPath(rc, radius))
                        {
                            g.SetClip(ap2);
                            Rectangle ar = new Rectangle(rc.X + 1, rc.Y, rc.Width - 2, 2);
                            if (ar.Width > 6)
                            {
                                using (LinearGradientBrush ab = new LinearGradientBrush(ar,
                                    Color.FromArgb(214, accent.R, accent.G, accent.B),
                                    Color.FromArgb(74, accent.R, accent.G, accent.B), 0f))
                                    g.FillRectangle(ab, ar);
                            }
                            g.ResetClip();
                        }
                    }
                }
                catch (Exception dg340_1) { Diag.Swallow("UiKit.cs:340", dg340_1); }
            };
        }

        public static Color Lighten(Color c, int a) { return Color.FromArgb(Math.Min(255, c.R + a), Math.Min(255, c.G + a), Math.Min(255, c.B + a)); }

        // v8.1：WCAG 亮度与对比度，文字可读性统一走这一套口径
        public static double Lum(Color c)
        {
            double rc = c.R / 255.0, gc = c.G / 255.0, bc = c.B / 255.0;
            rc = (rc <= 0.03928) ? rc / 12.92 : Math.Pow((rc + 0.055) / 1.055, 2.4);
            gc = (gc <= 0.03928) ? gc / 12.92 : Math.Pow((gc + 0.055) / 1.055, 2.4);
            bc = (bc <= 0.03928) ? bc / 12.92 : Math.Pow((bc + 0.055) / 1.055, 2.4);
            return 0.2126 * rc + 0.7152 * gc + 0.0722 * bc;
        }
        public static double ContrastRatio(Color a, Color b)
        {
            double l1 = Lum(a), l2 = Lum(b);
            double hi = Math.Max(l1, l2), lo = Math.Min(l1, l2);
            return (hi + 0.05) / (lo + 0.05);
        }
        /// <summary>取最近一个不透明祖先的底色，用来判断“这段字到底画在什么颜色上”。</summary>
        /// <summary>把带 alpha 的前景合到底色上，得到肉眼实际看到的颜色。</summary>
        public static Color Composite(Color fg, Color bg)
        {
            if (fg.A >= 255) return fg;
            double a = fg.A / 255.0;
            return Color.FromArgb(255,
                (int)(fg.R * a + bg.R * (1 - a)),
                (int)(fg.G * a + bg.G * (1 - a)),
                (int)(fg.B * a + bg.B * (1 - a)));
        }
        /// <summary>v19.17：两色之间按 t（0–1）线性混合，用于悬停/进场的柔化过渡。</summary>
        public static Color Blend(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
        // v8.2：自绘控件要跟卡片底色完全一致，就不能只拿父容器的 BackColor
        // （卡片是 Paint 里画的渐变，透明子控件只能取到父容器的纯色底）。
        // 这里直接把父容器在该区域“真正画出来的样子”借过来：先铺父容器底色，
        // 再反射调用父容器的 Paint（InvokePaint 在 Control 里是 protected，全信任下可反射）。
        // v17.6：SetStyle 是 protected，这里反射拿一份，
        // 用来把那些"屏幕上仍被系统按主题画"的按钮强制切回自绘。
        static readonly System.Reflection.MethodInfo mSetStyle =
            typeof(Control).GetMethod("SetStyle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        static readonly System.Reflection.MethodInfo mInvokePaint =
            typeof(Control).GetMethod("InvokePaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        // v17.6：PagePanel / BgPanel 这类页面面板把渐变底色画在 OnPaintBackground 里，
        // 而不是 OnPaint。只借 InvokePaint 拿不到底，圆角控件外面就会露出自己的黑 BackColor。
        static readonly System.Reflection.MethodInfo mOnPaintBg =
            typeof(Control).GetMethod("OnPaintBackground", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public static bool PaintParentBack(Control self, Graphics g)
        {
            try
            {
                Control p = self.Parent;
                if (p == null || g == null) return false;
                Color fallback = (p.BackColor != Color.Transparent) ? p.BackColor : UiKit.A(30, 36, 46);
                using (SolidBrush fb = new SolidBrush(fallback))
                    g.FillRectangle(fb, new Rectangle(0, 0, self.Width, self.Height));
                if (mInvokePaint == null && mOnPaintBg == null) return false;
                Rectangle r = new Rectangle(self.Left, self.Top, self.Width, self.Height);
                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(-self.Left, -self.Top);
                    g.SetClip(r, CombineMode.Intersect);
                    using (PaintEventArgs pe = new PaintEventArgs(g, r))
                    {
                        if (mOnPaintBg != null)
                        {
                            try { mOnPaintBg.Invoke(p, new object[] { pe }); }
                            catch (Exception dg410_1) { Diag.Swallow("UiKit.cs:410", dg410_1); }
                        }
                        if (mInvokePaint != null)
                        {
                            // v17.6：页面自己的 Paint 处理器在"小区域重放"时有可能抛异常
                            // （例如引用了还没准备好的数据）。这里必须单独兜住——
                            // 以前异常直接把 Graphics 的裁剪与平移状态留在原地没恢复，
                            // 结果自绘全部落空，按钮就退回成系统白底。
                            try { mInvokePaint.Invoke(p, new object[] { p, pe }); }
                            catch (Exception dg419_1) { Diag.Swallow("UiKit.cs:419", dg419_1); }
                        }
                    }
                }
                catch (Exception dg423_1) { Diag.Swallow("UiKit.cs:423", dg423_1); }
                finally { g.Restore(st); }
                return true;
            }
            catch { return false; }
        }

        // v17.6：程序里还有一批早年写下的原生 Button（白底黑字、系统灰边），
        // 在深色界面里就是一块块"系统色胶布"，跟方案四格格不入。
        // 这里统一接管：扁平化 + 深底浅字 + 1px 描边 + 按高度裁圆角；
        // 原本有彩色的（蓝 / 青绿 / 红）保留色相，只换白字和暗描边，主操作仍然跳得出来。
        // v17.8：方案四 Logo —— 尖顶六边形，深色底 + 青绿描边 + 白色实心闪电
        // v17.9：功能图标（线性白描符号），kind = ACTIONS 下标 0..9
        public static void Glyph(Graphics g, Rectangle rc, int kind)
        {
            float s = Math.Min(rc.Width, rc.Height) / 28f;
            GraphicsState gs = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(rc.X + (rc.Width - 28 * s) / 2f, rc.Y + (rc.Height - 28 * s) / 2f);
            g.ScaleTransform(s, s);
            Color w = Paper ? Color.FromArgb(255, 255, 255) : A(243, 251, 255);
            float pw = Math.Max(1f, 1.95f / s);
            using (Pen p = new Pen(w, pw))
            {
                p.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case 0:   // 工作台：立方体
                        g.DrawPolygon(p, new PointF[] { new PointF(14, 3.5f), new PointF(24.5f, 9), new PointF(14, 14.5f), new PointF(3.5f, 9) });
                        g.DrawLine(p, 3.5f, 9, 3.5f, 19.5f);
                        g.DrawLine(p, 24.5f, 9, 24.5f, 19.5f);
                        g.DrawLine(p, 3.5f, 19.5f, 14, 25);
                        g.DrawLine(p, 14, 25, 24.5f, 19.5f);
                        g.DrawLine(p, 14, 14.5f, 14, 25);
                        break;
                    case 1:   // 关机：电源
                        g.DrawArc(p, 5, 8, 18, 18, -62, 304);
                        g.DrawLine(p, 14, 3.5f, 14, 11.5f);
                        break;
                    case 2:   // C 盘清理：磁盘
                        g.DrawEllipse(p, 3, 4.5f, 22, 6);
                        g.DrawLine(p, 3, 7.5f, 3, 20);
                        g.DrawLine(p, 25, 7.5f, 25, 20);
                        g.DrawArc(p, 3, 17, 22, 6, 0, 180);
                        break;
                    case 3:   // 去水印：图片
                        using (GraphicsPath rp = RoundedPath(new Rectangle(3, 5, 22, 18), 3))
                            g.DrawPath(p, rp);
                        g.DrawLine(p, 5.5f, 20.5f, 10.5f, 13);
                        g.DrawLine(p, 10.5f, 13, 15.5f, 18.5f);
                        g.DrawLine(p, 15.5f, 18.5f, 19.5f, 14);
                        g.DrawLine(p, 19.5f, 14, 22.5f, 20.5f);
                        g.DrawEllipse(p, 7.5f, 8, 3.2f, 3.2f);
                        break;
                    case 4:   // Steam 价值：价签
                        g.DrawPolygon(p, new PointF[] { new PointF(10.5f, 3.5f), new PointF(24.5f, 10), new PointF(14, 24.5f), new PointF(3.5f, 10) });
                        g.DrawEllipse(p, 11, 9, 5, 5);
                        break;
                    case 5:   // 电脑配置：显示器
                        using (GraphicsPath rp = RoundedPath(new Rectangle(3, 5, 22, 14), 3))
                            g.DrawPath(p, rp);
                        g.DrawLine(p, 14, 19, 14, 23.5f);
                        g.DrawLine(p, 9.5f, 23.5f, 18.5f, 23.5f);
                        break;
                    case 6:   // 视频下载：播放
                        g.DrawEllipse(p, 4, 4, 20, 20);
                        g.DrawPolygon(p, new PointF[] { new PointF(11.5f, 9.5f), new PointF(11.5f, 18.5f), new PointF(19, 14) });
                        break;
                    case 7:   // 音乐下载：音符
                        g.DrawEllipse(p, 4.5f, 18.5f, 7.5f, 5.5f);
                        g.DrawLine(p, 12, 21.5f, 12, 5.5f);
                        g.DrawLine(p, 12, 5.5f, 20.5f, 3.5f);
                        g.DrawLine(p, 20.5f, 3.5f, 20.5f, 8.5f);
                        break;
                    case 8:   // Steam 成就：奖杯
                        g.DrawLine(p, 8.5f, 4, 19.5f, 4);
                        g.DrawLine(p, 8.5f, 4, 10, 13.5f);
                        g.DrawLine(p, 10, 13.5f, 14, 16.5f);
                        g.DrawLine(p, 14, 16.5f, 18, 13.5f);
                        g.DrawLine(p, 18, 13.5f, 19.5f, 4);
                        g.DrawArc(p, 3, 5, 6.5f, 8, 90, 180);
                        g.DrawArc(p, 18.5f, 5, 6.5f, 8, 270, 180);
                        g.DrawLine(p, 14, 16.5f, 14, 21);
                        g.DrawLine(p, 9, 24, 19, 24);
                        g.DrawLine(p, 11.5f, 21, 16.5f, 21);
                        break;
                    case 10:  // 系统激活：钥匙
                        g.DrawEllipse(p, 4, 4, 11, 11);
                        g.DrawEllipse(p, 7.2f, 7.2f, 4.6f, 4.6f);
                        g.DrawLine(p, 13.6f, 13.6f, 23.5f, 23.5f);
                        g.DrawLine(p, 18.6f, 18.6f, 15.8f, 21.4f);
                        g.DrawLine(p, 21.1f, 21.1f, 18.3f, 23.9f);
                        break;
                    default:  // 一键重装：循环
                        g.DrawArc(p, 4.5f, 4.5f, 19, 19, 38, 292);
                        g.DrawPolygon(p, new PointF[] { new PointF(24.5f, 7.5f), new PointF(19.5f, 5.5f), new PointF(20.5f, 11) });
                        break;
                }
            }
            g.Restore(gs);
        }

        public static PointF[] HexPoints(Rectangle rc)
        {
            float cx = rc.X + rc.Width / 2f, cy = rc.Y + rc.Height / 2f;
            float rad = Math.Min(rc.Width, rc.Height) / 2f - 1.5f;
            PointF[] p = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI / 180.0 * (-90 + 60 * i);
                p[i] = new PointF((float)(cx + rad * Math.Cos(a)), (float)(cy + rad * Math.Sin(a)));
            }
            return p;
        }

        public static void DrawLogo(Graphics g, Rectangle rc)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // v19.26.5：页头品牌标改为应用图标本体（龙 + 扳手），不再画六边形闪电。
            Bitmap mark = AppMark();
            if (mark != null)
            {
                float s = Math.Min(rc.Width / (float)mark.Width, rc.Height / (float)mark.Height);
                RectangleF dst = new RectangleF(
                    rc.X + (rc.Width - mark.Width * s) / 2f,
                    rc.Y + (rc.Height - mark.Height * s) / 2f,
                    mark.Width * s, mark.Height * s);
                InterpolationMode oldI = g.InterpolationMode;
                PixelOffsetMode oldP = g.PixelOffsetMode;
                CompositingQuality oldC = g.CompositingQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.DrawImage(mark, dst);
                g.InterpolationMode = oldI;
                g.PixelOffsetMode = oldP;
                g.CompositingQuality = oldC;
                return;
            }
            // 兜底：图标资源异常时仍保留旧的六边形闪电，避免页头开天窗。
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddPolygon(HexPoints(rc));
                using (Pen gp = new Pen(Color.FromArgb(40, ThemeColor.R, ThemeColor.G, ThemeColor.B), 4f))
                    g.DrawPath(gp, hp);
            }
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddPolygon(HexPoints(rc));
                using (LinearGradientBrush b = new LinearGradientBrush(rc, Color.FromArgb(18, 36, 46), Color.FromArgb(8, 15, 22), 90f))
                    g.FillPath(b, hp);
                using (Pen sp = new Pen(ThemeColor, 2.2f))
                    g.DrawPath(sp, hp);
            }
            float cx = rc.X + rc.Width / 2f, cy = rc.Y + rc.Height / 2f;
            float k = Math.Min(rc.Width, rc.Height) / 40f;
            float[,] pts = { { 1.6f, -13.5f }, { -8.1f, 0.8f }, { -2.2f, 0.8f }, { -4.1f, 12.2f },
                             { 7.6f, -2.7f }, { 1.1f, -2.7f }, { 3.1f, -13.5f } };
            PointF[] bp = new PointF[7];
            for (int i = 0; i < 7; i++) bp[i] = new PointF(cx + pts[i, 0] * k, cy + pts[i, 1] * k);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddPolygon(bp);
                using (SolidBrush wb = new SolidBrush(Color.White))
                    g.FillPath(wb, gp);
            }
        }

        public static void SkinButtons(Control root)
        {
            if (root == null) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c == null) continue;
                RoundBtn rb0 = c as RoundBtn;
                if (rb0 != null)
                {
                    // v17.6：RoundBtn 也钉死成"系统只能按我们的色画"的状态。
                    // 关键在 UseVisualStyleBackColor —— 它一旦是 true，系统就按主题白底再画一遍，
                    // 自绘结果直接被盖掉，看上去就是一颗白按钮。
                    try
                    {
                        rb0.UseVisualStyleBackColor = false;
                        rb0.FlatStyle = FlatStyle.Flat;
                        rb0.FlatAppearance.BorderSize = 0;
                        rb0.BackColor = rb0.Bg;
                        rb0.ForeColor = rb0.Fg;
                        try
                        {
                            mSetStyle.Invoke(rb0, new object[] { ControlStyles.UserPaint, true });
                            mSetStyle.Invoke(rb0, new object[] { ControlStyles.AllPaintingInWmPaint, true });
                            mSetStyle.Invoke(rb0, new object[] { ControlStyles.OptimizedDoubleBuffer, true });
                        }
                        catch (Exception dg591_1) { Diag.Swallow("UiKit.cs:591", dg591_1); }
                        // v17.6：切页后这些按钮是"刚被显示出来"，但一直没收到一次 WM_PAINT，
                        // 屏幕上就停在系统给的白底。这里强制立刻重画一遍。
                        rb0.Invalidate();
                        rb0.Update();
                        // v17.6：这里不再给 RoundBtn 设 Region —— 设了以后系统会按 Region 之外
                        // 的区域重画一次主题背景，自绘结果被盖掉，按钮就成了一颗白按钮。
                        // 圆角由 OnPaint 自己画（四角铺的是页面底色），不需要系统裁剪。
                    }
                    catch (Exception dg600_1) { Diag.Swallow("UiKit.cs:600", dg600_1); }
                }
                Button b = c as Button;
                if (b != null && !(b is RoundBtn))
                {
                    try
                    {
                        Color bg = b.BackColor;
                        bool transparent = false;
                        try { transparent = (bg == Color.Transparent); } catch (Exception dg609_1) { Diag.Swallow("UiKit.cs:609", dg609_1); }
                        if (transparent) bg = A(26, 36, 48);
                        int mx = Math.Max(bg.R, Math.Max(bg.G, bg.B));
                        int mn = Math.Min(bg.R, Math.Min(bg.G, bg.B));
                        bool nearWhite = transparent || (mx >= 168 && (mx - mn) <= 30);
                        // v17.6：必须是 Flat —— Standard 会走系统视觉样式，BackColor 直接被忽略，
                        // 屏幕上就是一块白底；Flat 才会老老实实按 BackColor + BorderColor 画。
                        b.FlatStyle = FlatStyle.Flat;
                        b.FlatAppearance.BorderSize = 1;
                        b.UseVisualStyleBackColor = false;
                        if (nearWhite)
                        {
                            b.BackColor = A(26, 36, 48);
                            b.ForeColor = A(226, 232, 240);
                            b.FlatAppearance.BorderColor = A(58, 70, 88);
                            b.FlatAppearance.MouseOverBackColor = A(36, 48, 64);
                            b.FlatAppearance.MouseDownBackColor = A(22, 31, 43);
                        }
                        else
                        {
                            b.ForeColor = Color.White;
                            b.FlatAppearance.BorderColor = Darken(bg, 26);
                            b.FlatAppearance.MouseOverBackColor = Lighten(bg, 18);
                            b.FlatAppearance.MouseDownBackColor = Darken(bg, 14);
                        }
                        int rr = Math.Max(4, Math.Min(10, Math.Min(b.Height, 22) / 2));
                        using (GraphicsPath gp = RoundedPath(new Rectangle(0, 0, b.Width, b.Height), rr))
                            b.Region = new Region(gp);
                    }
                    catch (Exception dg638_1) { Diag.Swallow("UiKit.cs:638", dg638_1); }
                }
                SkinButtons(c);   // 递归到卡片、面板里的按钮
            }
        }

        public static Color BackBehind(Control c)
        {
            Control p = c;
            for (int i = 0; i < 24 && p != null; i++)
            {
                if (p.BackColor.A >= 200) return p.BackColor;
                p = p.Parent;
            }
            return UiKit.A(24, 28, 34);
        }
        public static Color Darken(Color c, int a) { return Color.FromArgb(Math.Max(0, c.R - a), Math.Max(0, c.G - a), Math.Max(0, c.B - a)); }

    }
}













