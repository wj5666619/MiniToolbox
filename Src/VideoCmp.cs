using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// v19.38 HandBrake 式本地压缩：H.264 / H.265、CRF 质量、目标体积两遍编码、
    /// 只降不升的分辨率限制、AAC 音频、MP4 faststart。全部走本地 ffmpeg。
    /// </summary>
    static class VideoCmp
    {
        public class Options
        {
            public int TargetMB;          // >0 目标体积；<=0 质量优先
            public int MaxHeight;         // 0 原始；只降不升
            public string Codec = "h264"; // h264 / h265
            public int Crf = 22;          // 质量优先时使用，HandBrake 常用 20–24
            public string Preset = "medium"; // ultrafast / fast / medium / slow / veryslow
            public int AudioKbps = 128;
        }

        public static string Ffmpeg(string baseDir)
        {
            string p = Path.Combine(baseDir, "video_tool", "ffmpeg.exe");
            if (File.Exists(p)) return p;
            try { p = EnhanceRuntime.Ffmpeg(); if (p.Length > 0 && File.Exists(p)) return p; } catch (Exception dg) { Diag.Swallow("VideoCmp.cs:ff", dg); }
            return "";
        }

        public static string OutDir(string src)
        {
            string d = Path.GetDirectoryName(src);
            if (d == null || d.Length == 0) d = ".";
            string sub = Path.Combine(d, "_压缩");
            try
            {
                if (!Directory.Exists(sub)) Directory.CreateDirectory(sub);
                return sub;
            }
            catch (Exception) { return d; }
        }

        public static bool Compress(string baseDir, string src, int targetMB, int maxHeight,
            out string outFile, out string err, Action<int, string> prog)
        {
            Options o = new Options();
            o.TargetMB = targetMB;
            o.MaxHeight = maxHeight;
            o.Crf = 22;
            return Compress(baseDir, src, o, out outFile, out err, prog);
        }

        public static bool Compress(string baseDir, string src, Options opt,
            out string outFile, out string err, Action<int, string> prog)
        {
            outFile = "";
            err = "";
            string ff = Ffmpeg(baseDir);
            if (ff.Length == 0)
            {
                err = "缺少 ffmpeg：先在「视频下载」页用带 FFmpeg 的高清格式下一次，程序会自动部署。";
                return false;
            }
            if (!File.Exists(src)) { err = "文件不存在：" + src; return false; }
            if (opt == null) opt = new Options();
            long srcBytes = new FileInfo(src).Length;
            if (opt.TargetMB > 0 && srcBytes > 0 && (long)opt.TargetMB * 1024L * 1024L >= srcBytes)
            {
                err = "目标 " + opt.TargetMB + " MB 不小于原文件（" + (srcBytes / 1024.0 / 1024.0).ToString("0.0") + " MB），压缩不会变小；请把目标调小，或改用质量优先。";
                return false;
            }
            double dur = VideoProCore.Duration(baseDir, src);
            if (dur <= 0) { err = "读不出视频时长（文件可能损坏或不是视频）"; return false; }

            string codec = (opt.Codec != null && opt.Codec.ToLowerInvariant() == "h265") ? "libx265" : "libx264";
            string preset = SafePreset(opt.Preset);
            int crf = opt.Crf; if (crf < 0) crf = 0; if (crf > 51) crf = 51;
            int audio = opt.AudioKbps; if (audio < 64) audio = 64; if (audio > 320) audio = 320;

            string dir = OutDir(src);
            string name = Path.GetFileNameWithoutExtension(src);
            string tag = opt.TargetMB > 0 ? "_压缩" + opt.TargetMB + "M" : "_压缩";
            string dst = Path.Combine(dir, name + tag + ".mp4");
            if (File.Exists(dst))
                dst = Path.Combine(dir, name + tag + "_" + DateTime.Now.ToString("HHmmss") + ".mp4");

            string scale = "";
            if (opt.MaxHeight > 0)
                scale = "-vf \"scale=-2:min(" + opt.MaxHeight + "\\,ih)\" ";
            string map = "-map 0:v:0 -map 0:a? -sn -dn ";
            string head = "-hide_banner -nostdin -nostats -progress pipe:1 -y -i \"" + src + "\" " + scale + map;
            string passLog = Path.Combine(Path.GetTempPath(), "mtb_cmp_" + DateTime.Now.Ticks);
            int exit = -1;

            try
            {
                if (opt.TargetMB > 0)
                {
                    // 97% 留给容器与音频，避免目标 MB 被音频 / 封装顶破
                    double totalKbps = (double)opt.TargetMB * 8192.0 / dur * 0.97;
                    int vk = (int)(totalKbps - audio);
                    if (vk < 240) vk = 240;
                    if (prog != null) prog(-2, "第一遍分析（" + (opt.Codec == "h265" ? "H.265" : "H.264") + " · 目标 " + vk + "k）");
                    string pass1 = head + "-an -c:v " + codec + " -preset " + preset + " -b:v " + vk + "k -pass 1 -passlogfile \"" + passLog + "\" -f null NUL";
                    exit = RunProg(ff, pass1, dur, prog, true);
                    if (exit != 0) { err = "第一遍分析失败（ffmpeg 退出码 " + exit + "）"; return false; }

                    if (prog != null) prog(0, "第二遍编码（目标 " + vk + "k）");
                    string vcodec = "-c:v " + codec + " -preset " + preset + " -b:v " + vk + "k -pass 2 -passlogfile \"" + passLog + "\"";
                    if (codec == "libx265") vcodec += " -tag:v hvc1 -x265-params log-level=error";
                    string pass2 = head + vcodec + " -c:a aac -b:a " + audio + "k -pix_fmt yuv420p -movflags +faststart \"" + dst + "\"";
                    exit = RunProg(ff, pass2, dur, prog, false);
                }
                else
                {
                    if (prog != null) prog(0, "质量优先（CRF " + crf + " · " + (opt.Codec == "h265" ? "H.265" : "H.264") + "）");
                    string vcodec = "-c:v " + codec + " -preset " + preset + " -crf " + crf;
                    if (codec == "libx264") vcodec += " -profile:v high";
                    if (codec == "libx265") vcodec += " -tag:v hvc1 -x265-params log-level=error";
                    string one = head + vcodec + " -c:a aac -b:a " + audio + "k -pix_fmt yuv420p -movflags +faststart \"" + dst + "\"";
                    exit = RunProg(ff, one, dur, prog, false);
                }
            }
            finally
            {
                try
                {
                    foreach (string f in Directory.GetFiles(Path.GetDirectoryName(passLog), Path.GetFileName(passLog) + "*"))
                        File.Delete(f);
                }
                catch (Exception dg94_1) { Diag.Swallow("VideoCmp.cs:94", dg94_1); }
            }

            if (exit != 0 || !File.Exists(dst) || new FileInfo(dst).Length < 1024)
            {
                err = exit == 0 ? "编码失败（没有生成有效文件）" : "编码失败（ffmpeg 退出码 " + exit + "）";
                try { if (File.Exists(dst) && new FileInfo(dst).Length < 1024) File.Delete(dst); } catch (Exception dg) { Diag.Swallow("VideoCmp.cs:rollback", dg); }
                return false;
            }
            outFile = dst;
            return true;
        }

        static string SafePreset(string p)
        {
            string[] ok = new string[] { "ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow" };
            for (int i = 0; i < ok.Length; i++) if (ok[i] == p) return p;
            return "medium";
        }

        // pct >= 0：更新百分比；pct < 0：只更新文字；quiet：第一遍分析不推进度
        static int RunProg(string exe, string args, double dur, Action<int, string> prog, bool quiet)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            Process proc = Process.Start(psi);
            StringBuilder er = new StringBuilder();
            proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (er) { er.AppendLine(e.Data); if (er.Length > 3000) er.Remove(0, 1500); }
            };
            try { proc.BeginErrorReadLine(); } catch (Exception dg122_1) { Diag.Swallow("VideoCmp.cs:122", dg122_1); }
            string line;
            while ((line = proc.StandardOutput.ReadLine()) != null)
            {
                if (prog == null) continue;
                if (line.StartsWith("out_time_us=") || line.StartsWith("out_time_ms="))
                {
                    int ix = line.IndexOf('=');
                    long us = 0;
                    long.TryParse(line.Substring(ix + 1).Trim(), out us);
                    if (quiet || us <= 0 || dur <= 0) continue;
                    int pct = (int)(us / 1000000.0 / dur * 100.0);
                    if (pct > 99) pct = 99;
                    if (pct < 0) pct = 0;
                    prog(pct, "");
                }
                else if (line.StartsWith("speed="))
                {
                    string sp = line.Substring(6).Trim();
                    if (sp.Length > 0 && !sp.StartsWith("N/A")) prog(-1, "速度 " + sp);
                }
            }
            try { proc.WaitForExit(60000); } catch (Exception dg144_1) { Diag.Swallow("VideoCmp.cs:144", dg144_1); }
            return proc.HasExited ? proc.ExitCode : -1;
        }
    }
}
