using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    partial class MainForm
    {
        // ================= 09 资源中枢 / 链接解析 =================
        // 第 4 个页签：只调用本机 yt-dlp 做公开链接的元数据解析与下载，不接网盘/P2P，
        // 不复制任何第三方解析接口或下载引擎。
        TextBoxBase parseUrl;
        Label parseStatus, parseTitle, parseMeta, parseKind, parseDirLbl, parseQueueStatus, parseEngine;
        ComboBox parseFormats;
        ListView parseQueue;
        Panel parseBarBg, parseBarFill;
        Button parseRun, parsePaste, parseAdd, parseStop, parsePickDir, parseOpenDir;
        string parseOutDir;
        string parseAutoFmt = "bestvideo+bestaudio/best";
        bool parseMetaBusy = false;
        bool parseWorker = false;
        volatile bool parseStopFlag = false;
        Process parseProc;
        List<HubParseFormat> parseFmts = new List<HubParseFormat>();
        List<HubParseTask> parseTasks = new List<HubParseTask>();

        class HubParseFormat
        {
            public string Id;
            public string Disp;
            public bool Merge;
            public override string ToString() { return Disp; }
        }

        class HubParseTask
        {
            public string Url;
            public string Title;
            public string Fmt;
            public ListViewItem Item;
        }

        void BuildHubParse()
        {
            Panel cardA = HubCard(0, 0, 786, 132, ActCol("hub"));
            hubParse.Controls.Add(cardA);
            cardA.Controls.Add(HubText(T("A 解析链接 / PARSE", "A / PARSE"), 18, 10, 420, 24, 11F, true, C_TEXT));
            cardA.Controls.Add(HubText(T("粘贴视频、音乐或直链；先解析，再加入下载队列。只处理有权保存的公开内容。",
                "Paste a video, music or direct link. Parse first, then queue the download."),
                18, 31, 700, 18, 8F, false, C_SUB));

            parseUrl = HubInput(18, 50, 560, 34, false, T("https://…", "https://…"));
            cardA.Controls.Add(parseUrl);
            HubPlaceholder(parseUrl, T("粘贴视频 / 音乐 / 直链", "Paste video / music / direct URL"), cardA);

            parseRun = MakeBtn(T("解析", "Parse"), UiKit.ThemeColor, Color.White, 586, 50, 88, 34);
            parseRun.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            parseRun.Click += delegate { ParseStart(); };
            cardA.Controls.Add(parseRun);

            parsePaste = MakeBtn(T("粘贴", "Paste"), UiKit.A(38, 46, 60), Color.White, 682, 50, 86, 34);
            parsePaste.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            parsePaste.Click += delegate { ParsePaste(); };
            cardA.Controls.Add(parsePaste);

            parseKind = HubText(T("类型：等待解析", "Type: waiting"), 18, 90, 600, 18, 8F, false, C_SUB);
            cardA.Controls.Add(parseKind);

            parseStatus = HubText(T("等待粘贴链接。", "Ready."), 18, 108, 750, 18, 8F, false, C_SUB);
            cardA.Controls.Add(parseStatus);

            Panel cardB = HubCard(0, 142, 380, 246, UiKit.ThemeColor);
            hubParse.Controls.Add(cardB);
            cardB.Controls.Add(HubText(T("B 解析结果 / RESULT", "B / RESULT"), 18, 10, 340, 22, 11F, true, C_TEXT));

            parseTitle = HubText(T("等待解析结果", "No result yet"), 18, 34, 344, 42, 10F, true, C_TEXT);
            parseTitle.AutoEllipsis = true;
            cardB.Controls.Add(parseTitle);

            parseMeta = HubText(T("标题 · 时长 · 来源", "Title · duration · source"), 18, 78, 344, 18, 8F, false, C_SUB);
            parseMeta.AutoEllipsis = true;
            cardB.Controls.Add(parseMeta);

            parseFormats = new ComboBox();
            parseFormats.DropDownStyle = ComboBoxStyle.DropDownList;
            parseFormats.FlatStyle = FlatStyle.Standard;
            parseFormats.BackColor = C_INPUT;
            parseFormats.ForeColor = C_TEXT;
            parseFormats.Font = new Font("Microsoft YaHei UI", 8.5F);
            parseFormats.Location = new Point(18, 102);
            parseFormats.Size = new Size(344, 26);
            V71Ui.SkinCombo(parseFormats);
            parseFormats.Items.Add(T("自动最佳（解析后可用）", "Auto best (parse first)"));
            parseFormats.SelectedIndex = 0;
            parseFormats.Enabled = false;
            cardB.Controls.Add(parseFormats);

            parseAdd = MakeBtn(T("加入下载队列", "Add to queue"), UiKit.Paper ? Color.FromArgb(155, 108, 24) : Color.FromArgb(30, 120, 96),
                Color.White, 18, 138, 168, 32);
            parseAdd.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            parseAdd.Click += delegate { ParseAddTask(); };
            cardB.Controls.Add(parseAdd);
            ParseStyleAdd(false, T("先解析链接", "Parse first"));

            cardB.Controls.Add(HubText(T("格式只来自解析结果；无音轨的视频会与 bestaudio 合并。",
                "Formats come from the parse result; silent video merges with bestaudio."),
                18, 180, 344, 42, 7.5F, false, C_SUB));

            Panel cardC = HubCard(396, 142, 390, 246, UiKit.ThemeColor);
            hubParse.Controls.Add(cardC);
            cardC.Controls.Add(HubText(T("C 下载队列 / QUEUE", "C / QUEUE"), 18, 10, 260, 22, 11F, true, C_TEXT));

            parseQueue = MakeDarkList(new string[] { T("状态", "State"), T("任务", "Task") }, new int[] { 62, 290 }, 18, 36, 354, 120);
            parseQueue.FullRowSelect = true;
            parseQueue.HideSelection = false;
            cardC.Controls.Add(parseQueue);
            HubScrollCorner(parseQueue, cardC);

            parseBarBg = new Panel();
            parseBarBg.BackColor = UiKit.Paper ? Color.FromArgb(226, 216, 196) : UiKit.A(31, 40, 52);
            parseBarBg.Location = new Point(18, 166);
            parseBarBg.Size = new Size(354, 7);
            cardC.Controls.Add(parseBarBg);

            parseBarFill = new Panel();
            parseBarFill.BackColor = UiKit.ThemeColor;
            parseBarFill.Location = new Point(0, 0);
            parseBarFill.Size = new Size(0, 7);
            parseBarBg.Controls.Add(parseBarFill);

            parseQueueStatus = HubText(T("队列空闲。", "Queue idle."), 18, 180, 240, 20, 8F, false, C_SUB);
            parseQueueStatus.AutoEllipsis = true;
            cardC.Controls.Add(parseQueueStatus);

            parseStop = MakeBtn(T("停止", "Stop"), UiKit.A(92, 47, 54), Color.White, 270, 208, 102, 30);
            parseStop.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            parseStop.Enabled = false;
            parseStop.Click += delegate { ParseStop(); };
            cardC.Controls.Add(parseStop);

            Panel cardD = HubCard(0, 398, 786, 186, UiKit.Paper ? Color.FromArgb(205, 196, 176) : UiKit.A(74, 86, 106));
            hubParse.Controls.Add(cardD);
            cardD.Controls.Add(HubText(T("D 引擎与边界 / ENGINE", "D / ENGINE"), 18, 10, 420, 22, 11F, true, C_TEXT));

            parseDirLbl = HubText(T("保存到：", "Save to: ") + parseOutDir, 18, 36, 750, 18, 8F, false, C_SUB);
            parseDirLbl.AutoEllipsis = true;
            cardD.Controls.Add(parseDirLbl);

            parsePickDir = MakeBtn(T("保存目录", "Folder"), UiKit.A(38, 46, 60), Color.White, 18, 62, 112, 30);
            parsePickDir.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            parsePickDir.Click += delegate { ParsePickDir(); };
            cardD.Controls.Add(parsePickDir);

            parseOpenDir = MakeBtn(T("打开目录", "Open"), UiKit.A(38, 46, 60), Color.White, 140, 62, 112, 30);
            parseOpenDir.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            parseOpenDir.Click += delegate { ParseOpenDir(); };
            cardD.Controls.Add(parseOpenDir);

            parseEngine = HubText(T("引擎：yt-dlp · 本机组件；不接网盘 / P2P / 第三方解析接口",
                "Engine: local yt-dlp; no cloud-drive, P2P or third-party parser."),
                18, 102, 750, 18, 8F, false, C_SUB);
            cardD.Controls.Add(parseEngine);

            cardD.Controls.Add(HubText(T("支持：视频 / 音乐 / 直链。GitHub Release 页面请用「RELEASE 下载」页。",
                "Supports video / music / direct links. Use RELEASE for GitHub releases."),
                18, 124, 750, 18, 8F, false, C_SUB));

            cardD.Controls.Add(HubText(T("边界：只处理有权保存的公开内容；不绕过登录、付费墙或 DRM，不复制第三方项目内核。",
                "Boundary: public content you have the right to save only; no login/paywall/DRM bypass."),
                18, 150, 750, 32, 8F, false, C_SUB));

            parseOutDir = Path.Combine(vOutDir, "链接解析");
            try { if (!Directory.Exists(parseOutDir)) Directory.CreateDirectory(parseOutDir); } catch (Exception dgParseDir) { Diag.Swallow("MainForm.Parse.cs:dir", dgParseDir); }
            ParseUpdateDir();
        }

        void ParseUpdateDir()
        {
            if (parseDirLbl == null) return;
            string p = parseOutDir == null ? "" : parseOutDir;
            if (p.Length > 92) p = p.Substring(0, 36) + "…" + p.Substring(p.Length - 50);
            parseDirLbl.Text = T("保存到：", "Save to: ") + p;
        }

        void ParseStyleAdd(bool on, string text)
        {
            if (parseAdd == null) return;
            parseAdd.Text = text;
            parseAdd.Enabled = on;
            RoundBtn rb = parseAdd as RoundBtn;
            if (rb == null) return;
            rb.Bg = on ? (UiKit.Paper ? Color.FromArgb(155, 108, 24) : Color.FromArgb(30, 120, 96))
                : (UiKit.Paper ? Color.FromArgb(205, 196, 176) : UiKit.A(42, 50, 62));
            rb.Fg = on ? Color.White : C_SUB;
            rb.BackColor = rb.Bg;
            rb.ForeColor = rb.Fg;
            rb.Invalidate();
        }

        static bool ParseVideoExt(string ext)
        {
            ext = (ext == null ? "" : ext.ToLowerInvariant());
            return ext == "mp4" || ext == "mkv" || ext == "webm" || ext == "mov" || ext == "avi"
                || ext == "flv" || ext == "ts" || ext == "m4v" || ext == "mpg" || ext == "mpeg" || ext == "wmv";
        }

        static bool ParseAudioExt(string ext)
        {
            ext = (ext == null ? "" : ext.ToLowerInvariant());
            return ext == "mp3" || ext == "m4a" || ext == "aac" || ext == "flac" || ext == "wav"
                || ext == "ogg" || ext == "opus" || ext == "wma";
        }

        void ParsePaste()
        {
            try
            {
                string s = Clipboard.GetText();
                if (s != null && s.Trim().Length > 0) parseUrl.Text = s.Trim();
            }
            catch (Exception dgPaste) { Diag.Swallow("MainForm.Parse.cs:paste", dgPaste); }
        }

        void ParseStart()
        {
            if (parseMetaBusy) return;
            string url = parseUrl.Text.Trim();
            if (url.Length == 0 || !url.StartsWith("http"))
            {
                MessageBox.Show(this, T("请先粘贴一个 http/https 链接。", "Paste an http/https URL first."),
                    T("链接解析", "Link parse"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!EnsureVideoTool()) return;

            parseMetaBusy = true;
            parseRun.Enabled = false;
            ParseStyleAdd(false, T("解析中…", "Parsing…"));
            parseStatus.Text = T("正在解析链接…", "Parsing…");
            parseStatus.ForeColor = C_SUB;
            parseKind.Text = T("类型：解析中", "Type: parsing");
            parseTitle.Text = T("正在读取链接信息…", "Reading link info…");
            parseMeta.Text = "";
            parseFormats.Items.Clear();
            parseFormats.Items.Add(T("解析中…", "Parsing…"));
            parseFormats.SelectedIndex = 0;
            parseFormats.Enabled = false;
            parseFmts.Clear();
            parseAutoFmt = "bestvideo+bestaudio/best";

            Thread t = new Thread(delegate()
            {
                string err = "";
                string json = "";
                bool ok = false;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(VideoToolExe(),
                        "-J --no-playlist --no-warnings --no-check-certificate" + ProxyArgs() + " \"" + url + "\"");
                    psi.CreateNoWindow = true;
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.StandardOutputEncoding = Encoding.UTF8;
                    psi.StandardErrorEncoding = Encoding.UTF8;
                    Process p = Process.Start(psi);
                    StringBuilder so = new StringBuilder();
                    StringBuilder se = new StringBuilder();
                    p.OutputDataReceived += delegate(object s3, DataReceivedEventArgs e3) { if (e3.Data != null) so.AppendLine(e3.Data); };
                    p.ErrorDataReceived += delegate(object s3, DataReceivedEventArgs e3) { if (e3.Data != null) se.AppendLine(e3.Data); };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    bool exited = false;
                    try { exited = p.WaitForExit(70000); } catch (Exception dgWait) { Diag.Swallow("MainForm.Parse.cs:wait", dgWait); }
                    if (!exited) { try { p.Kill(); } catch (Exception dgKill) { Diag.Swallow("MainForm.Parse.cs:kill", dgKill); } }
                    json = so.ToString();
                    err = exited ? se.ToString() : T("解析超时（70 秒无响应），已中止。", "Parse timed out after 70 seconds.");
                    ok = exited && p.ExitCode == 0 && json.Trim().Length > 0;
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                }

                this.BeginInvoke((Action)delegate
                {
                    parseMetaBusy = false;
                    parseRun.Enabled = true;
                    parseAdd.Enabled = false;
                    if (!ok)
                    {
                        parseTitle.Text = T("解析失败", "Parse failed");
                        parseMeta.Text = T("检查链接、网络或代理后重试。", "Check the link, network or proxy.");
                        parseStatus.Text = T("失败：", "Failed: ") + FirstLine(err == null ? "" : err.Trim());
                        parseStatus.ForeColor = UiKit.A(240, 113, 120);
                        return;
                    }
                    try
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        ser.MaxJsonLength = int.MaxValue;
                        Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(json);
                        if (root == null) throw new Exception(T("解析结果为空。", "Empty parse result."));

                        string title = SOf(root, "title");
                        string uploader = SOf(root, "uploader");
                        string extractor = SOf(root, "extractor_key");
                        string duration = SOf(root, "duration");
                        if (title.Length == 0) title = url;
                        parseTitle.Text = title;
                        string meta = title;
                        if (uploader.Length > 0) meta += " · " + uploader;
                        if (duration.Length > 0)
                        {
                            double sec = 0;
                            // v20.8.5：yt-dlp 输出的是 JSON 数字（点小数点），不能按系统区域解析
                            try { sec = Convert.ToDouble(duration, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception dgDur) { Diag.Swallow("MainForm.Parse.cs:dur", dgDur); }
                            if (sec > 0) meta += " · " + WmFmtSec(sec);
                        }
                        if (extractor.Length > 0) meta += " · " + extractor;
                        parseMeta.Text = meta;

                        bool anyVideo = false;
                        bool anyAudio = false;
                        List<HubParseFormat> fmts = new List<HubParseFormat>();
                        if (root.ContainsKey("formats"))
                        {
                            object[] arr = ToArr(root["formats"]);
                            if (arr != null)
                            {
                                foreach (object o in arr)
                                {
                                    Dictionary<string, object> d = o as Dictionary<string, object>;
                                    if (d == null) continue;
                                    string id = SOf(d, "format_id");
                                    if (id.Length == 0) continue;
                                    string ext = SOf(d, "ext");
                                    string vc = SOf(d, "vcodec");
                                    string ac = SOf(d, "acodec");
                                    string vext = SOf(d, "video_ext");
                                    string aext = SOf(d, "audio_ext");
                                    // 直链/通用抽取器经常给出 vcodec=null、acodec 缺失，只能靠容器后缀判断，
                                    // 否则 mp4 直链会被当成"既无视频也无音频"直接丢掉。
                                    bool hasV = (vc.Length > 0 && vc != "none")
                                        || ((vc.Length == 0 || vc == "none")
                                            && (ParseVideoExt(ext) || (vext.Length > 0 && vext != "none")));
                                    bool hasA = (ac.Length > 0 && ac != "none")
                                        || ((ac.Length == 0 || ac == "none")
                                            && (ParseAudioExt(ext) || (aext.Length > 0 && aext != "none")));
                                    if (!hasV && !hasA) continue;
                                    int h = HOf(d);
                                    string note = SOf(d, "format_note");
                                    string size = "";
                                    object fsz;
                                    if (d.TryGetValue("filesize", out fsz) && fsz != null)
                                    {
                                        long fs = 0; long.TryParse(Convert.ToString(fsz), out fs);
                                        if (fs > 0) size = " · " + FmtSize(fs);
                                    }
                                    string disp;
                                    if (hasV)
                                    {
                                        anyVideo = true;
                                        string res = h > 0 ? h + "p" : (note.Length > 0 ? note : ext);
                                        disp = res + " " + ext + (hasA ? "" : T(" · 无音轨", " · silent")) + size;
                                    }
                                    else
                                    {
                                        anyAudio = true;
                                        string abr = SOf(d, "abr");
                                        disp = T("音频 ", "Audio ") + (abr.Length > 0 ? abr + "kbps " : "") + ext + size;
                                    }
                                    HubParseFormat pf = new HubParseFormat();
                                    pf.Id = id;
                                    pf.Disp = disp;
                                    pf.Merge = hasV && !hasA;
                                    fmts.Add(pf);
                                }
                            }
                        }

                        parseAutoFmt = anyVideo ? "bestvideo+bestaudio/best" : (anyAudio ? "bestaudio/best" : "best");
                        parseFormats.Items.Clear();
                        parseFormats.Items.Add(anyVideo ? T("自动最佳（视频 + 音频）", "Auto best (video + audio)") : T("自动最佳（音频）", "Auto best (audio)"));
                        parseFmts.Clear();
                        foreach (HubParseFormat f in fmts) { parseFormats.Items.Add(f); parseFmts.Add(f); }
                        parseFormats.SelectedIndex = 0;
                        parseFormats.Enabled = true;

                        parseKind.Text = T("类型：", "Type: ") + (anyVideo ? T("视频", "Video") : T("音频", "Audio"))
                            + (extractor.Length > 0 ? " · " + extractor : "");
                        parseStatus.Text = T("解析完成，选择格式后可加入队列。", "Parsed. Choose a format and add to queue.");
                        parseStatus.ForeColor = UiKit.Paper ? Color.FromArgb(61, 112, 79) : UiKit.A(143, 215, 191);
                        parseAdd.Enabled = true;
                        ParseStyleAdd(true, T("加入下载队列", "Add to queue"));
                    }
                    catch (Exception ex)
                    {
                        parseTitle.Text = T("解析结果不可用", "Unusable result");
                        parseMeta.Text = "";
                        parseFormats.Items.Clear();
                        parseFormats.Items.Add(T("解析失败", "Parse failed"));
                        parseFormats.SelectedIndex = 0;
                        parseFormats.Enabled = false;
                        parseAdd.Enabled = false;
                        ParseStyleAdd(false, T("先解析链接", "Parse first"));
                        parseStatus.Text = T("失败：", "Failed: ") + FirstLine(ex.Message);
                        parseStatus.ForeColor = UiKit.A(240, 113, 120);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void ParseAddTask()
        {
            string url = parseUrl.Text.Trim();
            string title = parseTitle.Text.Trim();
            if (url.Length == 0 || title.Length == 0 || title == T("等待解析结果", "No result yet")) return;
            if (parseFmts.Count == 0 && parseFormats.Items.Count == 0)
            {
                MessageBox.Show(this, T("请先解析链接。", "Parse the link first."), T("链接解析", "Link parse"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string fid = parseAutoFmt;
            HubParseFormat pf = parseFormats.SelectedItem as HubParseFormat;
            if (pf != null)
            {
                fid = pf.Merge ? (pf.Id + "+bestaudio/" + pf.Id) : pf.Id;
            }

            HubParseTask task = new HubParseTask();
            task.Url = url;
            task.Title = title;
            task.Fmt = fid;
            string show = title.Length > 46 ? title.Substring(0, 44) + "…" : title;
            task.Item = new ListViewItem(new string[] { T("排队", "Queued"), show });
            task.Item.Tag = task;
            parseTasks.Add(task);
            parseQueue.Items.Add(task.Item);
            parseQueue.Items[parseQueue.Items.Count - 1].EnsureVisible();
            parseQueueStatus.Text = T("队列 ", "Queue ") + parseTasks.Count + T(" 项", " tasks");
            parseQueueStatus.ForeColor = C_SUB;
            ParseStartNext();
        }

        void ParseStartNext()
        {
            if (parseWorker) return;
            HubParseTask task = null;
            for (int i = 0; i < parseTasks.Count; i++)
            {
                if (parseTasks[i].Item != null && parseTasks[i].Item.SubItems[0].Text == T("排队", "Queued"))
                {
                    task = parseTasks[i];
                    break;
                }
            }
            if (task == null)
            {
                parseWorker = false;
                parseStop.Enabled = false;
                parseQueueStatus.Text = T("队列空闲。", "Queue idle.");
                return;
            }

            parseWorker = true;
            parseStopFlag = false;
            parseStop.Enabled = true;
            task.Item.SubItems[0].Text = T("下载中", "Downloading");
            task.Item.EnsureVisible();
            parseQueueStatus.Text = T("正在下载：", "Downloading: ") + (task.Title.Length > 34 ? task.Title.Substring(0, 32) + "…" : task.Title);
            parseQueueStatus.ForeColor = C_SUB;
            parseBarFill.Width = 0;

            Thread t = new Thread(delegate() { ParseDownloadTask(task); });
            t.IsBackground = true;
            t.Start();
        }

        void ParseDownloadTask(HubParseTask task)
        {
            bool ok = false;
            bool stopped = false;
            string err = "";
            try
            {
                string args = "--no-playlist --newline --no-check-certificate --continue --windows-filenames --retries 10 --fragment-retries 10 --concurrent-fragments 4"
                    + ProxyArgs() + " -f \"" + task.Fmt + "\" -o \"" + Path.Combine(parseOutDir, "%(title)s.%(ext)s")
                    + "\" --progress-template \"download:DPP|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s\" \""
                    + task.Url + "\"";
                ProcessStartInfo psi = new ProcessStartInfo(VideoToolExe(), args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                Process p = Process.Start(psi);
                parseProc = p;
                StringBuilder se = new StringBuilder();
                p.ErrorDataReceived += delegate(object s3, DataReceivedEventArgs e3) { if (e3.Data != null) se.AppendLine(e3.Data); };
                p.BeginErrorReadLine();

                string line;
                while ((line = p.StandardOutput.ReadLine()) != null)
                {
                    if (parseStopFlag)
                    {
                        try { p.Kill(); } catch (Exception dgKill2) { Diag.Swallow("MainForm.Parse.cs:pkill", dgKill2); }
                        stopped = true;
                        break;
                    }
                    if (line.StartsWith("DPP|"))
                    {
                        string[] parts = line.Split('|');
                        string pct = parts.Length > 1 ? parts[1].Trim() : "";
                        string spd = parts.Length > 2 ? parts[2].Trim() : "";
                        string eta = parts.Length > 3 ? parts[3].Trim() : "";
                        int pv = 0;
                        float pfv;
                        if (float.TryParse(pct.TrimEnd('%'), out pfv)) pv = (int)pfv;
                        string msg = T("下载中 ", "Downloading ") + pct;
                        if (spd.Length > 0) msg += "  " + spd;
                        if (eta.Length > 0) msg += T("  剩余 ", "  ETA ") + eta;
                        int fillW = Math.Max(0, Math.Min(parseBarBg.Width, parseBarBg.Width * pv / 100));
                        this.BeginInvoke((Action)delegate
                        {
                            parseBarFill.Width = fillW;
                            parseQueueStatus.Text = msg;
                        });
                    }
                }
                if (!stopped) p.WaitForExit();
                ok = !stopped && p.ExitCode == 0;
                err = se.ToString();
            }
            catch (Exception ex)
            {
                err = ex.Message;
            }
            finally
            {
                parseProc = null;
            }

            this.BeginInvoke((Action)delegate
            {
                if (stopped || parseStopFlag)
                {
                    task.Item.SubItems[0].Text = T("已停止", "Stopped");
                    parseQueueStatus.Text = T("已停止当前任务；已下载分片保留。", "Stopped; downloaded parts are kept.");
                    parseQueueStatus.ForeColor = UiKit.A(240, 179, 92);
                }
                else if (ok)
                {
                    task.Item.SubItems[0].Text = T("完成", "Done");
                    parseBarFill.Width = parseBarBg.Width;
                    parseQueueStatus.Text = T("完成：", "Done: ") + (task.Title.Length > 32 ? task.Title.Substring(0, 30) + "…" : task.Title);
                    parseQueueStatus.ForeColor = UiKit.Paper ? Color.FromArgb(61, 112, 79) : UiKit.A(143, 215, 191);
                    Sfx.Done();
                }
                else
                {
                    task.Item.SubItems[0].Text = T("失败", "Failed");
                    parseQueueStatus.Text = T("失败：", "Failed: ") + FirstLine(err == null ? "" : err.Trim());
                    parseQueueStatus.ForeColor = UiKit.A(240, 113, 120);
                }
                parseWorker = false;
                parseStop.Enabled = false;
                if (parseStopFlag)
                {
                    for (int i = 0; i < parseTasks.Count; i++)
                        if (parseTasks[i].Item != null && parseTasks[i].Item.SubItems[0].Text == T("排队", "Queued"))
                            parseTasks[i].Item.SubItems[0].Text = T("已取消", "Cancelled");
                    parseStopFlag = false;
                    parseQueueStatus.Text = T("队列已停止。", "Queue stopped.");
                    parseBarFill.Width = 0;
                }
                else ParseStartNext();
            });
        }

        void ParseStop()
        {
            parseStopFlag = true;
            parseStop.Enabled = false;
            parseQueueStatus.Text = T("正在停止…", "Stopping…");
            parseQueueStatus.ForeColor = UiKit.A(240, 179, 92);
            try { if (parseProc != null) parseProc.Kill(); } catch (Exception dgStop) { Diag.Swallow("MainForm.Parse.cs:stop", dgStop); }
        }

        void ParsePickDir()
        {
            FolderBrowserDialog d = new FolderBrowserDialog();
            d.Description = T("选择链接解析保存目录", "Choose a folder for parsed downloads");
            d.SelectedPath = parseOutDir;
            if (d.ShowDialog(this) == DialogResult.OK)
            {
                parseOutDir = d.SelectedPath;
                try { if (!Directory.Exists(parseOutDir)) Directory.CreateDirectory(parseOutDir); } catch (Exception dgPick) { Diag.Swallow("MainForm.Parse.cs:pick", dgPick); }
                ParseUpdateDir();
            }
        }

        void ParseOpenDir()
        {
            try
            {
                if (!Directory.Exists(parseOutDir)) Directory.CreateDirectory(parseOutDir);
                Process.Start("explorer.exe", "\"" + parseOutDir + "\"");
            }
            catch (Exception dgOpen) { Diag.Swallow("MainForm.Parse.cs:open", dgOpen); }
        }
    }
}


