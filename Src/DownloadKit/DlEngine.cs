using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    // 全局限速：按字节排队匀速放行（多连接共享一个节奏，0 表示不限速）
    static class DlRate
    {
        static readonly object gate = new object();
        static double nextFree;      // 下一个字节允许发出的时刻（DateTime.UtcNow.Ticks）
        public static int LimitKB;

        public static void Reset()
        {
            lock (gate) { nextFree = 0; }
        }

        public static void Take(int n)
        {
            if (LimitKB <= 0 || n <= 0) return;
            double rate = LimitKB * 1024.0;
            int sleep = 0;
            lock (gate)
            {
                double now = DateTime.UtcNow.Ticks;
                if (nextFree < now) nextFree = now;
                nextFree += n / rate * 10000000.0;
                double wait = nextFree - now;
                if (wait > 0) sleep = (int)(wait / 10000.0);
                if (sleep > 3000)
                {
                    sleep = 1000;
                    nextFree = now + 1000 * 10000.0;
                }
            }
            if (sleep > 0) Thread.Sleep(sleep);
        }
    }

    // 下载中心 · 引擎（分段 / 续传 / 队列 / 限速 / 镜像 / 校验）
    static class DlEngine
    {
        public static readonly object Gate = new object();
        public static List<DlKit.Task> Tasks = new List<DlKit.Task>();
        public static int MaxTasks = 3;
        public static int DefaultConn = 8;
        public static string DefaultDir = "";
        public static bool ScheduleOn = false;
        public static string StartAt = "01:00";
        public static string StopAt = "07:00";
        public static string LastMsg = "";
        public static event Action Changed;

        // 默认 UA 用浏览器串：不少镜像站会直接 403 掉自报家门的小写 UA
        public const string DefaultUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        static Thread sched;
        static volatile bool inited;

        public static void Init(string baseDir)
        {
            if (inited) return;
            inited = true;
            DlKit.BaseDir = baseDir;
            DlKit.EnsureDir();
            // 下载引擎自己把 TLS 开到位：不依赖主窗体是否已经设过（独立跑/命令行也成立）
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(0xF00 | 0xC00); }
            catch (Exception dgTls) { Diag.Swallow("DlEngine.cs:tls", dgTls); }
            try { ServicePointManager.Expect100Continue = false; } catch { }
            try { if (ServicePointManager.DefaultConnectionLimit < 16) ServicePointManager.DefaultConnectionLimit = 16; } catch { }
            if (DefaultDir.Length == 0) DefaultDir = Path.Combine(baseDir, "下载");
            try { if (!Directory.Exists(DefaultDir)) Directory.CreateDirectory(DefaultDir); } catch { }
            DlKit.LoadRules();
            List<DlKit.Task> loaded = DlKit.LoadTasks();
            lock (Gate) { Tasks.Clear(); for (int i = 0; i < loaded.Count; i++) Tasks.Add(loaded[i]); }
            LoadCfg();
            sched = new Thread(SchedLoop);
            sched.IsBackground = true;
            sched.Name = "DlSched";
            sched.Start();
        }

        static string CfgPath { get { return Path.Combine(DlKit.BaseDir, "下载", "下载设置.json"); } }

        public static void LoadCfg()
        {
            try
            {
                if (!File.Exists(CfgPath)) return;
                string s = File.ReadAllText(CfgPath, Encoding.UTF8);
                System.Web.Script.Serialization.JavaScriptSerializer js = new System.Web.Script.Serialization.JavaScriptSerializer();
                Dictionary<string, object> d = js.DeserializeObject(s) as Dictionary<string, object>;
                if (d == null) return;
                MaxTasks = GetInt(d, "maxTasks", MaxTasks);
                DefaultConn = GetInt(d, "conn", DefaultConn);
                int kb = GetInt(d, "limitKB", 0);
                DlRate.LimitKB = kb;
                string dir = GetStr(d, "dir");
                if (dir.Length > 0) DefaultDir = dir;
                ScheduleOn = GetStr(d, "sched") == "1";
                string a = GetStr(d, "start");
                if (a.Length > 0) StartAt = a;
                string b = GetStr(d, "stop");
                if (b.Length > 0) StopAt = b;
            }
            catch { }
        }

        public static void SaveCfg()
        {
            try
            {
                DlKit.EnsureDir();
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["maxTasks"] = MaxTasks;
                d["conn"] = DefaultConn;
                d["limitKB"] = DlRate.LimitKB;
                d["dir"] = DefaultDir;
                d["sched"] = ScheduleOn ? "1" : "0";
                d["start"] = StartAt;
                d["stop"] = StopAt;
                File.WriteAllText(CfgPath, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }

        static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return def;
            try { return Convert.ToInt32(o); } catch { return def; }
        }

        static string GetStr(Dictionary<string, object> d, string k)
        {
            object o;
            if (!d.TryGetValue(k, out o) || o == null) return "";
            return Convert.ToString(o);
        }

        public static void Save()
        {
            List<DlKit.Task> copy;
            lock (Gate) copy = new List<DlKit.Task>(Tasks);
            DlKit.SaveTasks(copy);
        }

        static void Fire()
        {
            Action h = Changed;
            if (h != null) { try { h(); } catch { } }
        }

        public static DlKit.Task Find(string id)
        {
            lock (Gate)
            {
                for (int i = 0; i < Tasks.Count; i++) if (Tasks[i].Id == id) return Tasks[i];
            }
            return null;
        }

        static bool NameBusy(string dir, string name, string exceptId)
        {
            for (int i = 0; i < Tasks.Count; i++)
            {
                DlKit.Task o = Tasks[i];
                if (exceptId != null && o.Id == exceptId) continue;
                if (string.Equals(o.Dir, dir, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ---------- 添加任务 ----------
        public static DlKit.Task Add(string url, string dir, int conn, string referer, string ua, string mirrors)
        {
            DlKit.Task t = new DlKit.Task();
            t.Id = Guid.NewGuid().ToString("N").Substring(0, 12);
            t.Url = (url == null ? "" : url.Trim());
            t.Mirrors = mirrors == null ? "" : mirrors.Trim();
            t.Dir = string.IsNullOrEmpty(dir) ? DefaultDir : dir;
            t.Conn = conn <= 0 ? DefaultConn : conn;
            t.Referer = referer == null ? "" : referer.Trim();
            t.Ua = ua == null ? "" : ua.Trim();
            t.Created = DateTime.Now.Ticks;
            t.State = DlKit.ST_WAIT;
            t.Name = DlKit.NameFromUrl(t.Url);

            DlKit.Rule r = DlKit.MatchRule(t.Url);
            if (r != null)
            {
                if (t.Ua.Length == 0) t.Ua = r.Ua;
                if (t.Referer.Length == 0) t.Referer = r.Referer;
                if (t.Cookie.Length == 0) t.Cookie = r.Cookie;
                if (t.Proxy.Length == 0) t.Proxy = r.Proxy;
                if (r.Conn > 0) t.Conn = r.Conn;
            }

            try { if (!Directory.Exists(t.Dir)) Directory.CreateDirectory(t.Dir); } catch { }

            // 同名任务会抢同一个 .mtbpart，这里先避让
            t.Name = Path.GetFileName(DlKit.UniquePath(t.Dir, t.Name));

            lock (Gate)
            {
                if (NameBusy(t.Dir, t.Name, null))
                {
                    string stem = Path.GetFileNameWithoutExtension(t.Name);
                    string ext = Path.GetExtension(t.Name);
                    for (int i = 2; i < 9999; i++)
                    {
                        string cand = stem + " (" + i + ")" + ext;
                        if (!NameBusy(t.Dir, cand, null)) { t.Name = cand; break; }
                    }
                }
                Tasks.Add(t);
            }
            Save();
            Fire();
            return t;
        }

        // ---------- 控制 ----------
        public static void Start(string id)
        {
            DlKit.Task t = Find(id);
            if (t == null) return;
            if (t.State == DlKit.ST_DONE) return;
            lock (Gate) { t.State = DlKit.ST_WAIT; t.Error = ""; t.StopFlag = false; }
            Save();
            Fire();
        }

        public static void Pause(string id)
        {
            DlKit.Task t = Find(id);
            if (t == null) return;
            t.StopFlag = true;
            if (t.State == DlKit.ST_RUN || t.State == DlKit.ST_WAIT)
            {
                lock (Gate) t.State = DlKit.ST_PAUSE;
            }
            Save();
            Fire();
        }

        public static void Remove(string id, bool deleteFile)
        {
            DlKit.Task t = Find(id);
            if (t == null) return;
            t.StopFlag = true;
            lock (Gate) Tasks.Remove(t);
            if (deleteFile)
            {
                try
                {
                    string part = Path.Combine(t.Dir, t.Name) + ".mtbpart";
                    if (File.Exists(part)) File.Delete(part);
                    string meta = Path.Combine(t.Dir, "." + t.Id + ".mtbmeta");
                    if (File.Exists(meta)) File.Delete(meta);
                }
                catch { }
            }
            Save();
            Fire();
        }

        public static void StartAll()
        {
            lock (Gate)
            {
                for (int i = 0; i < Tasks.Count; i++)
                {
                    if (Tasks[i].State == DlKit.ST_PAUSE || Tasks[i].State == DlKit.ST_ERR)
                    {
                        Tasks[i].State = DlKit.ST_WAIT;
                        Tasks[i].StopFlag = false;
                        Tasks[i].Error = "";
                    }
                }
            }
            Fire();
        }

        public static void PauseAll()
        {
            lock (Gate)
            {
                for (int i = 0; i < Tasks.Count; i++)
                {
                    if (Tasks[i].State == DlKit.ST_RUN || Tasks[i].State == DlKit.ST_WAIT)
                    {
                        Tasks[i].StopFlag = true;
                        Tasks[i].State = DlKit.ST_PAUSE;
                    }
                }
            }
            Save();
            Fire();
        }

        public static void ClearDone()
        {
            lock (Gate)
            {
                for (int i = Tasks.Count - 1; i >= 0; i--)
                    if (Tasks[i].State == DlKit.ST_DONE) Tasks.RemoveAt(i);
            }
            Save();
            Fire();
        }

        // ---------- 调度 ----------
        static void SchedLoop()
        {
            long lastSave = 0;
            long prevTicks = 0;
            long[] prevDone = new long[0];
            while (true)
            {
                try
                {
                    Thread.Sleep(500);
                    long now = DateTime.UtcNow.Ticks;

                    List<DlKit.Task> snap;
                    lock (Gate) snap = new List<DlKit.Task>(Tasks);

                    // 计划任务：到点自动起停
                    if (ScheduleOn) ApplySchedule(snap);

                    // 起任务
                    int running = 0;
                    for (int i = 0; i < snap.Count; i++) if (snap[i].State == DlKit.ST_RUN) running++;
                    for (int i = 0; i < snap.Count && running < MaxTasks; i++)
                    {
                        DlKit.Task t = snap[i];
                        if (t.State != DlKit.ST_WAIT) continue;
                        if (t.Url.Length == 0) continue;
                        t.State = DlKit.ST_RUN;
                        t.StopFlag = false;
                        t.RunConn = 0;
                        running++;
                        Thread th = new Thread(delegate () { RunTask(t); });
                        th.IsBackground = true;
                        th.Name = "DlTask";
                        th.Start();
                    }

                    // 速度与剩余时间
                    double dt2 = prevTicks == 0 ? 0 : (now - prevTicks) / 10000000.0;
                    if (prevDone.Length != snap.Count) prevDone = new long[snap.Count];
                    long totalBps = 0;
                    for (int i = 0; i < snap.Count; i++)
                    {
                        DlKit.Task t = snap[i];
                        long done = t.Done;
                        if (dt2 > 0.1)
                        {
                            long delta = done - prevDone[i];
                            if (delta < 0) delta = 0;
                            long inst = (long)(delta / dt2);
                            // 500ms 采样的瞬时值跳动很大，做个指数平滑，进度条与剩余时间才稳
                            t.Bps = t.Bps <= 0 ? inst : (long)(t.Bps * 0.6 + inst * 0.4);
                            if (t.State != DlKit.ST_RUN) t.Bps = 0;
                            t.SpeedBps = t.Bps;
                            if (t.Size > 0 && t.Bps > 0) t.Eta = (t.Size - done) / t.Bps;
                            else t.Eta = 0;
                        }
                        prevDone[i] = done;
                        if (t.State == DlKit.ST_RUN) totalBps += t.Bps;
                    }
                    prevTicks = now;

                    // 定期落盘
                    if (now - lastSave > 30 * 10000000L)
                    {
                        lastSave = now;
                        bool dirty = false;
                        for (int i = 0; i < snap.Count; i++) if (snap[i].State == DlKit.ST_RUN) { dirty = true; break; }
                        if (dirty) Save();
                    }
                    Fire();
                }
                catch (Exception ex) { DlEngine.LastMsg = "调度异常：" + ex.Message; }
            }
        }

        static void ApplySchedule(List<DlKit.Task> snap)
        {
            try
            {
                TimeSpan now = DateTime.Now.TimeOfDay;
                TimeSpan a = ParseHm(StartAt, new TimeSpan(1, 0, 0));
                TimeSpan b = ParseHm(StopAt, new TimeSpan(7, 0, 0));
                bool inWin;
                if (a <= b) inWin = now >= a && now < b;
                else inWin = now >= a || now < b;
                if (inWin)
                {
                    for (int i = 0; i < snap.Count; i++)
                    {
                        if (snap[i].State == DlKit.ST_PAUSE && snap[i].Error.Length == 0)
                        {
                            snap[i].State = DlKit.ST_WAIT;
                            snap[i].StopFlag = false;
                        }
                    }
                }
            }
            catch { }
        }

        static TimeSpan ParseHm(string s, TimeSpan def)
        {
            try
            {
                string[] p = s.Split(':');
                if (p.Length != 2) return def;
                return new TimeSpan(int.Parse(p[0]), int.Parse(p[1]), 0);
            }
            catch { return def; }
        }

        // ---------- 单个任务 ----------
        static void RunTask(DlKit.Task t)
        {
            FileStream fs = null;
            try
            {
                string final = Path.Combine(t.Dir, t.Name);
                string part = final + ".mtbpart";
                string meta = Path.Combine(t.Dir, "." + t.Id + ".mtbmeta");

                bool needProbe = t.Size <= 0 || t.Segs.Count == 0;
                if (!needProbe && !File.Exists(part)) needProbe = true;
                if (!needProbe && new FileInfo(part).Length != t.Size) { t.Segs.Clear(); needProbe = true; }

                if (needProbe)
                {
                    t.Error = "";
                    bool ranged = Probe(t, out part, out final);
                    if (t.Size <= 0 && !ranged)
                    {
                        // 长度未知：单流直下
                        t.Conn = 1;
                    }
                    if (t.Segs.Count == 0)
                    {
                        long size = t.Size > 0 ? t.Size : 0;
                        // v20.8.4：单连接且从 0 开始时走普通 GET（不带 Range）——实测镜像对
                        // 带 Range 的请求走慢速通道（同一文件 2.2 MB/s vs 0.4 MB/s）。
                        if (size > 0 && t.Conn <= 1 && t.Done <= 0)
                        {
                            DlKit.Seg one = new DlKit.Seg();
                            one.Start = 0; one.End = -1; one.Pos = 0;
                            t.Segs.Add(one);
                        }
                        else if (size > 0)
                        {
                            int n = t.Conn;
                            long minChunk = 1024 * 1024;
                            if (size < minChunk * 2) n = 1;
                            if (n < 1) n = 1;
                            if (n > 32) n = 32;
                            long chunk = size / n;
                            for (int i = 0; i < n; i++)
                            {
                                DlKit.Seg s = new DlKit.Seg();
                                s.Start = i * chunk;
                                s.End = (i == n - 1) ? size : (i + 1) * chunk;
                                s.Pos = s.Start;
                                t.Segs.Add(s);
                            }
                        }
                        else
                        {
                            DlKit.Seg s = new DlKit.Seg();
                            s.Start = 0; s.End = -1; s.Pos = 0;
                            t.Segs.Add(s);
                        }
                    }
                    SaveMeta(t, meta);
                }

                if (t.Size > 0 && !File.Exists(part))
                {
                    using (FileStream pre = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.Read))
                    {
                        try { pre.SetLength(t.Size); } catch { }
                    }
                }

                fs = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
                t.RunConn = 0;

                int alive = t.Segs.Count;
                Exception lastEx = null;
                List<Thread> ths = new List<Thread>();
                object doneGate = new object();
                object wgate = new object();   // 每个任务一个写锁，别和全局 Gate（任务表）抢
                for (int i = 0; i < t.Segs.Count; i++)
                {
                    DlKit.Seg seg = t.Segs[i];
                    Thread th = new Thread(delegate ()
                    {
                        try { SegWorker(t, seg, fs, wgate); }
                        catch (Exception ex)
                        {
                            lock (doneGate) { lastEx = ex; seg.Dead = true; }
                        }
                    });
                    th.IsBackground = true;
                    t.RunConn++;
                    ths.Add(th);
                    th.Start();
                }
                for (int i = 0; i < ths.Count; i++) ths[i].Join();

                t.RunConn = 0;
                bool allDone = true;
                for (int i = 0; i < t.Segs.Count; i++)
                {
                    DlKit.Seg s = t.Segs[i];
                    if (s.End < 0) { /* 未知长度 */ }
                    else if (s.Pos < s.End) allDone = false;
                }

                if (t.StopFlag)
                {
                    SaveMeta(t, meta);
                    if (t.State != DlKit.ST_PAUSE) lock (Gate) t.State = DlKit.ST_PAUSE;
                    Fire();
                    return;
                }

                if (!allDone)
                {
                    t.Error = lastEx == null ? "连接中断" : lastEx.Message;
                    lock (Gate) t.State = DlKit.ST_ERR;
                    SaveMeta(t, meta);
                    Fire();
                    return;
                }

                // 收尾
                try { fs.Flush(); } catch { }
                try { fs.Close(); } catch { }
                fs = null;

                if (t.Size > 0)
                {
                    long len = new FileInfo(part).Length;
                    if (len != t.Size)
                    {
                        t.Error = "长度不符：期望 " + t.Size + "，实际 " + len;
                        lock (Gate) t.State = DlKit.ST_ERR;
                        Fire();
                        return;
                    }
                }

                if (t.Sha256.Length > 0)
                {
                    try
                    {
                        string got = HashFile(part, t.Sha256.Length == 64 ? "SHA256" : "MD5");
                        if (!string.Equals(got, t.Sha256, StringComparison.OrdinalIgnoreCase))
                        {
                            t.Error = "校验失败，期望 " + t.Sha256 + "，实际 " + got;
                            lock (Gate) t.State = DlKit.ST_ERR;
                            Fire();
                            return;
                        }
                    }
                    catch (Exception ex) { t.Error = "校验异常：" + ex.Message; }
                }

                try
                {
                    if (File.Exists(final)) File.Delete(final);
                    File.Move(part, final);
                    if (File.Exists(meta)) File.Delete(meta);
                }
                catch (Exception ex) { t.Error = "重命名失败：" + ex.Message; }

                t.Finished = DateTime.Now.Ticks;
                lock (Gate) t.State = DlKit.ST_DONE;
                Save();
                Fire();
            }
            catch (Exception ex)
            {
                t.Error = ex.Message;
                t.RunConn = 0;
                if (!t.StopFlag) lock (Gate) t.State = DlKit.ST_ERR;
                Fire();
            }
            finally
            {
                if (fs != null) { try { fs.Close(); } catch { } }
                t.RunConn = 0;
            }
        }

        static void SaveMeta(DlKit.Task t, string meta)
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["size"] = t.Size;
                d["etag"] = t.Etag;
                d["lastmod"] = t.LastMod;
                List<object> arr = new List<object>();
                for (int i = 0; i < t.Segs.Count; i++)
                {
                    Dictionary<string, object> s = new Dictionary<string, object>();
                    s["s"] = t.Segs[i].Start;
                    s["e"] = t.Segs[i].End;
                    s["p"] = t.Segs[i].Pos;
                    arr.Add(s);
                }
                d["segs"] = arr;
                File.WriteAllText(meta, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }

        static string HashFile(string path, string kind)
        {
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                System.Security.Cryptography.HashAlgorithm h;
                if (kind == "MD5") h = System.Security.Cryptography.MD5.Create();
                else h = System.Security.Cryptography.SHA256.Create();
                byte[] hash = h.ComputeHash(f);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // ---------- 探测 ----------
        static bool Probe(DlKit.Task t, out string part, out string final)
        {
            final = Path.Combine(t.Dir, t.Name);
            part = final + ".mtbpart";
            bool canRange = false;

            for (int attempt = 0; attempt < 2; attempt++)
            {
                HttpWebResponse resp = null;
                try
                {
                    HttpWebRequest req = MakeReq(t, t.Url, 0, 1);
                    resp = (HttpWebResponse)req.GetResponse();
                    int code = (int)resp.StatusCode;
                    string cr = resp.Headers["Content-Range"];
                    if (code == 206 && !string.IsNullOrEmpty(cr))
                    {
                        int slash = cr.LastIndexOf('/');
                        if (slash > 0)
                        {
                            long total;
                            if (long.TryParse(cr.Substring(slash + 1).Trim(), out total)) t.Size = total;
                        }
                        canRange = t.Size > 0;
                    }
                    else
                    {
                        t.Size = resp.ContentLength;
                        canRange = false;
                    }
                    t.Etag = resp.Headers["ETag"];
                    t.LastMod = resp.Headers["Last-Modified"];
                    string cd = resp.Headers["Content-Disposition"];
                    string nm = DlKit.NameFromDisposition(cd);
                    if (nm.Length > 0 && nm != t.Name)
                    {
                        t.Name = nm;
                        final = Path.Combine(t.Dir, t.Name);
                        part = final + ".mtbpart";
                    }
                    resp.Close();
                    return canRange;
                }
                catch (WebException we)
                {
                    if (resp != null) { try { resp.Close(); } catch { } }
                    HttpWebResponse er = we.Response as HttpWebResponse;
                    if (er != null)
                    {
                        int code = (int)er.StatusCode;
                        try { er.Close(); } catch { }
                        // 过期链接：换镜像再试一次
                        if ((code == 403 || code == 404 || code == 410) && attempt == 0)
                        {
                            string mir = FirstMirror(t.Mirrors);
                            if (mir.Length > 0) { t.Url = mir; continue; }
                        }
                        throw new Exception("服务器返回 " + code);
                    }
                    if (attempt == 0 && FirstMirror(t.Mirrors).Length > 0)
                    {
                        t.Url = FirstMirror(t.Mirrors);
                        continue;
                    }
                    throw;
                }
                finally
                {
                    if (resp != null) { try { resp.Close(); } catch { } }
                }
            }
            return canRange;
        }

        static string FirstMirror(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string[] p = s.Replace("\r", "\n").Split(new char[] { '\n', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < p.Length; i++)
                if (p[i].StartsWith("http", StringComparison.OrdinalIgnoreCase)) return p[i].Trim();
            return "";
        }

        static HttpWebRequest MakeReq(DlKit.Task t, string url, long from, long toOrZero)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.AllowAutoRedirect = true;
            req.MaximumAutomaticRedirections = 10;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            req.UserAgent = t.Ua.Length > 0 ? t.Ua : DlEngine.DefaultUa;
            req.Accept = "*/*";
            req.KeepAlive = false;
            req.AutomaticDecompression = DecompressionMethods.None;
            if (t.Referer.Length > 0) { try { req.Referer = t.Referer; } catch { } }
            if (t.Cookie.Length > 0) { try { req.Headers["Cookie"] = t.Cookie; } catch { } }
            if (t.Proxy.Length > 0)
            {
                try { req.Proxy = new WebProxy(t.Proxy.Trim()); } catch { }
            }
            if (toOrZero > 0) req.AddRange(from, toOrZero - 1);
            else if (from > 0) req.AddRange(from);
            return req;
        }

        // ---------- 分片工作线程 ----------
        static void SegWorker(DlKit.Task t, DlKit.Seg seg, FileStream fs, object wgate)
        {
            int fails = 0;
            byte[] buf = new byte[128 * 1024];
            while (!t.StopFlag)
            {
                long pos = Interlocked.Read(ref seg.Pos);
                if (seg.End >= 0 && pos >= seg.End) return;

                HttpWebResponse resp = null;
                try
                {
                    long from = pos;
                    long to = seg.End;
                    HttpWebRequest req = MakeReq(t, t.Url, from, to);

                    resp = (HttpWebResponse)req.GetResponse();
                    int code = (int)resp.StatusCode;
                    if (seg.End >= 0 && code != 206)
                        throw new Exception("服务器未按分段返回（HTTP " + code + "），可能不支持断点续传");
                    Stream st = resp.GetResponseStream();
                    while (!t.StopFlag)
                    {
                        int want = buf.Length;
                        if (seg.End >= 0)
                        {
                            long left = seg.End - Interlocked.Read(ref seg.Pos);
                            if (left <= 0) break;
                            if (left < want) want = (int)left;
                        }
                        int got = st.Read(buf, 0, want);
                        if (got <= 0) break;
                        DlRate.Take(got);
                        lock (wgate)
                        {
                            fs.Seek(Interlocked.Read(ref seg.Pos), SeekOrigin.Begin);
                            fs.Write(buf, 0, got);
                        }
                        Interlocked.Add(ref seg.Pos, got);

                        if (seg.End < 0 && got == 0) break;
                    }
                    try { st.Close(); } catch { }
                    try { resp.Close(); } catch { }
                    resp = null;
                    if (seg.End < 0) seg.End = seg.Pos; // 未知长度：读完即止
                    if (!t.StopFlag && (seg.End < 0 || Interlocked.Read(ref seg.Pos) >= seg.End)) return;
                    // 连接被服务器提前掐断：继续循环重试剩余部分
                    fails = 0;
                }
                catch (Exception ex)
                {
                    if (resp != null) { try { resp.Close(); } catch { } resp = null; }
                    if (t.StopFlag) return;
                    fails++;
                    if (fails >= 6)
                    {
                        // 换镜像
                        string mir = FirstMirror(t.Mirrors);
                        if (mir.Length > 0 && t.Url != mir)
                        {
                            t.Url = mir;
                            fails = 0;
                            continue;
                        }
                        throw new Exception("分段重试失败：" + ex.Message);
                    }
                    Thread.Sleep(400 * fails);
                }
            }
        }
    }
}
