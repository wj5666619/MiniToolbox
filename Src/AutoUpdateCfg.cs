using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.44.0：自动更新偏好。文件放在 exe 同目录，更新覆盖 exe 时配置保留。
    // 只记录“是否自动检查 / 频率 / 通道 / 上次检查时间”，不保存下载内容。
    static class AutoUpdateCfg
    {
        const string FILE_NAME = "更新设置.txt";
        static bool loaded;
        static bool auto = true;
        static string freq = "startup";
        static string channel = "stable";
        static DateTime last = DateTime.MinValue;

        public static bool AutoEnabled { get { Load(); return auto; } }
        public static string Frequency { get { Load(); return freq; } }
        public static string Channel { get { Load(); return channel; } }
        public static DateTime LastCheck { get { Load(); return last; } }

        static string PathFile()
        {
            return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), FILE_NAME);
        }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                string p = PathFile();
                if (!File.Exists(p)) return;
                foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                {
                    string s = (line ?? "").Trim();
                    if (s.Length == 0 || s.StartsWith("#")) continue;
                    int eq = s.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = s.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = s.Substring(eq + 1).Trim();
                    if (k == "auto") auto = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (k == "freq") freq = NormalizeFreq(v);
                    else if (k == "channel") channel = NormalizeChannel(v);
                    else if (k == "last")
                    {
                        DateTime t;
                        if (DateTime.TryParseExact(v, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                            last = t;
                    }
                }
            }
            catch (Exception ex) { Diag.Swallow("AutoUpdateCfg.Load", ex); }
        }

        static string NormalizeFreq(string v)
        {
            string s = (v ?? "").Trim().ToLowerInvariant();
            if (s == "daily" || s == "3days" || s == "weekly" || s == "startup") return s;
            return "startup";
        }

        static string NormalizeChannel(string v)
        {
            string s = (v ?? "").Trim().ToLowerInvariant();
            return s == "beta" ? "beta" : "stable";
        }

        public static void Save()
        {
            Load();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# 栖岚匣自动更新设置；删除本文件即恢复默认");
            sb.AppendLine("auto=" + (auto ? "1" : "0"));
            sb.AppendLine("freq=" + freq);
            sb.AppendLine("channel=" + channel);
            sb.AppendLine("last=" + (last == DateTime.MinValue ? "" : last.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
            try
            {
                string p = PathFile();
                string tmp = p + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(p))
                {
                    string bak = p + ".bak";
                    try
                    {
                        File.Replace(tmp, p, bak, true);
                        try { File.Delete(bak); } catch (Exception dgBak) { Diag.Swallow("AutoUpdateCfg.bak", dgBak); }
                    }
                    catch (Exception dgRep)
                    {
                        Diag.Swallow("AutoUpdateCfg.replace", dgRep);
                        File.Delete(p);
                        File.Move(tmp, p);
                    }
                }
                else File.Move(tmp, p);
            }
            catch (Exception ex) { Diag.Swallow("AutoUpdateCfg.Save", ex); }
        }

        public static void SetAuto(bool on) { Load(); auto = on; Save(); }
        public static void SetFrequency(string value) { Load(); freq = NormalizeFreq(value); Save(); }
        public static void SetChannel(string value) { Load(); channel = NormalizeChannel(value); Save(); }

        public static void MarkChecked()
        {
            Load();
            last = DateTime.Now;
            Save();
        }

        public static string LastText()
        {
            Load();
            return last == DateTime.MinValue ? "尚未检查" : last.ToString("yyyy/M/d HH:mm:ss");
        }

        public static bool ShouldCheckNow()
        {
            Load();
            if (!auto) return false;
            if (last == DateTime.MinValue) return true;
            TimeSpan span;
            if (freq == "daily") span = TimeSpan.FromDays(1);
            else if (freq == "3days") span = TimeSpan.FromDays(3);
            else if (freq == "weekly") span = TimeSpan.FromDays(7);
            else return true;
            return DateTime.Now - last >= span;
        }

        public static string FrequencyLabel(string value)
        {
            if (value == "daily") return Lang.T("每天", "Daily");
            if (value == "3days") return Lang.T("每 3 天", "Every 3 days");
            if (value == "weekly") return Lang.T("每周", "Weekly");
            return Lang.T("每次启动", "Every launch");
        }
    }
}
