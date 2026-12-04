using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ShutdownTool
{
    // B 站原生解析/下载：只调用 bilibili 公开 Web API，不接第三方解析站，不绕过登录、付费墙或 DRM。
    // 匿名状态通常最高 480P；用户把浏览器 Cookie 写入 bilibili_cookie.txt 后，可读取账号有权访问的清晰度。
    static class BilibiliCore
    {
        public const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
        public const string REF = "https://www.bilibili.com/";
        const string API = "https://api.bilibili.com";

        static BilibiliCore()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch (Exception dg0) { Diag.Swallow("BilibiliCore.tls", dg0); }
        }

        public class BiliPage
        {
            public int Index;
            public long Cid;
            public string Part;
            public int Duration;
        }

        public class BiliQuality
        {
            public int Qn;
            public int Height;
            public string Name;
            public string Codec;
            public string VideoUrl;
            public string AudioUrl;
            public long VideoBytes;
            public long AudioBytes;
            public List<string> Segments = new List<string>();
            public bool IsDurl;
        }

        public class BiliVideo
        {
            public string SourceUrl;
            public string Bvid;
            public string Aid;
            public string Title;
            public string Author;
            public string Cover;
            public string Desc;
            public int Duration;
            public int SelectedPage;
            public List<BiliPage> Pages = new List<BiliPage>();
            public List<BiliQuality> Qualities = new List<BiliQuality>();
        }

        public static string CookieFile(string baseDir)
        {
            return Path.Combine(baseDir, "bilibili_cookie.txt");
        }

        public static string LoadCookie(string baseDir)
        {
            try
            {
                string p = CookieFile(baseDir);
                if (!File.Exists(p)) return "";
                return File.ReadAllText(p, Encoding.UTF8).Trim();
            }
            catch (Exception dg) { Diag.Swallow("BilibiliCore.cookie-read", dg); return ""; }
        }

        public static bool SaveCookie(string baseDir, string cookie)
        {
            try
            {
                File.WriteAllText(CookieFile(baseDir), cookie == null ? "" : cookie.Trim(), new UTF8Encoding(false));
                return true;
            }
            catch (Exception dg) { Diag.Swallow("BilibiliCore.cookie-save", dg); return false; }
        }

        public static bool IsBilibiliUrl(string input)
        {
            string u = ExtractUrl(input);
            if (u.Length == 0) return false;
            string h = "";
            try { h = new Uri(u).Host.ToLowerInvariant(); } catch (Exception dg) { Diag.Swallow("BilibiliCore.host", dg); }
            return h == "b23.tv" || h.EndsWith(".b23.tv") || h == "bilibili.com" || h.EndsWith(".bilibili.com");
        }

        public static string ExtractUrl(string input)
        {
            if (input == null) return "";
            string s = input.Trim();
            Match m = Regex.Match(s, @"https?://[^\s<>""']+", RegexOptions.IgnoreCase);
            if (m.Success) s = m.Value.TrimEnd('.', ',', ';', '，', '。', '；', '：', ')', '）', ']', '】');
            else
            {
                if (s.IndexOf("b23.tv", StringComparison.OrdinalIgnoreCase) >= 0)
                    return "https://" + s.TrimStart('/', ' ');
                Match bv = Regex.Match(s, @"[Bb][Vv][0-9A-Za-z]{10}");
                if (bv.Success) return "https://www.bilibili.com/video/" + bv.Value;
                Match av = Regex.Match(s, @"[Aa][Vv]\d{1,12}");
                if (av.Success) return "https://www.bilibili.com/video/" + av.Value;
            }
            return s;
        }

        public static string ResolveUrl(string input, out string err)
        {
            err = "";
            string u = ExtractUrl(input);
            if (u.Length == 0) { err = "链接为空"; return ""; }
            if (!u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) u = "https://" + u;
            try
            {
                Uri uri = new Uri(u);
                string host = uri.Host.ToLowerInvariant();
                if (host == "b23.tv" || host.EndsWith(".b23.tv"))
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(u);
                    req.UserAgent = UA;
                    req.Referer = REF;
                    req.AllowAutoRedirect = true;
                    req.MaximumAutomaticRedirections = 8;
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 20000;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                        return resp.ResponseUri == null ? u : resp.ResponseUri.ToString();
                }
                return u;
            }
            catch (Exception ex)
            {
                err = "短链解析失败：" + FirstLine(ex.Message);
                return u;
            }
        }

        static string FirstLine(string s)
        {
            if (s == null) return "";
            string[] ls = s.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return ls.Length > 0 ? ls[0] : s;
        }

        public static BiliVideo Parse(string input, string baseDir, out string err)
        {
            err = "";
            string url = ResolveUrl(input, out err);
            if (err.Length > 0) return null;
            string bvid = "", aid = "";
            Match bm = Regex.Match(url, @"[Bb][Vv][0-9A-Za-z]{10}");
            if (bm.Success) bvid = bm.Value;
            Match am = Regex.Match(url, @"/[Aa][Vv](\d{1,12})");
            if (am.Success) aid = am.Groups[1].Value;
            if (bvid.Length == 0 && aid.Length == 0)
            {
                err = "没有识别到 BV / av 号；请粘贴 B 站视频链接或 b23.tv 短链。";
                return null;
            }

            string cookie = LoadCookie(baseDir);
            string api = API + "/x/web-interface/view?" + (bvid.Length > 0 ? "bvid=" + bvid : "aid=" + aid);
            string json = GetText(api, cookie, out err);
            if (json.Length == 0) return null;
            Dictionary<string, object> root = JsonObj(json);
            int code = IOf(root, "code");
            if (code != 0)
            {
                err = "B 站接口返回 " + code + "：" + SOf(root, "message") + "（稿件不可见、地区限制或需要登录）";
                return null;
            }
            Dictionary<string, object> data = DObj(root, "data");
            if (data == null) { err = "B 站返回空数据"; return null; }

            BiliVideo v = new BiliVideo();
            v.SourceUrl = url;
            v.Bvid = SOf(data, "bvid");
            v.Aid = SOf(data, "aid");
            v.Title = SOf(data, "title");
            v.Cover = SOf(data, "pic");
            if (v.Cover.StartsWith("//")) v.Cover = "https:" + v.Cover;
            v.Desc = SOf(data, "desc");
            v.Duration = IOf(data, "duration");
            Dictionary<string, object> owner = DObj(data, "owner");
            v.Author = owner == null ? "" : SOf(owner, "name");

            List<Dictionary<string, object>> pages = DList(data, "pages");
            for (int i = 0; i < pages.Count; i++)
            {
                BiliPage p = new BiliPage();
                p.Index = IOf(pages[i], "page");
                p.Cid = LOf(pages[i], "cid");
                p.Part = SOf(pages[i], "part");
                p.Duration = IOf(pages[i], "duration");
                v.Pages.Add(p);
            }
            if (v.Pages.Count == 0)
            {
                BiliPage p = new BiliPage();
                p.Index = 1;
                p.Cid = LOf(data, "cid");
                p.Part = v.Title;
                p.Duration = v.Duration;
                v.Pages.Add(p);
            }

            int pno = 1;
            Match pm = Regex.Match(url, @"[?&]p=(\d+)");
            if (pm.Success) int.TryParse(pm.Groups[1].Value, out pno);
            if (pno < 1 || pno > v.Pages.Count) pno = 1;
            v.SelectedPage = pno - 1;
            BiliPage page = v.Pages[v.SelectedPage];

            string purl = API + "/x/player/playurl?bvid=" + Uri.EscapeDataString(v.Bvid) + "&cid=" + page.Cid
                + "&qn=127&fnval=4048&fnver=0&fourk=1";
            string pjson = GetText(purl, cookie, out err);
            if (pjson.Length == 0) return null;
            Dictionary<string, object> proot = JsonObj(pjson);
            int pcode = IOf(proot, "code");
            if (pcode != 0)
            {
                // 某些稿件不接受 fnval=4048，退回标准 DASH 请求。
                purl = API + "/x/player/playurl?bvid=" + Uri.EscapeDataString(v.Bvid) + "&cid=" + page.Cid
                    + "&qn=80&fnval=16&fnver=0&fourk=1";
                pjson = GetText(purl, cookie, out err);
                if (pjson.Length == 0) return null;
                proot = JsonObj(pjson);
                pcode = IOf(proot, "code");
                if (pcode != 0)
                {
                    err = "B 站取流失败 " + pcode + "：" + SOf(proot, "message");
                    return null;
                }
            }
            Dictionary<string, object> pdata = DObj(proot, "data");
            if (pdata == null) { err = "B 站没有返回播放数据"; return null; }

            List<Dictionary<string, object>> support = DList(pdata, "support_formats");
            Dictionary<int, string> qnames = new Dictionary<int, string>();
            for (int i = 0; i < support.Count; i++)
            {
                int q = IOf(support[i], "quality");
                string nm = SOf(support[i], "new_description");
                if (nm.Length == 0) nm = SOf(support[i], "display_desc");
                if (q > 0 && nm.Length > 0) qnames[q] = nm;
            }

            Dictionary<string, object> dash = DObj(pdata, "dash");
            if (dash != null)
            {
                List<Dictionary<string, object>> videos = DList(dash, "video");
                Dictionary<int, Dictionary<string, object>> best = new Dictionary<int, Dictionary<string, object>>();
                for (int i = 0; i < videos.Count; i++)
                {
                    Dictionary<string, object> x = videos[i];
                    int q = IOf(x, "id");
                    if (q <= 0) continue;
                    Dictionary<string, object> old;
                    if (!best.TryGetValue(q, out old) || BetterVideo(x, old)) best[q] = x;
                }
                List<Dictionary<string, object>> audios = DList(dash, "audio");
                Dictionary<string, object> bestAudio = null;
                for (int i = 0; i < audios.Count; i++)
                {
                    if (bestAudio == null || LOf(audios[i], "bandwidth") > LOf(bestAudio, "bandwidth")) bestAudio = audios[i];
                }
                Dictionary<string, object> flac = DObj(dash, "flac");
                if (flac != null)
                {
                    Dictionary<string, object> fa = DObj(flac, "audio");
                    if (fa != null && (bestAudio == null || LOf(fa, "bandwidth") > LOf(bestAudio, "bandwidth"))) bestAudio = fa;
                }
                string audioUrl = bestAudio == null ? "" : UrlOf(bestAudio);
                long audioBytes = bestAudio == null ? 0 : EstimateBytes(bestAudio, page.Duration > 0 ? page.Duration : v.Duration);

                foreach (KeyValuePair<int, Dictionary<string, object>> kv in best)
                {
                    BiliQuality q = new BiliQuality();
                    q.Qn = kv.Key;
                    q.Height = IOf(kv.Value, "height");
                    q.Codec = CodecName(SOf(kv.Value, "codecs"));
                    q.VideoUrl = UrlOf(kv.Value);
                    q.AudioUrl = audioUrl;
                    q.VideoBytes = EstimateBytes(kv.Value, page.Duration > 0 ? page.Duration : v.Duration);
                    q.AudioBytes = audioBytes;
                    q.Name = qnames.ContainsKey(q.Qn) ? qnames[q.Qn] : QualityName(q.Qn, q.Height);
                    v.Qualities.Add(q);
                }
                v.Qualities.Sort(delegate(BiliQuality a, BiliQuality b)
                {
                    int c = b.Height.CompareTo(a.Height);
                    return c != 0 ? c : b.Qn.CompareTo(a.Qn);
                });
            }

            if (v.Qualities.Count == 0)
            {
                List<Dictionary<string, object>> durl = DList(pdata, "durl");
                if (durl.Count > 0)
                {
                    BiliQuality q = new BiliQuality();
                    q.Qn = IOf(pdata, "quality");
                    q.Height = IOf(pdata, "quality") >= 80 ? 1080 : (IOf(pdata, "quality") >= 64 ? 720 : 480);
                    q.Name = qnames.ContainsKey(q.Qn) ? qnames[q.Qn] : QualityName(q.Qn, q.Height);
                    q.Codec = "MP4";
                    q.IsDurl = true;
                    for (int i = 0; i < durl.Count; i++)
                    {
                        string u = SOf(durl[i], "url");
                        if (u.Length > 0) q.Segments.Add(u);
                    }
                    if (q.Segments.Count > 0) v.Qualities.Add(q);
                }
            }

            if (v.Qualities.Count == 0)
            {
                err = "没有拿到可下载的视频流；可能是番剧/地区限制/需要登录。";
                return null;
            }
            if (cookie.Length == 0 && MaxHeight(v) <= 480)
                err = "匿名状态最高 480P；把浏览器 Cookie 写入 bilibili_cookie.txt 可解锁账号有权访问的 1080P。";
            return v;
        }

        static int MaxHeight(BiliVideo v)
        {
            int h = 0;
            for (int i = 0; i < v.Qualities.Count; i++) if (v.Qualities[i].Height > h) h = v.Qualities[i].Height;
            return h;
        }

        static bool BetterVideo(Dictionary<string, object> x, Dictionary<string, object> old)
        {
            int nx = CodecRank(SOf(x, "codecs")), no = CodecRank(SOf(old, "codecs"));
            if (nx != no) return nx > no;
            return LOf(x, "bandwidth") > LOf(old, "bandwidth");
        }

        static int CodecRank(string codecs)
        {
            codecs = codecs == null ? "" : codecs.ToLowerInvariant();
            if (codecs.StartsWith("avc")) return 3;
            if (codecs.StartsWith("hev") || codecs.StartsWith("hvc")) return 2;
            if (codecs.StartsWith("av01")) return 1;
            return 0;
        }

        static string CodecName(string codecs)
        {
            codecs = codecs == null ? "" : codecs.ToLowerInvariant();
            if (codecs.StartsWith("avc")) return "AVC";
            if (codecs.StartsWith("hev") || codecs.StartsWith("hvc")) return "HEVC";
            if (codecs.StartsWith("av01")) return "AV1";
            return "";
        }

        static string QualityName(int qn, int h)
        {
            if (qn == 127) return "8K";
            if (qn == 126) return "杜比视界";
            if (qn == 125) return "HDR";
            if (qn == 120) return "4K";
            if (qn == 116) return "1080P60";
            if (qn == 112) return "1080P+";
            if (qn == 80) return "1080P";
            if (qn == 74) return "720P60";
            if (qn == 64) return "720P";
            if (qn == 32) return "480P";
            if (qn == 16) return "360P";
            return h > 0 ? h + "P" : "视频";
        }

        static string UrlOf(Dictionary<string, object> d)
        {
            string u = SOf(d, "baseUrl");
            if (u.Length == 0) u = SOf(d, "base_url");
            if (u.Length == 0)
            {
                List<Dictionary<string, object>> backup = DList(d, "backupUrl");
                if (backup.Count == 0) backup = DList(d, "backup_url");
                if (backup.Count > 0) u = SOf(backup[0], "url");
            }
            return u;
        }

        static long EstimateBytes(Dictionary<string, object> d, int duration)
        {
            long bw = LOf(d, "bandwidth");
            if (bw <= 0) bw = LOf(d, "bandwidth");
            if (bw <= 0 || duration <= 0) return 0;
            return bw / 8 * duration;
        }

        public static string MakeSafeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "B站视频";
            s = Regex.Replace(s, @"[\\/:*?""<>|\r\n\t]", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length > 96) s = s.Substring(0, 96).Trim();
            if (s.Length == 0) s = "B站视频";
            return s.TrimEnd('.');
        }

        public static bool Download(BiliVideo v, BiliQuality q, string outDir, bool audioOnly, bool saveCover, bool saveSub,
            string baseDir, Action<int, string> progress, out string outFile, out string err)
        {
            outFile = "";
            err = "";
            if (v == null || q == null) { err = "没有可下载的 B 站视频"; return false; }
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string baseName = MakeSafeName(v.Title);
            BiliPage page = v.Pages[v.SelectedPage];
            if (v.Pages.Count > 1)
                baseName += " - P" + (v.SelectedPage + 1) + " " + MakeSafeName(page.Part);
            string cookie = LoadCookie(baseDir);
            string ff = VideoProCore.Ffmpeg(baseDir);
            string tmpDir = Path.Combine(Path.GetTempPath(), "mtb_bili_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            long doneBytes = 0;
            long totalBytes = Math.Max(0, q.VideoBytes + q.AudioBytes);
            try
            {
                if (audioOnly)
                {
                    if (q.AudioUrl.Length == 0) { err = "该清晰度没有独立音轨"; return false; }
                    if (ff.Length == 0) { err = "缺少 ffmpeg，无法转 mp3；请先在视频页部署 FFmpeg"; return false; }
                    string ta = Path.Combine(tmpDir, "audio.m4s");
                    long got = 0;
                    if (!DownloadUrl(q.AudioUrl, ta, cookie, 0, q.AudioBytes, progress, out got, out err)) return false;
                    outFile = UniquePath(outDir, baseName, ".mp3");
                    string log = VideoProCore.Run(ff, "-hide_banner -y -i \"" + ta + "\" -vn -c:a libmp3lame -b:a 192k \"" + outFile + "\"", 1200000, null);
                    if (!File.Exists(outFile)) { err = "转 mp3 失败：" + Tail(log); return false; }
                    if (progress != null) progress(100, "音频完成");
                }
                else if (q.IsDurl)
                {
                    if (q.Segments.Count == 0) { err = "没有可下载的分段地址"; return false; }
                    List<string> parts = new List<string>();
                    for (int i = 0; i < q.Segments.Count; i++)
                    {
                        string tp = Path.Combine(tmpDir, "seg" + i + ".mp4");
                        long got = 0;
                        if (!DownloadUrl(q.Segments[i], tp, cookie, doneBytes, totalBytes > 0 ? totalBytes : 0, progress, out got, out err)) return false;
                        doneBytes += got;
                        parts.Add(tp);
                    }
                    outFile = UniquePath(outDir, baseName, ".mp4");
                    if (parts.Count == 1)
                    {
                        File.Move(parts[0], outFile);
                    }
                    else
                    {
                        if (ff.Length == 0) { err = "分段视频需要 FFmpeg 合并"; return false; }
                        string list = Path.Combine(tmpDir, "list.txt");
                        StringBuilder sb = new StringBuilder();
                        for (int i = 0; i < parts.Count; i++) sb.AppendLine("file '" + parts[i].Replace("\\", "/") + "'");
                        File.WriteAllText(list, sb.ToString(), Encoding.UTF8);
                        string log = VideoProCore.Run(ff, "-hide_banner -y -f concat -safe 0 -i \"" + list + "\" -c copy \"" + outFile + "\"", 1200000, null);
                        if (!File.Exists(outFile)) { err = "分段合并失败：" + Tail(log); return false; }
                    }
                }
                else
                {
                    if (q.VideoUrl.Length == 0) { err = "没有拿到视频流地址"; return false; }
                    string tv = Path.Combine(tmpDir, "video.m4s");
                    long gotV = 0;
                    if (!DownloadUrl(q.VideoUrl, tv, cookie, 0, q.VideoBytes, progress, out gotV, out err)) return false;
                    string ta = "";
                    if (q.AudioUrl.Length > 0)
                    {
                        ta = Path.Combine(tmpDir, "audio.m4s");
                        long gotA = 0;
                        if (!DownloadUrl(q.AudioUrl, ta, cookie, q.VideoBytes, totalBytes, progress, out gotA, out err)) return false;
                    }
                    outFile = UniquePath(outDir, baseName, ".mp4");
                    if (ff.Length == 0)
                    {
                        err = "B 站高清为音视频分离流，需要 FFmpeg 合并；请先在视频页部署 FFmpeg";
                        return false;
                    }
                    string args = "-hide_banner -y -i \"" + tv + "\"";
                    if (ta.Length > 0) args += " -i \"" + ta + "\"";
                    args += " -c copy -movflags +faststart \"" + outFile + "\"";
                    string log = VideoProCore.Run(ff, args, 1800000, null);
                    if (!File.Exists(outFile)) { err = "合并失败：" + Tail(log); return false; }
                }

                if (saveCover && v.Cover.Length > 0)
                {
                    try
                    {
                        string cdir = Path.Combine(outDir, "封面");
                        if (!Directory.Exists(cdir)) Directory.CreateDirectory(cdir);
                        string cp = UniquePath(cdir, baseName, ".jpg");
                        long got = 0;
                        string ce = "";
                        DownloadUrl(v.Cover, cp, cookie, 0, 0, null, out got, out ce);
                    }
                    catch (Exception dgc) { Diag.Swallow("BilibiliCore.cover", dgc); }
                }
                if (saveSub)
                {
                    try { DownloadSubtitle(v, outDir, baseName, cookie, baseDir); }
                    catch (Exception dgs) { Diag.Swallow("BilibiliCore.subtitle", dgs); }
                }
                if (progress != null) progress(100, "完成");
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch (Exception dg) { Diag.Swallow("BilibiliCore.tmp-clean", dg); }
            }
        }

        static bool DownloadUrl(string url, string file, string cookie, long baseBytes, long totalBytes,
            Action<int, string> progress, out long written, out string err)
        {
            written = 0;
            err = "";
            try
            {
                string cur = url;
                for (int hop = 0; hop < 6; hop++)
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(cur);
                    req.UserAgent = UA;
                    req.Referer = REF;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 60000;
                    req.AllowAutoRedirect = false;
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    req.Accept = "*/*";
                    try { req.Headers["Origin"] = "https://www.bilibili.com"; } catch (Exception dgo) { Diag.Swallow("BilibiliCore.origin", dgo); }
                    SetCookies(req, cookie);
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        int sc = (int)resp.StatusCode;
                        if (sc == 301 || sc == 302 || sc == 303 || sc == 307 || sc == 308)
                        {
                            string loc = resp.Headers["Location"];
                            if (string.IsNullOrEmpty(loc)) { err = "CDN 跳转缺少地址"; return false; }
                            cur = new Uri(req.RequestUri, loc).ToString();
                            continue;
                        }
                        if (sc >= 400) { err = "HTTP " + sc + " " + resp.StatusDescription; return false; }

                        using (Stream rs = resp.GetResponseStream())
                        using (FileStream fs = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            byte[] buf = new byte[65536];
                            long len = resp.ContentLength;
                            long local = 0;
                            DateTime last = DateTime.MinValue;
                            while (true)
                            {
                                int n = rs.Read(buf, 0, buf.Length);
                                if (n <= 0) break;
                                fs.Write(buf, 0, n);
                                local += n;
                                written += n;
                                if (progress != null && (DateTime.Now - last).TotalMilliseconds >= 180)
                                {
                                    last = DateTime.Now;
                                    long denom = totalBytes > 0 ? totalBytes : (len > 0 ? len : 0);
                                    long numer = baseBytes + local;
                                    int pct = denom > 0 ? (int)Math.Min(99, numer * 100 / denom) : -1;
                                    string msg = Human(local) + (len > 0 ? " / " + Human(len) : "");
                                    progress(pct, msg);
                                }
                            }
                            if (progress != null)
                            {
                                long denomEnd = totalBytes > 0 ? totalBytes : (len > 0 ? len : 0);
                                int endPct = denomEnd > 0 ? (int)Math.Min(99, (baseBytes + written) * 100 / denomEnd) : -1;
                                progress(endPct, Human(written));
                            }
                        }
                        return true;
                    }
                }
                err = "CDN 跳转次数过多";
                return false;
            }
            catch (Exception ex)
            {
                err = FirstLine(ex.Message);
                try { if (File.Exists(file)) File.Delete(file); } catch (Exception dg) { Diag.Swallow("BilibiliCore.dl-clean", dg); }
                return false;
            }
        }

        static void DownloadSubtitle(BiliVideo v, string outDir, string baseName, string cookie, string baseDir)
        {
            string gerr = "";
            string json = GetText(API + "/x/player/v2?bvid=" + Uri.EscapeDataString(v.Bvid) + "&cid=" + v.Pages[v.SelectedPage].Cid, cookie, out gerr);
            if (json.Length == 0) return;
            Dictionary<string, object> root = JsonObj(json);
            Dictionary<string, object> data = DObj(root, "data");
            if (data == null) return;
            Dictionary<string, object> sub = DObj(data, "subtitle");
            if (sub == null) return;
            List<Dictionary<string, object>> arr = DList(sub, "subtitles");
            if (arr.Count == 0) return;
            Dictionary<string, object> pick = null;
            for (int i = 0; i < arr.Count; i++)
            {
                string lan = SOf(arr[i], "lan").ToLowerInvariant();
                if (pick == null && (lan.StartsWith("zh") || lan.StartsWith("ai-zh"))) pick = arr[i];
            }
            if (pick == null) pick = arr[0];
            string su = SOf(pick, "subtitle_url");
            if (su.Length == 0) return;
            if (su.StartsWith("//")) su = "https:" + su;
            else if (su.StartsWith("/")) su = "https://www.bilibili.com" + su;
            string sj = GetText(su, cookie, out gerr);
            if (sj.Length == 0) return;
            Dictionary<string, object> sr = JsonObj(sj);
            List<Dictionary<string, object>> body = DList(sr, "body");
            if (body.Count == 0) return;
            string dir = Path.Combine(outDir, "字幕");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string dst = UniquePath(dir, baseName, ".srt");
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < body.Count; i++)
            {
                double from = DOf(body[i], "from");
                double to = DOf(body[i], "to");
                string text = SOf(body[i], "content");
                sb.AppendLine((i + 1).ToString());
                sb.AppendLine(SrtTime(from) + " --> " + SrtTime(to));
                sb.AppendLine(text);
                sb.AppendLine();
            }
            File.WriteAllText(dst, sb.ToString(), new UTF8Encoding(false));
        }

        static string SrtTime(double sec)
        {
            if (sec < 0) sec = 0;
            int ms = (int)Math.Round(sec * 1000);
            int h = ms / 3600000; ms %= 3600000;
            int m = ms / 60000; ms %= 60000;
            int s = ms / 1000; ms %= 1000;
            return h.ToString("00") + ":" + m.ToString("00") + ":" + s.ToString("00") + "," + ms.ToString("000");
        }

        static string Human(long b)
        {
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("0.00") + " GB";
            if (b >= 1048576L) return (b / 1048576.0).ToString("0.0") + " MB";
            if (b >= 1024L) return (b / 1024.0).ToString("0.0") + " KB";
            return b + " B";
        }

        static string Tail(string s)
        {
            if (s == null) return "";
            s = s.Trim();
            return s.Length <= 220 ? s : s.Substring(s.Length - 220);
        }

        static string UniquePath(string dir, string name, string ext)
        {
            string p = Path.Combine(dir, MakeSafeName(name) + ext);
            if (!File.Exists(p)) return p;
            for (int i = 2; i < 9999; i++)
            {
                p = Path.Combine(dir, MakeSafeName(name) + " (" + i + ")" + ext);
                if (!File.Exists(p)) return p;
            }
            return Path.Combine(dir, MakeSafeName(name) + "_" + DateTime.Now.Ticks + ext);
        }

        static void SetCookies(HttpWebRequest req, string cookie)
        {
            if (string.IsNullOrEmpty(cookie)) return;
            try
            {
                CookieContainer cc = new CookieContainer();
                string[] parts = cookie.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (p.Length == 0) continue;
                    try { cc.SetCookies(req.RequestUri, p); } catch (Exception dg) { Diag.Swallow("BilibiliCore.cookie-item", dg); }
                }
                req.CookieContainer = cc;
            }
            catch (Exception dg) { Diag.Swallow("BilibiliCore.cookies", dg); }
        }

        static string GetText(string url, string cookie, out string err)
        {
            err = "";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = UA;
                req.Referer = REF;
                req.Timeout = 25000;
                req.ReadWriteTimeout = 30000;
                req.AllowAutoRedirect = true;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                req.Headers["Accept-Language"] = "zh-CN,zh;q=0.9";
                SetCookies(req, cookie);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException wex)
            {
                try
                {
                    if (wex.Response != null)
                        using (StreamReader sr = new StreamReader(wex.Response.GetResponseStream(), Encoding.UTF8))
                            err = FirstLine(sr.ReadToEnd());
                    else err = FirstLine(wex.Message);
                }
                catch { err = FirstLine(wex.Message); }
                return "";
            }
            catch (Exception ex)
            {
                err = FirstLine(ex.Message);
                return "";
            }
        }

        static Dictionary<string, object> JsonObj(string json)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = int.MaxValue;
                return ser.Deserialize<Dictionary<string, object>>(json);
            }
            catch (Exception dg) { Diag.Swallow("BilibiliCore.json", dg); return null; }
        }

        static Dictionary<string, object> DObj(Dictionary<string, object> d, string k)
        {
            if (d == null) return null;
            object v;
            if (d.TryGetValue(k, out v)) return v as Dictionary<string, object>;
            return null;
        }

        static List<Dictionary<string, object>> DList(Dictionary<string, object> d, string k)
        {
            List<Dictionary<string, object>> r = new List<Dictionary<string, object>>();
            if (d == null) return r;
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return r;
            object[] arr = v as object[];
            if (arr == null)
            {
                System.Collections.ArrayList al = v as System.Collections.ArrayList;
                if (al != null)
                {
                    arr = new object[al.Count];
                    for (int i = 0; i < al.Count; i++) arr[i] = al[i];
                }
            }
            if (arr == null) return r;
            for (int i = 0; i < arr.Length; i++)
            {
                Dictionary<string, object> x = arr[i] as Dictionary<string, object>;
                if (x != null) r.Add(x);
            }
            return r;
        }

        static string SOf(Dictionary<string, object> d, string k)
        {
            if (d == null) return "";
            object v;
            if (!d.TryGetValue(k, out v) || v == null) return "";
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static int IOf(Dictionary<string, object> d, string k)
        {
            int n = 0;
            int.TryParse(SOf(d, k), out n);
            return n;
        }

        static long LOf(Dictionary<string, object> d, string k)
        {
            long n = 0;
            long.TryParse(SOf(d, k), out n);
            return n;
        }

        static double DOf(Dictionary<string, object> d, string k)
        {
            double n = 0;
            double.TryParse(SOf(d, k), NumberStyles.Any, CultureInfo.InvariantCulture, out n);
            return n;
        }
    }
}
