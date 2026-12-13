using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>
    /// v21 下载中心 · 视频页后端：调用外部 yt-dlp（+ ffmpeg 合流）抓取网页视频/音频。
    /// 只做进程编排与输出转发，不内嵌任何第三方源码。
    /// </summary>
    static class DlVideo
    {
        public static string LastError = "";
        static Process proc;
        static readonly object gate = new object();

        public static bool Running
        {
            get
            {
                lock (gate)
                {
                    try { return proc != null && !proc.HasExited; }
                    catch { return false; }
                }
            }
        }

        public static string Selector(string kind)
        {
            switch (kind)
            {
                case "1080": return "bv*[height<=1080]+ba/b[height<=1080]/b";
                case "720": return "bv*[height<=720]+ba/b[height<=720]/b";
                case "480": return "bv*[height<=480]+ba/b[height<=480]/b";
                case "audio": return "ba/b";
                default: return "bv*+ba/b";
            }
        }

        /// <summary>启动一次下载。log 逐行回调，done 在退出时回调（ok, 说明）。</summary>
        public static bool Start(string baseDir, string url, string saveDir, string kind, Action<string> log, Action<bool, string> done)
        {
            LastError = "";
            Stop();

            string ytdlp = DlTools.YtDlp(baseDir);
            if (ytdlp.Length == 0) { LastError = "no-ytdlp"; return false; }
            if (url == null || url.Trim().Length < 8) { LastError = "no-url"; return false; }

            if (saveDir == null || saveDir.Trim().Length == 0) saveDir = Path.Combine(baseDir, "下载");
            try { if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir); }
            catch { }

            string ff = DlTools.Ffmpeg(baseDir);

            StringBuilder a = new StringBuilder();
            a.Append("--no-playlist --no-mtime --newline --no-color ");
            a.Append("-P \"").Append(saveDir).Append("\" -o \"%(title)s.%(ext)s\" ");
            a.Append("-f \"").Append(Selector(kind)).Append("\" ");
            if (kind == "audio") a.Append("-x --audio-format mp3 --audio-quality 0 ");
            if (ff.Length > 0) a.Append("--ffmpeg-location \"").Append(ff).Append("\" ");
            a.Append("\"").Append(url.Trim()).Append("\"");

            ProcessStartInfo si = new ProcessStartInfo(ytdlp, a.ToString());
            si.UseShellExecute = false;
            si.CreateNoWindow = true;
            si.RedirectStandardOutput = true;
            si.RedirectStandardError = true;
            si.StandardOutputEncoding = Encoding.UTF8;
            si.StandardErrorEncoding = Encoding.UTF8;
            try { si.WorkingDirectory = saveDir; } catch { }

            Process p;
            try { p = Process.Start(si); }
            catch (Exception ex) { LastError = ex.Message; return false; }

            lock (gate) { proc = p; }

            Thread t1 = new Thread(delegate ()
            {
                try
                {
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null) { if (log != null) log(line); }
                }
                catch { }
            });
            t1.IsBackground = true; t1.Start();

            Thread t2 = new Thread(delegate ()
            {
                try
                {
                    string line;
                    while ((line = p.StandardError.ReadLine()) != null)
                    {
                        if (line.Trim().Length == 0) continue;
                        if (log != null) log(line);
                    }
                }
                catch { }
            });
            t2.IsBackground = true; t2.Start();

            Thread t3 = new Thread(delegate ()
            {
                bool ok = false; string why = "";
                try
                {
                    p.WaitForExit();
                    int code = p.ExitCode;
                    ok = (code == 0);
                    why = ok ? "" : ("exit " + code);
                }
                catch (Exception ex) { why = ex.Message; }
                lock (gate) { try { if (proc == p) proc = null; } catch { } }
                if (done != null) done(ok, why);
            });
            t3.IsBackground = true; t3.Start();

            return true;
        }

        public static void Stop()
        {
            lock (gate)
            {
                try
                {
                    if (proc != null && !proc.HasExited)
                    {
                        try { proc.Kill(); } catch { }
                    }
                }
                catch { }
                proc = null;
            }
        }

        /// <summary>从 yt-dlp 输出行里解析进度百分比，返回 -1 表示不是进度行。</summary>
        public static int ParsePercent(string line)
        {
            if (line == null) return -1;
            int tag = line.IndexOf("[download]", StringComparison.OrdinalIgnoreCase);
            if (tag < 0) return -1;
            int pct = line.IndexOf('%', tag);
            if (pct < 0) return -1;
            int s = pct - 1;
            while (s > tag && (char.IsDigit(line[s]) || line[s] == '.')) s--;
            string num = line.Substring(s + 1, pct - s - 1);
            double d;
            if (double.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d))
                return (int)Math.Round(d);
            return -1;
        }
    }
}
