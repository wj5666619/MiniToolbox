using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 1 第一版媒体工作台：工程、导入、探测、无损剪切、Whisper 字幕。
    /// 所有重活走 MediaEngine，页面不直接调 ffmpeg / whisper。
    /// </summary>
    class MediaStudioForm : Form
    {
        MediaProject project;
        ListView projects;
        ListView sources;
        ListView outputs;
        TextBox start;
        TextBox end;
        TextBox log;
        ComboBox language;
        Label status;
        Label projectInfo;

        Button btnNew;
        Button btnImport;
        Button btnProbe;
        Button btnRemove;
        Button btnCut;
        Button btnTranscribe;
        Button btnCancel;

        volatile bool busy;
        bool loadingProjects;
        string jobId = "";
        System.Windows.Forms.Timer jobTimer;

        public MediaStudioForm(string initial)
        {
            Text = "媒体工作台 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1180, 760);
            MinimumSize = new Size(1180, 760);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate
            {
                try { UiKit.DarkCaption(this); } catch { }
                ReloadProjects();
            };
            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (busy)
                {
                    e.Cancel = true;
                    status.Text = "当前任务还在跑，完成、取消或失败后再关闭。";
                    status.ForeColor = EnhanceUi.WARN;
                }
            };

            jobTimer = new System.Windows.Forms.Timer();
            jobTimer.Interval = 600;
            jobTimer.Tick += delegate { PollJob(); };

            EnhanceUi.Head(this, "媒体工作台", "媒体工程 · 无损剪切 · Whisper 字幕；产物落在本地 projects\\media，不覆盖原文件");

            // 左：工程与媒体源
            Label lp = EnhanceUi.Note("媒体工程", 24, 92, 120, 20);
            Controls.Add(lp);
            projects = EnhanceUi.List(new string[] { "工程", "更新" }, new int[] { 180, 98 }, 24, 114, 280, 148);
            projects.SelectedIndexChanged += delegate
            {
                if (loadingProjects || busy) return;
                string id = SelectedTag(projects);
                if (id.Length > 0) LoadProject(id);
            };
            Controls.Add(projects);

            btnNew = EnhanceUi.Btn("新建", EnhanceUi.CYAN, 24, 270, 82, 30);
            btnNew.Click += delegate { CreateProject(); };
            Controls.Add(btnNew);

            Button refresh = EnhanceUi.Btn("刷新", UiKit.A(148, 163, 184), 114, 270, 82, 30);
            refresh.Click += delegate { ReloadProjects(); };
            Controls.Add(refresh);

            Button folder = EnhanceUi.Btn("工程目录", UiKit.A(71, 85, 105), 204, 270, 100, 30);
            folder.Click += delegate { OpenProjectFolder(); };
            Controls.Add(folder);

            Label ls = EnhanceUi.Note("媒体源", 24, 316, 120, 20);
            Controls.Add(ls);
            sources = EnhanceUi.List(new string[] { "文件", "时长", "大小" }, new int[] { 150, 58, 72 }, 24, 338, 280, 228);
            sources.MultiSelect = true;
            sources.DoubleClick += delegate { OpenSelectedSource(); };
            Controls.Add(sources);

            btnImport = EnhanceUi.Btn("导入", EnhanceUi.BLUE, 24, 574, 76, 32);
            btnImport.Click += delegate { ImportFiles(); };
            Controls.Add(btnImport);

            btnProbe = EnhanceUi.Btn("探测", UiKit.A(56, 189, 248), 108, 574, 76, 32);
            btnProbe.Click += delegate { ProbeSelected(); };
            Controls.Add(btnProbe);

            btnRemove = EnhanceUi.Btn("移除", UiKit.A(71, 85, 105), 192, 574, 76, 32);
            btnRemove.Click += delegate { RemoveSelectedSource(); };
            Controls.Add(btnRemove);

            Label lh = EnhanceUi.Note("双击媒体源可定位；可多选批量剪切/转写。移除只从工程移除，不删原文件。", 24, 612, 280, 42);
            Controls.Add(lh);

            // 右：工程信息与操作
            projectInfo = EnhanceUi.Note("", 330, 92, 826, 38);
            projectInfo.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(projectInfo);

            Label lc = EnhanceUi.Note("无损剪切", 330, 140, 160, 22);
            lc.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            Controls.Add(lc);

            Label l1 = EnhanceUi.Note("入点", 330, 172, 40, 20);
            Controls.Add(l1);
            start = EnhanceUi.Box(372, 168, 120, 28);
            start.Text = "00:00:00.000";
            Controls.Add(start);

            Label l2 = EnhanceUi.Note("出点", 510, 172, 40, 20);
            Controls.Add(l2);
            end = EnhanceUi.Box(552, 168, 120, 28);
            end.Text = "";
            end.ForeColor = EnhanceUi.SUB;
            Controls.Add(end);

            btnCut = EnhanceUi.Btn("开始无损剪切", EnhanceUi.GREEN, 330, 206, 158, 36);
            btnCut.Click += delegate { RunCut(); };
            Controls.Add(btnCut);

            Label lcut = EnhanceUi.Note("留空出点 = 到结尾；默认 stream copy，不重编码。", 500, 212, 540, 22);
            Controls.Add(lcut);

            Label lt = EnhanceUi.Note("字幕转写", 330, 256, 160, 22);
            lt.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            Controls.Add(lt);

            Label ll = EnhanceUi.Note("语言", 330, 288, 40, 20);
            Controls.Add(ll);
            language = V71Ui.Combo(new string[] { "auto", "zh", "en", "ja", "ko" }, 372, 284, 92);
            language.SelectedIndex = 0;
            Controls.Add(language);

            btnTranscribe = EnhanceUi.Btn("生成 SRT 字幕", EnhanceUi.BLUE, 480, 280, 150, 34);
            btnTranscribe.Click += delegate { RunTranscribe(); };
            Controls.Add(btnTranscribe);

            Label lstt = EnhanceUi.Note("Whisper 本地离线转写；首次可能较慢，结果写入工程字幕目录。", 642, 288, 510, 22);
            Controls.Add(lstt);

            Label lo = EnhanceUi.Note("产物", 330, 330, 120, 22);
            lo.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            Controls.Add(lo);
            outputs = EnhanceUi.List(new string[] { "文件", "类型", "大小" }, new int[] { 560, 80, 100 }, 330, 354, 826, 166);
            outputs.DoubleClick += delegate { OpenSelectedOutput(); };
            Controls.Add(outputs);

            Button outDir = EnhanceUi.Btn("打开产物目录", UiKit.A(56, 189, 248), 330, 530, 132, 32);
            outDir.Click += delegate { OpenOutputFolder(); };
            Controls.Add(outDir);

            Button outOpen = EnhanceUi.Btn("打开选中产物", UiKit.A(148, 163, 184), 470, 530, 132, 32);
            outOpen.Click += delegate { OpenSelectedOutput(); };
            Controls.Add(outOpen);

            Button outCopy = EnhanceUi.Btn("复制路径", UiKit.A(71, 85, 105), 610, 530, 104, 32);
            outCopy.Click += delegate { CopySelectedOutputPath(); };
            Controls.Add(outCopy);

            Label lg = EnhanceUi.Note("运行日志", 330, 574, 120, 20);
            Controls.Add(lg);
            log = EnhanceUi.Multi(330, 596, 826, 118);
            log.ReadOnly = true;
            log.Font = new Font("Consolas", 8.5F);
            Controls.Add(log);

            status = EnhanceUi.Status(this);
            status.Text = "就绪：导入媒体源后开始。";

            btnCancel = EnhanceUi.Btn("取消任务", UiKit.A(248, 113, 113), 946, 720, 100, 32);
            btnCancel.Enabled = false;
            btnCancel.Click += delegate { CancelJob(); };
            btnCancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(btnCancel);
            btnCancel.BringToFront();

            Button close = EnhanceUi.Btn("关闭", UiKit.A(71, 85, 105), 1060, 720, 96, 32);
            close.Click += delegate { Close(); };
            close.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(close);
            close.BringToFront();

            if (initial != null && initial.Length > 0) log.AppendText("初始文件：" + initial + "\r\n");
        }

        // ================= 工程 =================

        void ReloadProjects()
        {
            if (busy) return;
            string keep = project == null ? "" : project.Id;
            List<MediaProject> list = MediaEngine.ListProjects();
            int idx = -1;
            loadingProjects = true;
            try
            {
                projects.BeginUpdate();
                projects.Items.Clear();
                foreach (MediaProject p in list)
                {
                    ListViewItem it = new ListViewItem(p.Name);
                    it.SubItems.Add(ShortTime(p.UpdatedAt));
                    it.Tag = p.Id;
                    projects.Items.Add(it);
                }
                projects.EndUpdate();

                if (keep.Length > 0)
                {
                    for (int i = 0; i < projects.Items.Count; i++)
                        if (string.Equals(projects.Items[i].Tag as string, keep, StringComparison.Ordinal)) { idx = i; break; }
                }
                if (idx < 0 && projects.Items.Count > 0) idx = 0;
                if (idx >= 0) projects.Items[idx].Selected = true;
            }
            finally { loadingProjects = false; }

            if (idx >= 0) LoadProject(projects.Items[idx].Tag as string);
            else CreateProject();
        }

        void CreateProject()
        {
            if (busy) return;
            project = MediaEngine.NewProject("媒体工程 " + DateTime.Now.ToString("MM-dd HH:mm"));
            if (!MediaEngine.Save(project))
            {
                status.Text = "新建工程失败：projects 目录不可写。";
                status.ForeColor = EnhanceUi.RED;
                return;
            }
            AppendLog("已新建工程：" + project.Name);
            ReloadProjects();
        }

        void LoadProject(string id)
        {
            if (busy || id == null || id.Length == 0) return;
            MediaProject p = MediaEngine.Load(id);
            if (p == null)
            {
                status.Text = "工程读取失败：" + id;
                status.ForeColor = EnhanceUi.RED;
                return;
            }
            project = p;
            ProjectInfo();
            Sources();
            Outputs();
            status.Text = "已打开：" + p.Name;
            status.ForeColor = EnhanceUi.SUB;
        }

        void ProjectInfo()
        {
            if (project == null) { projectInfo.Text = "未选择工程"; return; }
            projectInfo.Text = project.Name + "   ·   " + project.Sources.Count + " 个媒体源   ·   "
                + project.Outputs.Count + " 个产物   ·   更新于 " + project.UpdatedAt;
        }

        // ================= 媒体源 =================

        void Sources()
        {
            sources.BeginUpdate();
            sources.Items.Clear();
            if (project != null)
            {
                foreach (MediaSource s in project.Sources)
                {
                    ListViewItem it = new ListViewItem(Path.GetFileName(s.Path));
                    it.SubItems.Add(Dur(s.Duration));
                    it.SubItems.Add(SizeText(s.Size));
                    it.Tag = s.Id;
                    sources.Items.Add(it);
                }
            }
            sources.EndUpdate();
            ProjectInfo();
        }

        void ImportFiles()
        {
            if (project == null || busy) return;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "导入媒体源";
                d.Multiselect = true;
                d.Filter = "媒体文件|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.flv;*.mp3;*.m4a;*.wav;*.flac;*.aac;*.ogg|所有文件|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string[] files = d.FileNames;
                RunJob("导入", "导入媒体源", files.Length + " 个文件", delegate (JobContext ctx)
                {
                    int ok = 0;
                    for (int i = 0; i < files.Length; i++)
                    {
                        ctx.ThrowIfCancelled();
                        ctx.Progress(files.Length > 0 ? (int)((i * 100.0) / files.Length) : -1,
                            "导入 " + (i + 1) + "/" + files.Length + "：" + Path.GetFileName(files[i]));
                        try
                        {
                            MediaSource s = MediaEngine.AddSource(project, files[i]);
                            ok++;
                            AppendLog("导入：" + Path.GetFileName(s.Path) + " · " + Dur(s.Duration));
                        }
                        catch (Exception ex) { AppendLog("跳过 " + Path.GetFileName(files[i]) + "：" + ex.Message); }
                    }
                    MediaEngine.Save(project);
                    ctx.ThrowIfCancelled();
                    Ui(delegate { Sources(); });
                    return JobResult.Success("导入完成：" + ok + " / " + files.Length);
                });
            }
        }

        void ProbeSelected()
        {
            List<MediaSource> list = SelectedSources();
            if (list.Count == 0) { status.Text = "先选一个或多个媒体源。"; return; }
            string title = list.Count == 1 ? "探测媒体" : "批量探测";
            string detail = list.Count == 1 ? Path.GetFileName(list[0].Path) : list.Count + " 个媒体源";
            RunJob("探测", title, detail, delegate (JobContext ctx)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ctx.ThrowIfCancelled();
                    MediaSource s = list[i];
                    int pct = list.Count > 0 ? (int)((i * 100.0) / list.Count) : -1;
                    ctx.Progress(pct, "探测 " + (i + 1) + "/" + list.Count + "：" + Path.GetFileName(s.Path));
                    string err;
                    bool ok = MediaEngine.Probe(s, out err);
                    if (!ok) return JobResult.Fail("probe_failed", Path.GetFileName(s.Path) + "：" + err, "", false);
                    AppendLog("探测：" + Path.GetFileName(s.Path) + " · " + Dur(s.Duration) + " · " + SizeText(s.Size));
                }
                MediaEngine.Save(project);
                Ui(delegate { Sources(); });
                return JobResult.Success(list.Count == 1 ? "探测完成" : "批量探测完成：" + list.Count + " 个");
            });
        }

        void RemoveSelectedSource()
        {
            if (project == null || busy) return;
            List<MediaSource> list = SelectedSources();
            if (list.Count == 0) { status.Text = "先选一个或多个媒体源。"; return; }
            for (int k = 0; k < list.Count; k++)
            {
                MediaSource s = list[k];
                for (int i = project.Sources.Count - 1; i >= 0; i--)
                    if (project.Sources[i].Id == s.Id) project.Sources.RemoveAt(i);
            }
            MediaEngine.Save(project);
            Sources();
            status.Text = "已从工程移除 " + list.Count + " 个媒体源";
            status.ForeColor = EnhanceUi.SUB;
        }

        void OpenSelectedSource()
        {
            MediaSource s = SelectedSource();
            if (s == null || !File.Exists(s.Path)) return;
            try { Process.Start("explorer.exe", "/select,\"" + s.Path + "\""); } catch { }
        }

        MediaSource SelectedSource()
        {
            if (sources.SelectedItems.Count == 0 || project == null) return null;
            string id = sources.SelectedItems[0].Tag as string;
            for (int i = 0; i < project.Sources.Count; i++)
                if (project.Sources[i].Id == id) return project.Sources[i];
            return null;
        }

        List<MediaSource> SelectedSources()
        {
            List<MediaSource> list = new List<MediaSource>();
            if (project == null) return list;
            for (int k = 0; k < sources.SelectedItems.Count; k++)
            {
                string id = sources.SelectedItems[k].Tag as string;
                for (int i = 0; i < project.Sources.Count; i++)
                    if (project.Sources[i].Id == id) { list.Add(project.Sources[i]); break; }
            }
            return list;
        }

        // ================= 剪切 =================

        void RunCut()
        {
            List<MediaSource> list = SelectedSources();
            if (list.Count == 0) { status.Text = "先在左侧选一个或多个媒体源。"; status.ForeColor = EnhanceUi.WARN; return; }
            string startText = start.Text.Trim();
            string endText = end.Text.Trim();
            for (int i = 0; i < list.Count; i++)
            {
                MediaSource s = list[i];
                double total = s.Duration;
                double st = startText.Length == 0 ? 0 : VideoCutCore.ParseTime(startText, total);
                double en = endText.Length == 0 ? total : VideoCutCore.ParseTime(endText, total);
                if (st < 0 || en <= st) { status.Text = "出点必须大于入点：" + Path.GetFileName(s.Path); status.ForeColor = EnhanceUi.WARN; return; }
            }

            string title = list.Count == 1 ? "无损剪切" : "批量无损剪切";
            string detail = list.Count == 1 ? Path.GetFileName(list[0].Path) : list.Count + " 个媒体源";
            RunJob("剪切", title, detail, delegate (JobContext ctx)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ctx.ThrowIfCancelled();
                    MediaSource s = list[i];
                    double total = s.Duration;
                    double st = startText.Length == 0 ? 0 : VideoCutCore.ParseTime(startText, total);
                    double en = endText.Length == 0 ? total : VideoCutCore.ParseTime(endText, total);
                    int pct = list.Count > 0 ? (int)((i * 100.0) / list.Count) : -1;
                    ctx.Progress(pct, "剪切 " + (i + 1) + "/" + list.Count + "：" + Path.GetFileName(s.Path));
                    MediaOutput o;
                    string err;
                    bool ok = MediaEngine.Cut(project, s, st, en, out o, out err,
                        delegate (string line) { ctx.Progress(pct, line); AppendLog(line); },
                        delegate () { return ctx.IsCancelled; });
                    if (!ok)
                    {
                        AppendLog("剪切失败：" + err);
                        return JobResult.Fail(ctx.IsCancelled ? "cancelled" : "cut_failed",
                            Path.GetFileName(s.Path) + "：" + err, "", false);
                    }
                    AppendLog("剪切完成：" + o.Path + " · " + SizeText(o.Size));
                }
                return JobResult.Success(list.Count == 1 ? "剪切完成" : "批量剪切完成：" + list.Count + " 个");
            });
        }

        // ================= 字幕 =================

        void RunTranscribe()
        {
            List<MediaSource> list = SelectedSources();
            if (list.Count == 0) { status.Text = "先在左侧选一个或多个媒体源。"; status.ForeColor = EnhanceUi.WARN; return; }
            if (!WhisperAdapter.Ready)
            {
                status.Text = "Whisper 组件或模型未安装。";
                status.ForeColor = EnhanceUi.RED;
                return;
            }
            string lang = language.SelectedItem == null ? "auto" : language.SelectedItem.ToString();
            string title = list.Count == 1 ? "Whisper 转写" : "批量 Whisper 转写";
            string detail = list.Count == 1 ? Path.GetFileName(list[0].Path) + " · " + lang : list.Count + " 个媒体源 · " + lang;
            RunJob("转写", title, detail, delegate (JobContext ctx)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    ctx.ThrowIfCancelled();
                    MediaSource s = list[i];
                    int pct = list.Count > 0 ? (int)((i * 100.0) / list.Count) : -1;
                    ctx.Progress(pct, "转写 " + (i + 1) + "/" + list.Count + "：" + Path.GetFileName(s.Path));
                    string err;
                    bool ok = MediaEngine.Transcribe(project, s, "", lang,
                        delegate (string line) { ctx.Progress(pct, line); AppendLog(line); },
                        delegate () { return ctx.IsCancelled; }, out err);
                    if (!ok)
                    {
                        AppendLog("转写失败：" + err);
                        return JobResult.Fail(ctx.IsCancelled ? "cancelled" : "stt_failed",
                            Path.GetFileName(s.Path) + "：" + err, "", false);
                    }
                    AppendLog("字幕完成：" + Path.GetFileName(s.Path) + " → " + s.Id + ".srt");
                }
                return JobResult.Success(list.Count == 1 ? "字幕已生成" : "批量字幕完成：" + list.Count + " 个");
            });
        }

        // ================= 产物 =================

        void Outputs()
        {
            outputs.BeginUpdate();
            outputs.Items.Clear();
            if (project != null)
            {
                foreach (MediaOutput o in project.Outputs)
                {
                    ListViewItem it = new ListViewItem(Path.GetFileName(o.Path));
                    it.SubItems.Add(o.Kind);
                    it.SubItems.Add(SizeText(o.Size));
                    it.Tag = o.Id;
                    outputs.Items.Add(it);
                }
            }
            outputs.EndUpdate();
            ProjectInfo();
        }

        MediaOutput SelectedOutput()
        {
            if (outputs.SelectedItems.Count == 0 || project == null) return null;
            string id = outputs.SelectedItems[0].Tag as string;
            for (int i = 0; i < project.Outputs.Count; i++)
                if (project.Outputs[i].Id == id) return project.Outputs[i];
            return null;
        }

        void OpenSelectedOutput()
        {
            MediaOutput o = SelectedOutput();
            if (o == null || !File.Exists(o.Path)) { status.Text = "先选一个存在的产物。"; return; }
            try { Process.Start("explorer.exe", "/select,\"" + o.Path + "\""); } catch { }
        }

        void CopySelectedOutputPath()
        {
            MediaOutput o = SelectedOutput();
            if (o == null) { status.Text = "先选一个产物。"; return; }
            try { Clipboard.SetText(o.Path); status.Text = "路径已复制"; status.ForeColor = EnhanceUi.GREEN; } catch { }
        }

        void OpenOutputFolder()
        {
            if (project == null) return;
            try
            {
                string dir = MediaEngine.OutputDir(project);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { status.Text = "打开目录失败：" + ex.Message; status.ForeColor = EnhanceUi.RED; }
        }

        void OpenProjectFolder()
        {
            try
            {
                string dir = Path.Combine(ProjectStore.Root, "media");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { status.Text = "打开工程目录失败：" + ex.Message; status.ForeColor = EnhanceUi.RED; }
        }

        // ================= 通用 =================

        void RunJob(string type, string title, string detail, Func<JobContext, JobResult> body)
        {
            if (busy) { status.Text = "已有任务在跑：" + title + " 被忽略。"; return; }
            busy = true;
            jobId = "";
            SetBusy(true);
            status.Text = title + "…";
            status.ForeColor = EnhanceUi.CYAN;
            try
            {
                JobEngine.JobHandle h = JobEngine.Start("engine.media", type, title, detail, 0, body);
                jobId = h.Id;
                jobTimer.Start();
                PollJob();
            }
            catch (Exception ex)
            {
                busy = false;
                SetBusy(false);
                status.Text = "任务启动失败：" + ex.Message;
                status.ForeColor = EnhanceUi.RED;
            }
        }

        void PollJob()
        {
            if (jobId.Length == 0) return;
            JobEngine.Job job = null;
            foreach (JobEngine.Job j in JobEngine.Snapshot())
                if (j.Id == jobId) { job = j; break; }
            if (job == null) return;

            string detail = job.Detail == null ? "" : job.Detail;
            status.Text = job.Title + (detail.Length > 0 ? " · " + detail : "")
                + (job.Percent >= 0 ? " · " + job.Percent + "%" : "");
            status.ForeColor = EnhanceUi.CYAN;

            if (job.State == "完成" || job.State == "失败" || job.State == "已取消")
            {
                jobTimer.Stop();
                string state = job.State;
                string msg = job.ErrorMessage;
                jobId = "";
                busy = false;
                SetBusy(false);
                if (state == "完成")
                {
                    Outputs();
                    ProjectInfo();
                    status.Text = "完成：" + (detail.Length > 0 ? detail : job.Title);
                    status.ForeColor = EnhanceUi.GREEN;
                }
                else if (state == "已取消")
                {
                    status.Text = "已取消：" + (detail.Length > 0 ? detail : job.Title);
                    status.ForeColor = EnhanceUi.WARN;
                }
                else
                {
                    status.Text = "失败：" + (msg.Length > 0 ? msg : detail);
                    status.ForeColor = EnhanceUi.RED;
                }
            }
        }

        void CancelJob()
        {
            if (jobId.Length == 0) return;
            JobEngine.Cancel(jobId, "用户取消");
            status.Text = "正在取消…";
            status.ForeColor = EnhanceUi.WARN;
        }

        void SetBusy(bool v)
        {
            btnNew.Enabled = !v;
            btnImport.Enabled = !v;
            btnProbe.Enabled = !v;
            btnRemove.Enabled = !v;
            btnCut.Enabled = !v;
            btnTranscribe.Enabled = !v;
            btnCancel.Enabled = v;
            projects.Enabled = !v;
            sources.Enabled = !v;
            outputs.Enabled = !v;
        }

        void Ui(Action a)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(a); } catch { }
            }
            else a();
        }

        void AppendLog(string line)
        {
            string msg = DateTime.Now.ToString("HH:mm:ss") + "  " + line + "\r\n";
            Ui(delegate
            {
                if (log.TextLength > 60000) log.Text = "";
                log.AppendText(msg);
                log.SelectionStart = log.TextLength;
                log.ScrollToCaret();
            });
        }

        static string SelectedTag(ListView lv)
        {
            return lv.SelectedItems.Count > 0 ? (lv.SelectedItems[0].Tag as string ?? "") : "";
        }

        static string ShortTime(string s)
        {
            if (s == null) return "";
            return s.Length >= 16 ? s.Substring(5, 11) : s;
        }

        static string Dur(double sec)
        {
            if (sec <= 0) return "—";
            int h = (int)(sec / 3600);
            int m = (int)((sec % 3600) / 60);
            double s = sec % 60;
            return h > 0 ? string.Format("{0:00}:{1:00}:{2:00}", h, m, (int)s)
                : string.Format("{0:00}:{1:00}", m, (int)s);
        }

        static string SizeText(long bytes)
        {
            if (bytes <= 0) return "—";
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1048576) return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1073741824) return (bytes / 1048576.0).ToString("0.0") + " MB";
            return (bytes / 1073741824.0).ToString("0.00") + " GB";
        }
    }
}
