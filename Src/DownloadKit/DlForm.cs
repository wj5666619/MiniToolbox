using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using MonoTorrent.Client;

namespace ShutdownTool
{
    /// <summary>
    /// v21 下载中心：单一功能页。
    /// 左侧竖排导航切换「下载 / 添加 / 队列 / 规则 / 设置」，右侧同一页面内换内容，
    /// 添加与设置不再弹子窗，全部内嵌。
    /// </summary>
    class DlForm : Form
    {
        const int NAVW = 176;

        readonly bool langEn;
        readonly string baseDir;
        Panel host;
        Panel[] pages;
        DlNavItem[] navs;
        int cur = 0;
        Label status;
        System.Windows.Forms.Timer tick;

        // 下载页
        ListView lv;

        // 添加页
        TextBox aUrls, aDir, aRef, aUa, aMir, aSha;
        NumericUpDown aConn;
        Label aMsg;

        // 队列页
        NumericUpDown qTasks, qConn, qSpeed;
        CheckBox qSched;
        TextBox qStart, qStop;
        Label qMsg;

        // 规则页
        ListView rList;
        TextBox rHost, rUa, rRef, rCookie, rProxy;
        NumericUpDown rConn;
        Label rMsg;

        // 设置页
        TextBox sDir;
        Label sMsg;

        // 视频页
        TextBox vUrl, vDir, vLog;
        Button[] vKinds;
        Panel vMark;
        int vKindIdx;
        Label vMsg;
        bool vBusy;

        // 抓取页
        TextBox gUrl, gOut, rUrl;        NumericUpDown rMin;
        CheckBox rOn, cOn, cAuto, hOn;
        Label gMsg, fMsg, kMsg, hMsg;
        GrabCfg gcfg;
        string gLast = "";
        DateTime gLastRss = DateTime.MinValue;
        int gTick;

        // BT 页
        TextBox bSpec, bDir;
        ListView bList;
        Label bMsg;
        List<string[]> bSpecs = new List<string[]>();

        public DlForm(bool langEn, string baseDir)
        {
            this.langEn = langEn;
            this.baseDir = baseDir;
            Text = (langEn ? "Download center" : "下载中心") + " · 栖岚匣";
            BackColor = EnhanceUi.BG;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(1080, Math.Max(880, wa.Width - 80));
            int h = Math.Min(700, Math.Max(540, wa.Height - 48));
            ClientSize = new Size(w, h);
            MinimumSize = new Size(Math.Min(940, w), Math.Min(560, h));
            StartPosition = FormStartPosition.CenterParent;
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            KeyPreview = true;
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            DlEngine.Init(baseDir);

            BuildNav();
            BuildPages();
            BuildStatus();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 500;
            tick.Tick += delegate { OnTick(); };
            tick.Start();
            FormClosed += delegate { try { tick.Stop(); } catch { } DlEngine.Save(); try { DlHook.Stop(); } catch { } try { DlBt.Shutdown(); } catch { } };

            ShowPage(0);
        }

