using System;
using System.Drawing;

namespace ShutdownTool
{
    // v19.29 琉璃材质主题体系：旧 10 套独立主题全部删除。
    // 两套基础琉璃 + 一套 Windows 11 质感材质——黑色琉璃 / 白色琉璃 / 云母。
    // 云母片岩（Mica）与琉璃共用同一套排版、圆角与折射语法。
    public class ThemeProfile
    {
        public int Id;
        public string Zh;
        public string En;
        public string TagZh;
        public string TagEn;
        public bool Light;
        public bool Warm;
        public bool Glass;

        public Color BgTop;
        public Color BgBottom;
        public Color SideTop;
        public Color SideBottom;
        public Color HeadTop;
        public Color HeadBottom;
        public Color Surface;
        public Color SurfaceAlt;
        public Color Input;
        public Color Border;
        public Color BorderSoft;
        public Color Ink;
        public Color Ink2;
        public Color Ink3;
        public Color Accent;
        public Color AccentInk;
        public Color AccentSoft;
        public Color Danger;
        public Color Warn;
        public Color Success;

        // 琉璃液态的两道折射光：A 偏冷（冰蓝 / 月光），B 偏虹（淡紫 / 珠粉）。
        public Color AuraA;
        public Color AuraB;

        // 0 无纹理 / 1 方格 / 2 点阵 / 3 斜细线 / 4 纸张横线 / 5 扫描线 / 6 液态玻璃
        // 6 琉璃液态 / 8 云母岩纹
        public int Pattern;
        public float RadiusScale;
        public double AccentHue;
        public double AccentSat;

        public string PatternZh
        {
            get
            {
                switch (Pattern)
                {
                    case 1: return "细方格";
                    case 2: return "点阵";
                    case 3: return "斜纹";
                    case 4: return "纸纹";
                    case 5: return "扫描线";
                    case 6: return "液态玻璃";
                    case 8: return "云母岩纹";
                    default: return "纯净";
                }
            }
        }

        public string PatternEn
        {
            get
            {
                switch (Pattern)
                {
                    case 1: return "GRID";
                    case 2: return "DOTS";
                    case 3: return "DIAGONAL";
                    case 4: return "PAPER";
                    case 5: return "SCANLINE";
                    case 6: return "LIQUID GLASS";
                    case 8: return "MICA";
                    default: return "CLEAN";
                }
            }
        }

        public string ModeZh { get { return Light ? "浅色" : "深色"; } }
        public string ModeEn { get { return Light ? "LIGHT" : "DARK"; } }

        static Color C(int r, int g, int b) { return Color.FromArgb(255, r, g, b); }

