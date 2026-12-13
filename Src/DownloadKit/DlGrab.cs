using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml;

namespace ShutdownTool
{
    /// <summary>抓取页的持久化配置。</summary>
    class GrabCfg
    {
        public string RssUrl = "";
        public bool RssOn = false;
        public int RssMin = 30;
        public bool ClipOn = false;
        public bool AutoQueue = true;
        public bool HookOn = false;
        public int HookPort = 47801;
        public string HookToken = "";
    }

    /// <summary>
    /// v21 下载中心 · 抓取页后端：网页链接抽取、RSS/Atom 读取、已读记录、配置存取。
    /// 只用 .NET 自带 HttpWebRequest / XmlDocument，不依赖任何第三方库。
    /// </summary>
    static class DlGrab
    {
        public const string Ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        public static string Err = "";

        static string Dir(string baseDir) { return Path.Combine(baseDir, "下载"); }
        static string CfgPath(string baseDir) { return Path.Combine(Dir(baseDir), "抓取设置.json"); }
        static string SeenPath(string baseDir) { return Path.Combine(Dir(baseDir), "rss_seen.txt"); }

        // ---------------- 配置 ----------------
        public static GrabCfg LoadCfg(string baseDir)
        {
            try
            {
                if (File.Exists(CfgPath(baseDir)))
                {
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    GrabCfg c = js.Deserialize<GrabCfg>(File.ReadAllText(CfgPath(baseDir), Encoding.UTF8));
                    if (c != null) return c;
                }
            }
            catch { }
            return new GrabCfg();
        }

        public static void SaveCfg(string baseDir, GrabCfg c)
        {
            try
            {
                if (c == null) return;
                string d = Dir(baseDir);
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                JavaScriptSerializer js = new JavaScriptSerializer();
                File.WriteAllText(CfgPath(baseDir), js.Serialize(c), Encoding.UTF8);
            }
            catch { }
        }