        // ---------------- 左侧导航 ----------------
        void BuildNav()
        {
            Panel rail = new Panel();
            rail.BackColor = EnhanceUi.HEAD;
            rail.Location = new Point(0, 0);
            rail.Size = new Size(NAVW, ClientSize.Height - 34);
            rail.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            rail.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiKit.AA(36, 45, 212, 191), 1f))
                    e.Graphics.DrawLine(p, rail.Width - 1, 0, rail.Width - 1, rail.Height);
            };
            Controls.Add(rail);

            Label brand = new Label();
            brand.Text = langEn ? "DOWNLOAD" : "下载中心";
            brand.ForeColor = Color.White;
            brand.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            brand.BackColor = Color.Transparent;
            brand.Location = new Point(22, 20);
            brand.AutoSize = true;
            rail.Controls.Add(brand);

            Label sub = new Label();
            sub.Text = DlKit.FormatSize(0).Length > 0 ? (langEn ? "one page, all tools" : "单页 · 全部功能") : "";
            sub.ForeColor = Color.FromArgb(150, 168, 190);
            sub.Font = new Font("Microsoft YaHei UI", 8F);
            sub.BackColor = Color.Transparent;
            sub.Location = new Point(23, 50);
            sub.AutoSize = true;
            rail.Controls.Add(sub);

            string[] zh = new string[] { "下载列表", "添加链接", "视频下载", "网页抓取", "BT 下载", "队列与计划", "站点规则", "设置" };
            string[] en = new string[] { "Downloads", "Add link", "Video", "Grabber", "BitTorrent", "Queue & plan", "Site rules", "Options" };
            string[] chip = new string[] { "下", "加", "视", "抓", "种", "队", "规", "设" };

            navs = new DlNavItem[8];
            for (int i = 0; i < navs.Length; i++)
            {
                DlNavItem it = new DlNavItem();
                it.Text = langEn ? en[i] : zh[i];
                it.Chip = chip[i];
                it.Index = i;
                it.Location = new Point(0, 84 + i * 54);
                it.Size = new Size(NAVW, 48);
                it.Click += delegate (object s, EventArgs e)
                {
                    DlNavItem me = (DlNavItem)s;
                    ShowPage(me.Index);
                };
                rail.Controls.Add(it);
                navs[i] = it;
            }
        }

        void BuildPages()
        {
            host = new Panel();
            host.BackColor = EnhanceUi.BG;
            host.Location = new Point(NAVW, 0);
            host.Size = new Size(ClientSize.Width - NAVW, ClientSize.Height - 34);
            host.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(host);

            pages = new Panel[8];
            for (int i = 0; i < 8; i++)
            {
                Panel p = new Panel();
                p.BackColor = EnhanceUi.BG;
                p.Location = new Point(0, 0);
                p.Size = host.ClientSize;
                p.Visible = false;
                host.Controls.Add(p);
                pages[i] = p;
            }
            host.Resize += delegate
            {
                for (int i = 0; i < pages.Length; i++) pages[i].Size = host.ClientSize;
            };

            BuildDownloadPage(pages[0]);
            BuildAddPage(pages[1]);
            BuildVideoPage(pages[2]);
            BuildGrabPage(pages[3]);
            BuildBtPage(pages[4]);
            BuildQueuePage(pages[5]);
            BuildRulePage(pages[6]);
            BuildOptionPage(pages[7]);
        }

        void BuildStatus()
        {
            Panel bar = new Panel();
            bar.BackColor = EnhanceUi.HEAD;
            bar.Location = new Point(0, ClientSize.Height - 34);
            bar.Size = new Size(ClientSize.Width, 34);
            bar.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(bar);

            status = new Label();
            status.Text = "";
            status.ForeColor = Color.FromArgb(198, 212, 228);
            status.Font = new Font("Microsoft YaHei UI", 8.5F);
            status.AutoSize = false;
            status.Location = new Point(20, 7);
            status.Size = new Size(ClientSize.Width - 40, 20);
            status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            bar.Controls.Add(status);
        }

        // ---------------- 换页 ----------------
        void ShowPage(int idx)
        {
            if (idx < 0 || idx >= pages.Length) return;
            cur = idx;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = (i == idx);
            for (int i = 0; i < navs.Length; i++) navs[i].Active = (i == idx);
            if (idx == 6) ReloadRules();
            if (idx == 7) sDir.Text = DlEngine.DefaultDir;
            if (idx == 2) VideoDetect();
            if (idx == 4) BtRefresh();
            if (idx == 0) Refresh2();
        }

        void OnTick()
        {
            long bps = 0; int running = 0; int total = 0;
            lock (DlEngine.Gate)
            {
                total = DlEngine.Tasks.Count;
                for (int i = 0; i < DlEngine.Tasks.Count; i++)
                {
                    if (DlEngine.Tasks[i].State == DlKit.ST_RUN) { running++; bps += DlEngine.Tasks[i].Bps; }
                }
            }
            Text = (langEn ? "Download center" : "下载中心") + (bps > 0 ? "（" + DlKit.FormatSize(bps) + "/s）" : "") + " · 栖岚匣";
            if (cur == 0) Refresh2();
            if (cur == 4 && (gTick % 2) == 0) BtRefresh();
            GrabTick();
            status.Text = string.Format(langEn
                ? "{0} tasks · {1} running · {2}/s · limit {3} · folder {4}"
                : "共 {0} 个任务 · {1} 个下载中 · 总速度 {2}/s · 限速 {3} · 目录 {4}",
                total, running, DlKit.FormatSize(bps),
                DlRate.LimitKB > 0 ? DlRate.LimitKB + " KB/s" : "不限",
                DlEngine.DefaultDir);
        }

        // ---------------- 下载列表页 ----------------
        void BuildDownloadPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Downloads" : "下载列表",
                langEn ? "Pick a row, then use the icon rail on the right or right-click." : "选中一行，用右侧竖排操作条或右键菜单。");

            lv = EnhanceUi.List(
                new string[] { langEn ? "File" : "文件", langEn ? "Size" : "大小", langEn ? "Progress" : "进度", langEn ? "Speed" : "速度", langEn ? "Left" : "剩余", langEn ? "State" : "状态", langEn ? "Folder" : "保存到" },
                new int[] { 250, 76, 72, 78, 72, 140, 190 },
                0, head, p.ClientSize.Width - 104, p.ClientSize.Height - head);
            lv.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            lv.FullRowSelect = true;
            lv.DoubleClick += delegate { OpenItem(); };
            lv.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Delete) Del();
                else if (e.KeyCode == Keys.Enter) OpenItem();
            };
            lv.MouseUp += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                ListViewItem it = lv.GetItemAt(e.X, e.Y);
                if (it == null) return;
                it.Selected = true;
                ShowMenu(e.Location);
            };
            p.Controls.Add(lv);

            int bx = p.ClientSize.Width - 96;
            Button b1 = RailBtn(p, "开始", 0, bx); b1.Click += delegate { Act(START); };
            Button b2 = RailBtn(p, "暂停", 1, bx); b2.Click += delegate { Act(PAUSE); };
            Button b3 = RailBtn(p, "删除", 2, bx); b3.Click += delegate { Del(); };
            Button b4 = RailBtn(p, "目录", 3, bx); b4.Click += delegate { OpenDir(); };
            Button b5 = RailBtn(p, "全停", 4, bx); b5.Click += delegate { DlEngine.PauseAll(); Refresh2(); };
            Button b6 = RailBtn(p, "清理", 5, bx); b6.Click += delegate { DlEngine.ClearDone(); Refresh2(); };
        }

        Button RailBtn(Panel p, string text, int slot, int x)
        {
            Button b = EnhanceUi.Btn(text, EnhanceUi.SUB, x, 44 + slot * 44, 72, 36);
            b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            p.Controls.Add(b);
            return b;
        }

        // ---------------- 添加页 ----------------
        void BuildAddPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Add downloads" : "添加链接",
                langEn ? "One link per line. Everything is added to the queue at once." : "一行一个链接，可批量；添加后自动进队列。");

            Label l1 = Sub(p, langEn ? "Links" : "下载链接", 0, head);
            aUrls = EnhanceUi.Multi(0, head + 24, p.ClientSize.Width - 300, 150);
            aUrls.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            aUrls.Text = "https://";
            aUrls.SelectAll();
            p.Controls.Add(aUrls);

            Button batch = EnhanceUi.Btn(langEn ? "Paste list" : "从剪贴板粘贴", EnhanceUi.SUB, p.ClientSize.Width - 296, head + 24, 280, 32);
            batch.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            batch.Click += delegate
            {
                try { string s = Clipboard.GetText(); if (s != null && s.Trim().Length > 0) aUrls.Text = s; } catch { }
            };
            p.Controls.Add(batch);

            Button pick = EnhanceUi.Btn(langEn ? "Choose folder" : "选目录", EnhanceUi.SUB, p.ClientSize.Width - 288, head + 64, 136, 32);
            pick.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pick.Click += delegate
            {
                using (FolderBrowserDialog fd = new FolderBrowserDialog())
                {
                    fd.Description = langEn ? "Save to" : "选择保存目录";
                    if (fd.ShowDialog(this) == DialogResult.OK) aDir.Text = fd.SelectedPath;
                }
            };
            p.Controls.Add(pick);

            Button clear = EnhanceUi.Btn(langEn ? "Clear" : "清空", EnhanceUi.SUB, p.ClientSize.Width - 144, head + 64, 136, 32);
            clear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            clear.Click += delegate { aUrls.Text = ""; aRef.Text = ""; aUa.Text = ""; aMir.Text = ""; aSha.Text = ""; };
            p.Controls.Add(clear);

            int y = head + 196;
            Label l2 = Sub(p, langEn ? "Save to" : "保存目录", 0, y);
            aDir = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 8, 30);
            aDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            aDir.Text = DlEngine.DefaultDir;
            p.Controls.Add(aDir);

            y += 68;
            Label l3 = Sub(p, langEn ? "Connections" : "连接数", 0, y);
            aConn = Num(p, 0, y + 22, DlEngine.DefaultConn <= 0 ? 8 : Math.Min(32, DlEngine.DefaultConn), 1, 32);
            Label l4 = Sub(p, langEn ? "Referer" : "引用页 Referer", 96, y);
            aRef = EnhanceUi.Box(96, y + 22, 320, 30);
            aRef.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            p.Controls.Add(aRef);

            y += 68;
            Label l5 = Sub(p, langEn ? "User-Agent" : "User-Agent", 0, y);
            aUa = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 8, 30);
            aUa.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(aUa);

            y += 68;
            Label l6 = Sub(p, langEn ? "Mirrors" : "备用镜像", 0, y);
            aMir = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 8, 30);
            aMir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            EnhanceUi.Tip(aMir, langEn ? "Split with ; — used when the main link returns 403/404." : "多条用分号隔开；主链接 403/404 时自动换镜像。");
            p.Controls.Add(aMir);

            y += 68;
            Label l7 = Sub(p, langEn ? "SHA-256 (optional)" : "校验 SHA-256（可空）", 0, y);
            aSha = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 8, 30);
            aSha.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(aSha);

            aMsg = new Label();
            aMsg.Text = "";
            aMsg.ForeColor = EnhanceUi.SUB;
            aMsg.AutoSize = false;
            aMsg.Location = new Point(0, y + 62);
            aMsg.Size = new Size(p.ClientSize.Width - 220, 22);
            aMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(aMsg);

            Button add = EnhanceUi.Btn(langEn ? "Add to queue" : "加入队列", EnhanceUi.CYAN, p.ClientSize.Width - 208, y + 56, 192, 40);
            add.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            add.Click += delegate { DoAdd(); };
            p.Controls.Add(add);
        }

        void DoAdd()
        {
            string[] lines = aUrls.Text.Replace("\r", "\n").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int n = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i].Trim();
                if (s.Length < 9) continue;
                if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                DlKit.Task t = DlEngine.Add(s, aDir.Text.Trim(), (int)aConn.Value, aRef.Text.Trim(), aUa.Text.Trim(), aMir.Text.Trim());
                if (aSha.Text.Trim().Length > 0) t.Sha256 = aSha.Text.Trim();
                n++;
            }
            if (n == 0) { aMsg.Text = langEn ? "No http(s) link found." : "没找到 http/https 链接。"; return; }
            DlEngine.Save();
            DlEngine.StartAll();
            aMsg.Text = string.Format(langEn ? "Queued {0} link(s)." : "已加入 {0} 个链接，正在排队。", n);
            ShowPage(0);
        }

        // ---------------- 视频页 ----------------
        void BuildVideoPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Video" : "视频下载",
                langEn ? "Hand a page link to yt-dlp; ffmpeg merges the audio track." : "把视频页地址交给 yt-dlp 抓取，ffmpeg 负责合并音轨。");

            Sub(p, langEn ? "Page link" : "视频 / 音频页面地址", 0, head);
            vUrl = EnhanceUi.Box(0, head + 22, p.ClientSize.Width - 308, 30);
            vUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            vUrl.Text = "https://";
            p.Controls.Add(vUrl);

            Button paste = EnhanceUi.Btn(langEn ? "Paste" : "从剪贴板粘贴", EnhanceUi.SUB, p.ClientSize.Width - 296, head + 22, 280, 32);
            paste.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            paste.Click += delegate
            {
                try { string s = Clipboard.GetText(); if (s != null && s.Trim().Length > 0) vUrl.Text = s.Trim(); } catch { }
            };
            p.Controls.Add(paste);

            int y = head + 68;
            Sub(p, langEn ? "Save to" : "保存目录", 0, y);
            vDir = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 308, 30);
            vDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(vDir);

            Button pick = EnhanceUi.Btn(langEn ? "Choose folder" : "选目录", EnhanceUi.SUB, p.ClientSize.Width - 296, y + 22, 280, 32);
            pick.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pick.Click += delegate
            {
                using (FolderBrowserDialog fd = new FolderBrowserDialog())
                {
                    fd.Description = langEn ? "Save to" : "选择保存目录";
                    if (fd.ShowDialog(this) == DialogResult.OK) vDir.Text = fd.SelectedPath;
                }
            };
            p.Controls.Add(pick);

            y += 68;
            Sub(p, langEn ? "Quality" : "画质", 0, y);
            string[] vlab = new string[]
            {
                langEn ? "Best" : "最佳画质", "1080p", "720p", "480p",
                langEn ? "Audio" : "仅音频"
            };
            vKinds = new Button[vlab.Length];
            for (int i = 0; i < vlab.Length; i++)
            {
                Button b = EnhanceUi.Btn(vlab[i], EnhanceUi.SUB, i * 104, y + 20, 96, 34);
                int k = i;
                b.Click += delegate { vKindIdx = k; MarkKind(); };
                p.Controls.Add(b);
                vKinds[i] = b;
            }
            vMark = new Panel();
            vMark.BackColor = EnhanceUi.CYAN;
            vMark.Size = new Size(96, 3);
            vMark.Location = new Point(0, y + 54);
            p.Controls.Add(vMark);
            vMark.BringToFront();
            MarkKind();

            int bx = vlab.Length * 104 + 10;
            Button go = EnhanceUi.Btn(langEn ? "Start" : "开始下载", EnhanceUi.CYAN, bx, y + 18, 150, 36);
            go.Click += delegate { DoVideo(); };
            p.Controls.Add(go);

            Button stop = EnhanceUi.Btn(langEn ? "Stop" : "停止", EnhanceUi.SUB, bx + 162, y + 18, 96, 36);
            stop.Click += delegate
            {
                DlVideo.Stop();
                vMsg.Text = langEn ? "Stopped." : "已停止。";
                vBusy = false;
            };
            p.Controls.Add(stop);

            vMsg = new Label();
            vMsg.Text = "";
            vMsg.ForeColor = EnhanceUi.SUB;
            vMsg.AutoSize = false;
            vMsg.Location = new Point(0, y + 64);
            vMsg.Size = new Size(p.ClientSize.Width - 24, 22);
            vMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(vMsg);

            vLog = new TextBox();
            vLog.Multiline = true;
            vLog.ReadOnly = true;
            vLog.ScrollBars = ScrollBars.Vertical;
            vLog.WordWrap = false;
            vLog.BackColor = EnhanceUi.INPUT;
            vLog.ForeColor = Color.FromArgb(190, 205, 222);
            vLog.BorderStyle = BorderStyle.FixedSingle;
            vLog.Font = new Font("Consolas", 9F);
            vLog.Location = new Point(0, y + 92);
            vLog.Size = new Size(p.ClientSize.Width - 24, p.ClientSize.Height - y - 112);
            vLog.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(vLog);
        }

        static readonly string[] VKIND = new string[] { "best", "1080", "720", "480", "audio" };

        void MarkKind()
        {
            if (vKinds == null || vMark == null) return;
            for (int i = 0; i < vKinds.Length; i++)
            {
                if (vKinds[i] == null) continue;
                vKinds[i].ForeColor = (i == vKindIdx) ? Color.White : Color.FromArgb(196, 212, 230);
            }
            vMark.Left = vKindIdx * 104;
            vMark.BringToFront();
        }

        void VideoDetect()
        {
            string yt = DlTools.YtDlp(baseDir);
            string ff = DlTools.Ffmpeg(baseDir);
            if (vDir.Text.Trim().Length == 0) vDir.Text = DlEngine.DefaultDir;
            if (!vBusy)
            {
                if (yt.Length == 0)
                    vMsg.Text = langEn
                        ? "yt-dlp not found: put it in 组件\\yt-dlp\\yt-dlp.exe"
                        : "没找到 yt-dlp：放到「组件\\yt-dlp\\yt-dlp.exe」，或加入 PATH。";
                else if (ff.Length == 0)
                    vMsg.Text = (langEn ? "yt-dlp ready, ffmpeg missing (single stream only): " : "yt-dlp 就绪；缺 ffmpeg，只能下单流画质：") + yt;
                else
                    vMsg.Text = (langEn ? "Ready · yt-dlp + ffmpeg found" : "就绪 · 已找到 yt-dlp 与 ffmpeg") + " · " + Path.GetFileName(yt);
            }
        }

        void DoVideo()
        {
            if (vBusy) { vMsg.Text = langEn ? "A job is already running." : "已有任务在跑，先点停止。"; return; }
            string url = vUrl.Text.Trim();
            if (url.Length < 10)
            {
                vMsg.Text = langEn ? "Paste a page link first." : "先粘贴视频页面地址。";
                return;
            }
            string dir = vDir.Text.Trim().Length > 0 ? vDir.Text.Trim() : DlEngine.DefaultDir;
            string kind = VKIND[Math.Max(0, Math.Min(VKIND.Length - 1, vKindIdx))];

            vLog.Text = "";
            vMsg.Text = langEn ? "Starting yt-dlp…" : "正在启动 yt-dlp…";
            vBusy = true;

            bool ok = DlVideo.Start(baseDir, url, dir, kind,
                delegate (string line) { LogLine(line); },
                delegate (bool good, string why)
                {
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            vBusy = false;
                            vMsg.Text = good
                                ? (langEn ? "Done." : "完成。") + " " + dir
                                : (langEn ? "Failed: " : "失败：") + (why.Length > 0 ? why : "yt-dlp");
                        });
                    }
                    catch { }
                });

            if (!ok)
            {
                vBusy = false;
                if (DlVideo.LastError == "no-ytdlp") VideoDetect();
                else vMsg.Text = (langEn ? "Cannot start: " : "启动失败：") + DlVideo.LastError;
            }
        }

        void LogLine(string line)
        {
            try
            {
                if (IsDisposed) return;
                BeginInvoke((Action)delegate
                {
                    if (vLog.TextLength > 40000) vLog.Text = "";
                    vLog.AppendText(line + "\r\n");
                    int pct = DlVideo.ParsePercent(line);
                    if (pct >= 0) vMsg.Text = (langEn ? "Downloading " : "下载中 ") + pct + "%";
                });
            }
            catch { }
        }

        // ---------------- 抓取页 ----------------
        void BuildGrabPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Grabber" : "网页抓取",
                langEn ? "Pull links out of a page, watch a feed, catch clipboard links." : "从页面抽链接、盯一个订阅、接住剪贴板里的链接。");
            gcfg = DlGrab.LoadCfg(baseDir);

            Sub(p, langEn ? "Page to scan" : "要扫描的页面", 0, head);
            gUrl = EnhanceUi.Box(0, head + 22, p.ClientSize.Width - 308, 30);
            gUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            gUrl.Text = "https://";
            p.Controls.Add(gUrl);

            Button grab = EnhanceUi.Btn(langEn ? "Scan page" : "抓取链接", EnhanceUi.SUB, p.ClientSize.Width - 296, head + 22, 280, 32);
            grab.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            grab.Click += delegate { GrabGo(); };
            p.Controls.Add(grab);

            gOut = new TextBox();
            gOut.Multiline = true;
            gOut.ScrollBars = ScrollBars.Vertical;
            gOut.WordWrap = false;
            gOut.BackColor = EnhanceUi.INPUT;
            gOut.ForeColor = Color.FromArgb(190, 205, 222);
            gOut.BorderStyle = BorderStyle.FixedSingle;
            gOut.Font = new Font("Consolas", 9F);
            gOut.Location = new Point(0, head + 62);
            gOut.Size = new Size(p.ClientSize.Width - 16, 132);
            gOut.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(gOut);

            int y = head + 202;
            Button gadd = EnhanceUi.Btn(langEn ? "Queue all" : "全部加入队列", EnhanceUi.CYAN, 0, y, 168, 36);
            gadd.Click += delegate { GrabAdd(); };
            p.Controls.Add(gadd);

            Button gclr = EnhanceUi.Btn(langEn ? "Clear" : "清空", EnhanceUi.SUB, 176, y, 88, 36);
            gclr.Click += delegate { gOut.Text = ""; gMsg.Text = ""; };
            p.Controls.Add(gclr);

            gMsg = new Label();
            gMsg.Text = "";
            gMsg.ForeColor = EnhanceUi.SUB;
            gMsg.AutoSize = false;
            gMsg.Location = new Point(276, y + 8);
            gMsg.Size = new Size(p.ClientSize.Width - 292, 22);
            gMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(gMsg);

            int y2 = y + 54;
            Sub(p, langEn ? "RSS / Atom feed" : "RSS / Atom 订阅地址", 0, y2);
            rUrl = EnhanceUi.Box(0, y2 + 22, p.ClientSize.Width - 308, 30);
            rUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            rUrl.Text = gcfg.RssUrl;
            p.Controls.Add(rUrl);

            Button rnow = EnhanceUi.Btn(langEn ? "Check now" : "立即检查", EnhanceUi.SUB, p.ClientSize.Width - 296, y2 + 22, 136, 32);
            rnow.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            rnow.Click += delegate { RssNow(); };
            p.Controls.Add(rnow);

            rOn = new CheckBox();
            rOn.Text = langEn ? "Auto" : "定时检查";
            rOn.ForeColor = EnhanceUi.TEXT;
            rOn.BackColor = Color.Transparent;
            rOn.AutoSize = true;
            rOn.Checked = gcfg.RssOn;
            rOn.Location = new Point(p.ClientSize.Width - 148, y2 + 28);
            rOn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            rOn.CheckedChanged += delegate { SaveGrabCfg(); };
            p.Controls.Add(rOn);

            y2 += 66;
            Sub(p, langEn ? "Every (minutes)" : "间隔（分钟）", 0, y2);
            rMin = Num(p, 0, y2 + 22, gcfg.RssMin, 5, 1440);
            rMin.ValueChanged += delegate { SaveGrabCfg(); };
            fMsg = new Label();
            fMsg.Text = "";
            fMsg.ForeColor = EnhanceUi.SUB;
            fMsg.AutoSize = false;
            fMsg.Location = new Point(96, y2 + 26);
            fMsg.Size = new Size(p.ClientSize.Width - 112, 22);
            fMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(fMsg);

            int y3 = y2 + 60;
            cOn = new CheckBox();
            cOn.Text = langEn ? "Watch clipboard links" : "监听剪贴板里的链接";
            cOn.ForeColor = EnhanceUi.TEXT;
            cOn.BackColor = Color.Transparent;
            cOn.AutoSize = true;
            cOn.Checked = gcfg.ClipOn;
            cOn.Location = new Point(0, y3);
            cOn.CheckedChanged += delegate { SaveGrabCfg(); };
            p.Controls.Add(cOn);

            cAuto = new CheckBox();
            cAuto.Text = langEn ? "Queue automatically" : "自动加入队列";
            cAuto.ForeColor = EnhanceUi.TEXT;
            cAuto.BackColor = Color.Transparent;
            cAuto.AutoSize = true;
            cAuto.Checked = gcfg.AutoQueue;
            cAuto.Location = new Point(230, y3);
            cAuto.CheckedChanged += delegate { SaveGrabCfg(); };
            p.Controls.Add(cAuto);

            kMsg = new Label();
            kMsg.Text = "";
            kMsg.ForeColor = EnhanceUi.SUB;
            kMsg.AutoSize = false;
            kMsg.Location = new Point(0, y3 + 28);
            kMsg.Size = new Size(p.ClientSize.Width - 16, 40);
            kMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(kMsg);

            // 浏览器接管：本地端口 + 令牌
            int y4 = y3 + 66;
            if (gcfg.HookToken == null || gcfg.HookToken.Trim().Length == 0)
            {
                gcfg.HookToken = Guid.NewGuid().ToString("N").Substring(0, 12);
                DlGrab.SaveCfg(baseDir, gcfg);
            }

            hOn = new CheckBox();
            hOn.Text = langEn ? "Accept links from browser (local port)" : "接受浏览器推送（本地端口）";
            hOn.ForeColor = EnhanceUi.TEXT;
            hOn.BackColor = Color.Transparent;
            hOn.AutoSize = true;
            hOn.Checked = gcfg.HookOn;
            hOn.Location = new Point(0, y4);
            hOn.CheckedChanged += delegate { HookApply(); };
            p.Controls.Add(hOn);

            hMsg = new Label();
            hMsg.Text = "";
            hMsg.ForeColor = EnhanceUi.SUB;
            hMsg.AutoSize = false;
            hMsg.Location = new Point(0, y4 + 26);
            hMsg.Size = new Size(p.ClientSize.Width - 16, 20);
            hMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(hMsg);

            Button bm = EnhanceUi.Btn(langEn ? "Copy bookmarklet" : "复制书签脚本", EnhanceUi.SUB, 0, y4 + 46, 150, 32);
            bm.Click += delegate
            {
                if (!DlHook.Running) { hMsg.Text = langEn ? "Turn the switch on first." : "先勾上开关。"; return; }
                try { Clipboard.SetText(DlHook.Bookmarklet()); hMsg.Text = langEn ? "Bookmarklet copied." : "书签脚本已复制，存到书签栏即可。"; }
                catch { }
            };
            p.Controls.Add(bm);

            Button cp = EnhanceUi.Btn(langEn ? "Copy add URL" : "复制添加地址", EnhanceUi.SUB, 158, y4 + 46, 150, 32);
            cp.Click += delegate
            {
                if (!DlHook.Running) { hMsg.Text = langEn ? "Turn the switch on first." : "先勾上开关。"; return; }
                try { Clipboard.SetText(DlHook.AddUrl("https://example.com/file.zip")); hMsg.Text = langEn ? "Add URL copied (url= is the link)." : "地址已复制（url= 后面换成目标链接）。"; }
                catch { }
            };
            p.Controls.Add(cp);

            if (gcfg.HookOn) HookApply();
        }

        void HookApply()
        {
            if (hOn == null) return;
            if (hOn.Checked)
            {
                bool ok = DlHook.Start(gcfg.HookPort, gcfg.HookToken);
                if (!ok)
                {
                    hMsg.Text = (langEn ? "Cannot listen: " : "启动失败：") + DlHook.Err;
                    return;
                }
                gcfg.HookPort = DlHook.Port;
                hMsg.Text = string.Format(langEn ? "Listening on 127.0.0.1:{0} (token protected)" : "正在监听 127.0.0.1:{0}（令牌校验）", DlHook.Port);
            }
            else
            {
                DlHook.Stop();
                hMsg.Text = "";
            }
            gcfg.HookOn = hOn.Checked;
            DlGrab.SaveCfg(baseDir, gcfg);
        }

        void SaveGrabCfg()
        {
            if (gcfg == null || rUrl == null) return;
            gcfg.RssUrl = rUrl.Text.Trim();
            gcfg.RssOn = rOn.Checked;
            gcfg.RssMin = (int)rMin.Value;
            gcfg.ClipOn = cOn.Checked;
            gcfg.AutoQueue = cAuto.Checked;
            DlGrab.SaveCfg(baseDir, gcfg);
        }

        void GrabGo()
        {
            string url = gUrl.Text.Trim();
            if (url.Length < 10) { gMsg.Text = langEn ? "Fill a page link first." : "先填页面地址。"; return; }
            gMsg.Text = langEn ? "Scanning…" : "抓取中…";

            ThreadPool.QueueUserWorkItem(delegate
            {
                string html = DlGrab.Fetch(url, 20000);
                string err = DlGrab.Err;
                List<string> ls = html.Length > 0 ? DlGrab.Links(url, html) : new List<string>();
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (html.Length == 0) { gMsg.Text = (langEn ? "Fetch failed: " : "抓取失败：") + err; return; }
                        StringBuilder sb = new StringBuilder();
                        for (int i = 0; i < ls.Count; i++) sb.AppendLine(ls[i]);
                        gOut.Text = sb.ToString();
                        gMsg.Text = string.Format(langEn ? "{0} link(s) found." : "抓到 {0} 条链接。", ls.Count);
                    });
                }
                catch { }
            });
        }

        void GrabAdd()
        {
            string[] lines = gOut.Text.Replace("\r", "\n").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int n = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i].Trim();
                if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                DlEngine.Add(s, DlEngine.DefaultDir, DlEngine.DefaultConn, gUrl.Text.Trim(), "", "");
                n++;
            }
            if (n == 0) { gMsg.Text = langEn ? "Nothing to queue." : "没有可入队的链接。"; return; }
            DlEngine.Save();
            DlEngine.StartAll();
            gMsg.Text = string.Format(langEn ? "Queued {0} link(s)." : "已加入 {0} 条，开始下载。", n);
        }

        void RssNow()
        {
            string feed = rUrl.Text.Trim();
            if (feed.Length < 10) { fMsg.Text = langEn ? "Fill a feed address first." : "先填订阅地址。"; return; }
            fMsg.Text = langEn ? "Checking…" : "检查中…";
            gLastRss = DateTime.Now;
            SaveGrabCfg();

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<string> all = DlGrab.Rss(feed);
                string err = DlGrab.Err;
                int add = 0;
                if (all.Count > 0)
                {
                    HashSet<string> seen = DlGrab.LoadSeen(baseDir);
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (seen.Contains(all[i])) continue;
                        seen.Add(all[i]);
                        DlEngine.Add(all[i], DlEngine.DefaultDir, DlEngine.DefaultConn, "", "", "");
                        add++;
                    }
                    DlGrab.SaveSeen(baseDir, seen);
                    if (add > 0) { DlEngine.Save(); DlEngine.StartAll(); }
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (all.Count == 0) { fMsg.Text = err.Length > 0 ? err : (langEn ? "No items." : "没有条目。"); return; }
                        fMsg.Text = string.Format(langEn ? "{0} item(s), {1} new queued." : "订阅共 {0} 条，新增 {1} 条已入队。", all.Count, add);
                    });
                }
                catch { }
            });
        }

        void GrabTick()
        {
            gTick++;
            if (gcfg == null) return;

            if (gcfg.RssOn && rUrl != null)
            {
                int mins = rMin == null ? 30 : (int)rMin.Value;
                if (mins < 5) mins = 5;
                if (gLastRss == DateTime.MinValue) gLastRss = DateTime.Now;
                if ((DateTime.Now - gLastRss).TotalMinutes >= mins && rUrl.Text.Trim().Length > 10) RssNow();
            }

            if (cOn != null && cOn.Checked && gTick % 3 == 0)
            {
                string t = "";
                try { if (Clipboard.ContainsText()) t = Clipboard.GetText().Trim(); } catch { }
                if (t.Length > 10 && t != gLast && t.IndexOf('\n') < 0)
                {
                    gLast = t;
                    bool isUrl = t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                    if (isUrl)
                    {
                        if (cAuto != null && cAuto.Checked)
                        {
                            DlEngine.Add(t, DlEngine.DefaultDir, DlEngine.DefaultConn, "", "", "");
                            DlEngine.Save();
                            DlEngine.StartAll();
                            kMsg.Text = (langEn ? "Queued from clipboard: " : "已从剪贴板入队：") + t;
                        }
                        else kMsg.Text = (langEn ? "Clipboard link (not queued): " : "剪贴板有链接（未自动入队）：") + t;
                    }
                }
            }
        }

        // ---------------- BT 页 ----------------
        void BuildBtPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "BitTorrent" : "BT 下载",
                langEn ? "Magnet links or .torrent files, one per line. Starts right away."
                       : "磁力链接或 .torrent 文件，一行一个；加完自动开始。");

            Sub(p, langEn ? "Magnet / .torrent" : "磁力链接 / 种子文件", 0, head);
            bSpec = new TextBox();
            bSpec.Multiline = true;
            bSpec.ScrollBars = ScrollBars.Vertical;
            bSpec.BackColor = EnhanceUi.INPUT;
            bSpec.ForeColor = EnhanceUi.TEXT;
            bSpec.BorderStyle = BorderStyle.FixedSingle;
            bSpec.Font = new Font("Consolas", 9F);
            bSpec.Location = new Point(0, head + 22);
            bSpec.Size = new Size(p.ClientSize.Width - 16, 74);
            bSpec.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            EnhanceUi.Tip(bSpec, langEn ? "magnet:?xt=urn:btih:... or D:\\path\\file.torrent" : "magnet:?xt=urn:btih:... 或 D:\\路径\\文件.torrent");
            p.Controls.Add(bSpec);

            int y = head + 106;
            Sub(p, langEn ? "Save to" : "保存目录", 0, y);
            bDir = EnhanceUi.Box(0, y + 22, p.ClientSize.Width - 308, 30);
            bDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            bDir.Text = DlEngine.DefaultDir;
            p.Controls.Add(bDir);

            Button pick = EnhanceUi.Btn(langEn ? "Choose folder" : "选目录", EnhanceUi.SUB, p.ClientSize.Width - 296, y + 22, 280, 32);
            pick.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pick.Click += delegate
            {
                using (FolderBrowserDialog fd = new FolderBrowserDialog())
                {
                    fd.Description = langEn ? "Save to" : "选择保存目录";
                    if (fd.ShowDialog(this) == DialogResult.OK) bDir.Text = fd.SelectedPath;
                }
            };
            p.Controls.Add(pick);

            y += 68;
            Button add = EnhanceUi.Btn(langEn ? "Add & start" : "添加并开始", EnhanceUi.CYAN, 0, y, 168, 36);
            add.Click += delegate { BtAdd(); };
            p.Controls.Add(add);

            Button start = EnhanceUi.Btn(langEn ? "Resume" : "继续", EnhanceUi.SUB, 176, y, 88, 36);
            start.Click += delegate { BtAct(0); };
            p.Controls.Add(start);

            Button pause = EnhanceUi.Btn(langEn ? "Pause" : "暂停", EnhanceUi.SUB, 272, y, 88, 36);
            pause.Click += delegate { BtAct(1); };
            p.Controls.Add(pause);

            Button del = EnhanceUi.Btn(langEn ? "Remove" : "移除", EnhanceUi.SUB, 368, y, 88, 36);
            del.Click += delegate { BtAct(2); };
            p.Controls.Add(del);

            bMsg = new Label();
            bMsg.Text = "";
            bMsg.ForeColor = EnhanceUi.SUB;
            bMsg.AutoSize = false;
            bMsg.Location = new Point(470, y + 8);
            bMsg.Size = new Size(p.ClientSize.Width - 486, 22);
            bMsg.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            p.Controls.Add(bMsg);

            bList = EnhanceUi.List(
                new string[] { langEn ? "Name" : "名称", langEn ? "Size" : "大小", langEn ? "Progress" : "进度",
                               langEn ? "Speed" : "速度", langEn ? "Peers" : "连接", langEn ? "State" : "状态" },
                new int[] { 306, 92, 82, 96, 92, 108 },
                0, y + 46, p.ClientSize.Width - 16, p.ClientSize.Height - y - 46);
            bList.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            bList.FullRowSelect = true;
            p.Controls.Add(bList);

            // 恢复上次的磁力清单（以暂停态加入，避免一开窗就抢带宽）
            bSpecs = DlBt.LoadList(baseDir);
            if (bSpecs.Count > 0 && DlBt.Init(baseDir))
            {
                for (int i = 0; i < bSpecs.Count; i++)
                    DlBt.Add(baseDir, bSpecs[i][0], bSpecs[i].Length > 1 && bSpecs[i][1].Length > 0 ? bSpecs[i][1] : DlEngine.DefaultDir, false);
            }
        }

        void BtAdd()
        {
            string[] lines = bSpec.Text.Replace("\r", "\n").Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int ok = 0; string lastErr = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string spec = lines[i].Trim();
                if (spec.Length < 8) continue;
                TorrentManager tm = DlBt.Add(baseDir, spec, bDir.Text.Trim(), true);
                if (tm == null) { lastErr = DlBt.Err; continue; }
                ok++;
                bSpecs.Add(new string[] { spec, bDir.Text.Trim() });
            }
            if (ok > 0) DlBt.SaveList(baseDir, bSpecs);
            bMsg.Text = ok > 0
                ? string.Format(langEn ? "Added {0} torrent(s)." : "已添加 {0} 个任务。", ok)
                : ((langEn ? "Failed: " : "添加失败：") + lastErr);
            bSpec.Text = "";
            BtRefresh();
        }

        void BtAct(int kind)
        {
            if (bList == null || bList.SelectedItems.Count == 0)
            {
                bMsg.Text = langEn ? "Select a row first." : "先选中一行。";
                return;
            }
            TorrentManager tm = bList.SelectedItems[0].Tag as TorrentManager;
            if (tm == null) return;

            if (kind == 0) { DlBt.Start(tm); bMsg.Text = langEn ? "Resumed." : "已继续。"; }
            else if (kind == 1) { DlBt.Pause(tm); bMsg.Text = langEn ? "Paused." : "已暂停。"; }
            else
            {
                int idx = DlBt.Items().IndexOf(tm);
                DlBt.Remove(tm);
                if (idx >= 0 && idx < bSpecs.Count) bSpecs.RemoveAt(idx);
                DlBt.SaveList(baseDir, bSpecs);
                bMsg.Text = langEn ? "Removed (files kept)." : "已移除（文件保留）。";
            }
            BtRefresh();
        }

        void BtRefresh()
        {
            if (bList == null || bList.IsDisposed) return;
            List<TorrentManager> items = DlBt.Items();

            if (bList.Items.Count != items.Count)
            {
                bList.BeginUpdate();
                bList.Items.Clear();
                for (int i = 0; i < items.Count; i++)
                {
                    ListViewItem row = new ListViewItem(NameOf(items[i]));
                    row.SubItems.Add("");
                    row.SubItems.Add("");
                    row.SubItems.Add("");
                    row.SubItems.Add("");
                    row.SubItems.Add("");
                    row.Tag = items[i];
                    bList.Items.Add(row);
                }
                bList.EndUpdate();
                return;
            }

            for (int i = 0; i < items.Count && i < bList.Items.Count; i++)
            {
                TorrentManager tm = items[i];
                ListViewItem row = bList.Items[i];
                row.Tag = tm;
                string name = NameOf(tm);
                if (row.Text != name) row.Text = name;

                string size = tm.Size > 0 ? DlKit.FormatSize(tm.Size) : (langEn ? "unknown" : "未知");
                string prog = (tm.HasMetadata || tm.Size > 0) ? string.Format("{0:0.0}%", tm.Progress * 100) : "—";
                long sp = 0;
                int peers = 0;
                string st = "";
                try { sp = tm.Monitor.DownloadSpeed; } catch { }
                try { peers = tm.Peers.Leechs + tm.Peers.Seeds; } catch { }
                try { st = DlBt.StateText(tm.State); } catch { }
                string rate = sp > 0 ? DlKit.FormatSize(sp) + "/s" : "—";

                SetSub(row, 1, size);
                SetSub(row, 2, prog);
                SetSub(row, 3, rate);
                SetSub(row, 4, peers.ToString());
                SetSub(row, 5, st);
            }
        }

        static void SetSub(ListViewItem row, int idx, string text)
        {
            if (row.SubItems.Count <= idx) return;
            if (row.SubItems[idx].Text != text) row.SubItems[idx].Text = text;
        }

        static string NameOf(TorrentManager tm)
        {
            try
            {
                if (tm.Torrent != null && !string.IsNullOrEmpty(tm.Torrent.Name)) return tm.Torrent.Name;
                if (tm.MagnetLink != null && !string.IsNullOrEmpty(tm.MagnetLink.Name)) return tm.MagnetLink.Name;
                if (tm.InfoHash != null) return tm.InfoHash.ToHex().Substring(0, 8) + "…";
            }
            catch { }
            return "…";
        }

        // ---------------- 队列页 ----------------
        void BuildQueuePage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Queue & schedule" : "队列与计划",
                langEn ? "Concurrency, speed limit and a time window for unattended runs." : "并发、限速与无人值守时间窗。");

            int y = head;
            Label l1 = Sub(p, langEn ? "Tasks at once" : "同时下载任务数", 0, y);
            qTasks = Num(p, 0, y + 22, DlEngine.MaxTasks, 1, 16);
            Label l2 = Sub(p, langEn ? "Connections per task" : "每任务连接数", 96, y);
            qConn = Num(p, 96, y + 22, DlEngine.DefaultConn, 1, 32);
            Label l3 = Sub(p, langEn ? "Speed limit KB/s (0 = off)" : "全局限速 KB/s（0 不限）", 192, y);
            qSpeed = Num(p, 192, y + 22, DlRate.LimitKB, 0, 1048576);
            qSpeed.Increment = 256; qSpeed.Width = 100;

            y += 82;
            qSched = new CheckBox();
            qSched.Text = langEn ? "Only download inside a time window" : "只在时间窗内下载（计划任务）";
            qSched.ForeColor = EnhanceUi.TEXT;
            qSched.BackColor = Color.Transparent;
            qSched.Location = new Point(0, y);
            qSched.AutoSize = true;
            qSched.Checked = DlEngine.ScheduleOn;
            p.Controls.Add(qSched);

            y += 40;
            Label l4 = Sub(p, langEn ? "From" : "开始", 0, y);
            qStart = EnhanceUi.Box(0, y + 22, 84, 28);
            qStart.Text = DlEngine.StartAt;
            p.Controls.Add(qStart);
            Label l5 = Sub(p, langEn ? "To" : "到", 100, y);
            qStop = EnhanceUi.Box(100, y + 22, 84, 28);
            qStop.Text = DlEngine.StopAt;
            p.Controls.Add(qStop);
            Label l6 = new Label();
            l6.Text = "HH:mm";
            l6.ForeColor = EnhanceUi.SUB;
            l6.Location = new Point(194, y + 26);
            l6.AutoSize = true;
            p.Controls.Add(l6);

            y += 76;
            Button save = EnhanceUi.Btn(langEn ? "Save" : "保存设置", EnhanceUi.CYAN, 0, y, 132, 38);
            save.Click += delegate
            {
                DlEngine.MaxTasks = (int)qTasks.Value;
                DlEngine.DefaultConn = (int)qConn.Value;
                DlRate.LimitKB = (int)qSpeed.Value;
                DlRate.Reset();
                DlEngine.ScheduleOn = qSched.Checked;
                if (ValidHm(qStart.Text)) DlEngine.StartAt = qStart.Text.Trim();
                if (ValidHm(qStop.Text)) DlEngine.StopAt = qStop.Text.Trim();
                DlEngine.SaveCfg();
                qMsg.Text = langEn ? "Saved." : "已保存，立即生效。";
            };
            p.Controls.Add(save);

            Button all = EnhanceUi.Btn(langEn ? "Start all" : "全部开始", EnhanceUi.BLUE, 144, y, 116, 38);
            all.Click += delegate { DlEngine.StartAll(); };
            p.Controls.Add(all);

            Button pz = EnhanceUi.Btn(langEn ? "Pause all" : "全部暂停", EnhanceUi.WARN, 272, y, 116, 38);
            pz.Click += delegate { DlEngine.PauseAll(); };
            p.Controls.Add(pz);

            Button cl = EnhanceUi.Btn(langEn ? "Clear done" : "清空已完成", EnhanceUi.SUB, 400, y, 124, 38);
            cl.Click += delegate { DlEngine.ClearDone(); };
            p.Controls.Add(cl);

            int y2 = y + 82;
            Button exp = EnhanceUi.Btn(langEn ? "Export list" : "导出清单", EnhanceUi.SUB, 0, y2, 132, 34);
            exp.Click += delegate { QueueExport(); };
            p.Controls.Add(exp);

            Button imp = EnhanceUi.Btn(langEn ? "Import links" : "导入链接", EnhanceUi.SUB, 140, y2, 132, 34);
            imp.Click += delegate { QueueImport(); };
            p.Controls.Add(imp);

            Label tip = new Label();
            tip.Text = langEn ? "Export writes every link to a .txt; import reads one link per line."
                              : "导出把现有链接写成 txt；导入按一行一个链接入队。";
            tip.ForeColor = EnhanceUi.SUB;
            tip.AutoSize = true;
            tip.Location = new Point(284, y2 + 9);
            p.Controls.Add(tip);

            qMsg = new Label();
            qMsg.Text = "";
            qMsg.ForeColor = EnhanceUi.SUB;
            qMsg.AutoSize = false;
            qMsg.Location = new Point(0, y + 50);
            qMsg.Size = new Size(p.ClientSize.Width - 20, 22);
            p.Controls.Add(qMsg);

            Label note = EnhanceUi.Note(langEn
                ? "Files are written as <name>.mtbpart and renamed when done. Closing the window keeps tasks; unfinished ones resume where they stopped."
                : "未完成文件写成「文件名.mtbpart」，完成后自动改名；关窗不丢任务，下次接着下。", 0, y + 126, p.ClientSize.Width - 24, 60);
            p.Controls.Add(note);
        }

        // ---------------- 规则页 ----------------
        void QueueExport()
        {
            List<string> lines = new List<string>();
            lock (DlEngine.Gate)
            {
                for (int i = 0; i < DlEngine.Tasks.Count; i++) lines.Add(DlEngine.Tasks[i].Url);
            }
            if (lines.Count == 0) { qMsg.Text = langEn ? "Nothing to export." : "没有任务可导出。"; return; }
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = langEn ? "Export task list" : "导出任务清单";
                sd.Filter = "*.txt|*.txt";
                sd.FileName = "下载清单.txt";
                if (sd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllLines(sd.FileName, lines.ToArray(), Encoding.UTF8);
                    qMsg.Text = string.Format(langEn ? "Exported {0} link(s)." : "已导出 {0} 条链接。", lines.Count);
                }
                catch (Exception ex) { qMsg.Text = (langEn ? "Export failed: " : "导出失败：") + ex.Message; }
            }
        }

        void QueueImport()
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = langEn ? "Import links" : "导入链接清单";
                od.Filter = "*.txt|*.txt|*.*|*.*";
                if (od.ShowDialog(this) != DialogResult.OK) return;
                int n = 0;
                try
                {
                    string[] lines = File.ReadAllLines(od.FileName, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string s = lines[i].Trim();
                        if (s.Length < 9) continue;
                        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                        DlEngine.Add(s, DlEngine.DefaultDir, DlEngine.DefaultConn, "", "", "");
                        n++;
                    }
                }
                catch (Exception ex) { qMsg.Text = (langEn ? "Import failed: " : "导入失败：") + ex.Message; return; }
                if (n == 0) { qMsg.Text = langEn ? "No link found in the file." : "文件里没有可用的链接。"; return; }
                DlEngine.Save();
                DlEngine.StartAll();
                qMsg.Text = string.Format(langEn ? "Imported {0} link(s)." : "已导入 {0} 条链接并开始下载。", n);
            }
        }

        void BuildRulePage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Site rules" : "站点规则",
                langEn ? "Per-host headers and connection count. Applied when a link is added." : "按域名预置请求头与连接数，添加链接时自动套用。");

            rList = EnhanceUi.List(
                new string[] { "域名", "UA", "Referer", "Cookie", "代理", "连接" },
                new int[] { 180, 220, 200, 160, 140, 66 },
                0, head, p.ClientSize.Width - 8, 210);
            rList.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            rList.SelectedIndexChanged += delegate { FillRule(); };
            p.Controls.Add(rList);

            int y = head + 226;
            rHost = Field(p, langEn ? "Host" : "域名", 0, y, 180);
            rRef = Field(p, "Referer", 196, y, 200);
            rCookie = Field(p, "Cookie", 412, y, 200);
            rProxy = Field(p, langEn ? "Proxy" : "代理", 0, y + 66, 180);
            rUa = Field(p, "User-Agent", 196, y + 66, 200);
            Label lc = Sub(p, langEn ? "Conn" : "连接数", 412, y + 66);
            rConn = Num(p, 412, y + 88, 8, 1, 32);

            Button add = EnhanceUi.Btn(langEn ? "Add / update" : "新增 / 更新", EnhanceUi.CYAN, 512, y + 88, 130, 34);
            add.Click += delegate { SaveRule(); };
            p.Controls.Add(add);

            Button del = EnhanceUi.Btn(langEn ? "Delete" : "删除选中", EnhanceUi.RED, 650, y + 88, 116, 34);
            del.Click += delegate
            {
                if (rList.SelectedItems.Count == 0) return;
                string host = Convert.ToString(rList.SelectedItems[0].Text);
                for (int i = DlKit.Rules.Count - 1; i >= 0; i--) if (DlKit.Rules[i].Host == host) DlKit.Rules.RemoveAt(i);
                DlKit.SaveRules(); ReloadRules();
                rMsg.Text = langEn ? "Deleted." : "已删除：" + host;
            };
            p.Controls.Add(del);

            rMsg = new Label();
            rMsg.Text = "";
            rMsg.ForeColor = EnhanceUi.SUB;
            rMsg.AutoSize = false;
            rMsg.Location = new Point(0, y + 132);
            rMsg.Size = new Size(p.ClientSize.Width - 20, 22);
            p.Controls.Add(rMsg);
        }

        TextBox Field(Panel p, string label, int x, int y, int w)
        {
            Sub(p, label, x, y);
            TextBox b = EnhanceUi.Box(x, y + 22, w, 28);
            p.Controls.Add(b);
            return b;
        }

        void ReloadRules()
        {
            if (rList == null) return;
            rList.BeginUpdate();
            rList.Items.Clear();
            for (int i = 0; i < DlKit.Rules.Count; i++)
            {
                DlKit.Rule r = DlKit.Rules[i];
                ListViewItem it = new ListViewItem(r.Host);
                it.SubItems.Add(r.Ua);
                it.SubItems.Add(r.Referer);
                it.SubItems.Add(r.Cookie);
                it.SubItems.Add(r.Proxy);
                it.SubItems.Add(r.Conn.ToString());
                rList.Items.Add(it);
            }
            rList.EndUpdate();
        }

        void FillRule()
        {
            if (rList.SelectedItems.Count == 0) return;
            ListViewItem it = rList.SelectedItems[0];
            rHost.Text = it.Text;
            rUa.Text = it.SubItems[1].Text;
            rRef.Text = it.SubItems[2].Text;
            rCookie.Text = it.SubItems[3].Text;
            rProxy.Text = it.SubItems[4].Text;
            int c; if (int.TryParse(it.SubItems[5].Text, out c) && c >= 1 && c <= 32) rConn.Value = c;
        }

        void SaveRule()
        {
            string host = rHost.Text.Trim();
            if (host.Length == 0) { rMsg.Text = langEn ? "Host is required." : "域名不能为空。"; return; }
            DlKit.Rule r = null;
            for (int i = 0; i < DlKit.Rules.Count; i++) if (string.Equals(DlKit.Rules[i].Host, host, StringComparison.OrdinalIgnoreCase)) { r = DlKit.Rules[i]; break; }
            if (r == null) { r = new DlKit.Rule(); r.Host = host; DlKit.Rules.Add(r); }
            r.Ua = rUa.Text.Trim();
            r.Referer = rRef.Text.Trim();
            r.Cookie = rCookie.Text.Trim();
            r.Proxy = rProxy.Text.Trim();
            r.Conn = (int)rConn.Value;
            DlKit.SaveRules();
            ReloadRules();
            rMsg.Text = langEn ? "Saved: " + host : "已保存规则：" + host;
        }

        // ---------------- 设置页 ----------------
        void BuildOptionPage(Panel p)
        {
            int head = PageTitle(p, langEn ? "Options" : "设置",
                langEn ? "Where downloads go, and what the app does around them." : "下载放哪里，以及周边行为。");

            Sub(p, langEn ? "Default folder" : "默认保存目录", 0, head);
            sDir = EnhanceUi.Box(0, head + 22, p.ClientSize.Width - 300, 30);
            sDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            sDir.Text = DlEngine.DefaultDir;
            p.Controls.Add(sDir);

            Button pick = EnhanceUi.Btn(langEn ? "Browse" : "浏览", EnhanceUi.SUB, p.ClientSize.Width - 288, head + 22, 130, 30);
            pick.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pick.Click += delegate
            {
                using (FolderBrowserDialog fd = new FolderBrowserDialog())
                {
                    fd.Description = langEn ? "Default folder" : "默认保存目录";
                    if (fd.ShowDialog(this) == DialogResult.OK) sDir.Text = fd.SelectedPath;
                }
            };
            p.Controls.Add(pick);

            Button save = EnhanceUi.Btn(langEn ? "Save" : "保存", EnhanceUi.CYAN, p.ClientSize.Width - 138, head + 22, 130, 30);
            save.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            save.Click += delegate
            {
                string d = sDir.Text.Trim();
                if (d.Length == 0) { sMsg.Text = langEn ? "Folder is empty." : "目录不能为空。"; return; }
                try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); } catch (Exception ex) { sMsg.Text = ex.Message; return; }
                DlEngine.DefaultDir = d; DlEngine.SaveCfg();
                sMsg.Text = langEn ? "Saved." : "已保存。";
            };
            p.Controls.Add(save);

            int y = head + 76;
            Button open = EnhanceUi.Btn(langEn ? "Open folder" : "打开下载目录", EnhanceUi.BLUE, 0, y, 150, 36);
            open.Click += delegate
            {
                try
                {
                    string d = DlEngine.DefaultDir;
                    if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + d + "\"") { UseShellExecute = true });
                }
                catch (Exception ex) { sMsg.Text = ex.Message; }
            };
            p.Controls.Add(open);

            sMsg = new Label();
            sMsg.Text = "";
            sMsg.ForeColor = EnhanceUi.SUB;
            sMsg.AutoSize = false;
            sMsg.Location = new Point(0, y + 48);
            sMsg.Size = new Size(p.ClientSize.Width - 20, 22);
            p.Controls.Add(sMsg);

            string note = langEn
                ? "Data lives in <program folder>\\下载: 任务.json, 下载设置.json, 站点规则.json.\nUnfinished files: <name>.mtbpart (+ .mtbid.mtbmeta).\nFront end: Ctrl+K → type \"download\"."
                : "数据在 <程序目录>\\下载：任务.json、下载设置.json、站点规则.json。\n未完成文件为「文件名.mtbpart」（同目录 .mtbid.mtbmeta 记录分段）。\n入口：Ctrl+K 输入「下载」。";
            Label n = EnhanceUi.Note(note, 0, y + 82, p.ClientSize.Width - 24, 110);
            p.Controls.Add(n);
        }

        // ---------------- 公共小件 ----------------
        int PageTitle(Panel p, string title, string sub)
        {
            Label t = new Label();
            t.Text = title;
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold);
            t.BackColor = Color.Transparent;
            t.Location = new Point(0, 0);
            t.AutoSize = true;
            p.Controls.Add(t);

            Label s = new Label();
            s.Text = sub;
            s.ForeColor = EnhanceUi.SUB;
            s.Font = new Font("Microsoft YaHei UI", 8.5F);
            s.BackColor = Color.Transparent;
            s.Location = new Point(1, 32);
            s.AutoSize = true;
            p.Controls.Add(s);
            return 60;
        }

        Label Sub(Panel p, string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = EnhanceUi.SUB;
            l.BackColor = Color.Transparent;
            l.Location = new Point(x, y);
            l.AutoSize = true;
            p.Controls.Add(l);
            return l;
        }

        NumericUpDown Num(Panel p, int x, int y, int val, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, val));
            n.Location = new Point(x, y);
            n.Width = 78;
            n.BackColor = EnhanceUi.INPUT;
            n.ForeColor = EnhanceUi.TEXT;
            n.BorderStyle = BorderStyle.FixedSingle;
            p.Controls.Add(n);
            return n;
        }

        static bool ValidHm(string s)
        {
            try
            {
                string[] a = s.Trim().Split(':');
                if (a.Length != 2) return false;
                int h = int.Parse(a[0]); int m = int.Parse(a[1]);
                return h >= 0 && h < 24 && m >= 0 && m < 60;
            }
            catch { return false; }
        }

        // ---------------- 任务操作 ----------------
        const int START = 0, PAUSE = 1;

        DlKit.Task Sel()
        {
            if (lv == null || lv.SelectedItems.Count == 0) return null;
            return DlEngine.Find(Convert.ToString(lv.SelectedItems[0].Tag));
        }

        void Act(int what)
        {
            DlKit.Task t = Sel();
            if (t == null) return;
            if (what == START) DlEngine.Start(t.Id);
            else DlEngine.Pause(t.Id);
            Refresh2();
        }

        void Del()
        {
            DlKit.Task t = Sel();
            if (t == null) return;
            bool del = false;
            if (t.State != DlKit.ST_DONE)
            {
                del = MessageBox.Show(this, langEn ? "Also delete the partial file?" : "同时删除未完成的临时文件吗？",
                    langEn ? "Delete" : "删除任务", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            }
            DlEngine.Remove(t.Id, del);
            Refresh2();
        }

        void OpenItem()
        {
            DlKit.Task t = Sel();
            if (t == null) return;
            try
            {
                string f = Path.Combine(t.Dir, t.Name);
                if (File.Exists(f)) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });
                else OpenDirOf(t);
            }
            catch { }
        }

        void OpenDirOf(DlKit.Task t)
        {
            try
            {
                string d = Directory.Exists(t.Dir) ? t.Dir : baseDir;
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + d + "\"") { UseShellExecute = true });
            }
            catch { }
        }

        void OpenDir()
        {
            DlKit.Task t = Sel();
            if (t != null) OpenDirOf(t);
            else
            {
                try
                {
                    string d = DlEngine.DefaultDir;
                    if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + d + "\"") { UseShellExecute = true });
                }
                catch { }
            }
        }

        void ShowMenu(Point pt)
        {
            DlKit.Task t = Sel();
            if (t == null) return;
            ContextMenuStrip m = new ContextMenuStrip();
            m.Items.Add(langEn ? "Start" : "立即开始", null, delegate { DlEngine.Start(t.Id); });
            m.Items.Add(langEn ? "Pause" : "暂停", null, delegate { DlEngine.Pause(t.Id); });
            m.Items.Add(langEn ? "Redownload" : "重新下载", null, delegate
            {
                try
                {
                    string part = Path.Combine(t.Dir, t.Name) + ".mtbpart";
                    if (File.Exists(part)) File.Delete(part);
                    t.Segs.Clear(); t.Size = -1; t.Error = ""; t.StopFlag = false;
                    DlEngine.Start(t.Id);
                }
                catch { }
            });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(langEn ? "Copy link" : "复制链接", null, delegate { try { Clipboard.SetText(t.Url); } catch { } });
            m.Items.Add(langEn ? "Open file" : "打开文件", null, delegate { OpenItem(); });
            m.Items.Add(langEn ? "Open folder" : "打开所在目录", null, delegate { OpenDirOf(t); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(langEn ? "Delete" : "删除任务", null, delegate { DlEngine.Remove(t.Id, false); Refresh2(); });
            m.Items.Add(langEn ? "Delete + file" : "删除任务和临时文件", null, delegate { DlEngine.Remove(t.Id, true); Refresh2(); });
            m.Show(lv, pt);
        }

        void Refresh2()
        {
            if (lv == null) return;
            List<DlKit.Task> ts;
            lock (DlEngine.Gate) ts = new List<DlKit.Task>(DlEngine.Tasks);

            string keep = lv.SelectedItems.Count > 0 ? Convert.ToString(lv.SelectedItems[0].Tag) : "";
            if (lv.Items.Count != ts.Count)
            {
                lv.BeginUpdate();
                lv.Items.Clear();
                for (int i = 0; i < ts.Count; i++)
                {
                    ListViewItem it = new ListViewItem("");
                    it.Tag = ts[i].Id;
                    lv.Items.Add(it);
                }
                lv.EndUpdate();
            }
            lv.BeginUpdate();
            for (int i = 0; i < ts.Count && i < lv.Items.Count; i++)
            {
                DlKit.Task t = ts[i];
                ListViewItem it = lv.Items[i];
                if (Convert.ToString(it.Tag) != t.Id) it.Tag = t.Id;
                it.Text = t.Name;
                while (it.SubItems.Count < 7) it.SubItems.Add("");
                it.SubItems[1].Text = DlKit.FormatSize(t.Size);
                it.SubItems[2].Text = t.Size > 0 ? t.Percent.ToString("0.0") + "%" : DlKit.FormatSize(t.Done);
                it.SubItems[3].Text = DlKit.FormatSpeed(t.Bps);
                it.SubItems[4].Text = DlKit.FormatEta(t.Eta);
                it.SubItems[5].Text = DlKit.StateText(t.State) + (t.State == DlKit.ST_ERR && t.Error.Length > 0 ? "：" + Trim(t.Error, 30) : "");
                it.SubItems[6].Text = t.Dir;
                if (keep == t.Id) it.Selected = true;
            }
            lv.EndUpdate();
        }

        static string Trim(string s, int n)
        {
            if (s == null) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }
    }

    /// <summary>左侧导航项：圆角字牌 + 标题，选中态左侧亮条。</summary>
    class DlNavItem : Panel
    {
        public int Index;
        public string Chip = "";
        bool hover, active;

        public DlNavItem()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            MouseEnter += delegate { hover = true; Invalidate(); };
            MouseLeave += delegate { hover = false; Invalidate(); };
        }

        public bool Active
        {
            get { return active; }
            set { active = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color head = EnhanceUi.HEAD;
            Color accent = EnhanceUi.CYAN;

            if (active)
            {
                using (SolidBrush b = new SolidBrush(UiKit.AA(26, accent.R, accent.G, accent.B)))
                    g.FillRectangle(b, 0, 0, Width, Height);
                using (SolidBrush b = new SolidBrush(accent))
                    g.FillRectangle(b, 0, 6, 3, Height - 12);
            }
            else if (hover)
            {
                using (SolidBrush b = new SolidBrush(UiKit.AA(16, 255, 255, 255)))
                    g.FillRectangle(b, 0, 0, Width, Height);
            }

            Rectangle chip = new Rectangle(20, (Height - 28) / 2, 28, 28);
            using (GraphicsPath gp = UiKit.RoundedPath(chip, 8))
            using (SolidBrush b = new SolidBrush(active ? accent : UiKit.AA(30, 255, 255, 255)))
            {
                g.FillPath(b, gp);
            }
            using (Font f = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                using (SolidBrush tb = new SolidBrush(active ? Color.FromArgb(16, 24, 32) : Color.FromArgb(214, 226, 240)))
                    g.DrawString(Chip, f, tb, chip, sf);
            }
            using (Font f = new Font("Microsoft YaHei UI", active ? 10F : 9.5F, active ? FontStyle.Bold : FontStyle.Regular))
            using (SolidBrush tb = new SolidBrush(active ? Color.White : Color.FromArgb(186, 200, 216)))
            {
                g.DrawString(Text, f, tb, new PointF(60, (Height - 22) / 2));
            }
            using (Pen p = new Pen(UiKit.AA(18, 255, 255, 255)))
                g.DrawLine(p, 16, Height - 1, Width - 16, Height - 1);
        }
    }
}







