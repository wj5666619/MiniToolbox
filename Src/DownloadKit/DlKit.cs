using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ShutdownTool
{
    // 下载中心 · 数据层（v21 起）
    // 独立实现，未引用任何第三方下载器源码；分段/续传/队列均为自写协议。
    static class DlKit
    {
        public const int ST_WAIT = 0;
        public const int ST_RUN = 1;
        public const int ST_PAUSE = 2;
        public const int ST_DONE = 3;
        public const int ST_ERR = 4;

        public class Seg
        {
            public long Start;
            public long End;      // 不含
            public long Pos;      // 下一个要写的字节
            public bool Dead;     // 该分片重试耗尽
            public long Get { get { return Pos - Start; } }
        }

        public class Task
        {
            public string Id = "";
            public string Url = "";
            public string Mirrors = "";     // 备用镜像，换行或分号分隔
            public string Name = "";
            public string Dir = "";
            public string Ua = "";
            public string Referer = "";
            public string Cookie = "";
            public string Proxy = "";
            public string Etag = "";
            public string LastMod = "";
            public string Sha256 = "";
            public string Error = "";
            public long Size = -1;          // -1 未知
            public int Conn = 8;
            public int State = ST_WAIT;
            public long Created;
            public long Finished;
            public List<Seg> Segs = new List<Seg>();

            // 运行时字段，不落盘
            public long Bps;
            public long SpeedBps;
            public long Eta;
            public int RunConn;
            public volatile bool StopFlag;

            public bool Active { get { return State == ST_RUN; } }

            public long Done
            {
                get
                {
                    long n = 0;
                    for (int i = 0; i < Segs.Count; i++) n += Segs[i].Get;
                    return n;
                }
            }

            public double Percent
            {
                get
                {
                    if (Size <= 0) return 0;
                    double p = (double)Done * 100.0 / (double)Size;
                    if (p < 0) p = 0;
                    if (p > 100) p = 100;
                    return p;
                }
            }
        }

        public class Rule
        {
            public string Host = "";
            public string Ua = "";
            public string Referer = "";
            public string Cookie = "";
            public string Proxy = "";
            public int Conn;
        }

        public static string BaseDir = "";
        public static string TaskFile { get { return Path.Combine(BaseDir, "下载", "任务.json"); } }
        public static string RuleFile { get { return Path.Combine(BaseDir, "下载", "站点规则.json"); } }

        public static void EnsureDir()
        {
            try { if (!Directory.Exists(BaseDir)) Directory.CreateDirectory(BaseDir); } catch { }
            try
            {
                string d = Path.Combine(BaseDir, "下载");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            catch { }
        }

        // ---------- 文件名 ----------
        public static string SafeName(string s)
        {
            if (s == null) return "";
            s = s.Trim().Trim('"');
            char[] bad = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                bool hit = false;
                for (int k = 0; k < bad.Length; k++) if (bad[k] == c) { hit = true; break; }
                sb.Append(hit ? '_' : c);
            }
            string r = sb.ToString().Trim().TrimEnd('.');
            if (r.Length > 150) r = r.Substring(0, 150);
            if (r.Length == 0) r = "download";
            // Windows 保留名
            string up = r.ToUpperInvariant();
            string[] reserved = new string[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
            for (int i = 0; i < reserved.Length; i++)
                if (up == reserved[i] || up.StartsWith(reserved[i] + ".")) r = "_" + r;
            return r;
        }

        public static string NameFromUrl(string url)
        {
            try
            {
                Uri u = new Uri(url);
                string p = Uri.UnescapeDataString(u.AbsolutePath);
                string n = Path.GetFileName(p);
                if (string.IsNullOrEmpty(n) || n == "/") n = u.Host;
                return SafeName(n);
            }
            catch { return "download"; }
        }

        // 从 Content-Disposition 里取文件名（含 RFC 5987 的 filename*）
        public static string NameFromDisposition(string cd)
        {
            if (string.IsNullOrEmpty(cd)) return "";
            try
            {
                Match m = Regex.Match(cd, "filename\\*\\s*=\\s*([^;]+)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string v = m.Groups[1].Value.Trim().Trim('"');
                    int i = v.IndexOf("''");
                    if (i >= 0) v = v.Substring(i + 2);
                    return SafeName(Uri.UnescapeDataString(v));
                }
                m = Regex.Match(cd, "filename\\s*=\\s*(\"([^\"]*)\"|[^;]+)", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string v = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[1].Value.Trim().Trim('"');
                    return SafeName(v);
                }
            }
            catch { }
            return "";
        }

        public static string UniquePath(string dir, string name)
        {
            string full = Path.Combine(dir, name);
            if (!File.Exists(full) && !File.Exists(full + ".mtbpart")) return full;
            string stem = Path.GetFileNameWithoutExtension(name);
            string ext = Path.GetExtension(name);
            for (int i = 2; i < 9999; i++)
            {
                string cand = Path.Combine(dir, stem + " (" + i + ")" + ext);
                if (!File.Exists(cand) && !File.Exists(cand + ".mtbpart")) return cand;
            }
            return full;
        }

        public static string FormatSize(long b)
        {
            if (b < 0) return "未知";
            if (b < 1024) return b + " B";
            double k = b / 1024.0;
            if (k < 1024) return k.ToString("0.0") + " KB";
            double m = k / 1024.0;
            if (m < 1024) return m.ToString("0.0") + " MB";
            return (m / 1024.0).ToString("0.00") + " GB";
        }

        public static string FormatSpeed(long bps)
        {
            if (bps <= 0) return "—";
            return FormatSize(bps) + "/s";
        }

        public static string FormatEta(long sec)
        {
            if (sec <= 0) return "—";
            if (sec < 60) return sec + " 秒";
            long m = sec / 60;
            if (m < 60) return m + " 分 " + (sec % 60) + " 秒";
            long h = m / 60;
            return h + " 时 " + (m % 60) + " 分";
        }

        public static string StateText(int st)
        {
            if (st == ST_WAIT) return "等待";
            if (st == ST_RUN) return "下载中";
            if (st == ST_PAUSE) return "已暂停";
            if (st == ST_DONE) return "已完成";
            return "出错";
        }

        // ---------- 站点规则 ----------
        public static List<Rule> Rules = new List<Rule>();

        public static void LoadRules()
        {
            Rules.Clear();
            try
            {
                if (!File.Exists(RuleFile)) return;
                JavaScriptSerializer js = new JavaScriptSerializer();
                object o = js.DeserializeObject(File.ReadAllText(RuleFile, Encoding.UTF8));
                object[] arr = o as object[];
                if (arr == null) return;
                for (int i = 0; i < arr.Length; i++)
                {
                    Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    Rule r = new Rule();
                    r.Host = Str(d, "host");
                    r.Ua = Str(d, "ua");
                    r.Referer = Str(d, "referer");
                    r.Cookie = Str(d, "cookie");
                    r.Proxy = Str(d, "proxy");
                    r.Conn = (int)Num(d, "conn");
                    if (r.Host.Length > 0) Rules.Add(r);
                }
            }
            catch { }
        }

        public static void SaveRules()
        {
            try
            {
                EnsureDir();
                List<object> arr = new List<object>();
                for (int i = 0; i < Rules.Count; i++)
                {
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["host"] = Rules[i].Host;
                    d["ua"] = Rules[i].Ua;
                    d["referer"] = Rules[i].Referer;
                    d["cookie"] = Rules[i].Cookie;
                    d["proxy"] = Rules[i].Proxy;
                    d["conn"] = Rules[i].Conn;
                    arr.Add(d);
                }
                File.WriteAllText(RuleFile, new JavaScriptSerializer().Serialize(arr), new UTF8Encoding(false));
            }
            catch { }
        }

        public static Rule MatchRule(string url)
        {
            try
            {
                Uri u = new Uri(url);
                for (int i = 0; i < Rules.Count; i++)
                {
                    string h = Rules[i].Host;
                    if (h.Length == 0) continue;
                    if (u.Host.Equals(h, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase))
                        return Rules[i];
                }
            }
            catch { }
            return null;
        }

        // ---------- 任务清单 ----------
        public static List<Task> LoadTasks()
        {
            List<Task> list = new List<Task>();
            try
            {
                if (!File.Exists(TaskFile)) return list;
                JavaScriptSerializer js = new JavaScriptSerializer();
                object o = js.DeserializeObject(File.ReadAllText(TaskFile, Encoding.UTF8));
                object[] arr = o as object[];
                if (arr == null) return list;
                for (int i = 0; i < arr.Length; i++)
                {
                    Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    Task t = new Task();
                    t.Id = Str(d, "id");
                    t.Url = Str(d, "url");
                    t.Mirrors = Str(d, "mirrors");
                    t.Name = Str(d, "name");
                    t.Dir = Str(d, "dir");
                    t.Ua = Str(d, "ua");
                    t.Referer = Str(d, "referer");
                    t.Cookie = Str(d, "cookie");
                    t.Proxy = Str(d, "proxy");
                    t.Etag = Str(d, "etag");
                    t.LastMod = Str(d, "lastmod");
                    t.Sha256 = Str(d, "sha256");
                    t.Size = (long)Num(d, "size");
                    t.Conn = (int)Num(d, "conn");
                    t.State = (int)Num(d, "state");
                    t.Created = (long)Num(d, "created");
                    t.Finished = (long)Num(d, "finished");
                    object so;
                    if (d.TryGetValue("segs", out so))
                    {
                        object[] sa = so as object[];
                        if (sa != null)
                        {
                            for (int k = 0; k < sa.Length; k++)
                            {
                                Dictionary<string, object> sd = sa[k] as Dictionary<string, object>;
                                if (sd == null) continue;
                                Seg s = new Seg();
                                s.Start = (long)Num(sd, "s");
                                s.End = (long)Num(sd, "e");
                                s.Pos = (long)Num(sd, "p");
                                s.Dead = Str(sd, "dead") == "1";
                                t.Segs.Add(s);
                            }
                        }
                    }
                    if (t.Id.Length == 0) continue;
                    // 上次退出时还在跑的，接回队列
                    if (t.State == ST_RUN) t.State = ST_WAIT;
                    if (t.State == ST_PAUSE) t.State = ST_PAUSE;
                    list.Add(t);
                }
            }
            catch { }
            return list;
        }

        public static void SaveTasks(List<Task> tasks)
        {
            try
            {
                EnsureDir();
                List<object> arr = new List<object>();
                for (int i = 0; i < tasks.Count; i++)
                {
                    Task t = tasks[i];
                    Dictionary<string, object> d = new Dictionary<string, object>();
                    d["id"] = t.Id;
                    d["url"] = t.Url;
                    d["mirrors"] = t.Mirrors;
                    d["name"] = t.Name;
                    d["dir"] = t.Dir;
                    d["ua"] = t.Ua;
                    d["referer"] = t.Referer;
                    d["cookie"] = t.Cookie;
                    d["proxy"] = t.Proxy;
                    d["etag"] = t.Etag;
                    d["lastmod"] = t.LastMod;
                    d["sha256"] = t.Sha256;
                    d["size"] = t.Size;
                    d["conn"] = t.Conn;
                    d["state"] = t.State;
                    d["created"] = t.Created;
                    d["finished"] = t.Finished;
                    List<object> segs = new List<object>();
                    for (int k = 0; k < t.Segs.Count; k++)
                    {
                        Dictionary<string, object> sd = new Dictionary<string, object>();
                        sd["s"] = t.Segs[k].Start;
                        sd["e"] = t.Segs[k].End;
                        sd["p"] = t.Segs[k].Pos;
                        sd["dead"] = t.Segs[k].Dead ? "1" : "0";
                        segs.Add(sd);
                    }
                    d["segs"] = segs;
                    arr.Add(d);
                }
                string tmp = TaskFile + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(arr), new UTF8Encoding(false));
                if (File.Exists(TaskFile)) File.Delete(TaskFile);
                File.Move(tmp, TaskFile);
            }
            catch { }
        }

        static string Str(Dictionary<string, object> d, string k)
        {
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return "";
            return Convert.ToString(o);
        }

        static double Num(Dictionary<string, object> d, string k)
        {
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return 0;
            try { return Convert.ToDouble(o); } catch { return 0; }
        }
    }
}