        public static ThemeProfile[] Build()
        {
            ThemeProfile[] t = new ThemeProfile[3];

            // 00 黑色琉璃：近黑烟熏玻璃，冷白文字，冰蓝 / 淡紫折射。
            t[0] = new ThemeProfile
            {
                Id = 0, Zh = "黑色琉璃", En = "Liquid Obsidian",
                TagZh = "烟熏黑玻璃 · 冰蓝淡紫折射", TagEn = "Smoked black glass / ice-violet",
                Light = false, Warm = false, Glass = true, Pattern = 6, RadiusScale = 0.92f,
                BgTop = C(8, 11, 16), BgBottom = C(2, 4, 7),
                SideTop = C(8, 12, 22), SideBottom = C(2, 4, 9),
                HeadTop = C(17, 23, 38), HeadBottom = C(8, 11, 19),
                Surface = C(18, 25, 34), SurfaceAlt = C(12, 17, 24), Input = C(13, 19, 27),
                Border = C(52, 68, 86), BorderSoft = C(96, 120, 145),
                Ink = C(246, 251, 255), Ink2 = C(174, 190, 205), Ink3 = C(126, 145, 164),
                Accent = C(168, 236, 255), AccentInk = C(4, 19, 25), AccentSoft = C(23, 55, 69),
                Danger = C(255, 132, 150), Warn = C(255, 199, 115), Success = C(140, 231, 190),
                AuraA = C(118, 208, 255), AuraB = C(186, 154, 255)
            };

            // 01 白色琉璃：乳白珍珠玻璃，冷灰文字，蓝粉柔光折射。
            t[1] = new ThemeProfile
            {
                Id = 1, Zh = "白色琉璃", En = "Liquid Pearl",
                TagZh = "珍珠乳白玻璃 · 蓝粉柔光折射", TagEn = "Pearl white glass / blue-rose",
                Light = true, Warm = false, Glass = true, Pattern = 6, RadiusScale = 0.88f,
                BgTop = C(247, 250, 253), BgBottom = C(226, 235, 244),
                SideTop = C(19, 24, 39), SideBottom = C(7, 10, 20),
                HeadTop = C(29, 35, 54), HeadBottom = C(10, 14, 26),
                Surface = C(255, 255, 255), SurfaceAlt = C(243, 247, 251), Input = C(234, 241, 248),
                Border = C(199, 212, 226), BorderSoft = C(166, 184, 204),
                Ink = C(15, 20, 28), Ink2 = C(66, 80, 97), Ink3 = C(108, 124, 143),
                Accent = C(74, 104, 255), AccentInk = C(255, 255, 255), AccentSoft = C(224, 232, 255),
                Danger = C(196, 64, 78), Warn = C(176, 108, 30), Success = C(38, 133, 95),
                AuraA = C(110, 208, 255), AuraB = C(255, 176, 214)
            };

            // 02 云母：Windows 11 Mica 的片岩质感，暖灰矿物底，冷绿与砂金微光。
            t[2] = new ThemeProfile
            {
                Id = 2, Zh = "云母", En = "Mica",
                TagZh = "云母片岩 · 暖灰矿物微光", TagEn = "Mica sheet / warm mineral grain",
                Light = true, Warm = true, Glass = true, Pattern = 8, RadiusScale = 0.92f,
                BgTop = C(246, 243, 237), BgBottom = C(227, 222, 212),
                SideTop = C(38, 37, 33), SideBottom = C(18, 18, 16),
                HeadTop = C(49, 49, 43), HeadBottom = C(24, 24, 21),
                Surface = C(255, 253, 248), SurfaceAlt = C(243, 239, 231), Input = C(238, 233, 224),
                Border = C(201, 194, 181), BorderSoft = C(170, 164, 150),
                Ink = C(27, 26, 23), Ink2 = C(82, 79, 70), Ink3 = C(122, 117, 104),
                Accent = C(92, 124, 124), AccentInk = C(255, 255, 255), AccentSoft = C(224, 236, 234),
                Danger = C(170, 52, 58), Warn = C(136, 88, 24), Success = C(32, 112, 82),
                AuraA = C(176, 214, 206), AuraB = C(232, 205, 184)
            };

            foreach (ThemeProfile p in t)
            {
                double h, s, l;
                HueSat(p.Accent, out h, out s, out l);
                p.AccentHue = h;
                p.AccentSat = s;
            }
            return t;
        }

        public static void HueSat(Color c, out double h, out double s, out double l)
        {
            double rr = c.R / 255.0, gg = c.G / 255.0, bb = c.B / 255.0;
            double mx = Math.Max(rr, Math.Max(gg, bb)), mn = Math.Min(rr, Math.Min(gg, bb));
            l = (mx + mn) / 2.0;
            h = 0; s = 0;
            if (mx == mn) return;
            double d = mx - mn;
            s = l > 0.5 ? d / (2.0 - mx - mn) : d / (mx + mn);
            if (mx == rr) h = (gg - bb) / d + (gg < bb ? 6.0 : 0.0);
            else if (mx == gg) h = (bb - rr) / d + 2.0;
            else h = (rr - gg) / d + 4.0;
            h *= 60.0;
            if (h < 0) h += 360.0;
        }

        public Color MapSurface(double l)
        {
            return UiKit.Blend(SurfaceAlt, Surface, (float)Math.Max(0, Math.Min(1, (l - 0.20) / 0.16)));
        }
    }
}
