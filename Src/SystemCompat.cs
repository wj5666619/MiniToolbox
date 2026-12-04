using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace ShutdownTool
{
    /// <summary>
    /// Windows 10 / 11 兼容信息。只读，不修改系统。
    /// 程序清单已声明 supportedOS Win10 GUID；这里再用 RtlGetVersion 兜底，
    /// 避免被「兼容模式」谎报成 Windows 8（6.2）。
    /// </summary>
    static class SystemCompat
    {
        public sealed class Info
        {
            public int Major;
            public int Minor;
            public int Build;
            public int Ubr;
            public string Product = "";
            public string Display = "";
            public string Edition = "";
            public bool X64;
            public int OcrLanguages = -1;
            public string OcrError = "";
            public bool ManifestApplied;

            public bool IsWin11 { get { return Build >= 22000; } }
            public bool IsWin10 { get { return Major == 10 && Build >= 10240 && Build < 22000; } }
            public bool IsSupported { get { return Major == 10 && Build >= 10240; } }
            public bool HasOcr { get { return Build >= 15063 && OcrLanguages > 0; } }
            public bool HasDarkTitle { get { return Build >= 17763; } }

            public string VersionName
            {
                get
                {
                    if (IsWin11) return "Windows 11";
                    if (IsWin10) return "Windows 10";
                    if (Major == 10) return "Windows 10/11";
                    return "Windows " + Major + "." + Minor;
                }
            }

            public string ShortName
            {
                get
                {
                    string v = VersionName;
                    if (Display.Length > 0) v += " " + Display;
                    return v;
                }
            }

            public string FullName
            {
                get
                {
                    StringBuilder sb = new StringBuilder();
                    if (Product.Length > 0) sb.Append(Product);
                    else sb.Append(VersionName);
                    if (Display.Length > 0) sb.Append(" ").Append(Display);
                    sb.Append(" · ").Append(Major).Append(".").Append(Minor).Append(".").Append(Build);
                    if (Ubr > 0) sb.Append(".").Append(Ubr);
                    if (Product.Length == 0 && Edition.Length > 0) sb.Append(" · ").Append(Edition);
                    return sb.ToString();
                }
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OSVERSIONINFOEXW
        {
            public int dwOSVersionInfoSize;
            public int dwMajorVersion;
            public int dwMinorVersion;
            public int dwBuildNumber;
            public int dwPlatformId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szCSDVersion;
            public ushort wServicePackMajor;
            public ushort wServicePackMinor;
            public ushort wSuiteMask;
            public byte wProductType;
            public byte wReserved;
        }

        [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
        static extern int RtlGetVersion(ref OSVERSIONINFOEXW info);

        static Info cached;
        static readonly object gate = new object();

        public static Info Get()
        {
            lock (gate)
            {
                if (cached != null) return cached;
                Info i = new Info();
                i.X64 = Environment.Is64BitProcess;
                i.ManifestApplied = Environment.OSVersion.Version.Major >= 10;
                try
                {
                    OSVERSIONINFOEXW v = new OSVERSIONINFOEXW();
                    v.dwOSVersionInfoSize = Marshal.SizeOf(typeof(OSVERSIONINFOEXW));
                    int r = RtlGetVersion(ref v);
                    if (r == 0)
                    {
                        i.Major = v.dwMajorVersion;
                        i.Minor = v.dwMinorVersion;
                        i.Build = v.dwBuildNumber;
                    }
                }
                catch (Exception dg) { Diag.Swallow("SystemCompat.cs:RtlGetVersion", dg); }
                if (i.Build == 0)
                {
                    i.Major = Environment.OSVersion.Version.Major;
                    i.Minor = Environment.OSVersion.Version.Minor;
                    i.Build = Environment.OSVersion.Version.Build;
                }
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    {
                        if (k != null)
                        {
                            i.Product = (k.GetValue("ProductName") + "").Trim();
                            i.Display = (k.GetValue("DisplayVersion") + "").Trim();
                            i.Edition = (k.GetValue("EditionID") + "").Trim();
                            int ubr;
                            if (int.TryParse(k.GetValue("UBR") + "", out ubr)) i.Ubr = ubr;
                            if (i.Build >= 22000 && i.Product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                                i.Product = "Windows 11" + i.Product.Substring("Windows 10".Length);
                        }
                    }
                }
                catch (Exception dg) { Diag.Swallow("SystemCompat.cs:registry", dg); }
                if (i.Display.Length == 0)
                {
                    // Win10 1507/1511 没有 DisplayVersion，用发行版代号兜底
                    if (i.Build >= 22000) i.Display = "";
                    else if (i.Build >= 19041) i.Display = "2004+";
                    else if (i.Build >= 18362) i.Display = "1903";
                    else if (i.Build >= 17763) i.Display = "1809";
                }
                try
                {
                    int n = 0;
                    foreach (Windows.Globalization.Language l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages) n++;
                    i.OcrLanguages = n;
                }
                catch (Exception ex)
                {
                    i.OcrLanguages = 0;
                    i.OcrError = ex.Message;
                }
                cached = i;
                return i;
            }
        }

        public static string ShortName()
        {
            try { return Get().ShortName; } catch { return "Windows 10/11"; }
        }

        public static string FullName()
        {
            try { return Get().FullName; } catch { return Environment.OSVersion.VersionString; }
        }

        public static string Report()
        {
            Info i = Get();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("栖岚匣兼容信息（只读）");
            sb.AppendLine("系统: " + i.FullName);
            sb.AppendLine("版本: " + i.Major + "." + i.Minor + "." + i.Build + (i.Ubr > 0 ? "." + i.Ubr : ""));
            sb.AppendLine("架构: " + (i.X64 ? "x64" : "x86") + " / 进程 " + (Environment.Is64BitProcess ? "x64" : "x86"));
            sb.AppendLine("兼容层: " + (i.ManifestApplied ? "已启用（Win10/11 manifest）" : "未启用，读到的是兼容模式版本"));
            sb.AppendLine("支持范围: " + (i.IsSupported ? "Windows 10/11 可用" : "仅支持 Windows 10/11（当前 " + i.VersionName + "）"));
            sb.AppendLine("暗色标题: " + (i.HasDarkTitle ? "支持" : "不支持，使用浅色标题栏"));
            sb.AppendLine("OCR: " + (i.HasOcr ? "可用（" + i.OcrLanguages + " 种语言）"
                : (i.Build < 15063 ? "不可用：Windows 10 版本过低（需 1703+）" : "不可用：未安装 OCR 语言包")));
            if (i.OcrError.Length > 0) sb.AppendLine("OCR 原因: " + i.OcrError);
            return sb.ToString();
        }

        public static bool OpenOcrLanguageSettings()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
                return true;
            }
            catch (Exception dg)
            {
                Diag.Swallow("SystemCompat.cs:open-language", dg);
                try
                {
                    Process.Start(new ProcessStartInfo("ms-settings:language") { UseShellExecute = true });
                    return true;
                }
                catch (Exception dg2) { Diag.Swallow("SystemCompat.cs:open-language2", dg2); }
            }
            return false;
        }
    }
}
