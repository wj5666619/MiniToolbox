using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 1：D3 媒体引擎 facade。先提供工程、探测、无损剪切、字幕转写，
    /// 不接 UI；后续页面只通过这里调用，不直接碰 ffmpeg / whisper。
    /// </summary>
    internal static class MediaEngine
    {
        public static bool Ready { get { return Ffmpeg().Length > 0; } }

        public static string Ffmpeg()
        {
            try { return EnhanceRuntime.Ffmpeg(); }
            catch { return ""; }
        }

        public static MediaProject NewProject(string name)
        {
            MediaProject p = new MediaProject();
            p.Id = "m" + DateTime.Now.ToString("yyyyMMddHHmmssfff");
            p.Name = string.IsNullOrEmpty(name) ? "未命名媒体工程" : name;
            p.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            p.UpdatedAt = p.CreatedAt;
            p.Settings.Model = EnhanceRuntime.WhisperModel();
            return p;
        }

        public static string ProjectRelativePath(MediaProject p)
        {
            if (p == null || p.Id == null || p.Id.Length == 0) return "";
            return "media/" + p.Id + ".pmproj";
        }

        public static bool Save(MediaProject p)
        {
            if (p == null || p.Id == null || p.Id.Length == 0) return false;
            p.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return ProjectStore.SaveObject(ProjectRelativePath(p), p);
        }

        public static MediaProject Load(string projectId)
        {
            if (projectId == null || projectId.Length == 0) return null;
            return ProjectStore.LoadObject<MediaProject>("media/" + projectId + ".pmproj", null);
        }

        /// <summary>列出本地媒体工程，按更新时间倒序；坏文件跳过，不阻断页面。</summary>
        public static List<MediaProject> ListProjects()
        {
            List<MediaProject> list = new List<MediaProject>();
            try
            {
                string dir = Path.Combine(ProjectStore.Root, "media");
                if (!Directory.Exists(dir)) return list;
                foreach (string file in Directory.GetFiles(dir, "*.pmproj"))
                {
                    try
                    {
                        MediaProject p = ProjectStore.LoadObject<MediaProject>("media/" + Path.GetFileName(file), null);
                        if (p != null && p.Id != null && p.Id.Length > 0) list.Add(p);
                    }
                    catch { }
                }
            }
            catch { }
            list.Sort(delegate (MediaProject a, MediaProject b)
            {
                return string.Compare(b.UpdatedAt, a.UpdatedAt, StringComparison.Ordinal);
            });
            return list;
        }

        public static MediaSource AddSource(MediaProject p, string path)
        {
            if (p == null || path == null || !File.Exists(path))
                throw new FileNotFoundException("媒体源不存在", path);

            MediaSource s = new MediaSource();
            s.Id = "s" + (p.Sources.Count + 1).ToString("00") + "-" + DateTime.Now.ToString("HHmmss");
            s.Path = Path.GetFullPath(path);
            s.Kind = KindOf(path);
            s.Size = new FileInfo(path).Length;
            s.Duration = VideoCutCore.Duration(path);
            s.ProbedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            p.Sources.Add(s);
            return s;
        }

        public static bool Probe(MediaSource s, out string err)
        {
            err = "";
            if (s == null || s.Path == null || !File.Exists(s.Path)) { err = "媒体源不存在"; return false; }
            s.Size = new FileInfo(s.Path).Length;
            s.Duration = VideoCutCore.Duration(s.Path);
            s.ProbedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            if (s.Duration <= 0) { err = "读不出媒体时长"; return false; }
            return true;
        }

        public static bool Cut(MediaProject p, MediaSource s, double start, double end,
            out MediaOutput output, out string err, Action<string> log)
        {
            return Cut(p, s, start, end, out output, out err, log, null);
        }

        public static bool Cut(MediaProject p, MediaSource s, double start, double end,
            out MediaOutput output, out string err, Action<string> log, Func<bool> cancelled)
        {
            output = null;
            err = "";
            if (p == null || s == null) { err = "工程或媒体源为空"; return false; }
            if (cancelled != null && cancelled()) { err = "已取消"; return false; }
            if (Ffmpeg().Length == 0) { err = "缺少 FFmpeg 组件"; return false; }
            if (start < 0) start = 0;
            if (end <= start) { err = "出点必须大于入点"; return false; }
            if (s.Duration > 0 && end > s.Duration) end = s.Duration;

            string outDir = OutputDir(p);
            try { if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir); }
            catch (Exception ex) { err = "创建输出目录失败：" + ex.Message; return false; }

            string ext = Path.GetExtension(s.Path);
            if (string.IsNullOrEmpty(ext)) ext = ".mp4";
            string baseName = SafeName(Path.GetFileNameWithoutExtension(s.Path))
                + "_" + start.ToString("0.000") + "-" + end.ToString("0.000");
            string dst = Path.Combine(outDir, baseName + ext);

            bool ok = VideoCutCore.Cut(s.Path, dst, start, end, out err, log, cancelled);
            if (!ok) return false;
            if (cancelled != null && cancelled()) { err = "已取消"; return false; }

            MediaOutput o = new MediaOutput();
            o.Id = "o" + (p.Outputs.Count + 1).ToString("00") + "-" + DateTime.Now.ToString("HHmmss");
            o.Path = dst;
            o.Kind = "cut";
            o.Size = new FileInfo(dst).Length;
            o.Sha256 = Sha256(dst);
            o.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            p.Outputs.Add(o);

            MediaSegment seg = new MediaSegment();
            seg.Id = "g" + (p.Segments.Count + 1).ToString("00");
            seg.SourceId = s.Id;
            seg.Mode = "copy";
            seg.Start = start;
            seg.End = end;
            seg.OutputId = o.Id;
            seg.Status = "done";
            p.Segments.Add(seg);

            Save(p);
            output = o;
            return true;
        }

        public static bool Transcribe(MediaProject p, MediaSource s, string outSrt,
            Action<string> progress, out string err)
        {
            return Transcribe(p, s, outSrt, "auto", progress, out err);
        }

        public static bool Transcribe(MediaProject p, MediaSource s, string outSrt, string language,
            Action<string> progress, out string err)
        {
            return Transcribe(p, s, outSrt, language, progress, null, out err);
        }

        public static bool Transcribe(MediaProject p, MediaSource s, string outSrt, string language,
            Action<string> progress, Func<bool> cancelled, out string err)
        {
            err = "";
            if (p == null || s == null) { err = "工程或媒体源为空"; return false; }
            if (cancelled != null && cancelled()) { err = "已取消"; return false; }
            if (!WhisperAdapter.Ready) { err = "Whisper 组件或模型未安装"; return false; }
            if (outSrt == null || outSrt.Length == 0)
            {
                string dir = Path.Combine(ProjectStore.Root, "media", p.Id, "subtitles");
                outSrt = Path.Combine(dir, s.Id + ".srt");
            }
            try
            {
                string dir = Path.GetDirectoryName(outSrt);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception ex) { err = "创建字幕目录失败：" + ex.Message; return false; }

            bool ok = WhisperAdapter.TranscribeToSrt(s.Path, outSrt, language, progress, cancelled, out err);
            if (!ok) return false;
            if (cancelled != null && cancelled()) { err = "已取消"; return false; }

            MediaOutput o = new MediaOutput();
            o.Id = "o" + (p.Outputs.Count + 1).ToString("00") + "-" + DateTime.Now.ToString("HHmmss");
            o.Path = outSrt;
            o.Kind = "srt";
            o.Size = new FileInfo(outSrt).Length;
            o.Sha256 = Sha256(outSrt);
            o.CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            p.Outputs.Add(o);
            Save(p);
            return true;
        }

        public static string OutputDir(MediaProject p)
        {
            if (p != null && p.Settings != null && p.Settings.OutputDir != null && p.Settings.OutputDir.Length > 0)
            {
                try
                {
                    return Path.IsPathRooted(p.Settings.OutputDir)
                        ? p.Settings.OutputDir
                        : ProjectStore.Resolve(p.Settings.OutputDir);
                }
                catch { }
            }
            return Path.Combine(ProjectStore.Root, "media", p == null ? "default" : p.Id, "outputs");
        }

        public static string Sha256(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (SHA256Managed sha = new SHA256Managed())
                {
                    byte[] hash = sha.ComputeHash(fs);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
            catch { return ""; }
        }

        static string KindOf(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".mp4" || ext == ".mkv" || ext == ".mov" || ext == ".avi" || ext == ".webm" || ext == ".flv")
                return "video";
            if (ext == ".mp3" || ext == ".m4a" || ext == ".wav" || ext == ".flac" || ext == ".aac" || ext == ".ogg")
                return "audio";
            if (ext == ".srt" || ext == ".ass" || ext == ".vtt") return "subtitle";
            return "file";
        }

        static string SafeName(string s)
        {
            if (s == null) return "output";
            char[] bad = Path.GetInvalidFileNameChars();
            for (int i = 0; i < bad.Length; i++) s = s.Replace(bad[i], '_');
            return s.Length == 0 ? "output" : s;
        }
    }

    /// <summary>
    /// v20 Phase 1：Whisper 适配器。只调用组件目录里的 whisper-cli.exe，
    /// 输出 SRT；不引入 Python，不加载 DLL。
    /// </summary>
    internal static class WhisperAdapter
    {
        public static bool Ready
        {
            get
            {
                try { return EnhanceRuntime.WhisperCli().Length > 0 && EnhanceRuntime.WhisperModel().Length > 0; }
                catch { return false; }
            }
        }

        public static bool TranscribeToSrt(string src, string outSrt, string language,
            Action<string> progress, out string err)
        {
            return TranscribeToSrt(src, outSrt, language, progress, null, out err);
        }

        public static bool TranscribeToSrt(string src, string outSrt, string language,
            Action<string> progress, Func<bool> cancelled, out string err)
        {
            err = "";
            string wav = "";
            string outBase = "";
            try
            {
                if (cancelled != null && cancelled()) { err = "已取消"; return false; }
                string cli = EnhanceRuntime.WhisperCli();
                string model = EnhanceRuntime.WhisperModel();
                if (cli.Length == 0 || model.Length == 0) { err = "Whisper 组件或模型未安装"; return false; }

                language = NormalizeLanguage(language);
                wav = SpeechCore.ToWav(src, out err);
                if (wav.Length == 0) return false;
                if (cancelled != null && cancelled()) { err = "已取消"; return false; }

                outBase = Path.Combine(Path.GetTempPath(), "pm_whisper_" + DateTime.Now.Ticks);
                string args = "-m \"" + model + "\" -f \"" + wav + "\" -l " + language + " -osrt -of \"" + outBase + "\"";
                if (progress != null) progress("Whisper 正在转写并生成 SRT…");
                int code = -1;
                string log = EnhanceRuntime.Run(cli, args, 0, out code, cancelled);
                if (cancelled != null && cancelled()) { err = "已取消"; return false; }
                string tempSrt = outBase + ".srt";
                if (!File.Exists(tempSrt) || new FileInfo(tempSrt).Length == 0)
                {
                    err = "Whisper 没有输出 SRT（退出码 " + code + "）：" + EnhanceRuntime.Tail(log, 700);
                    return false;
                }
                File.Copy(tempSrt, outSrt, true);
                if (progress != null) progress("SRT 已生成：" + Path.GetFileName(outSrt));
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
            finally
            {
                try { if (wav.Length > 0 && File.Exists(wav)) File.Delete(wav); } catch { }
                try { if (outBase.Length > 0 && File.Exists(outBase + ".srt")) File.Delete(outBase + ".srt"); } catch { }
            }
        }

        static string NormalizeLanguage(string language)
        {
            if (string.IsNullOrEmpty(language)) return "auto";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < language.Length; i++)
            {
                char c = language[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '-') sb.Append(c);
            }
            string s = sb.ToString().ToLowerInvariant();
            return s.Length == 0 ? "auto" : s;
        }
    }
}
