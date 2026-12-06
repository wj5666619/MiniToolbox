using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>无损剪切 / 拼接：默认 -c copy，不重编码；剪切点会贴到最近关键帧。</summary>
    static class VideoCutCore
    {
        public static string Ffmpeg()
        {
            string p = EnhanceRuntime.Ffmpeg();
            if (p.Length > 0) return p;
            return VideoProCore.Ffmpeg(Cfg.Dir);
        }

        public static bool Ready { get { return Ffmpeg().Length > 0; } }

        public static double Duration(string file)
        {
            string ff = Ffmpeg();
            if (ff.Length == 0 || !File.Exists(file)) return 0;
            string log = VideoProCore.Run(ff, "-hide_banner -i \"" + file + "\"", 12000, null);
            return VideoProCore.ParseDuration(log);
        }

        static string Fmt(double sec)
        {
            if (sec < 0) sec = 0;
            return sec.ToString("0.000", CultureInfo.InvariantCulture);
        }

        public static double ParseTime(string text, double total)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            text = text.Trim();
            if (text.Length == 0) return -1;
            // 支持 12、12.5、00:12、00:00:12.5
            string[] parts = text.Split(':');
            double v = 0;
            try
            {
                if (parts.Length == 1) v = double.Parse(parts[0], CultureInfo.InvariantCulture);
                else if (parts.Length == 2) v = double.Parse(parts[0], CultureInfo.InvariantCulture) * 60 + double.Parse(parts[1], CultureInfo.InvariantCulture);
                else if (parts.Length == 3) v = double.Parse(parts[0], CultureInfo.InvariantCulture) * 3600 + double.Parse(parts[1], CultureInfo.InvariantCulture) * 60 + double.Parse(parts[2], CultureInfo.InvariantCulture);
                else return -1;
            }
            catch { return -1; }
            if (v < 0) return -1;
            if (total > 0 && v > total + 0.5) return -1;
            return v;
        }

        public static bool Cut(string src, string dst, double start, double end, out string err, Action<string> log)
        {
            return Cut(src, dst, start, end, out err, log, null);
        }

        public static bool Cut(string src, string dst, double start, double end, out string err, Action<string> log, Func<bool> cancelled)
        {
            err = "";
            try
            {
                if (!File.Exists(src)) { err = "找不到源文件"; return false; }
                if (cancelled != null && cancelled()) { err = "已取消"; return false; }
                double total = Duration(src);
                if (total <= 0) { err = "读不出视频时长"; return false; }
                if (start < 0) start = 0;
                if (end <= start) { err = "出点必须大于入点"; return false; }
                if (end > total) end = total;
                if (start > total - 0.05) { err = "入点超过视频时长"; return false; }
                string dir = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(dst)) File.Delete(dst);

                string args = "-hide_banner -y -i \"" + src + "\" -ss " + Fmt(start) + " -t " + Fmt(end - start)
                    + " -map 0 -c copy -avoid_negative_ts make_zero \"" + dst + "\"";
                string o = VideoProCore.Run(Ffmpeg(), args, 0, log, cancelled);
                if (cancelled != null && cancelled())
                {
                    err = "已取消";
                    try { if (File.Exists(dst)) File.Delete(dst); } catch { }
                    return false;
                }
                if (!File.Exists(dst) || new FileInfo(dst).Length <= 0)
                {
                    err = "无损剪切失败：" + Tail(o);
                    try { if (File.Exists(dst)) File.Delete(dst); } catch { }
                    return false;
                }
                double got = Duration(dst);
                if (log != null)
                {
                    if (got > 0 && Math.Abs(got - (end - start)) > 0.45)
                        log("提示：剪切点贴到最近关键帧，实际片段 " + got.ToString("0.00") + " 秒（目标 " + (end - start).ToString("0.00") + " 秒）。");
                    else log("已输出 " + Path.GetFileName(dst) + " · " + got.ToString("0.00") + " 秒");
                }
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public static bool Concat(List<string> parts, string dst, bool allowReencode, out string err, Action<string> log)
        {
            err = "";
            string list = Path.Combine(Path.GetTempPath(), "mtb_cutcat_" + DateTime.Now.Ticks + ".txt");
            try
            {
                if (parts == null || parts.Count == 0) { err = "没有可拼接的片段"; return false; }
                StringBuilder sb = new StringBuilder();
                foreach (string p in parts)
                {
                    if (!File.Exists(p)) { err = "片段不存在：" + p; return false; }
                    sb.AppendLine("file '" + p.Replace("'", "'\\''").Replace("\\", "/") + "'");
                }
                File.WriteAllText(list, sb.ToString(), Encoding.UTF8);
                if (File.Exists(dst)) File.Delete(dst);
                string args = "-hide_banner -y -f concat -safe 0 -i \"" + list + "\" -c copy \"" + dst + "\"";
                string o = VideoProCore.Run(Ffmpeg(), args, 0, log);
                if (!File.Exists(dst) || new FileInfo(dst).Length <= 0)
                {
                    if (!allowReencode)
                    {
                        err = "无损拼接失败（片段编码参数可能不一致，勾选“失败时重编码”再试）：" + Tail(o);
                        return false;
                    }
                    if (log != null) log("无损拼接失败，按勾选改用重编码…");
                    args = "-hide_banner -y -f concat -safe 0 -i \"" + list + "\" -c:v libx264 -preset veryfast -crf 20 -c:a aac -b:a 128k \"" + dst + "\"";
                    o = VideoProCore.Run(Ffmpeg(), args, 0, log);
                }
                if (!File.Exists(dst) || new FileInfo(dst).Length <= 0) { err = "拼接失败：" + Tail(o); return false; }
                if (log != null) log("已拼接 " + parts.Count + " 段 → " + Path.GetFileName(dst) + " · " + Duration(dst).ToString("0.00") + " 秒");
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
            finally { try { if (File.Exists(list)) File.Delete(list); } catch { } }
        }

        public static bool CutKeep(string src, string dst, double start, double end, out string err, Action<string> log)
        {
            return Cut(src, dst, start, end, out err, log);
        }

        public static bool CutRemoveMiddle(string src, string dst, double cutStart, double cutEnd, bool allowReencode, out string err, Action<string> log)
        {
            err = "";
            double total = Duration(src);
            if (total <= 0) { err = "读不出视频时长"; return false; }
            if (cutStart <= 0.05 && cutEnd >= total - 0.05) { err = "删除区间覆盖了整个视频，没有可保留的内容"; return false; }
            List<string> parts = new List<string>();
            string ext = Path.GetExtension(src);
            string tmp = Path.Combine(Path.GetTempPath(), "mtb_cutpart_" + DateTime.Now.Ticks);
            try
            {
                if (cutStart > 0.05)
                {
                    string a = tmp + "_a" + ext;
                    if (!Cut(src, a, 0, cutStart, out err, log)) return false;
                    parts.Add(a);
                }
                if (cutEnd < total - 0.05)
                {
                    string b = tmp + "_b" + ext;
                    if (!Cut(src, b, cutEnd, total, out err, log)) return false;
                    parts.Add(b);
                }
                if (parts.Count == 0) { err = "没有可保留的片段"; return false; }
                if (parts.Count == 1)
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Copy(parts[0], dst, true);
                    return true;
                }
                return Concat(parts, dst, allowReencode, out err, log);
            }
            finally
            {
                foreach (string p in parts) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
            }
        }

        static string Tail(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            return s.Length > 500 ? s.Substring(s.Length - 500) : s;
        }
    }
}
