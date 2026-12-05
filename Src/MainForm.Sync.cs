using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    partial class MainForm
    {
        // ================= 组件中心（资源中枢第 5 个页签） =================
        // 四套原版组件的统一入口：只从各自 GitHub 官方 Release 取资产，
        // 不修改安装包、不托管第三方下载站；装完后由用户点“打开”启动原程序。
        class SyncItem
        {
            public string Key;
            public string Title;
            public string Desc;
            public string Repo;
            public string Match;
            public string Size;
            public string License;
            public string Requirement;
            public string Kind;          // installer / exe / zip
            public string Fallback;
            public bool Exact;
            public Color Accent;

            public string Exe;
            public string Url;
            public string AssetName;
            public string Sha256;

            public Label Status;
            public Button Run;
            public Button Aux;
        }

        SyncItem[] syncItems = new SyncItem[4];
        Label syncSummary;
        bool syncBusy = false;
        WebClient syncWeb;
        System.Windows.Forms.Timer syncTimer;
        bool syncTimeoutHit = false;
        int syncGen = 0;

        void BuildHubSync()
        {
            Label head = HubText(T("四套原版组件 · 同一入口", "Four original components · one entry"), 0, 2, 560, 20, 10.5F, true, C_TEXT);
            hubSync.Controls.Add(head);

            syncSummary = HubText(T("0 / 4 已就绪 · 官方源按需下载", "0 / 4 ready · official source"), 0, 24, 560, 16, 8F, false, C_SUB);
            hubSync.Controls.Add(syncSummary);

            Button refresh = MakeBtn(T("刷新", "Refresh"), UiKit.A(48, 56, 70), Color.White, 596, 2, 74, 26);
            refresh.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            refresh.Click += delegate { Sfx.Click(); SyncRefreshAll(); };
            hubSync.Controls.Add(refresh);

            Button dir = MakeBtn(T("组件目录", "Folder"), UiKit.A(48, 56, 70), Color.White, 676, 2, 104, 26);
            dir.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            dir.Click += delegate { Sfx.Click(); SyncOpenRoot(); };
            hubSync.Controls.Add(dir);

            string[,] data = langEn
                ? new string[,] {
                    { "Winhance", "Winhance · Windows tuning", "539 settings for gaming, privacy, updates and notifications.", "memstechtips/Winhance", "installer", "87.2 MB", "PolyForm Shield", "UAC required; installer writes system settings.", "installer", "https://github.com/memstechtips/Winhance/releases/latest/download/Winhance.Installer.exe" },
                    { "MyDouyin", "MyDouyin · Seven platforms", "Douyin, Hongguo, TikTok, Bilibili, YouTube, Renren and TVBox.", "margbug01/MyDouyin", "MyDouyin.exe", "28.1 MB", "Apache-2.0", "Portable; sign in per platform when needed.", "exe", "https://github.com/margbug01/MyDouyin/releases/latest/download/MyDouyin.exe" },
                    { "Mirbox", "Mirbox · Archive mount", "Mount ZIP/7Z/RAR/ISO as a read-only drive letter.", "qinglong-ql/mirbox", "Setup", "8.3 MB", "GPL-3.0", "WinFsp driver and UAC admin required.", "installer", "https://github.com/qinglong-ql/mirbox/releases/latest/download/MirboxSetup.exe" },
                    { "FluxDown", "FluxDown · Multi-protocol", "HTTP/FTP/BT/magnet/eD2K/HLS/DASH with resume.", "zerx-lab/FluxDown", "windows-x64-portable.zip", "87.8 MB", "AGPL-3.0", "Portable; desktop starts a background service.", "zip", "" }
                }
                : new string[,] {
                    { "Winhance", "Winhance · Windows 调校", "539 项设置：游戏、隐私、更新、通知分类，官方原版一比一。", "memstechtips/Winhance", "installer", "87.2 MB", "PolyForm Shield", "需要 UAC；安装版会写入系统设置。", "installer", "https://github.com/memstechtips/Winhance/releases/latest/download/Winhance.Installer.exe" },
                    { "MyDouyin", "MyDouyin · 七平台视频", "抖音、红果、TikTok、B站、YouTube、人人视频、TVBox 单窗切换。", "margbug01/MyDouyin", "MyDouyin.exe", "28.1 MB", "Apache-2.0", "免安装；首次运行按平台要求登录。", "exe", "https://github.com/margbug01/MyDouyin/releases/latest/download/MyDouyin.exe" },
                    { "Mirbox", "Mirbox · 压缩包挂盘", "ZIP/7Z/RAR/ISO 挂成只读盘符，不解压整包。", "qinglong-ql/mirbox", "Setup", "8.3 MB", "GPL-3.0", "需 WinFsp 驱动与 UAC 管理员；原包不改。", "installer", "https://github.com/qinglong-ql/mirbox/releases/latest/download/MirboxSetup.exe" },
                    { "FluxDown", "FluxDown · 多协议下载", "HTTP/FTP/BT/磁力/eD2K/HLS/DASH，动态分段与断点续传。", "zerx-lab/FluxDown", "windows-x64-portable.zip", "87.8 MB", "AGPL-3.0", "便携包；桌面端会拉起常驻下载服务。", "zip", "" }
                };

            Color[] accents = new Color[] {
                UiKit.A(47, 166, 194),
                UiKit.A(55, 184, 158),
                UiKit.A(123, 123, 200),
                UiKit.A(188, 92, 116)
            };

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int x = (i % 2 == 0) ? 0 : 396;
                int y = (i < 2) ? 44 : 292;
                SyncItem it = new SyncItem();
                it.Key = data[i, 0];
                it.Title = data[i, 1];
                it.Desc = data[i, 2];
                it.Repo = data[i, 3];
                it.Match = data[i, 4];
                it.Size = data[i, 5];
                it.License = data[i, 6];
                it.Requirement = data[i, 7];
                it.Kind = data[i, 8];
                it.Fallback = data[i, 9];
                it.Exact = (i == 1);
                it.Accent = accents[i];
                syncItems[i] = it;

                Panel card = HubCard(x, y, 380, 244, it.Accent);
                card.Name = "syncCard" + i;
                hubSync.Controls.Add(card);

                Panel bar = new Panel();
                bar.BackColor = it.Accent;
                bar.Location = new Point(0, 0);
                bar.Size = new Size(380, 3);
                card.Controls.Add(bar);

                Label title = HubText(it.Title, 18, 14, 340, 22, 12F, true, C_TEXT);
                card.Controls.Add(title);

                Label desc = HubText(it.Desc, 18, 38, 340, 38, 8.2F, false, C_SUB);
                card.Controls.Add(desc);

                it.Status = HubText(T("未安装", "Not installed"), 18, 78, 340, 18, 8.5F, true, C_SUB);
                card.Controls.Add(it.Status);

                Label meta = HubText(it.Size + " · " + it.License, 18, 100, 340, 16, 7.8F, false, C_SUB);
                card.Controls.Add(meta);

                Label req = HubText(it.Requirement, 18, 120, 340, 30, 7.8F, false, C_SUB);
                card.Controls.Add(req);

                it.Run = MakeBtn(T("下载", "Download"), UiKit.A(40, 50, 64), Color.White, 18, 190, 150, 32);
                it.Run.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                it.Run.Click += delegate { Sfx.Click(); SyncMainClick(idx); };
                card.Controls.Add(it.Run);

                it.Aux = MakeBtn(T("项目主页", "Project"), UiKit.A(40, 50, 64), Color.White, 176, 190, 110, 32);
                it.Aux.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
                it.Aux.Click += delegate { Sfx.Click(); SyncAuxClick(idx); };
                card.Controls.Add(it.Aux);

                Label hint = HubText(T("官方原版 · 不修改安装包", "Official build · unmodified"), 18, 226, 340, 14, 7.5F, false, C_SUB);
                card.Controls.Add(hint);
            }

            SyncRefreshAll();
        }

        string SyncRoot()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PerchMist", "Components");
            try { Directory.CreateDirectory(root); } catch (Exception dgSyncRoot) { Diag.Swallow("MainForm.Sync.cs:root", dgSyncRoot); }
            return root;
        }

        string SyncCacheDir()
        {
            string dir = Path.Combine(SyncRoot(), "_cache");
            try { Directory.CreateDirectory(dir); } catch (Exception dgSyncCache) { Diag.Swallow("MainForm.Sync.cs:cache", dgSyncCache); }
            return dir;
        }

        void SyncOpenRoot()
        {
            try { Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + SyncRoot() + "\"", UseShellExecute = true }); }
            catch (Exception ex) { SyncToast(T("打开组件目录失败：", "Open folder failed: ") + ex.Message); }
        }

        void SyncOpenRepo(SyncItem it)
        {
            try { Process.Start(new ProcessStartInfo { FileName = "https://github.com/" + it.Repo, UseShellExecute = true }); }
            catch (Exception ex) { SyncToast(T("打开项目主页失败：", "Open project failed: ") + ex.Message); }
        }

        void SyncToast(string msg)
        {
            try { Ui2.Toast(this, msg); } catch (Exception dgSyncToast) { Diag.Swallow("MainForm.Sync.cs:toast", dgSyncToast); }
        }

        void SyncRefreshAll()
        {
            if (syncItems == null || syncItems.Length == 0) return;
            int ready = 0;
            for (int i = 0; i < syncItems.Length; i++)
            {
                SyncItem it = syncItems[i];
                if (it == null) continue;
                it.Exe = SyncFindExe(it);
                bool has = !string.IsNullOrEmpty(it.Exe);
                if (has) ready++;
                if (it.Status != null)
                {
                    it.Status.Text = has ? T("已就绪", "Ready") : T("未安装", "Not installed");
                    it.Status.ForeColor = has ? HubOk() : C_SUB;
                }
                if (it.Run != null)
                {
                    it.Run.Text = has ? T("打开", "Open") : (it.Kind == "installer" ? T("下载安装", "Install") : T("下载", "Download"));
                    it.Run.Enabled = !syncBusy;
                }
                if (it.Aux != null)
                {
                    it.Aux.Text = has ? T("组件目录", "Folder") : T("项目主页", "Project");
                    it.Aux.Enabled = !syncBusy;
                }
            }
            if (syncSummary != null)
            {
                syncSummary.Text = ready + " / 4 " + T("已就绪 · ", "ready · ") + (syncBusy ? T("任务进行中", "working") : T("官方源按需下载", "official source"));
            }
        }

        void SyncSetBusy(bool busy)
        {
            syncBusy = busy;
            if (!busy && syncTimer != null) { try { syncTimer.Stop(); } catch (Exception dgSyncTStop) { Diag.Swallow("MainForm.Sync.cs:tstop", dgSyncTStop); } }
            if (syncItems == null) return;
            for (int i = 0; i < syncItems.Length; i++)
            {
                SyncItem it = syncItems[i];
                if (it == null) continue;
                if (it.Run != null) it.Run.Enabled = !busy;
                if (it.Aux != null) it.Aux.Enabled = !busy;
            }
            if (syncSummary != null)
            {
                int ready = 0;
                for (int i = 0; i < syncItems.Length; i++) if (syncItems[i] != null && !string.IsNullOrEmpty(syncItems[i].Exe)) ready++;
                syncSummary.Text = ready + " / 4 " + T("已就绪 · ", "ready · ") + (busy ? T("任务进行中", "working") : T("官方源按需下载", "official source"));
            }
        }

        void SyncMainClick(int i)
        {
            if (i < 0 || i >= syncItems.Length) return;
            SyncItem it = syncItems[i];
            if (it == null) return;
            it.Exe = SyncFindExe(it);
            if (!string.IsNullOrEmpty(it.Exe))
            {
                SyncLaunch(it.Exe);
                return;
            }
            if (syncBusy) { SyncToast(T("已有组件任务在进行，请等它完成。", "A component task is already running.")); return; }
            SyncResolve(it);
        }

        void SyncAuxClick(int i)
        {
            if (i < 0 || i >= syncItems.Length) return;
            SyncItem it = syncItems[i];
            if (it == null) return;
            if (!string.IsNullOrEmpty(it.Exe))
            {
                try { Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + Path.GetDirectoryName(it.Exe) + "\"", UseShellExecute = true }); }
                catch (Exception ex) { SyncToast(T("打开目录失败：", "Open folder failed: ") + ex.Message); }
            }
            else SyncOpenRepo(it);
        }

        void SyncResolve(SyncItem it)
        {
            SyncSetBusy(true);
            it.Status.Text = T("正在读取 GitHub 最新版…", "Reading latest GitHub release…");
            it.Status.ForeColor = C_SUB;
            SyncItem cap = it;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    List<HubReleaseInfo> rels = HubFetchReleases(cap.Repo, "", true);
                    if (rels == null || rels.Count == 0) throw new Exception(T("没有找到 Release", "No release found"));
                    HubReleaseInfo rel = rels[0];
                    HubAsset best = null;
                    for (int a = 0; a < rel.Assets.Count; a++)
                    {
                        HubAsset asset = rel.Assets[a];
                        if (asset == null || string.IsNullOrEmpty(asset.Url)) continue;
                        bool hit = cap.Exact ? asset.Name.Equals(cap.Match, StringComparison.OrdinalIgnoreCase)
                                             : asset.Name.IndexOf(cap.Match, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (hit) { best = asset; break; }
                    }
                    if (best == null) throw new Exception(T("最新版里没有匹配的资产：", "No matching asset: ") + cap.Match);
                    HubUi(delegate
                    {
                        cap.Url = best.Url;
                        cap.AssetName = best.Name;
                        cap.Sha256 = SyncDigest(best.Digest);
                        cap.Status.Text = T("开始下载 ", "Downloading ") + HubFmtSize(best.Size) + "…";
                        cap.Status.ForeColor = C_SUB;
                        SyncDownload(cap, 0);
                    });
                }
                catch (Exception ex)
                {
                    HubUi(delegate
                    {
                        if (!string.IsNullOrEmpty(cap.Fallback))
                        {
                            cap.Url = cap.Fallback;
                            cap.AssetName = Path.GetFileName(new Uri(cap.Fallback).AbsolutePath);
                            cap.Sha256 = "";
                            cap.Status.Text = T("API 受限，改用官方直链…", "API limited, using official direct link…");
                            cap.Status.ForeColor = C_SUB;
                            SyncDownload(cap, 0);
                        }
                        else
                        {
                            SyncSetBusy(false);
                            cap.Status.Text = T("获取失败：", "Fetch failed: ") + HubShortError(ex);
                            cap.Status.ForeColor = HubErr();
                        }
                    });
                }
            });
        }

        string SyncDigest(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string h = raw.Trim();
            int colon = h.IndexOf(':');
            if (colon >= 0) h = h.Substring(colon + 1);
            h = h.Trim().ToLowerInvariant();
            if (h.Length != 64) return "";
            for (int i = 0; i < h.Length; i++) if (!Uri.IsHexDigit(h[i])) return "";
            return h;
        }

        string SyncDownloadUrl(SyncItem it, int mode)
        {
            if (mode == 2) return "https://gh-proxy.com/" + it.Url;
            return it.Url;
        }

        void SyncFail(SyncItem it, int mode, string temp, Exception ex)
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception dgSyncDelFail) { Diag.Swallow("MainForm.Sync.cs:delFail", dgSyncDelFail); }
            if (mode < 2)
            {
                it.Status.Text = mode == 0
                    ? T("直连失败，尝试系统代理…", "Direct failed, trying system proxy…")
                    : T("代理失败，尝试加速镜像…", "Proxy failed, trying mirror…");
                it.Status.ForeColor = HubWarn();
                SyncDownload(it, mode + 1);
                return;
            }
            SyncSetBusy(false);
            it.Status.Text = T("下载失败：", "Download failed: ") + HubShortError(ex);
            it.Status.ForeColor = HubErr();
        }

        void SyncDownload(SyncItem it, int mode)
        {
            if (it == null || string.IsNullOrEmpty(it.Url)) { SyncSetBusy(false); return; }
            if (mode < 0 || mode > 2) mode = 0;
            int gen = ++syncGen;
            string cache = SyncCacheDir();
            string finalDest = Path.Combine(cache, it.AssetName);
            string dest = finalDest + ".part" + gen;
            try { if (File.Exists(dest)) File.Delete(dest); } catch (Exception dgSyncDel) { Diag.Swallow("MainForm.Sync.cs:del", dgSyncDel); }
            if (mode == 0)
            {
                try { if (File.Exists(finalDest)) File.Delete(finalDest); } catch (Exception dgSyncDelFinal) { Diag.Swallow("MainForm.Sync.cs:delFinal", dgSyncDelFinal); }
            }

            try
            {
                HubEnsureTls();
                WebClient wc = new WebClient();
                syncWeb = wc;
                wc.Headers.Add("User-Agent", "PerchMist/" + UiKit.VER + " (+https://github.com/wj5666619/MiniToolbox)");
                try
                {
                    if (mode == 1)
                    {
                        wc.Proxy = WebRequest.GetSystemWebProxy();
                        wc.Proxy.Credentials = CredentialCache.DefaultCredentials;
                    }
                    else
                    {
                        wc.Proxy = null;   // 直连优先；镜像也不需要本机代理
                    }
                }
                catch (Exception dgSyncProxy) { Diag.Swallow("MainForm.Sync.cs:proxy", dgSyncProxy); }
                syncTimeoutHit = false;
                SyncStartTimeout(it, mode, dest, gen);
                wc.DownloadProgressChanged += delegate(object s, DownloadProgressChangedEventArgs e)
                {
                    if (gen != syncGen) return;
                    string stage = mode == 1 ? T("代理 ", "proxy ") : (mode == 2 ? T("镜像 ", "mirror ") : "");
                    it.Status.Text = stage + T("下载中 ", "Downloading ") + e.ProgressPercentage + "% · " + HubFmtSize(e.BytesReceived) + " / " + HubFmtSize(e.TotalBytesToReceive);
                    it.Status.ForeColor = C_SUB;
                    SyncTouchTimeout();
                };
                wc.DownloadFileCompleted += delegate(object s, AsyncCompletedEventArgs e)
                {
                    if (syncWeb == wc) syncWeb = null;
                    try { wc.Dispose(); } catch (Exception dgSyncDispose) { Diag.Swallow("MainForm.Sync.cs:dispose", dgSyncDispose); }
                    if (gen != syncGen) return;
                    if (syncTimer != null) { try { syncTimer.Stop(); } catch (Exception dgSyncTStop2) { Diag.Swallow("MainForm.Sync.cs:tstop2", dgSyncTStop2); } }
                    HubUi(delegate
                    {
                        if (gen != syncGen) return;
                        if (syncTimeoutHit)
                        {
                            SyncSetBusy(false);
                            it.Status.Text = T("下载超时，请检查网络或代理。", "Download timed out; check network or proxy.");
                            it.Status.ForeColor = HubErr();
                            return;
                        }
                        if (e.Cancelled)
                        {
                            SyncFail(it, mode, dest, new Exception(T("已取消", "Cancelled")));
                            return;
                        }
                        if (e.Error != null)
                        {
                            SyncFail(it, mode, dest, e.Error);
                            return;
                        }
                        string hash = SyncHash(dest);
                        if (!string.IsNullOrEmpty(it.Sha256) && !hash.Equals(it.Sha256, StringComparison.OrdinalIgnoreCase))
                        {
                            try { if (File.Exists(dest)) File.Delete(dest); } catch (Exception dgSyncDelBad) { Diag.Swallow("MainForm.Sync.cs:delBad", dgSyncDelBad); }
                            if (mode < 2)
                            {
                                it.Status.Text = T("校验不一致，换源重试…", "Checksum mismatch, retrying mirror…");
                                it.Status.ForeColor = HubWarn();
                                SyncDownload(it, mode + 1);
                            }
                            else
                            {
                                SyncSetBusy(false);
                                it.Status.Text = T("校验失败，已删除缓存。", "Checksum failed; cache removed.");
                                it.Status.ForeColor = HubErr();
                            }
                            return;
                        }
                        try
                        {
                            File.Copy(dest, finalDest, true);
                            File.Delete(dest);
                        }
                        catch (Exception moveEx)
                        {
                            SyncFail(it, mode, dest, moveEx);
                            return;
                        }
                        it.Status.Text = T("下载完成，正在校验…", "Downloaded, verifying…");
                        it.Status.ForeColor = C_SUB;
                        SyncAfterDownload(it, finalDest);
                    });
                };
                wc.DownloadFileAsync(new Uri(SyncDownloadUrl(it, mode)), dest);
            }
            catch (Exception ex)
            {
                SyncFail(it, mode, dest, ex);
            }
        }

        void SyncStartTimeout(SyncItem it, int mode, string temp, int gen)
        {
            if (syncTimer == null)
            {
                syncTimer = new System.Windows.Forms.Timer();
                syncTimer.Interval = 60000;
                syncTimer.Tick += delegate
                {
                    try
                    {
                        object[] tag = syncTimer.Tag as object[];
                        if (tag == null || tag.Length < 4) { syncTimer.Stop(); return; }
                        SyncItem cur = tag[0] as SyncItem;
                        int curMode = Convert.ToInt32(tag[1]);
                        string curTemp = Convert.ToString(tag[2]);
                        int curGen = Convert.ToInt32(tag[3]);
                        if (curGen != syncGen) { syncTimer.Stop(); return; }
                        syncTimer.Stop();
                        syncTimeoutHit = true;
                        WebClient wc = syncWeb;
                        syncWeb = null;
                        if (wc != null)
                        {
                            try { wc.CancelAsync(); } catch (Exception dgSyncCancel) { Diag.Swallow("MainForm.Sync.cs:cancel", dgSyncCancel); }
                            try { wc.Dispose(); } catch (Exception dgSyncAbort) { Diag.Swallow("MainForm.Sync.cs:abort", dgSyncAbort); }
                        }
                        try { if (File.Exists(curTemp)) File.Delete(curTemp); } catch (Exception dgSyncDelTo) { Diag.Swallow("MainForm.Sync.cs:delTimeout", dgSyncDelTo); }
                        if (cur != null && curMode < 2)
                        {
                            cur.Status.Text = curMode == 0
                                ? T("直连超时，尝试系统代理…", "Direct timed out, trying proxy…")
                                : T("代理超时，尝试加速镜像…", "Proxy timed out, trying mirror…");
                            cur.Status.ForeColor = HubWarn();
                            SyncDownload(cur, curMode + 1);
                            return;
                        }
                        SyncSetBusy(false);
                        if (cur != null)
                        {
                            cur.Status.Text = T("下载超时，请检查网络或代理。", "Download timed out; check network or proxy.");
                            cur.Status.ForeColor = HubErr();
                        }
                    }
                    catch (Exception dgSyncTick) { Diag.Swallow("MainForm.Sync.cs:tick", dgSyncTick); }
                };
            }
            syncTimer.Tag = new object[] { it, mode, temp, gen };
            syncTimer.Stop();
            syncTimer.Start();
        }
        void SyncTouchTimeout()
        {
            if (syncTimer == null) return;
            try
            {
                syncTimer.Stop();
                syncTimer.Start();
            }
            catch (Exception dgSyncTouch) { Diag.Swallow("MainForm.Sync.cs:touch", dgSyncTouch); }
        }


        string SyncHash(string path)
        {
            try
            {
                using (FileStream fs = File.OpenRead(path))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] h = sha.ComputeHash(fs);
                    return BitConverter.ToString(h).Replace("-", "").ToLowerInvariant();
                }
            }
            catch (Exception dgSyncHash) { Diag.Swallow("MainForm.Sync.cs:hash", dgSyncHash); return ""; }
        }

        void SyncAfterDownload(SyncItem it, string file)
        {
            string hash = SyncHash(file);
            if (hash.Length >= 16) it.Status.Text = T("SHA256 ", "SHA256 ") + hash.Substring(0, 16) + "…";
            if (it.Kind == "installer")
            {
                SyncStartInstaller(it, file);
                return;
            }
            if (it.Kind == "exe")
            {
                string targetDir = Path.Combine(SyncRoot(), it.Key);
                string target = Path.Combine(targetDir, it.AssetName);
                it.Status.Text = T("正在放置便携程序…", "Placing portable app…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        Directory.CreateDirectory(targetDir);
                        File.Copy(file, target, true);
                        HubUi(delegate
                        {
                            SyncSetBusy(false);
                            it.Exe = target;
                            it.Status.Text = T("已就绪", "Ready");
                            it.Status.ForeColor = HubOk();
                            SyncRefreshAll();
                            SyncLaunch(target);
                        });
                    }
                    catch (Exception ex)
                    {
                        HubUi(delegate
                        {
                            SyncSetBusy(false);
                            it.Status.Text = T("放置失败：", "Copy failed: ") + HubShortError(ex);
                            it.Status.ForeColor = HubErr();
                        });
                    }
                });
                return;
            }
            if (it.Kind == "zip")
            {
                it.Status.Text = T("正在解压便携包…", "Extracting portable package…");
                string targetDir = Path.Combine(SyncRoot(), it.Key);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
                        Directory.CreateDirectory(targetDir);
                        ZipFile.ExtractToDirectory(file, targetDir);
                        string exe = SyncFindExe(it);
                        HubUi(delegate
                        {
                            SyncSetBusy(false);
                            it.Exe = exe;
                            it.Status.Text = string.IsNullOrEmpty(exe) ? T("已解压，未找到主程序", "Extracted, exe not found") : T("已就绪", "Ready");
                            it.Status.ForeColor = string.IsNullOrEmpty(exe) ? HubWarn() : HubOk();
                            SyncRefreshAll();
                            if (!string.IsNullOrEmpty(exe)) SyncLaunch(exe);
                        });
                    }
                    catch (Exception ex)
                    {
                        HubUi(delegate
                        {
                            SyncSetBusy(false);
                            it.Status.Text = T("解压失败：", "Extract failed: ") + HubShortError(ex);
                            it.Status.ForeColor = HubErr();
                        });
                    }
                });
            }
        }

        void SyncStartInstaller(SyncItem it, string file)
        {
            try
            {
                Process p = Process.Start(new ProcessStartInfo { FileName = file, WorkingDirectory = Path.GetDirectoryName(file), UseShellExecute = true });
                if (p != null)
                {
                    try
                    {
                        p.EnableRaisingEvents = true;
                        p.Exited += delegate
                        {
                            try { BeginInvoke(new MethodInvoker(delegate { SyncRefreshAll(); })); } catch (Exception dgSyncExit) { Diag.Swallow("MainForm.Sync.cs:exit", dgSyncExit); }
                        };
                    }
                    catch (Exception dgSyncWatch) { Diag.Swallow("MainForm.Sync.cs:watch", dgSyncWatch); }
                }
                SyncSetBusy(false);
                it.Status.Text = T("安装程序已启动（需 UAC），完成后点刷新", "Installer launched (UAC), refresh when done");
                it.Status.ForeColor = HubWarn();
            }
            catch (Exception ex)
            {
                SyncSetBusy(false);
                it.Status.Text = T("启动安装失败：", "Installer failed: ") + HubShortError(ex);
                it.Status.ForeColor = HubErr();
            }
        }

        void SyncLaunch(string exe)
        {
            try
            {
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { SyncToast(T("程序不存在，请重新下载。", "Executable missing, download again.")); return; }
                Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
            }
            catch (Exception ex) { SyncToast(T("启动失败：", "Launch failed: ") + HubShortError(ex)); }
        }

        string SyncFindExe(SyncItem it)
        {
            if (it == null) return null;
            string comp = Path.Combine(SyncRoot(), it.Key);
            if (it.Key == "MyDouyin")
            {
                string p = Path.Combine(comp, "MyDouyin.exe");
                return File.Exists(p) ? p : null;
            }
            if (it.Key == "FluxDown")
            {
                string p = SyncFindUnder(comp, "FluxDown.exe");
                if (!string.IsNullOrEmpty(p)) return p;
                p = SyncFindUnder(comp, "*.exe");
                return p;
            }
            if (it.Key == "Winhance")
            {
                string p = SyncFindKnown("Winhance", "Winhance.exe");
                if (!string.IsNullOrEmpty(p)) return p;
                return SyncFindUnder(Path.Combine(SyncRoot(), "Winhance"), "*.exe");
            }
            if (it.Key == "Mirbox")
            {
                string p = SyncFindKnown("Mirbox", "Mirbox.exe");
                if (!string.IsNullOrEmpty(p)) return p;
                return SyncFindUnder(Path.Combine(SyncRoot(), "Mirbox"), "*.exe");
            }
            return null;
        }

        string SyncFindKnown(string folder, string exe)
        {
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string programsX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                string[] roots = new string[] {
                    Path.Combine(local, "Programs"),
                    Path.Combine(local, folder),
                    Path.Combine(programs, folder),
                    Path.Combine(programsX86, folder),
                    local
                };
                for (int i = 0; i < roots.Length; i++)
                {
                    string p = Path.Combine(roots[i], exe);
                    if (File.Exists(p)) return p;
                    p = Path.Combine(roots[i], folder, exe);
                    if (File.Exists(p)) return p;
                }
                return SyncFindUnder(Path.Combine(local, "Programs", folder), exe);
            }
            catch (Exception dgSyncKnown) { Diag.Swallow("MainForm.Sync.cs:known", dgSyncKnown); return null; }
        }

        string SyncFindUnder(string root, string pattern)
        {
            try
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return null;
                string[] files = Directory.GetFiles(root, pattern, SearchOption.AllDirectories);
                if (files.Length == 0) return null;
                for (int i = 0; i < files.Length; i++)
                {
                    string n = Path.GetFileName(files[i]).ToLowerInvariant();
                    if (n.Contains("uninstall") || n.Contains("update") || n.Contains("setup")) continue;
                    return files[i];
                }
                return files[0];
            }
            catch (Exception dgSyncFind) { Diag.Swallow("MainForm.Sync.cs:find", dgSyncFind); return null; }
        }
    }
}

