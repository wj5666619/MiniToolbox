using System;
using System.IO;
using System.Text;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 1 内部自测：媒体工程保存/读取、探测、无损剪切、Whisper SRT。
    /// 用法：小工具箱.exe /mediatest
    /// </summary>
    internal static class MediaSelfTest
    {
        static string WaitJob(string id, int timeoutMs)
        {
            DateTime t0 = DateTime.Now;
            string state = "排队";
            while ((DateTime.Now - t0).TotalMilliseconds < timeoutMs)
            {
                foreach (JobEngine.Job j in JobEngine.Snapshot())
                {
                    if (j.Id == id)
                    {
                        state = j.State;
                        if (state == "完成" || state == "失败" || state == "已取消") return state;
                        break;
                    }
                }
                System.Threading.Thread.Sleep(100);
            }
            return state;
        }

        public static int Run()
        {
            string baseDir = Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath);
            string sampleRoot = Path.Combine(baseDir, "验收");
            if (!Directory.Exists(sampleRoot)) sampleRoot = baseDir;
            string sample = Path.Combine(sampleRoot, "media_sample.mp4");
            string speech = Path.Combine(sampleRoot, "media_speech.wav");
            StringBuilder log = new StringBuilder();
            bool ok = true;
            try
            {
                Diag.Init(baseDir);
                Cfg.Load(baseDir);
                Policy.Load();
                TaskHub.Init(baseDir);
                CoreBootstrap.Init(baseDir);

                if (!File.Exists(sample))
                {
                    log.AppendLine("Sample=MISSING " + sample);
                    ok = false;
                }
                else
                {
                    MediaProject p = MediaEngine.NewProject("Phase1 自测");
                    MediaSource s = MediaEngine.AddSource(p, sample);
                    log.AppendLine("Probe=" + (s.Duration > 0 ? "OK" : "FAIL") + " duration=" + s.Duration.ToString("0.000"));
                    if (s.Duration <= 0) ok = false;

                    bool saved = MediaEngine.Save(p);
                    MediaProject loaded = MediaEngine.Load(p.Id);
                    bool roundTrip = saved && loaded != null && loaded.Sources.Count == 1 && Math.Abs(loaded.Sources[0].Duration - s.Duration) < 0.01;
                    log.AppendLine("ProjectRoundTrip=" + (roundTrip ? "OK" : "FAIL"));
                    if (!roundTrip) ok = false;

                    MediaOutput cut;
                    string err;
                    bool cutOk = MediaEngine.Cut(p, s, 1.0, 2.0, out cut, out err, delegate (string line) { });
                    double cutDuration = cutOk ? VideoCutCore.Duration(cut.Path) : 0;
                    log.AppendLine("Cut=" + (cutOk ? "OK" : "FAIL") + " duration=" + cutDuration.ToString("0.000") + (err.Length > 0 ? " err=" + err : ""));
                    if (!cutOk || cut == null || cut.Size <= 0 || Math.Abs(cutDuration - 1.0) > 0.6) ok = false;

                    JobEngine.JobHandle jh = JobEngine.Start("engine.media", "cut", "自测任务剪切", "1.0-2.0", 0,
                        delegate (JobContext ctx)
                        {
                            MediaOutput jo;
                            string je;
                            bool jok = MediaEngine.Cut(p, s, 1.0, 2.0, out jo, out je,
                                delegate (string line) { ctx.Progress(-1, line); },
                                delegate () { return ctx.IsCancelled; });
                            if (!jok) return JobResult.Fail(ctx.IsCancelled ? "cancelled" : "cut_failed", je, "", false);
                            return JobResult.Success("自测任务剪切完成");
                        });
                    string jstate = WaitJob(jh.Id, 30000);
                    log.AppendLine("JobCut=" + jstate);
                    if (jstate != "完成") ok = false;

                    MediaProject bp = MediaEngine.NewProject("Phase2 批量自测");
                    MediaSource bs1 = MediaEngine.AddSource(bp, sample);
                    MediaSource bs2 = MediaEngine.AddSource(bp, sample);
                    MediaEngine.Save(bp);
                    JobEngine.JobHandle jb = JobEngine.Start("engine.media", "batch-cut", "自测批量剪切", "2 个媒体源", 0,
                        delegate (JobContext ctx)
                        {
                            MediaSource[] arr = new MediaSource[] { bs1, bs2 };
                            for (int i = 0; i < arr.Length; i++)
                            {
                                ctx.ThrowIfCancelled();
                                int pct = (int)((i * 100.0) / arr.Length);
                                ctx.Progress(pct, "批量剪切 " + (i + 1) + "/" + arr.Length);
                                MediaOutput bo;
                                string be;
                                double bst = 0.5 + i * 0.5;
                                bool bok = MediaEngine.Cut(bp, arr[i], bst, bst + 1.0, out bo, out be,
                                    delegate (string line) { ctx.Progress(pct, line); },
                                    delegate () { return ctx.IsCancelled; });
                                if (!bok) return JobResult.Fail(ctx.IsCancelled ? "cancelled" : "batch_failed", be, "", false);
                            }
                            return JobResult.Success("自测批量剪切完成");
                        });
                    string bstate = WaitJob(jb.Id, 30000);
                    log.AppendLine("JobBatch=" + bstate);
                    if (bstate != "完成") ok = false;
                }

                if (!File.Exists(speech))
                {
                    log.AppendLine("Whisper=SKIP no speech sample");
                }
                else if (!WhisperAdapter.Ready)
                {
                    log.AppendLine("Whisper=SKIP component missing");
                }
                else
                {
                    MediaProject p = MediaEngine.NewProject("Phase1 语音自测");
                    MediaSource s = MediaEngine.AddSource(p, speech);
                    string err;
                    bool sttOk = MediaEngine.Transcribe(p, s, "", delegate (string line) { }, out err);
                    string srt = "";
                    if (p.Outputs.Count > 0 && p.Outputs[p.Outputs.Count - 1].Kind == "srt") srt = p.Outputs[p.Outputs.Count - 1].Path;
                    bool srtOk = sttOk && File.Exists(srt) && new FileInfo(srt).Length > 0;
                    log.AppendLine("Whisper=" + (srtOk ? "OK" : "FAIL") + (err.Length > 0 ? " err=" + err : ""));
                    if (!srtOk) ok = false;

                    JobEngine.JobHandle jc = JobEngine.Start("engine.media", "stt", "自测任务取消", s.Path, 0,
                        delegate (JobContext ctx)
                        {
                            string ce;
                            bool cok = MediaEngine.Transcribe(p, s, "", "auto",
                                delegate (string line) { ctx.Progress(-1, line); },
                                delegate () { return ctx.IsCancelled; }, out ce);
                            if (!cok) return JobResult.Fail(ctx.IsCancelled ? "cancelled" : "stt_failed", ce, "", false);
                            return JobResult.Success("自测任务取消未生效");
                        });
                    JobEngine.Cancel(jc.Id, "自测取消");
                    string cstate = WaitJob(jc.Id, 20000);
                    log.AppendLine("JobCancel=" + cstate);
                    if (cstate != "已取消") ok = false;
                }

                log.AppendLine("Result=" + (ok ? "PASS" : "FAIL"));
            }
            catch (Exception ex)
            {
                ok = false;
                log.AppendLine("Exception=" + ex);
            }
            finally
            {
                try { CoreBootstrap.Shutdown(); } catch { }
            }

            try { File.WriteAllText(Path.Combine(baseDir, "_mediatest.txt"), log.ToString(), new UTF8Encoding(false)); } catch { }
            return ok ? 0 : 1;
        }
    }
}
