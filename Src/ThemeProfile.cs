using System;
using System.Drawing;

namespace ShutdownTool
{
    // v20.0 全量主题体系：旧「静谧便当 / 纸感手绘」两套皮肤已删除，
    // 改为 10 套独立、语义完整、可逐套验收的界面主题。
    // 每套主题不再只是「换一个色相」，而是同时定义：页面底色、侧栏、页头、
    // 卡片/输入框/描边、三级文字、强调色、危险/警告/成功色、圆角比例与背景纹理。
    public class ThemeProfile
    {
        public int Id;
        public string Zh;
        public string En;
        public string TagZh;
        public string TagEn;
        public bool Light;
        public bool Warm;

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

        // 0 无纹理 / 1 方格 / 2 点阵 / 3 斜细线 / 4 纸张横线 / 5 扫描线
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
                    default: return "纯净";
                }
            }
        }

        public string ModeZh { get { return Light ? "浅色" : "深色"; } }
        public string ModeEn { get { return Light ? "LIGHT" : "DARK"; } }

        static Color C(int r, int g, int b) { return Color.FromArgb(255, r, g, b); }

        public static ThemeProfile[] Build()
        {
            ThemeProfile[] t = new ThemeProfile[10];

            t[0] = new ThemeProfile
            {
                Id = 0, Zh = "曜石黑", En = "Obsidian", TagZh = "近黑 · 铜金 · 冷静", TagEn = "Near-black / brass",
                Light = false, Warm = true, Pattern = 0, RadiusScale = 0.55f,
                BgTop = C(16, 20, 24), BgBottom = C(8, 10, 12),
                SideTop = C(10, 13, 16), SideBottom = C(6, 8, 10),
                HeadTop = C(21, 26, 31), HeadBottom = C(10, 13, 16),
                Surface = C(23, 29, 35), SurfaceAlt = C(18, 24, 29), Input = C(16, 22, 27),
                Border = C(45, 58, 69), BorderSoft = C(58, 72, 84),
                Ink = C(241, 245, 248), Ink2 = C(170, 181, 193), Ink3 = C(126, 138, 150),
                Accent = C(226, 165, 94), AccentInk = C(27, 18, 6), AccentSoft = C(58, 42, 23),
                Danger = C(238, 127, 131), Warn = C(240, 184, 94), Success = C(121, 210, 157)
            };

            t[1] = new ThemeProfile
            {
                Id = 1, Zh = "深潜蓝", En = "Abyss", TagZh = "深海 · 冷青 · 数据感", TagEn = "Deep sea / cyan",
                Light = false, Warm = false, Pattern = 1, RadiusScale = 0.70f,
                BgTop = C(7, 18, 31), BgBottom = C(4, 10, 18),
                SideTop = C(6, 16, 26), SideBottom = C(4, 9, 14),
                HeadTop = C(10, 27, 44), HeadBottom = C(5, 14, 24),
                Surface = C(14, 30, 46), SurfaceAlt = C(11, 24, 37), Input = C(10, 22, 34),
                Border = C(36, 64, 87), BorderSoft = C(52, 84, 110),
                Ink = C(237, 245, 250), Ink2 = C(159, 182, 200), Ink3 = C(111, 135, 153),
                Accent = C(52, 198, 224), AccentInk = C(4, 34, 42), AccentSoft = C(11, 51, 64),
                Danger = C(238, 122, 128), Warn = C(240, 180, 92), Success = C(105, 207, 167)
            };

            t[2] = new ThemeProfile
            {
                Id = 2, Zh = "苔原绿", En = "Tundra", TagZh = "苔藓 · 薄荷 · 安静", TagEn = "Moss / mint",
                Light = false, Warm = false, Pattern = 2, RadiusScale = 0.45f,
                BgTop = C(11, 21, 17), BgBottom = C(6, 12, 9),
                SideTop = C(8, 17, 13), SideBottom = C(5, 9, 7),
                HeadTop = C(13, 26, 21), HeadBottom = C(6, 13, 10),
                Surface = C(20, 34, 28), SurfaceAlt = C(16, 27, 22), Input = C(14, 24, 19),
                Border = C(45, 69, 56), BorderSoft = C(60, 86, 70),
                Ink = C(239, 245, 240), Ink2 = C(169, 187, 173), Ink3 = C(124, 145, 131),
                Accent = C(111, 213, 160), AccentInk = C(8, 30, 20), AccentSoft = C(20, 51, 39),
                Danger = C(235, 128, 126), Warn = C(235, 183, 96), Success = C(130, 214, 150)
            };

            t[3] = new ThemeProfile
            {
                Id = 3, Zh = "余烬橙", En = "Ember", TagZh = "炭火 · 琥珀 · 温度", TagEn = "Charcoal / amber",
                Light = false, Warm = true, Pattern = 3, RadiusScale = 0.80f,
                BgTop = C(22, 17, 12), BgBottom = C(11, 8, 6),
                SideTop = C(18, 13, 9), SideBottom = C(9, 7, 4),
                HeadTop = C(28, 21, 16), HeadBottom = C(12, 8, 6),
                Surface = C(39, 27, 20), SurfaceAlt = C(31, 22, 16), Input = C(26, 18, 13),
                Border = C(71, 49, 37), BorderSoft = C(92, 65, 48),
                Ink = C(247, 240, 231), Ink2 = C(192, 170, 152), Ink3 = C(146, 124, 106),
                Accent = C(240, 138, 63), AccentInk = C(38, 16, 4), AccentSoft = C(58, 33, 19),
                Danger = C(238, 118, 104), Warn = C(240, 180, 82), Success = C(141, 199, 132)
            };

            t[4] = new ThemeProfile
            {
                Id = 4, Zh = "鸢尾紫", En = "Iris", TagZh = "夜色 · 紫罗兰 · 创作", TagEn = "Night / violet",
                Light = false, Warm = false, Pattern = 1, RadiusScale = 1.00f,
                BgTop = C(18, 15, 29), BgBottom = C(8, 7, 14),
                SideTop = C(14, 11, 23), SideBottom = C(7, 5, 11),
                HeadTop = C(24, 18, 42), HeadBottom = C(11, 8, 20),
                Surface = C(30, 24, 49), SurfaceAlt = C(24, 19, 38), Input = C(21, 16, 32),
                Border = C(59, 49, 88), BorderSoft = C(78, 65, 112),
                Ink = C(244, 240, 255), Ink2 = C(180, 169, 210), Ink3 = C(135, 124, 167),
                Accent = C(167, 139, 250), AccentInk = C(22, 11, 45), AccentSoft = C(42, 33, 72),
                Danger = C(235, 130, 150), Warn = C(236, 178, 105), Success = C(126, 206, 173)
            };

            t[5] = new ThemeProfile
            {
                Id = 5, Zh = "冷银灰", En = "Steel", TagZh = "石墨 · 冰蓝 · 克制", TagEn = "Graphite / ice",
                Light = false, Warm = false, Pattern = 3, RadiusScale = 0.25f,
                BgTop = C(13, 18, 23), BgBottom = C(7, 11, 15),
                SideTop = C(10, 15, 19), SideBottom = C(6, 9, 12),
                HeadTop = C(19, 26, 32), HeadBottom = C(8, 13, 17),
                Surface = C(27, 35, 43), SurfaceAlt = C(21, 29, 36), Input = C(18, 26, 33),
                Border = C(51, 66, 78), BorderSoft = C(68, 86, 100),
                Ink = C(240, 245, 248), Ink2 = C(167, 182, 193), Ink3 = C(122, 138, 149),
                Accent = C(140, 200, 228), AccentInk = C(9, 30, 40), AccentSoft = C(30, 54, 68),
                Danger = C(235, 126, 124), Warn = C(235, 182, 96), Success = C(112, 200, 165)
            };

            t[6] = new ThemeProfile
            {
                Id = 6, Zh = "赤霞酒红", En = "Bordeaux", TagZh = "酒红 · 玫瑰金 · 戏剧", TagEn = "Wine / rose gold",
                Light = false, Warm = true, Pattern = 2, RadiusScale = 0.70f,
                BgTop = C(24, 13, 18), BgBottom = C(12, 6, 8),
                SideTop = C(19, 10, 13), SideBottom = C(8, 4, 5),
                HeadTop = C(33, 16, 23), HeadBottom = C(14, 7, 10),
                Surface = C(42, 22, 29), SurfaceAlt = C(34, 18, 26), Input = C(29, 15, 22),
                Border = C(74, 42, 53), BorderSoft = C(96, 56, 70),
                Ink = C(251, 240, 243), Ink2 = C(200, 168, 176), Ink3 = C(155, 121, 132),
                Accent = C(225, 122, 147), AccentInk = C(39, 9, 18), AccentSoft = C(58, 27, 36),
                Danger = C(240, 112, 115), Warn = C(235, 176, 94), Success = C(135, 197, 150)
            };

            t[7] = new ThemeProfile
            {
                Id = 7, Zh = "黄铜棕", En = "Brass", TagZh = "暗棕 · 黄铜 · 手作", TagEn = "Dark oak / brass",
                Light = false, Warm = true, Pattern = 4, RadiusScale = 0.40f,
                BgTop = C(20, 18, 12), BgBottom = C(11, 9, 7),
                SideTop = C(16, 14, 10), SideBottom = C(8, 7, 5),
                HeadTop = C(27, 24, 17), HeadBottom = C(12, 10, 7),
                Surface = C(34, 31, 21), SurfaceAlt = C(27, 24, 17), Input = C(23, 20, 14),
                Border = C(66, 59, 41), BorderSoft = C(86, 76, 53),
                Ink = C(246, 241, 227), Ink2 = C(190, 180, 158), Ink3 = C(143, 134, 114),
                Accent = C(214, 178, 92), AccentInk = C(29, 21, 4), AccentSoft = C(55, 45, 22),
                Danger = C(234, 122, 106), Warn = C(226, 168, 68), Success = C(142, 194, 128)
            };

            t[8] = new ThemeProfile
            {
                Id = 8, Zh = "冰川白", En = "Glacier", TagZh = "冷白 · 石板 · 清透", TagEn = "Cool white / slate",
                Light = true, Warm = false, Pattern = 1, RadiusScale = 0.90f,
                BgTop = C(238, 244, 246), BgBottom = C(226, 235, 239),
                SideTop = C(26, 39, 46), SideBottom = C(17, 27, 33),
                HeadTop = C(24, 37, 44), HeadBottom = C(15, 24, 29),
                Surface = C(255, 255, 255), SurfaceAlt = C(246, 249, 250), Input = C(233, 240, 243),
                Border = C(196, 210, 217), BorderSoft = C(168, 188, 198),
                Ink = C(30, 42, 48), Ink2 = C(78, 96, 106), Ink3 = C(122, 139, 148),
                Accent = C(45, 127, 142), AccentInk = C(255, 255, 255), AccentSoft = C(203, 226, 230),
                Danger = C(180, 71, 67), Warn = C(169, 106, 30), Success = C(63, 124, 93)
            };

            t[9] = new ThemeProfile
            {
                Id = 9, Zh = "纸白", En = "Paper", TagZh = "米白 · 暖墨 · 纸纹", TagEn = "Warm paper / ink",
                Light = true, Warm = true, Pattern = 4, RadiusScale = 0.35f,
                BgTop = C(245, 239, 226), BgBottom = C(238, 228, 208),
                SideTop = C(43, 37, 29), SideBottom = C(27, 23, 19),
                HeadTop = C(43, 37, 29), HeadBottom = C(25, 22, 18),
                Surface = C(255, 252, 243), SurfaceAlt = C(247, 241, 228), Input = C(239, 227, 204),
                Border = C(200, 185, 162), BorderSoft = C(170, 152, 128),
                Ink = C(43, 37, 31), Ink2 = C(98, 87, 72), Ink3 = C(135, 122, 104),
                Accent = C(184, 134, 11), AccentInk = C(255, 252, 243), AccentSoft = C(232, 217, 190),
                Danger = C(179, 71, 60), Warn = C(176, 106, 28), Success = C(79, 122, 82)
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


