using System;
using System.Drawing;

namespace ShutdownTool
{
// v19.25 设计系统令牌（双皮肤）
// 规则来源：ui-ux-pro-max 的 Design System / UX / Typography 检索结论，
// 结合 Windows 桌面端 110% 缩放与绝对布局做了落地收敛。
// 只做“语义令牌 + 取色/字号/圆角”，不改变各页面业务逻辑。
static class DesignTokens
{
    public static bool Paper { get { return UiKit.Paper; } }

    // ---- 静谧便当（深色漆器） ----
    public static readonly Color DarkChrome = Color.FromArgb(255, 11, 17, 23);
    public static readonly Color DarkSidebar = Color.FromArgb(255, 8, 12, 17);
    public static readonly Color DarkCanvas = Color.FromArgb(255, 12, 18, 18);
    public static readonly Color DarkSurface = Color.FromArgb(255, 22, 32, 42);
    public static readonly Color DarkSurfaceAlt = Color.FromArgb(255, 16, 24, 32);
    public static readonly Color DarkInput = Color.FromArgb(255, 15, 23, 30);
    public static readonly Color DarkBorder = Color.FromArgb(255, 46, 58, 70);
    public static readonly Color DarkBorderSoft = Color.FromArgb(180, 74, 94, 112);
    public static readonly Color DarkInk = Color.FromArgb(255, 237, 242, 246);
    public static readonly Color DarkInk2 = Color.FromArgb(255, 166, 181, 197);
    public static readonly Color DarkInk3 = Color.FromArgb(255, 138, 154, 172);
    public static readonly Color DarkAccent = Color.FromArgb(255, 53, 208, 165);
    public static readonly Color DarkAccentInk = Color.FromArgb(255, 7, 24, 20);
    public static readonly Color DarkAccentSoft = Color.FromArgb(255, 23, 59, 48);
    public static readonly Color DarkDanger = Color.FromArgb(255, 240, 113, 120);
    public static readonly Color DarkWarn = Color.FromArgb(255, 242, 179, 92);
    public static readonly Color DarkSuccess = Color.FromArgb(255, 109, 211, 160);

    // ---- 纸感手绘（米白纸 + 暖墨 + 黄铜） ----
    public static readonly Color PaperChrome = Color.FromArgb(255, 245, 239, 226);
    public static readonly Color PaperSidebar = Color.FromArgb(255, 238, 229, 211);
    public static readonly Color PaperCanvas = Color.FromArgb(255, 245, 239, 226);
    public static readonly Color PaperSurface = Color.FromArgb(255, 255, 252, 243);
    public static readonly Color PaperSurfaceAlt = Color.FromArgb(255, 248, 242, 229);
    public static readonly Color PaperInput = Color.FromArgb(255, 240, 229, 206);
    public static readonly Color PaperBorder = Color.FromArgb(255, 201, 187, 162);
    public static readonly Color PaperBorderSoft = Color.FromArgb(160, 166, 148, 120);
    public static readonly Color PaperInk = Color.FromArgb(255, 42, 37, 31);
    public static readonly Color PaperInk2 = Color.FromArgb(255, 94, 85, 72);
    public static readonly Color PaperInk3 = Color.FromArgb(255, 130, 120, 106);
    public static readonly Color PaperAccent = Color.FromArgb(255, 184, 134, 11);
    public static readonly Color PaperAccentInk = Color.FromArgb(255, 255, 252, 243);
    public static readonly Color PaperAccentSoft = Color.FromArgb(255, 234, 220, 194);
    public static readonly Color PaperDanger = Color.FromArgb(255, 180, 71, 60);
    public static readonly Color PaperWarn = Color.FromArgb(255, 176, 106, 28);
    public static readonly Color PaperSuccess = Color.FromArgb(255, 79, 122, 82);

    // ---- 语义角色 ----
    public static Color ChromeBg { get { return Paper ? PaperChrome : DarkChrome; } }
    public static Color SidebarBg { get { return Paper ? PaperSidebar : DarkSidebar; } }
    public static Color CanvasBg { get { return Paper ? PaperCanvas : DarkCanvas; } }
    public static Color Surface { get { return Paper ? PaperSurface : DarkSurface; } }
    public static Color SurfaceAlt { get { return Paper ? PaperSurfaceAlt : DarkSurfaceAlt; } }
    public static Color InputBg { get { return Paper ? PaperInput : DarkInput; } }
    public static Color Border { get { return Paper ? PaperBorder : DarkBorder; } }
    public static Color BorderSoft { get { return Paper ? PaperBorderSoft : DarkBorderSoft; } }
    public static Color Ink { get { return Paper ? PaperInk : DarkInk; } }
    public static Color Ink2 { get { return Paper ? PaperInk2 : DarkInk2; } }
    public static Color Ink3 { get { return Paper ? PaperInk3 : DarkInk3; } }
    public static Color Accent { get { return Paper ? PaperAccent : DarkAccent; } }
    public static Color AccentInk { get { return Paper ? PaperAccentInk : DarkAccentInk; } }
    public static Color AccentSoft { get { return Paper ? PaperAccentSoft : DarkAccentSoft; } }
    public static Color Danger { get { return Paper ? PaperDanger : DarkDanger; } }
    public static Color Warn { get { return Paper ? PaperWarn : DarkWarn; } }
    public static Color Success { get { return Paper ? PaperSuccess : DarkSuccess; } }

    // ---- 排版（110% UI 缩放下的实际可用字号） ----
    public const float TypeDisplay = 22F;
    public const float TypeH1 = 16F;
    public const float TypeH2 = 13F;
    public const float TypeBody = 9.5F;
    public const float TypeCaption = 8.5F;
    public const float TypeMicro = 8F;
    public const float TypeFloor = 8.5F;   // 全界面最小可读字号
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
        string fam = Paper ? PaperHeadingFamily : UiFamily;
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