        // ---------------- 已读记录 ----------------
        public static HashSet<string> LoadSeen(string baseDir)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string f = SeenPath(baseDir);
                if (!File.Exists(f)) return set;
                string[] lines = File.ReadAllLines(f, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string s = lines[i].Trim();
                    if (s.Length > 0) set.Add(s);
                }
            }
            catch { }
            return set;
        }

        public static void SaveSeen(string baseDir, HashSet<string> set)
        {
            try
            {
                if (set == null) return;
                string d = Dir(baseDir);
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                List<string> all = new List<string>(set);
                int from = all.Count > 800 ? all.Count - 800 : 0;
                File.WriteAllLines(SeenPath(baseDir), all.GetRange(from, all.Count - from).ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        // ---------------- 抓网页 ----------------
        public static string Fetch(string url, int timeoutMs)
        {
            Err = "";
            string body = Try(url, timeoutMs, null);
            if (body != null) return body;
            string first = Err;
            // 系统代理常常是死的（关机、VPN 掉线），直连再试一次
            body = Try(url, timeoutMs, NoProxy);
            if (body != null) return body;
            Err = first.Length > 0 ? first : Err;
            return "";
        }

        static readonly IWebProxy NoProxy = new DirectProxy();

        class DirectProxy : IWebProxy
        {
            public ICredentials Credentials { get; set; }
            public Uri GetProxy(Uri dest) { return dest; }
            public bool IsBypassed(Uri host) { return true; }
        }

        static string Try(string url, int timeoutMs, IWebProxy proxy)
        {
            try
            {
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
                r.UserAgent = Ua;
                r.Timeout = timeoutMs;
                r.ReadWriteTimeout = timeoutMs;
                r.AllowAutoRedirect = true;
                r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                if (proxy != null) r.Proxy = proxy;
                using (HttpWebResponse resp = (HttpWebResponse)r.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (Exception ex) { Err = ex.Message; return null; }
        }

        static readonly Regex LinkRx = new Regex(@"(?:href|src)\s*=\s*[""']?([^""'\s>]+)", RegexOptions.IgnoreCase);
        static readonly string[] PageExt = new string[]
        {
            ".html", ".htm", ".php", ".asp", ".aspx", ".jsp", ".cgi", ".js", ".css", ".json", ".xml", ".txt"
        };

        /// <summary>从页面 HTML 抽出可下载链接：绝对化、去重、剔掉站内页面与脚本样式。</summary>
        public static List<string> Links(string pageUrl, string html)
        {
            List<string> outp = new List<string>();
            if (html == null || html.Length == 0) return outp;

            Uri baseUri = null;
            try { baseUri = new Uri(pageUrl); } catch { }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MatchCollection ms = LinkRx.Matches(html);
            for (int i = 0; i < ms.Count; i++)
            {
                string raw = ms[i].Groups[1].Value.Trim();
                if (raw.Length == 0) continue;
                if (raw.StartsWith("#")) continue;
                string low = raw.ToLowerInvariant();
                if (low.StartsWith("javascript:") || low.StartsWith("mailto:") || low.StartsWith("tel:") || low.StartsWith("data:")) continue;

                raw = raw.Replace("&amp;", "&");

                string abs = raw;
                if (!low.StartsWith("http://") && !low.StartsWith("https://"))
                {
                    if (baseUri == null) continue;
                    try { abs = new Uri(baseUri, raw).ToString(); } catch { continue; }
                }
                else
                {
                    try { abs = new Uri(raw).ToString(); } catch { continue; }
                }

                if (baseUri != null)
                {
                    try
                    {
                        Uri u = new Uri(abs);
                        if (string.Equals(u.GetLeftPart(UriPartial.Path), baseUri.GetLeftPart(UriPartial.Path), StringComparison.OrdinalIgnoreCase)) continue;
                    }
                    catch { continue; }
                }

                string path = "";
                try { path = new Uri(abs).AbsolutePath.ToLowerInvariant(); } catch { }
                bool isPage = false;
                for (int k = 0; k < PageExt.Length; k++) if (path.EndsWith(PageExt[k])) { isPage = true; break; }
                if (isPage) continue;

                if (seen.Add(abs)) outp.Add(abs);
            }
            return outp;
        }

        // ---------------- RSS / Atom ----------------
        public static List<string> Rss(string feedUrl)
        {
            List<string> outp = new List<string>();
            string xml = Fetch(feedUrl, 20000);
            if (xml.Length == 0) return outp;

            XmlDocument d = new XmlDocument();
            d.XmlResolver = null;
            try { d.LoadXml(xml); }
            catch (Exception ex) { Err = "订阅内容不是有效 XML：" + ex.Message; return outp; }

            XmlNodeList items = d.GetElementsByTagName("item");
            for (int i = 0; i < items.Count; i++) AddFeedItem(outp, items[i], false);

            if (outp.Count == 0)
            {
                XmlNodeList entries = d.GetElementsByTagName("entry");
                for (int i = 0; i < entries.Count; i++) AddFeedItem(outp, entries[i], true);
            }
            if (outp.Count == 0 && Err.Length == 0) Err = "订阅里没有可用条目。";
            return outp;
        }

        static void AddFeedItem(List<string> outp, XmlNode n, bool atom)
        {
            string url = "";
            XmlNode enc = n.SelectSingleNode("enclosure");
            if (enc != null && enc.Attributes["url"] != null) url = enc.Attributes["url"].Value.Trim();

            if (url.Length == 0 && atom)
            {
                XmlNodeList links = n.SelectNodes("link");
                if (links != null)
                {
                    for (int i = 0; i < links.Count; i++)
                    {
                        string rel = links[i].Attributes["rel"] != null ? links[i].Attributes["rel"].Value : "";
                        string href = links[i].Attributes["href"] != null ? links[i].Attributes["href"].Value : "";
                        if (href.Length == 0) continue;
                        bool isEnc = string.Equals(rel, "enclosure", StringComparison.OrdinalIgnoreCase);
                        if (isEnc) { url = href.Trim(); break; }
                        if (url.Length == 0 && rel.Length == 0) url = href.Trim();
                    }
                }
            }

            if (url.Length == 0)
            {
                XmlNode lk = n.SelectSingleNode("link");
                if (lk != null) url = lk.InnerText.Trim();
            }

            if (url.Length < 8) return;
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            if (!outp.Contains(url)) outp.Add(url);
        }
    }
}

