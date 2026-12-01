using System;
using System.Drawing;

namespace ShutdownTool
{
    // v20.0 设计令牌：由 10 套主题配置实时派生，不再写死两套皮肤颜色。
    static class DesignTokens
    {
        public static bool Paper { get { return UiKit.Paper; } }
        public static ThemeProfile T { get { return UiKit.Current; } }

        public static Color ChromeBg { get { return T.HeadTop; } }
        public static Color SidebarBg { get { return T.SideTop; } }
        public static Color CanvasBg { get { return T.BgTop; } }
        public static Color Surface { get { return T.Surface; } }
        public static Color SurfaceAlt { get { return T.SurfaceAlt; } }
        public static Color InputBg { get { return T.Input; } }
        public static Color Border { get { return T.Border; } }
        public static Color BorderSoft { get { return T.BorderSoft; } }
        public static Color Ink { get { return T.Ink; } }
        public static Color Ink2 { get { return T.Ink2; } }
        public static Color Ink3 { get { return T.Ink3; } }
        public static Color Accent { get { return T.Accent; } }
        public static Color AccentInk { get { return T.AccentInk; } }
        public static Color AccentSoft { get { return T.AccentSoft; } }
        public static Color Danger { get { return T.Danger; } }
        public static Color Warn { get { return T.Warn; } }
        public static Color Success { get { return T.Success; } }

        // 兼容旧引用：统一指回当前主题的语义色
        public static Color DarkChrome { get { return T.HeadTop; } }
        public static Color DarkSidebar { get { return T.SideTop; } }
        public static Color DarkCanvas { get { return T.BgTop; } }
        public static Color DarkSurface { get { return T.Surface; } }
        public static Color DarkSurfaceAlt { get { return T.SurfaceAlt; } }
        public static Color DarkInput { get { return T.Input; } }
        public static Color DarkBorder { get { return T.Border; } }
        public static Color DarkBorderSoft { get { return T.BorderSoft; } }
        public static Color DarkInk { get { return T.Ink; } }
        public static Color DarkInk2 { get { return T.Ink2; } }
        public static Color DarkInk3 { get { return T.Ink3; } }
        public static Color DarkAccent { get { return T.Accent; } }
        public static Color DarkAccentInk { get { return T.AccentInk; } }
        public static Color DarkAccentSoft { get { return T.AccentSoft; } }
        public static Color DarkDanger { get { return T.Danger; } }
        public static Color DarkWarn { get { return T.Warn; } }
        public static Color DarkSuccess { get { return T.Success; } }

        public static Color PaperChrome { get { return T.HeadTop; } }
        public static Color PaperSidebar { get { return T.SideTop; } }
        public static Color PaperCanvas { get { return T.BgTop; } }
        public static Color PaperSurface { get { return T.Surface; } }
        public static Color PaperSurfaceAlt { get { return T.SurfaceAlt; } }
        public static Color PaperInput { get { return T.Input; } }
        public static Color PaperBorder { get { return T.Border; } }
        public static Color PaperBorderSoft { get { return T.BorderSoft; } }
        public static Color PaperInk { get { return T.Ink; } }
        public static Color PaperInk2 { get { return T.Ink2; } }
        public static Color PaperInk3 { get { return T.Ink3; } }
        public static Color PaperAccent { get { return T.Accent; } }
        public static Color PaperAccentInk { get { return T.AccentInk; } }
        public static Color PaperAccentSoft { get { return T.AccentSoft; } }
        public static Color PaperDanger { get { return T.Danger; } }
        public static Color PaperWarn { get { return T.Warn; } }
        public static Color PaperSuccess { get { return T.Success; } }

        // ---- 排版（110% UI 缩放下的实际可用字号） ----
        public const float TypeDisplay = 22F;
        public const float TypeH1 = 16F;
        public const float TypeH2 = 13F;
        public const float TypeBody = 9.5F;
        public const float TypeCaption = 8.5F;
        public const float TypeMicro = 8F;
        public const float TypeFloor = 8.5F;
        public const string UiFamily = "Microsoft YaHei UI";
        public const string PaperHeadingFamily = "KaiTi";
        public const string MonoFamily = "Consolas";

        // ---- 8pt 间距与圆角 ----
        public const int Gap1 = 4;
        public const int Gap2 = 8;
        public const int Gap3 = 12;
        public const int Gap4 = 16;
        public const int Gap5 = 24;
        public const int Gap6 = 32;
        public const int RadiusCard = 12;
        public const int RadiusControl = 10;
        public const int RadiusPill = 18;

        public static Font Heading(float size, bool bold)
        {
            string fam = (Paper && T.Warm) ? PaperHeadingFamily : UiFamily;
            return new Font(fam, size, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        public static Font Body(float size)
        {
            return new Font(UiFamily, size, FontStyle.Regular);
        }

        public static Font Mono(float size, bool bold)
        {
            return new Font(MonoFamily, size, bold ? FontStyle.Bold : FontStyle.Regular);
        }
    }
}


