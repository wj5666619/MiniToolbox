using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    partial class MainForm
    {
        class HubAsset
        {
            public string Repo;
            public string Tag;
            public string Name;
            public string Url;
            public string Digest;
            public string Platform;
            public long Size;
        }

        class HubReleaseInfo
        {
            public string Tag;
            public List<HubAsset> Assets = new List<HubAsset>();
        }

        class RadarItem
        {
            public string Kind;      // freebie / deal / opensource
            public string Title;
            public string Source;
            public string Desc;
            public string Url;
            public string End;
            public string Worth;
            public string Category;
        }

        class LinkRow
        {
            public string Name;
            public string Type;
            public string Speed;
            public string IPv4;
            public string Gateway;
            public string Latency;
        }

        class HubCounter
        {
            public long Done;
            public long Total;
        }

        bool hubRadarBusy = false;

        Color HubErr() { return UiKit.Paper ? Color.FromArgb(168, 52, 44) : UiKit.A(255, 120, 120); }
        Color HubWarn() { return UiKit.Paper ? Color.FromArgb(154, 108, 34) : UiKit.A(250, 204, 120); }
        Color HubOk() { return UiKit.Paper ? Color.FromArgb(66, 112, 70) : UiKit.A(120, 220, 160); }

        string HubFmtSize(long bytes)
        {
            if (bytes <= 0) return "—";
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024L * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
            if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
        }

        void HubEnsureTls()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception dgHubTls) { Diag.Swallow("MainForm.HubData.cs:tls", dgHubTls); }
        }

        // ================= GitHub API =================
        string HubHttpGet(string url, string token, int timeoutMs)
        {
            HubEnsureTls();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "MiniToolbox/" + UiKit.VER + " (+https://github.com/wj5666619/MiniToolbox)";
            req.Accept = "application/vnd.github+json";
            req.Headers["X-GitHub-Api-Version"] = "2022-11-28";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            if (!string.IsNullOrEmpty(token)) req.Headers["Authorization"] = "Bearer " + token;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException we)
            {
                string body = "";
                try
                {
                    if (we.Response != null)
                        using (StreamReader sr = new StreamReader(we.Response.GetResponseStream(), Encoding.UTF8))
                            body = sr.ReadToEnd();
                }
                catch (Exception dgHubErrBody) { Diag.Swallow("MainForm.HubData.cs:body", dgHubErrBody); }
                int code = 0;
                try { code = (int)((HttpWebResponse)we.Response).StatusCode; } catch (Exception dgHubCode) { Diag.Swallow("MainForm.HubData.cs:code", dgHubCode); }
                if (code == 404) throw new Exception("仓库或 Release 不存在（404）");
                if (code == 403 || code == 429) throw new Exception("GitHub API 限额或访问被拒（" + code + "），可填写 Token 后重试");
                if (body.Length > 0)
                {
                    try
                    {
                        Dictionary<string, object> err = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(body);
                        if (err != null && err.ContainsKey("message")) throw new Exception(Convert.ToString(err["message"]));
                    }
                    catch (Exception dgHubJsonErr) { Diag.Swallow("MainForm.HubData.cs:jsonErr", dgHubJsonErr); }
                }
                throw new Exception("网络请求失败（" + code + "）：" + we.Message);
            }
        }

        List<HubReleaseInfo> HubFetchReleases(string repo, string token, bool latestOnly)
        {
            string url = "https://api.github.com/repos/" + repo + "/releases?per_page=" + (latestOnly ? "5" : "20");
            string json = HubHttpGet(url, token, 20000);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            ArrayList arr = HubList(rootObj);
            List<HubReleaseInfo> result = new List<HubReleaseInfo>();
            if (arr == null) return result;
            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> rel = arr[i] as Dictionary<string, object>;
                if (rel == null) continue;
                bool pre = false;
                try { pre = Convert.ToBoolean(rel["prerelease"]); } catch (Exception dgHubPre) { Diag.Swallow("MainForm.HubData.cs:pre", dgHubPre); }
                if (latestOnly && pre) continue;
                HubReleaseInfo info = new HubReleaseInfo();
                info.Tag = HubS(rel["tag_name"]);
                if (info.Tag.Length == 0) info.Tag = HubS(rel["name"]);
                ArrayList assets = HubList(rel["assets"]);
                if (assets != null)
                {
                    for (int a = 0; a < assets.Count; a++)
                    {
                        Dictionary<string, object> asset = assets[a] as Dictionary<string, object>;
                        if (asset == null) continue;
                        HubAsset ha = new HubAsset();
                        ha.Name = HubS(asset["name"]);
                        ha.Url = HubS(asset["browser_download_url"]);
                        ha.Digest = HubS(asset["digest"]);
                        ha.Size = HubL(asset["size"]);
                        ha.Platform = HubPlatformOf(ha.Name);
                        if (ha.Name.Length > 0 && ha.Url.Length > 0) info.Assets.Add(ha);
                    }
                }
                result.Add(info);
                if (latestOnly) break;
            }
            return result;
        }

        string HubS(object o)
        {
            if (o == null) return "";
            return Convert.ToString(o);
        }

        long HubL(object o)
        {
            try { return Convert.ToInt64(o); } catch (Exception dgHubL) { Diag.Swallow("MainForm.HubData.cs:long", dgHubL); return 0; }
        }

        string HubPlatformOf(string name)
        {
            string n = (name == null ? "" : name).ToLowerInvariant();
            if (n.EndsWith(".apk") || n.EndsWith(".aab") || n.Contains("android")) return "Android";
            if (n.Contains("macos") || n.Contains("darwin") || n.EndsWith(".dmg") || n.EndsWith(".pkg") || n.Contains("apple")) return "macOS";
            if (n.Contains("linux") || n.EndsWith(".appimage") || n.EndsWith(".deb") || n.EndsWith(".rpm")) return "Linux";
            if (n.Contains("win") || n.Contains("windows") || n.EndsWith(".exe") || n.EndsWith(".msi") || n.EndsWith(".msix")) return "Windows";
            return "Other";
        }

        // ================= 下载 =================
        void HubStartDownload()
        {
            HubEnsureBuilt();
            if (hubBusy) return;
            List<HubAsset> picked = new List<HubAsset>();
            for (int i = 0; i < hubAssetList.Items.Count; i++)
            {
                if (!hubAssetList.Items[i].Checked) continue;
                HubAsset a = hubAssetList.Items[i].Tag as HubAsset;
                if (a != null) picked.Add(a);
            }
            if (picked.Count == 0)
            {
                HubReleaseStatus(T("请至少勾选一个资产。", "Select at least one asset."), HubErr());
                return;
            }
            if (string.IsNullOrEmpty(hubSaveDir))
            {
                HubChooseFolder();
                if (string.IsNullOrEmpty(hubSaveDir)) return;
            }
            hubStopFlag = false;
            HubSetBusy(true);
            HubProgress(0, 100);
            hubSpeedBps = 0;
            hubSpeedLastTime = DateTime.MinValue;
            HubApplyLimit(hubLimitKb);
            HubReleaseStatus(T("准备下载 ", "Preparing ") + picked.Count + T(" 个文件…", " files…"), C_SUB);
            string token = hubToken.Text == null ? "" : hubToken.Text.Trim();
            bool mirror = hubMirror.Checked;
            int segs = hubSegments;
            int par = Math.Max(1, Math.Min(3, hubParallel));
            if (par > picked.Count) par = picked.Count;
            string root = hubSaveDir;
            ThreadPool.QueueUserWorkItem(delegate
            {
                long total = 0;
                for (int i = 0; i < picked.Count; i++) if (picked[i].Size > 0) total += picked[i].Size;
                HubCounter counter = new HubCounter();
                counter.Total = total;
                int ok = 0, fail = 0;
                string lastErr = "";
                object errLock = new object();
                // v20.8：多文件并行。worker 用原子索引从同一个队列里领文件，
                // 每个文件的内部还是按分片走 n 个线程，限速令牌桶全局限速所以总和不会被放大。
                int next = -1;
                Thread[] workers = new Thread[par];
                for (int w = 0; w < par; w++)
                {
                    workers[w] = new Thread(delegate()
                    {
                        while (true)
                        {
                            if (hubStopFlag) break;
                            int i = Interlocked.Increment(ref next);
                            if (i >= picked.Count) break;
                            HubAsset a = picked[i];
                            string dir = Path.Combine(root, HubSafe(a.Repo), a.Platform);
                            try { Directory.CreateDirectory(dir); } catch (Exception dgHubMk) { Diag.Swallow("MainForm.HubData.cs:mkdir", dgHubMk); }
                            string target = Path.Combine(dir, HubSafe(a.Name));
                            hubCurName = a.Name;
                            HubUi(delegate
                            {
                                string head = hubParallel > 1
                                    ? T("并行 " + par + " 路，正在下载 ", "Parallel x" + par + ", downloading ")
                                    : T("正在下载 ", "Downloading ");
                                HubReleaseStatus(head + (i + 1) + "/" + picked.Count + "：" + a.Name, C_SUB);
                                if (hubAssetList.Items.Count > i) hubAssetList.Items[i].SubItems[5].Text = T("下载中", "Downloading");
                            });
                            try
                            {
                                if (File.Exists(target) && new FileInfo(target).Length == a.Size && a.Size > 0)
                                {
                                    Interlocked.Add(ref counter.Done, a.Size);
                                    Interlocked.Increment(ref ok);
                                    HubMarkAsset(a, T("已存在", "Exists"), true);
                                    continue;
                                }
                                HubDownloadAsset(a, target, token, mirror, segs, counter);
                                Interlocked.Increment(ref ok);
                                HubMarkAsset(a, T("完成", "Done"), true);
                            }
                            catch (Exception ex)
                            {
                                if (hubStopFlag)
                                {
                                    HubMarkAsset(a, T("已停止", "Stopped"), false);
                                    break;
                                }
                                Interlocked.Increment(ref fail);
                                lock (errLock) lastErr = ex.Message;
                                HubMarkAsset(a, T("失败", "Failed"), false);
                                Diag.Warn("资源中枢下载失败 " + a.Repo + "/" + a.Name + "：" + ex.Message);
                            }
                        }
                    });
                    workers[w].IsBackground = true;
                    workers[w].Start();
                }
                for (int w = 0; w < workers.Length; w++) workers[w].Join();
                HubUi(delegate
                {
                    HubSetBusy(false);
                    HubProgress(counter.Done, counter.Total > 0 ? counter.Total : 100);
                    string s = (hubStopFlag ? T("已停止：", "Stopped: ") : T("下载结束：", "Finished: ")) + ok + T(" 成功 / ", " ok / ") + fail + T(" 失败", " failed");
                    if (lastErr.Length > 0) s += " · " + lastErr;
                    HubReleaseStatus(s, fail > 0 ? HubWarn() : HubOk());
                });
            });
        }

        void HubMarkAsset(HubAsset a, string state, bool ok)
        {
            HubUi(delegate
            {
                for (int i = 0; i < hubAssetList.Items.Count; i++)
                {
                    HubAsset x = hubAssetList.Items[i].Tag as HubAsset;
                    if (x != null && x.Repo == a.Repo && x.Name == a.Name && x.Url == a.Url)
                    {
                        hubAssetList.Items[i].SubItems[5].Text = state;
                        if (!ok) hubAssetList.Items[i].ForeColor = HubErr();
                        break;
                    }
                }
            });
        }

        string HubSafe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "unknown";
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool ok = true;
                for (int b = 0; b < bad.Length; b++) if (c == bad[b]) { ok = false; break; }
                sb.Append(ok ? c : '_');
            }
            string r = sb.ToString().Trim();
            if (r.Length == 0) r = "unknown";
            return r;
        }

        void HubDownloadAsset(HubAsset a, string target, string token, bool mirror, int segs, HubCounter counter)
        {
            long size = a.Size;
            if (size <= 0) size = HubContentLength(a.Url, token);
            if (size <= 0) throw new Exception("无法获取文件大小");
            int n = Math.Min(Math.Max(1, segs), (int)Math.Max(1, size / (1024 * 1024)));
            if (n > 64) n = 64;

            string metaPath = target + ".part.meta";
            bool resume = false;
            try
            {
                if (File.Exists(metaPath))
                {
                    string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                    // v2：分片数也参与判定。中途改过 4/6/8 路的话，旧 .partN 的边界已经对不上，
                    // 只比 size+url 会照旧去拼，最后卡在"合并后大小不一致"。这里直接判成不可续传。
                    resume = meta.Contains("size=" + size) && meta.Contains("url=" + a.Url) && meta.Contains("n=" + n);
                }
            }
            catch (Exception dgHubMetaRead) { Diag.Swallow("MainForm.HubData.cs:metaRead", dgHubMetaRead); }
            if (!resume) HubDeleteParts(target);
            try
            {
                File.WriteAllText(metaPath,
                    "v=2\nrepo=" + a.Repo + "\nsize=" + size + "\nurl=" + a.Url + "\nname=" + a.Name + "\nn=" + n + "\n", Encoding.UTF8);
            }
            catch (Exception dgHubMetaWrite) { Diag.Swallow("MainForm.HubData.cs:metaWrite", dgHubMetaWrite); }

            // 断点续传时把已下完的分片计入进度，否则进度条永远停在原地
            if (resume)
            {
                long had = 0;
                for (int i = 0; i < n; i++)
                {
                    try
                    {
                        string pt = target + ".part" + i;
                        if (File.Exists(pt)) had += new FileInfo(pt).Length;
                    }
                    catch (Exception dgHubHad) { Diag.Swallow("MainForm.HubData.cs:had", dgHubHad); }
                }
                if (had > 0) Interlocked.Add(ref counter.Done, had);
            }
            long each = size / n;
            List<string> parts = new List<string>();
            List<Thread> ths = new List<Thread>();
            Exception[] errs = new Exception[n];
            for (int i = 0; i < n; i++)
            {
                long start = i * each;
                long end = (i == n - 1) ? (size - 1) : (start + each - 1);
                string part = target + ".part" + i;
                parts.Add(part);
                int idx = i;
                Thread th = new Thread(delegate()
                {
                    try { HubDownloadSegment(a.Url, part, start, end, token, mirror, counter); }
                    catch (Exception ex) { errs[idx] = ex; }
                });
                th.IsBackground = true;
                th.Start();
                ths.Add(th);
            }
            for (int i = 0; i < ths.Count; i++) ths[i].Join();
            if (hubStopFlag) throw new Exception("用户停止");
            Exception first = null;
            for (int i = 0; i < errs.Length; i++) if (errs[i] != null) { first = errs[i]; break; }
            if (first != null)
            {
                // 服务器不支持 Range：清理分片后退回单连接，避免拼出坏文件
                if (first is HubRangeUnsupported)
                {
                    HubDeleteParts(target);
                    HubDownloadSingle(a.Url, target, token, a.Digest, counter);
                    try { File.Delete(metaPath); } catch (Exception dgHubMetaDel) { Diag.Swallow("MainForm.HubData.cs:metaDel", dgHubMetaDel); }
                    return;
                }
                throw first;
            }

            long sum = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                try { sum += new FileInfo(parts[i]).Length; } catch (Exception dgHubPartSum) { Diag.Swallow("MainForm.HubData.cs:partSum", dgHubPartSum); }
            }
            if (sum != size) throw new Exception("分片总长不一致：" + sum + " / " + size);

            string tmp = target + ".merging";
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception dgHubTmpDel) { Diag.Swallow("MainForm.HubData.cs:tmpDel", dgHubTmpDel); }
            using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    using (FileStream input = new FileStream(parts[i], FileMode.Open, FileAccess.Read, FileShare.Read))
                        input.CopyTo(output, 65536);
                }
            }
            if (new FileInfo(tmp).Length != size) throw new Exception("合并后大小不一致");
            // 合并完成先按 GitHub 给的 digest 校验，不通过就不落盘、保留分片，避免把坏文件当成功
            if (!HubDigestOk(tmp, a.Digest))
            {
                try { File.Delete(tmp); } catch (Exception dgHubBadDel) { Diag.Swallow("MainForm.HubData.cs:badDel", dgHubBadDel); }
                throw new Exception("SHA256 校验不通过，已保留分片可重试");
            }
            try { if (File.Exists(target)) File.Delete(target); } catch (Exception dgHubTargetDel) { Diag.Swallow("MainForm.HubData.cs:targetDel", dgHubTargetDel); }
            File.Move(tmp, target);
            HubDeleteParts(target);
            try { File.Delete(metaPath); } catch (Exception dgHubMetaDel2) { Diag.Swallow("MainForm.HubData.cs:metaDel2", dgHubMetaDel2); }
        }

        class HubRangeUnsupported : Exception
        {
            public HubRangeUnsupported(string m) : base(m) { }
        }

        // ===== 全局限速：所有分片线程共享一个令牌桶（0 = 不限速） =====
        static long hubLimitBps = 0;
        static readonly object hubLimitLock = new object();
        static double hubLimitNext = 0;
        static readonly System.Diagnostics.Stopwatch hubLimitClock = System.Diagnostics.Stopwatch.StartNew();

        static void HubLimitTake(int bytes)
        {
            long cap = Interlocked.Read(ref hubLimitBps);
            if (cap <= 0) return;
            long wait = 0;
            lock (hubLimitLock)
            {
                double now = hubLimitClock.Elapsed.TotalMilliseconds;
                if (hubLimitNext < now) hubLimitNext = now;
                hubLimitNext += bytes * 1000.0 / cap;
                // 允许半秒的突发缓冲，避免每 64KB 都精确休眠导致吞吐抖动
                wait = (long)(hubLimitNext - now - 500);
            }
            if (wait > 0) Thread.Sleep((int)Math.Min(wait, 400));
        }

        void HubApplyLimit(int kbPerSec)
        {
            Interlocked.Exchange(ref hubLimitBps, kbPerSec <= 0 ? 0 : (long)kbPerSec * 1024);
            lock (hubLimitLock) hubLimitNext = hubLimitClock.Elapsed.TotalMilliseconds;
        }

        long HubContentLength(string url, string token)
        {
            HubEnsureTls();
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "HEAD";
            req.UserAgent = "MiniToolbox/" + UiKit.VER;
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            if (!string.IsNullOrEmpty(token)) req.Headers["Authorization"] = "Bearer " + token;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    return resp.ContentLength;
            }
            catch (Exception dgHubHead) { Diag.Swallow("MainForm.HubData.cs:head", dgHubHead); return 0; }
        }

        List<string> HubRoutes(string url, bool mirror)
        {
            List<string> r = new List<string>();
            r.Add(url);
            if (mirror && url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
            {
                r.Add("https://gh-proxy.com/" + url);
                r.Add("https://ghproxy.net/" + url);
                r.Add("https://gh-proxy.org/" + url);
            }
            return r;
        }

        void HubDownloadSegment(string url, string part, long start, long end, string token, bool mirror, HubCounter counter)
        {
            List<string> routes = HubRoutes(url, mirror);
            Exception last = null;
            for (int r = 0; r < routes.Count; r++)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (hubStopFlag) throw new Exception("用户停止");
                    try
                    {
                        long already = 0;
                        try { if (File.Exists(part)) already = new FileInfo(part).Length; } catch (Exception dgHubPartLen) { Diag.Swallow("MainForm.HubData.cs:partLen", dgHubPartLen); }
                        long from = start + already;
                        if (from > end) return;
                        HubEnsureTls();
                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(routes[r]);
                        req.UserAgent = "MiniToolbox/" + UiKit.VER;
                        req.Timeout = 20000;
                        req.ReadWriteTimeout = 60000;
                        req.AutomaticDecompression = DecompressionMethods.None;
                        if (!string.IsNullOrEmpty(token)) req.Headers["Authorization"] = "Bearer " + token;
                        req.AddRange(from, end);
                        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                        {
                            if (resp.StatusCode != HttpStatusCode.PartialContent)
                            {
                                if (already == 0) throw new HubRangeUnsupported("服务器不支持 Range");
                                throw new Exception("续传请求未返回 206");
                            }
                            using (Stream input = resp.GetResponseStream())
                            using (FileStream output = new FileStream(part, FileMode.Append, FileAccess.Write, FileShare.Read))
                            {
                                byte[] buf = new byte[65536];
                                while (true)
                                {
                                    if (hubStopFlag) throw new Exception("用户停止");
                                    int n = input.Read(buf, 0, buf.Length);
                                    if (n <= 0) break;
                                    output.Write(buf, 0, n);
                                    Interlocked.Add(ref counter.Done, n);
                                    HubProgressThrottled(counter);
                                }
                            }
                        }
                        long got = 0;
                        try { got = new FileInfo(part).Length; } catch (Exception dgHubGot) { Diag.Swallow("MainForm.HubData.cs:got", dgHubGot); }
                        long need = end - start + 1;
                        if (got < need) throw new Exception("分片未下完：" + got + " / " + need);
                        return;
                    }
                    catch (Exception ex)
                    {
                        last = ex;
                        if (ex is HubRangeUnsupported) throw ex;
                        if (hubStopFlag) throw new Exception("用户停止");
                        Thread.Sleep(attempt == 0 ? 350 : 900);
                    }
                }
            }
            throw last == null ? new Exception("下载失败") : last;
        }

        // 按 GitHub 资产 digest（"sha256:xxxx"）校验；没有 digest 或算法不认识就当通过
        bool HubDigestOk(string path, string digest)
        {
            if (string.IsNullOrEmpty(digest)) return true;
            string d = digest.Trim();
            int c = d.IndexOf(':');
            if (c > 0)
            {
                string alg = d.Substring(0, c).Trim().ToLowerInvariant();
                d = d.Substring(c + 1).Trim();
                if (alg != "sha256") return true;
            }
            if (d.Length != 64) return true;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                {
                    byte[] h = sha.ComputeHash(fs);
                    StringBuilder sb = new StringBuilder(64);
                    for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                    return string.Equals(sb.ToString(), d, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception dgHubDig) { Diag.Swallow("MainForm.HubData.cs:digest", dgHubDig); return true; }
        }

        DateTime hubLastProgress = DateTime.MinValue;
        long hubSpeedLastDone = 0;
        DateTime hubSpeedLastTime = DateTime.MinValue;
        double hubSpeedBps = 0;
        string hubCurName = "";

        string HubSizeText(double kb)
        {
            if (kb <= 0) return ""; 
            if (kb >= 1024 * 1024) return (kb / 1024.0 / 1024.0).ToString("0.0") + " GB/s";
            if (kb >= 1024) return (kb / 1024.0).ToString("0.0") + " MB/s";
            return kb.ToString("0") + " KB/s";
        }

        void HubProgressThrottled(HubCounter c)
        {
            DateTime now = DateTime.Now;
            if ((now - hubLastProgress).TotalMilliseconds < 180) return;
            hubLastProgress = now;
            long done = Interlocked.Read(ref c.Done);
            // 速度：两次采样之间的增量，做一点平滑，避免数字乱跳
            if (hubSpeedLastTime != DateTime.MinValue)
            {
                double dt = (now - hubSpeedLastTime).TotalSeconds;
                if (dt > 0.05)
                {
                    double inst = Math.Max(0, done - hubSpeedLastDone) / dt;
                    hubSpeedBps = hubSpeedBps <= 0 ? inst : hubSpeedBps * 0.65 + inst * 0.35;
                    hubSpeedLastDone = done;
                    hubSpeedLastTime = now;
                }
            }
            else { hubSpeedLastDone = done; hubSpeedLastTime = now; }
            int pct = c.Total > 0 ? (int)Math.Min(100, done * 100 / c.Total) : 0;
            double kb = hubSpeedBps / 1024.0;
            string line = (hubCurName.Length > 0 ? hubCurName + " · " : "") + HubSizeText(kb) + " · " + pct + "%";
            HubUi(delegate
            {
                HubProgress(done, c.Total);
                HubReleaseStatus(line, C_SUB);
            });
        }

        void HubDownloadSingle(string url, string target, string token, string digest, HubCounter counter)
        {
            HubEnsureTls();
            string tmp = target + ".single";
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception dgHubSingleDel) { Diag.Swallow("MainForm.HubData.cs:singleDel", dgHubSingleDel); }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "MiniToolbox/" + UiKit.VER;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 60000;
            if (!string.IsNullOrEmpty(token)) req.Headers["Authorization"] = "Bearer " + token;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream input = resp.GetResponseStream())
            using (FileStream output = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] buf = new byte[65536];
                while (true)
                {
                    if (hubStopFlag) throw new Exception("用户停止");
                    int n = input.Read(buf, 0, buf.Length);
                    if (n <= 0) break;
                    output.Write(buf, 0, n);
                    Interlocked.Add(ref counter.Done, n);
                    HubProgressThrottled(counter);
                }
            }
            if (!HubDigestOk(tmp, digest))
            {
                try { File.Delete(tmp); } catch (Exception dgHubSglBad) { Diag.Swallow("MainForm.HubData.cs:sglBad", dgHubSglBad); }
                throw new Exception("SHA256 校验不通过");
            }
            try { if (File.Exists(target)) File.Delete(target); } catch (Exception dgHubSingleTarget) { Diag.Swallow("MainForm.HubData.cs:singleTarget", dgHubSingleTarget); }
            File.Move(tmp, target);
        }
        void HubDeleteParts(string target)
        {
            try
            {
                string dir = Path.GetDirectoryName(target);
                string file = Path.GetFileName(target);
                if (!Directory.Exists(dir)) return;
                string[] files = Directory.GetFiles(dir, file + ".part*");
                for (int i = 0; i < files.Length; i++)
                {
                    try { File.Delete(files[i]); } catch (Exception dgHubDelPart) { Diag.Swallow("MainForm.HubData.cs:delPart", dgHubDelPart); }
                }
            }
            catch (Exception dgHubDelParts) { Diag.Swallow("MainForm.HubData.cs:delParts", dgHubDelParts); }
        }

        // ================= RADAR =================
        void HubRadarRefresh()
        {
            HubEnsureBuilt();
            if (hubRadarBusy) return;
            hubRadarBusy = true;
            hubRadarStatus.Text = T("正在拉取公开源（最多 5 个，单源超时会跳过）…", "Fetching public sources (max 5; timeouts are skipped)…");
            hubRadarStatus.ForeColor = C_SUB;
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<RadarItem>[] parts = new List<RadarItem>[5];
                int[] ok = new int[5];
                string[] bad = new string[5];
                Thread[] th = new Thread[5];
                for (int i = 0; i < 5; i++)
                {
                    int fi = i;
                    th[i] = new Thread(delegate()
                    {
                        try
                        {
                            List<RadarItem> one = new List<RadarItem>();
                            int n = 0;
                            if (fi == 0) n = HubRadarEpic(one);
                            else if (fi == 1) n = HubRadarGamerPower(one);
                            else if (fi == 2) n = HubRadarCheapShark(one);
                            else if (fi == 3) n = HubRadarGitHub(one);
                            else n = HubRadarSteam(one);
                            parts[fi] = one;
                            ok[fi] = n;
                        }
                        catch (Exception ex)
                        {
                            bad[fi] = (fi == 0 ? "Epic" : fi == 1 ? "GamerPower" : fi == 2 ? "CheapShark" : fi == 3 ? "GitHub" : "Steam");
                            Diag.Warn("雷达 " + bad[fi] + "：" + ex.Message);
                        }
                    });
                    th[i].IsBackground = true;
                    th[i].Start();
                }
                // 五个源并行，总等待上限 9 秒；卡住的源直接跳过，不拖住整个页面
                DateTime deadline = DateTime.UtcNow.AddSeconds(9);
                for (int i = 0; i < 5; i++)
                {
                    int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                    if (left < 0) left = 0;
                    if (!th[i].Join(left) && bad[i] == null) bad[i] = "超时";
                }
                List<RadarItem> got = new List<RadarItem>();
                int okSources = 0;
                string err = "";
                for (int i = 0; i < 5; i++)
                {
                    if (ok[i] > 0) okSources++;
                    if (parts[i] != null && parts[i].Count > 0) got.AddRange(parts[i]);
                    if (bad[i] != null) err = bad[i];
                }

                got = HubRadarDedup(got);
                got.Sort(delegate(RadarItem a, RadarItem b)
                {
                    int ka = HubRadarKindRank(a.Kind), kb = HubRadarKindRank(b.Kind);
                    if (ka != kb) return ka - kb;
                    return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
                });
                hubRadarItems = got;
                if (got.Count > 0) HubSaveRadarCache();
                HubUi(delegate
                {
                    hubRadarBusy = false;
                    HubRadarFill();
                    hubRadarStatus.Text = T("已载入 ", "Loaded ") + got.Count + T(" 条 · ", " items · ") + okSources + T("/5 源可用", "/5 sources")
                        + (err.Length > 0 ? T(" · 最近失败：", " · last failed: ") + err : "")
                        + T(" · 规则分类，无 AI 调用", " · rule-based, no AI");
                    hubRadarStatus.ForeColor = got.Count > 0 ? C_SUB : HubWarn();
                });
            });
        }

        int HubRadarEpic(List<RadarItem> list)
        {
            string json = HubHttpGet("https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions?locale=zh-CN&country=CN&allowCountries=CN", "", 15000); Diag.Info("雷达 Epic 原始长度=" + json.Length);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            Dictionary<string, object> data = HubDict(root, "data");
            Dictionary<string, object> catalog = HubDict(data, "Catalog");
            Dictionary<string, object> store = HubDict(catalog, "searchStore");
            ArrayList elems = HubArr(store, "elements");
            int n = 0;
            if (elems == null) return 0;
            for (int i = 0; i < elems.Count; i++)
            {
                Dictionary<string, object> e = elems[i] as Dictionary<string, object>;
                if (e == null) continue;
                string title = HubS(e["title"]);
                if (title.Length == 0) continue;
                Dictionary<string, object> price = HubDict(e, "price");
                Dictionary<string, object> total = HubDict(price, "totalPrice");
                long discount = HubL(total == null ? null : total["discountPrice"]);
                Dictionary<string, object> promos = HubDict(e, "promotions");
                ArrayList offers = HubArr(promos, "promotionalOffers");
                if (offers == null || offers.Count == 0) continue;
                if (discount != 0) continue;
                Dictionary<string, object> offer = offers[0] as Dictionary<string, object>;
                ArrayList inner = HubArr(offer, "promotionalOffers");
                string end = "";
                if (inner != null && inner.Count > 0)
                {
                    Dictionary<string, object> o2 = inner[0] as Dictionary<string, object>;
                    end = HubS(o2["endDate"]);
                }
                string slug = HubS(e["productSlug"]);
                if (slug.Length == 0) slug = HubS(e["urlSlug"]);
                RadarItem it = new RadarItem();
                it.Kind = "freebie";
                it.Title = title;
                it.Source = "Epic";
                it.Category = "游戏";
                it.Desc = HubS(e["description"]);
                it.Url = slug.Length > 0 ? "https://store.epicgames.com/zh-CN/p/" + slug : "https://store.epicgames.com/zh-CN/free-games";
                it.End = end;
                it.Worth = T("限时免费", "Limited free");
                list.Add(it);
                n++;
            }
            Diag.Info("雷达 Epic 条目=" + n);
            return n;
        }

        int HubRadarGamerPower(List<RadarItem> list)
        {
            string json = HubHttpGet("https://www.gamerpower.com/api/giveaways?platform=pc&type=game", "", 15000); Diag.Info("雷达 GamerPower 原始长度=" + json.Length);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            ArrayList arr = HubList(rootObj);
            if (arr == null) return 0;
            int n = 0;
            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> e = arr[i] as Dictionary<string, object>;
                if (e == null) continue;
                string title = HubS(e["title"]);
                string url = HubS(e["open_giveaway_url"]);
                if (title.Length == 0 || url.Length == 0) continue;
                RadarItem it = new RadarItem();
                it.Kind = "freebie";
                it.Title = title;
                it.Source = "GamerPower";
                it.Category = HubS(e["type"]);
                it.Desc = HubS(e["description"]);
                it.Url = url;
                it.End = HubS(e["end_date"]);
                it.Worth = HubS(e["worth"]);
                list.Add(it);
                n++;
            }
            Diag.Info("雷达 GamerPower 条目=" + n);
            return n;
        }

        int HubRadarCheapShark(List<RadarItem> list)
        {
            string json = HubHttpGet("https://www.cheapshark.com/api/1.0/deals?upperPrice=0&pageSize=30&sortBy=recent", "", 15000);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            ArrayList arr = HubList(rootObj);
            if (arr == null) return 0;
            int n = 0;
            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> e = arr[i] as Dictionary<string, object>;
                if (e == null) continue;
                string sale = HubS(e["salePrice"]);
                string normal = HubS(e["normalPrice"]);
                if (sale.Length == 0) continue;
                double sp = 0;
                try { sp = Convert.ToDouble(sale, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception dgHubSp) { Diag.Swallow("MainForm.HubData.cs:sp", dgHubSp); }
                if (sp > 0) continue;
                string title = HubS(e["title"]);
                if (title.Length == 0) continue;
                RadarItem it = new RadarItem();
                it.Kind = "freebie";
                it.Title = title;
                it.Source = "CheapShark";
                it.Category = T("游戏", "Game");
                it.Desc = T("原价 ", "Was ") + normal;
                it.Url = "https://www.cheapshark.com/redirect?dealID=" + HubS(e["dealID"]);
                it.End = "";
                it.Worth = T("原价 ", "Was ") + normal;
                list.Add(it);
                n++;
            }
            Diag.Info("雷达 CheapShark 条目=" + n);
            return n;
        }

        int HubRadarGitHub(List<RadarItem> list)
        {
            string since = DateTime.Now.AddDays(-60).ToString("yyyy-MM-dd");
            string q = "created:>" + since + " stars:>50";
            string url = "https://api.github.com/search/repositories?q=" + Uri.EscapeDataString(q) + "&sort=stars&order=desc&per_page=20";
            string token = hubToken == null || hubToken.Text == null ? "" : hubToken.Text.Trim();
            string json = HubHttpGet(url, token, 15000);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            ArrayList items = HubArr(root, "items");
            if (items == null) return 0;
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Dictionary<string, object> e = items[i] as Dictionary<string, object>;
                if (e == null) continue;
                string title = HubS(e["full_name"]);
                if (title.Length == 0) continue;
                RadarItem it = new RadarItem();
                it.Kind = "opensource";
                it.Title = title;
                it.Source = "GitHub";
                it.Category = HubS(e["language"]);
                it.Desc = HubS(e["description"]);
                it.Url = HubS(e["html_url"]);
                it.End = "";
                it.Worth = "★ " + HubS(e["stargazers_count"]);
                list.Add(it);
                n++;
            }
            Diag.Info("雷达 GitHub 条目=" + n);
            return n;
        }

        int HubRadarSteam(List<RadarItem> list)
        {
            string json = HubHttpGet("https://store.steampowered.com/api/featuredcategories?cc=cn&l=zh", "", 15000); Diag.Info("雷达 Steam 原始长度=" + json.Length);
            object rootObj = new JavaScriptSerializer().DeserializeObject(json);
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            Dictionary<string, object> specials = HubDict(root, "specials");
            ArrayList items = HubArr(specials, "items");
            if (items == null) return 0;
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Dictionary<string, object> e = items[i] as Dictionary<string, object>;
                if (e == null) continue;
                string title = HubS(e["name"]);
                if (title.Length == 0) continue;
                long finalPrice = HubL(e["final_price"]);
                RadarItem it = new RadarItem();
                it.Kind = finalPrice == 0 ? "freebie" : "deal";
                it.Title = title;
                it.Source = "Steam";
                it.Category = T("游戏", "Game");
                it.Desc = T("折扣 ", "Discount ") + HubS(e["discount_percent"]) + "%";
                it.Url = "https://store.steampowered.com/app/" + HubS(e["id"]);
                it.End = "";
                it.Worth = finalPrice == 0 ? T("免费", "Free") : HubS(e["final_price"]) + " " + HubS(e["currency"]);
                list.Add(it);
                n++;
            }
            Diag.Info("雷达 Steam 条目=" + n);
            return n;
        }

        List<RadarItem> HubRadarDedup(List<RadarItem> list)
        {
            List<RadarItem> result = new List<RadarItem>();
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < list.Count; i++)
            {
                RadarItem it = list[i];
                string key = (it.Title == null ? "" : it.Title.Trim().ToLowerInvariant()) + "|" + (it.Source == null ? "" : it.Source);
                if (key.Length < 3 || seen.Contains(key)) continue;
                seen.Add(key);
                result.Add(it);
            }
            return result;
        }

        int HubRadarKindRank(string k)
        {
            if (k == "freebie") return 0;
            if (k == "deal") return 1;
            if (k == "opensource") return 2;
            return 3;
        }

        void HubRadarFill()
        {
            if (hubRadarList == null) return;
            hubRadarList.BeginUpdate();
            hubRadarList.Items.Clear();
            int[] counts = new int[3];
            for (int i = 0; i < hubRadarItems.Count; i++)
            {
                RadarItem it = hubRadarItems[i];
                int k = 0;
                if (it.Kind == "deal") k = 1; else if (it.Kind == "opensource") k = 2;
                if (k < counts.Length) counts[k]++;
                if (hubRadarFilter >= 0 && k != hubRadarFilter) continue;
                string kindText = it.Kind == "freebie" ? T("免费", "Free") : (it.Kind == "deal" ? T("好价", "Deal") : T("开源", "OSS"));
                string when = it.End;
                if (when != null && when.Length > 24) when = when.Substring(0, 24);
                if (string.IsNullOrEmpty(when)) when = it.Worth;
                ListViewItem li = new ListViewItem(new string[] { kindText, it.Title, it.Source, when });
                li.Tag = it;
                if (it.Kind == "freebie") li.ForeColor = UiKit.Paper ? Color.FromArgb(66, 112, 70) : UiKit.A(130, 226, 176);
                else if (it.Kind == "deal") li.ForeColor = UiKit.Paper ? Color.FromArgb(148, 96, 32) : UiKit.A(250, 204, 120);
                hubRadarList.Items.Add(li);
            }
            hubRadarList.EndUpdate();
            HubStyleRadarFilters();
            if (hubRadarList.Items.Count > 0)
            {
                hubRadarList.Items[0].Selected = true;
                hubRadarList.Items[0].Focused = true;
                hubRadarList.Focus();
            }
            HubRadarDetailShow();
            if (hubRadarStatus != null && hubRadarItems.Count == 0)
                hubRadarStatus.Text = T("暂无数据。点「刷新雷达」拉取公开源。", "No data. Press Refresh to fetch public sources.");
        }

        void HubStyleRadarFilters()
        {
            for (int i = 0; i < hubRadarFilters.Length; i++)
            {
                if (hubRadarFilters[i] == null) continue;
                bool on = (i == 0 && hubRadarFilter < 0) || (i > 0 && hubRadarFilter == i - 1);
                RoundBtn b = hubRadarFilters[i] as RoundBtn;
                if (b != null)
                {
                    b.Bg = on ? UiKit.ThemeColor : (UiKit.Paper ? Color.FromArgb(232, 223, 207) : UiKit.A(38, 46, 60));
                    b.Fg = on ? Color.White : C_TEXT;
                    b.Mark = on;
                    b.Ghost = !on;
                }
                hubRadarFilters[i].Invalidate();
            }
        }

        void HubRadarDetailShow()
        {
            if (hubRadarDetail == null || hubRadarList.SelectedItems.Count == 0) return;
            RadarItem it = hubRadarList.SelectedItems[0].Tag as RadarItem;
            if (it == null) return;
            string kind = it.Kind == "freebie" ? T("免费", "Free") : (it.Kind == "deal" ? T("好价", "Deal") : T("开源", "OSS"));
            string s = it.Title + "\r\n" + T("来源：", "Source: ") + it.Source + "　" + T("类型：", "Type: ") + kind;
            if (!string.IsNullOrEmpty(it.End)) s += "　" + T("截止：", "Ends: ") + it.End;
            if (!string.IsNullOrEmpty(it.Worth)) s += "　" + T("价值：", "Worth: ") + it.Worth;
            s += "\r\n" + (it.Desc == null ? "" : it.Desc);
            hubRadarDetail.Text = s;
        }

        void HubRadarOpen()
        {
            if (hubRadarList == null || hubRadarList.SelectedItems.Count == 0) return;
            RadarItem it = hubRadarList.SelectedItems[0].Tag as RadarItem;
            if (it == null || string.IsNullOrEmpty(it.Url)) return;
            try { Process.Start(it.Url); } catch (Exception ex) { hubRadarStatus.Text = T("打开链接失败：", "Open failed: ") + ex.Message; hubRadarStatus.ForeColor = HubErr(); }
        }

        void HubLoadRadarCache()
        {
            try
            {
                string p = Path.Combine(BASE_DIR, "radar_cache.json");
                if (!File.Exists(p)) return;
                string json = File.ReadAllText(p, Encoding.UTF8);
                List<RadarItem> list = new JavaScriptSerializer().Deserialize<List<RadarItem>>(json);
                if (list != null && list.Count > 0)
                {
                    hubRadarItems = list;
                    HubRadarFill();
                    if (hubRadarStatus != null) hubRadarStatus.Text = T("本地缓存：", "Local cache: ") + list.Count + T(" 条 · 点刷新更新", " items · press Refresh to update");
                }
            }
            catch (Exception dgHubCache) { Diag.Swallow("MainForm.HubData.cs:cache", dgHubCache); }
        }

        void HubSaveRadarCache()
        {
            try
            {
                string p = Path.Combine(BASE_DIR, "radar_cache.json");
                string json = new JavaScriptSerializer().Serialize(hubRadarItems);
                File.WriteAllText(p, json, new UTF8Encoding(false));
            }
            catch (Exception dgHubCacheSave) { Diag.Swallow("MainForm.HubData.cs:cacheSave", dgHubCacheSave); }
        }

        Dictionary<string, object> HubDict(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key)) return null;
            return d[key] as Dictionary<string, object>;
        }

        ArrayList HubArr(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key)) return null;
            return HubList(d[key]);
        }

        // JavaScriptSerializer 的嵌套数组有时是 object[] 而不是 ArrayList，统一转成 ArrayList
        ArrayList HubList(object o)
        {
            if (o == null) return null;
            if (o is ArrayList) return (ArrayList)o;
            if (o is object[])
            {
                ArrayList a = new ArrayList();
                a.AddRange((object[])o);
                return a;
            }
            System.Collections.IList il = o as System.Collections.IList;
            if (il != null)
            {
                ArrayList a = new ArrayList();
                for (int i = 0; i < il.Count; i++) a.Add(il[i]);
                return a;
            }
            return null;
        }

        // ================= LINK =================
        void HubRefreshLinks()
        {
            HubEnsureBuilt();
            if (hubLinkList == null) return;
            hubLinkList.BeginUpdate();
            hubLinkList.Items.Clear();
            int count = 0;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface ni = nics[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    IPInterfaceProperties ip = ni.GetIPProperties();
                    string ipv4 = "";
                    try
                    {
                        foreach (UnicastIPAddressInformation u in ip.UnicastAddresses)
                        {
                            if (u.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            { ipv4 = u.Address.ToString(); break; }
                        }
                    }
                    catch (Exception dgHubIp) { Diag.Swallow("MainForm.HubData.cs:ip", dgHubIp); }
                    if (ipv4.Length == 0) continue;
                    string gw = "";
                    try
                    {
                        foreach (GatewayIPAddressInformation g in ip.GatewayAddresses)
                        {
                            if (g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            { gw = g.Address.ToString(); break; }
                        }
                    }
                    catch (Exception dgHubGw) { Diag.Swallow("MainForm.HubData.cs:gw", dgHubGw); }
                    LinkRow row = new LinkRow();
                    row.Name = ni.Name;
                    row.Type = HubLinkType(ni.NetworkInterfaceType);
                    row.Speed = ni.Speed > 0 ? (ni.Speed / 1000000).ToString("0") + " Mbps" : "—";
                    row.IPv4 = ipv4;
                    row.Gateway = gw.Length > 0 ? gw : "—";
                    row.Latency = "—";
                    ListViewItem li = new ListViewItem(new string[] { row.Name, row.Type, row.Speed, row.IPv4, row.Gateway, row.Latency });
                    li.Tag = row;
                    hubLinkList.Items.Add(li);
                    count++;
                }
            }
            catch (Exception ex)
            {
                if (hubLinkStatus != null) { hubLinkStatus.Text = T("枚举网卡失败：", "Adapter enum failed: ") + ex.Message; hubLinkStatus.ForeColor = HubErr(); }
            }
            hubLinkList.EndUpdate();
            if (hubLinkStatus != null)
            {
                hubLinkStatus.Text = T("活动网卡 ", "Active adapters ") + count + T(" 张 · 双击打开系统网络设置", " · double-click opens Windows network settings");
                hubLinkStatus.ForeColor = C_SUB;
            }
        }

        string HubLinkType(NetworkInterfaceType t)
        {
            switch (t)
            {
                case NetworkInterfaceType.Ethernet: return T("有线", "Ethernet");
                case NetworkInterfaceType.Wireless80211: return T("无线", "Wi-Fi");
                case NetworkInterfaceType.Ppp: return T("拨号", "PPP");
                case NetworkInterfaceType.Tunnel: return T("隧道", "Tunnel");
                default: return t.ToString();
            }
        }

        void HubProbeLinks()
        {
            HubEnsureBuilt();
            if (hubLinkList == null || hubLinkList.Items.Count == 0) { HubRefreshLinks(); return; }
            if (hubLinkStatus != null) { hubLinkStatus.Text = T("正在体检网关与外网延迟…", "Probing gateway and internet latency…"); hubLinkStatus.ForeColor = C_SUB; }
            List<LinkRow> rows = new List<LinkRow>();
            for (int i = 0; i < hubLinkList.Items.Count; i++)
            {
                LinkRow r = hubLinkList.Items[i].Tag as LinkRow;
                if (r != null) rows.Add(r);
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    LinkRow r = rows[i];
                    string gw = r.Gateway == "—" ? "" : r.Gateway;
                    long g = HubPing(gw);
                    long w = HubPing("223.5.5.5");
                    string text = (gw.Length > 0 ? (g > 0 ? g + " ms" : T("失败", "fail")) : "—") + " / " + (w > 0 ? w + " ms" : T("失败", "fail"));
                    r.Latency = text;
                    LinkRow rr = r;
                    HubUi(delegate
                    {
                        for (int k = 0; k < hubLinkList.Items.Count; k++)
                        {
                            LinkRow x = hubLinkList.Items[k].Tag as LinkRow;
                            if (x == rr) { hubLinkList.Items[k].SubItems[5].Text = rr.Latency; break; }
                        }
                    });
                }
                HubUi(delegate
                {
                    if (hubLinkStatus != null)
                    {
                        hubLinkStatus.Text = T("体检完成：延迟格式为「网关 / 外网」，数值为单次 ICMP 往返。", "Probe done: latency is gateway / internet, single ICMP round-trip.");
                        hubLinkStatus.ForeColor = C_SUB;
                    }
                });
            });
        }

        long HubPing(string host)
        {
            if (string.IsNullOrEmpty(host)) return -1;
            try
            {
                using (Ping p = new Ping())
                {
                    PingReply r = p.Send(host, 1600);
                    if (r != null && r.Status == IPStatus.Success) return r.RoundtripTime;
                }
            }
            catch (Exception dgHubPing) { Diag.Swallow("MainForm.HubData.cs:ping", dgHubPing); }
            return -1;
        }

        void HubDetectHypoMux(bool verbose)
        {
            HubEnsureBuilt();
            string found = "";
            List<string> paths = new List<string>();
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (pf.Length > 0) paths.Add(Path.Combine(pf, "HypoMux", "HypoMux.exe"));
                if (pf86.Length > 0) paths.Add(Path.Combine(pf86, "HypoMux", "HypoMux.exe"));
                if (la.Length > 0) paths.Add(Path.Combine(la, "Programs", "HypoMux", "HypoMux.exe"));
            }
            catch (Exception dgHubPaths) { Diag.Swallow("MainForm.HubData.cs:paths", dgHubPaths); }
            for (int i = 0; i < paths.Count; i++)
            {
                try { if (File.Exists(paths[i])) { found = paths[i]; break; } } catch (Exception dgHubExists) { Diag.Swallow("MainForm.HubData.cs:exists", dgHubExists); }
            }
            if (found.Length == 0)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo("where.exe", "hypomux.exe");
                    psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
                    using (Process p = Process.Start(psi))
                    {
                        string outp = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(1500);
                        string[] ls = outp.Replace("\r", "\n").Split(new char[] { '\n' });
                        for (int i = 0; i < ls.Length; i++)
                        {
                            string s = ls[i].Trim();
                            if (s.Length > 0 && File.Exists(s)) { found = s; break; }
                        }
                    }
                }
                catch (Exception dgHubWhere) { Diag.Swallow("MainForm.HubData.cs:where", dgHubWhere); }
            }
            hubHypoPath = found;
            if (hubHypoState != null)
            {
                if (found.Length > 0)
                {
                    hubHypoState.Text = T("已检测到：", "Detected: ") + found;
                    hubHypoState.ForeColor = HubOk();
                    if (hubHypoRun != null)
                    {
                        hubHypoRun.Enabled = true;
                        RoundBtn rb = hubHypoRun as RoundBtn;
                        if (rb != null) { rb.Bg = UiKit.ThemeColor; rb.Fg = Color.White; }
                        hubHypoRun.Invalidate();
                    }
                }
                else
                {
                    hubHypoState.Text = T("未检测到本机安装 · 可打开官网了解", "Not installed · open the website to learn more");
                    hubHypoState.ForeColor = C_SUB;
                    if (hubHypoRun != null)
                    {
                        hubHypoRun.Enabled = false;
                        RoundBtn rb = hubHypoRun as RoundBtn;
                        if (rb != null) { rb.Bg = UiKit.A(38, 46, 60); rb.Fg = UiKit.A(110, 121, 136); }
                        hubHypoRun.Invalidate();
                    }
                }
            }
            if (verbose && found.Length == 0 && hubLinkStatus != null)
            {
                hubLinkStatus.Text = T("未发现 HypoMux；本页不会自动下载或安装外部程序。", "HypoMux not found; this page will not auto-download or install external software.");
                hubLinkStatus.ForeColor = HubWarn();
            }
        }

        void HubLaunchHypoMux()
        {
            if (string.IsNullOrEmpty(hubHypoPath) || !File.Exists(hubHypoPath))
            {
                HubDetectHypoMux(true);
                return;
            }
            try { Process.Start(hubHypoPath); }
            catch (Exception ex)
            {
                if (hubLinkStatus != null) { hubLinkStatus.Text = T("启动 HypoMux 失败：", "Launch failed: ") + ex.Message; hubLinkStatus.ForeColor = HubErr(); }
            }
        }
    }
}


