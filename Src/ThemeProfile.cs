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

            // 00 墨海：深海军蓝石墨玻璃，冷白文字，青蓝主光 / 紫罗兰副光。
            // v20：降低大面积折射，收紧圆角，把“炫技玻璃”收成可长时间工作的精密表面。
            t[0] = new ThemeProfile
            {
                Id = 0, Zh = "墨海", En = "Ink Sea",
                TagZh = "深海军蓝玻璃 · 青蓝与紫罗兰微光", TagEn = "Deep navy glass / cyan-violet",
                Light = false, Warm = false, Glass = true, Pattern = 6, RadiusScale = 0.74f,
                BgTop = C(11, 18, 32), BgBottom = C(5, 9, 17),
                SideTop = C(10, 17, 32), SideBottom = C(4, 8, 16),
                HeadTop = C(17, 28, 49), HeadBottom = C(9, 15, 27),
                Surface = C(21, 30, 44), SurfaceAlt = C(15, 22, 34), Input = C(12, 18, 29),
                Border = C(42, 58, 82), BorderSoft = C(108, 134, 168),
                Ink = C(245, 249, 255), Ink2 = C(180, 194, 212), Ink3 = C(132, 150, 174),
                Accent = C(125, 211, 252), AccentInk = C(6, 32, 43), AccentSoft = C(18, 58, 74),
                Danger = C(255, 143, 163), Warn = C(248, 201, 118), Success = C(134, 239, 196),
                AuraA = C(91, 200, 255), AuraB = C(167, 139, 250)
            };

            // 01 霜白：冷调纸白工作面，深海军蓝侧栏，钴蓝主色与蓝粉微光。
            t[1] = new ThemeProfile
            {
                Id = 1, Zh = "霜白", En = "Frost White",
                TagZh = "冷调纸白 · 钴蓝主色 · 蓝粉微光", TagEn = "Cool paper white / cobalt",
                Light = true, Warm = false, Glass = true, Pattern = 6, RadiusScale = 0.70f,
                BgTop = C(247, 249, 252), BgBottom = C(232, 239, 247),
                SideTop = C(11, 22, 40), SideBottom = C(6, 12, 24),
                HeadTop = C(21, 35, 60), HeadBottom = C(10, 19, 34),
                Surface = C(255, 255, 255), SurfaceAlt = C(244, 247, 251), Input = C(237, 243, 249),
                Border = C(214, 224, 235), BorderSoft = C(177, 194, 212),
                Ink = C(11, 21, 36), Ink2 = C(61, 76, 96), Ink3 = C(111, 128, 148),
                Accent = C(29, 111, 232), AccentInk = C(255, 255, 255), AccentSoft = C(220, 233, 255),
                Danger = C(196, 61, 79), Warn = C(178, 106, 18), Success = C(31, 122, 90),
                AuraA = C(124, 200, 255), AuraB = C(255, 180, 216)
            };

            // 02 云母：Windows 11 Mica 的片岩质感，暖灰矿物底，深矿物绿与砂金微光。
            t[2] = new ThemeProfile
            {
                Id = 2, Zh = "云母", En = "Mica",
                TagZh = "云母片岩 · 暖灰矿物 · 深绿主色", TagEn = "Mica sheet / mineral green",
                Light = true, Warm = true, Glass = true, Pattern = 8, RadiusScale = 0.74f,
                BgTop = C(245, 242, 235), BgBottom = C(229, 224, 214),
                SideTop = C(38, 38, 33), SideBottom = C(17, 17, 14),
                HeadTop = C(53, 52, 45), HeadBottom = C(24, 24, 20),
                Surface = C(255, 253, 248), SurfaceAlt = C(243, 239, 231), Input = C(237, 232, 223),
                Border = C(209, 200, 186), BorderSoft = C(177, 168, 150),
                Ink = C(28, 27, 24), Ink2 = C(85, 81, 71), Ink3 = C(124, 118, 104),
                Accent = C(63, 122, 110), AccentInk = C(255, 255, 255), AccentSoft = C(220, 235, 230),
                Danger = C(168, 58, 63), Warn = C(140, 90, 24), Success = C(39, 116, 91),
                AuraA = C(182, 216, 207), AuraB = C(229, 201, 176)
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
