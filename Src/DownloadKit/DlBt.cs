using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using MonoTorrent;
using MonoTorrent.Client;

namespace ShutdownTool
{
    /// <summary>
    /// v21 下载中心 · BT 后端：薄封装 MonoTorrent（MIT），只做磁力/种子入列与状态读取。
    /// MonoTorrent / Mono.Nat / ReusableTasks 三个程序集以资源内嵌，运行时按需从字节加载。
    /// </summary>
    static class DlBt
    {
        public static string Err = "";
        static ClientEngine engine;
        static string cacheDir = "";
        static readonly object gate = new object();

        public static bool Ready { get { lock (gate) { return engine != null; } } }

        public static string CacheDir { get { return cacheDir; } }

        /// <summary>在 Main 里先装好，保证任何 MonoTorrent 类型被 JIT 之前资源解析已生效。</summary>
        public static void InstallResolver()
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object s, ResolveEventArgs e)
            {
                string name;
                try { name = new AssemblyName(e.Name).Name; } catch { return null; }
                if (name != "MonoTorrent" && name != "Mono.Nat" && name != "ReusableTasks") return null;
                try
                {
                    Assembly self = Assembly.GetExecutingAssembly();
                    using (Stream st = self.GetManifestResourceStream(name + ".dll"))
                    {
                        if (st == null) return null;
                        byte[] buf = new byte[st.Length];
                        int off = 0;
                        while (off < buf.Length)
                        {
                            int n = st.Read(buf, off, buf.Length - off);
                            if (n <= 0) break;
                            off += n;
                        }
                        return Assembly.Load(buf);
                    }
                }
                catch { return null; }
            };
        }

        public static bool Init(string baseDir)
        {
            lock (gate)
            {
                if (engine != null) return true;
                Err = "";
                try
                {
                    cacheDir = Path.Combine(baseDir, "下载", "bt缓存");
                    if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);

                    EngineSettings es = new EngineSettingsBuilder
                    {
                        CacheDirectory = cacheDir,
                        ListenPort = 0,
                        AllowPortForwarding = false,
                        AllowLocalPeerDiscovery = true,
                        AutoSaveLoadFastResume = true,
                        AutoSaveLoadDhtCache = true
                    }.ToSettings();

                    engine = new ClientEngine(es);
                    return true;
                }
                catch (Exception ex) { Err = ex.Message; engine = null; return false; }
            }
        }

        public static List<TorrentManager> Items()
        {
            List<TorrentManager> list = new List<TorrentManager>();
            lock (gate)
            {
                if (engine == null) return list;
                foreach (TorrentManager tm in engine.Torrents) list.Add(tm);
            }
            return list;
        }

        public static long TotalSpeed()
        {
            lock (gate) { return engine == null ? 0 : engine.TotalDownloadSpeed; }
        }

        /// <summary>spec 可以是 magnet 链接，也可以是 .torrent 文件路径。</summary>
        public static TorrentManager Add(string baseDir, string spec, string dir) { return Add(baseDir, spec, dir, true); }

        public static TorrentManager Add(string baseDir, string spec, string dir, bool start)
        {
            Err = "";
            spec = (spec == null ? "" : spec.Trim());
            if (spec.Length == 0) { Err = "空链接"; return null; }
            if (!Init(baseDir)) return null;
            if (dir == null || dir.Trim().Length == 0) dir = Path.Combine(baseDir, "下载");
            try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); } catch { }

            try
            {
                TorrentManager tm = null;
                if (spec.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
                {
                    MagnetLink m = MagnetLink.Parse(spec);
                    tm = engine.AddAsync(m, dir).GetAwaiter().GetResult();
                }
                else if (File.Exists(spec))
                {
                    Torrent t = Torrent.Load(spec);
                    tm = engine.AddAsync(t, dir).GetAwaiter().GetResult();
                }
                else
                {
                    Err = "既不是 magnet 链接，也找不到这个种子文件。";
                    return null;
                }
                tm.StartAsync().GetAwaiter().GetResult();
                return tm;
            }
            catch (Exception ex) { Err = ex.Message; return null; }
        }

        public static void Start(TorrentManager tm)
        {
            try { if (tm != null) tm.StartAsync().GetAwaiter().GetResult(); } catch { }
        }

        public static void Pause(TorrentManager tm)
        {
            try { if (tm != null) tm.PauseAsync().GetAwaiter().GetResult(); } catch { }
        }

        public static void PauseAll()
        {
            try { if (engine != null) engine.PauseAll(); } catch { }
        }

        public static void Remove(TorrentManager tm)
        {
            try
            {
                if (tm == null || engine == null) return;
                engine.RemoveAsync(tm, RemoveMode.KeepAllData).GetAwaiter().GetResult();
            }
            catch { }
        }

        public static string StateText(TorrentState st)
        {
            switch (st)
            {
                case TorrentState.Metadata: return "取元数据";
                case TorrentState.Hashing: return "校验中";
                case TorrentState.HashingPaused: return "校验暂停";
                case TorrentState.Downloading: return "下载中";
                case TorrentState.Seeding: return "做种中";
                case TorrentState.Paused: return "已暂停";
                case TorrentState.Starting: return "启动中";
                case TorrentState.Stopping: return "停止中";
                case TorrentState.Error: return "出错";
                default: return "已停止";
            }
        }

        // ---------------- 任务清单（magnet 文本即可恢复） ----------------
        static string ListPath(string baseDir) { return Path.Combine(baseDir, "下载", "bt任务.txt"); }

        public static List<string[]> LoadList(string baseDir)
        {
            List<string[]> outp = new List<string[]>();
            try
            {
                string f = ListPath(baseDir);
                if (!File.Exists(f)) return outp;
                string[] lines = File.ReadAllLines(f, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string s = lines[i].Trim();
                    if (s.Length == 0) continue;
                    int tab = s.IndexOf('\t');
                    if (tab > 0) outp.Add(new string[] { s.Substring(0, tab), s.Substring(tab + 1) });
                    else outp.Add(new string[] { s, "" });
                }
            }
            catch { }
            return outp;
        }

        public static void SaveList(string baseDir, List<string[]> items)
        {
            try
            {
                string f = ListPath(baseDir);
                string d = Path.GetDirectoryName(f);
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < items.Count; i++)
                {
                    sb.Append(items[i][0]);
                    if (items[i].Length > 1 && items[i][1].Length > 0) sb.Append('\t').Append(items[i][1]);
                    sb.Append("\r\n");
                }
                File.WriteAllText(f, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public static void Shutdown()
        {
            lock (gate)
            {
                try { if (engine != null) { engine.StopAllAsync().GetAwaiter().GetResult(); engine.Dispose(); } }
                catch { }
                engine = null;
            }
        }
    }
}


