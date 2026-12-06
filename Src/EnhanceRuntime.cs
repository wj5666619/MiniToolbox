using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// v19.32 九项增强工具的基础设施：组件目录、按需下载、进程调用、内存回收。
    /// 设计原则：主程序只带原生实现；qpdf / whisper / LocalSend 等重组件放「组件」目录，首次使用时下载。
    /// </summary>
    static class EnhanceRuntime
    {
        public const string QPDF_VER = "12.4.2";
        public const string WHISPER_TAG = "b5907";
        public const string LOCAL_SEND_VER = "1.19.0";
        public const string SMART_VER = "7.5";
        public const string RG_VER = "16.0.0";

        static string compDir;
        public static string ComponentDir
        {
            get
            {
                if (compDir != null && compDir.Length > 0) return compDir;
                string d = Path.Combine(Cfg.Dir, "components");
                try
                {
                    Directory.CreateDirectory(d);
                    string probe = Path.Combine(d, ".w");
                    File.WriteAllText(probe, "1");
                    File.Delete(probe);
                    compDir = d;
                }
                catch
                {
                    d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "MiniToolbox", "组件");
                    try { Directory.CreateDirectory(d); } catch { }
                    compDir = d;
                }
                return compDir;
            }
        }

        public static string LocalSendDir { get { return Path.Combine(ComponentDir, "localsend"); } }
        public static string QpdfDir { get { return Path.Combine(ComponentDir, "qpdf"); } }
        public static string WhisperDir { get { return Path.Combine(ComponentDir, "whisper"); } }
        public static string SmartDir { get { return Path.Combine(ComponentDir, "smartmontools"); } }
        public static string RipgrepDir { get { return Path.Combine(ComponentDir, "ripgrep"); } }

        public static string Human(long bytes)
        {
            if (bytes < 0) return "0 B";
            double v = bytes;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            return v.ToString(i == 0 ? "0" : "0.0") + " " + u[i];
        }

        public static string DurationText(long ticks100ns)
        {
            if (ticks100ns <= 0) return "";
            TimeSpan t = TimeSpan.FromTicks(ticks100ns * 10);
            if (t.TotalHours >= 1) return ((int)t.TotalHours).ToString("00") + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
            return t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00") + "." + (t.Milliseconds / 100);
        }

        public static void OpenPath(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path) && !Directory.Exists(path)) return;
                ProcessStartInfo psi = new ProcessStartInfo(path);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.OpenPath", dg); }
        }

        public static void SelectInExplorer(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"");
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.Select", dg); }
        }

        public static string FirstExisting(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                try { if (!string.IsNullOrEmpty(paths[i]) && File.Exists(paths[i])) return paths[i]; }
                catch { }
            }
            return "";
        }

        public static string Ffmpeg()
        {
            string p = "";
            try { p = VideoProCore.Ffmpeg(Cfg.Dir); } catch { }
            if (p.Length > 0) return p;
            return FirstExisting(
                Path.Combine(ComponentDir, "ffmpeg", "bin", "ffmpeg.exe"),
                Path.Combine(ComponentDir, "ffmpeg", "ffmpeg.exe"),
                Path.Combine(Cfg.Dir, "ffmpeg.exe"));
        }

        public static string Qpdf()
        {
            return FirstExisting(
                Path.Combine(QpdfDir, "bin", "qpdf.exe"),
                Path.Combine(QpdfDir, "qpdf.exe"),
                Path.Combine(ComponentDir, "qpdf.exe"),
                Path.Combine(Cfg.Dir, "组件", "qpdf", "bin", "qpdf.exe"));
        }

        public static string WhisperCli()
        {
            string p = FirstExisting(
                Path.Combine(WhisperDir, "bin", "whisper-cli.exe"),
                Path.Combine(WhisperDir, "whisper-cli.exe"),
                Path.Combine(WhisperDir, "bin", "main.exe"),
                Path.Combine(WhisperDir, "main.exe"));
            if (p.Length > 0) return p;
            try
            {
                if (Directory.Exists(WhisperDir))
                {
                    string[] hits = Directory.GetFiles(WhisperDir, "whisper-cli.exe", SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.WhisperCli", dg); }
            return "";
        }

        public static string WhisperModel()
        {
            try
            {
                if (!Directory.Exists(WhisperDir)) return "";
                string[] hits = Directory.GetFiles(WhisperDir, "ggml-*.bin", SearchOption.AllDirectories);
                if (hits.Length == 0) return "";
                Array.Sort(hits, delegate (string a, string b)
                {
                    try { return new FileInfo(a).Length.CompareTo(new FileInfo(b).Length); }
                    catch { return 0; }
                });
                return hits[hits.Length - 1];
            }
            catch { return ""; }
        }

        public static string LocalSend()
        {
            return FirstExisting(
                Path.Combine(LocalSendDir, "LocalSend.exe"),
                Path.Combine(ComponentDir, "LocalSend.exe"),
                Path.Combine(Cfg.Dir, "LocalSend.exe"));
        }

        public static string Smartctl()
        {
            string p = FirstExisting(
                Path.Combine(SmartDir, "bin", "smartctl.exe"),
                Path.Combine(SmartDir, "smartctl.exe"),
                Path.Combine(ComponentDir, "smartctl.exe"),
                Path.Combine(Cfg.Dir, "smartctl.exe"));
            if (p.Length > 0) return p;
            try
            {
                if (Directory.Exists(SmartDir))
                {
                    string[] hits = Directory.GetFiles(SmartDir, "smartctl.exe", SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.Smartctl", dg); }
            return "";
        }

        public static string Rg()
        {
            string p = FirstExisting(
                Path.Combine(RipgrepDir, "rg.exe"),
                Path.Combine(ComponentDir, "rg.exe"),
                Path.Combine(Cfg.Dir, "rg.exe"));
            if (p.Length > 0) return p;
            try
            {
                if (Directory.Exists(RipgrepDir))
                {
                    string[] hits = Directory.GetFiles(RipgrepDir, "rg.exe", SearchOption.AllDirectories);
                    if (hits.Length > 0) return hits[0];
                }
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.Rg", dg); }
            return "";
        }

        static string Find7z()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string[] cand = new string[] {
                Path.Combine(ComponentDir, "7z", "7z.exe"),
                Path.Combine(Cfg.Dir, "7z.exe"),
                Path.Combine(pf, "7-Zip", "7z.exe"),
                Path.Combine(pf86, "7-Zip", "7z.exe"),
                Path.Combine(pf, "NVIDIA Corporation", "NVIDIA App", "7z.exe"),
                Path.Combine(pf86, "NVIDIA Corporation", "NVIDIA App", "7z.exe")
            };
            for (int i = 0; i < cand.Length; i++)
                if (File.Exists(cand[i])) return cand[i];
            return "";
        }

        static string[] Mirrors(string url)
        {
            return new string[] {
                url,
                "https://ghfast.top/" + url,
                "https://gh-proxy.com/" + url,
                "https://ghproxy.net/" + url
            };
        }

        public static bool DownloadAny(string[] urls, string dest, Action<long, long> progress, out string err)
        {
            err = "";
            string last = "";
            for (int i = 0; i < urls.Length; i++)
            {
                string e = "";
                if (Download(urls[i], dest, progress, out e)) return true;
                last = e;
            }
            err = last.Length > 0 ? last : "下载失败";
            return false;
        }

        public static bool DownloadSmartctl(Action<long, long> progress, out string err)
        {
            err = "";
            string seven = Find7z();
            if (seven.Length == 0)
            {
                err = "未找到 7-Zip 解包器。请先安装 7-Zip，或手动把 smartctl.exe 放到 components\\smartmontools\\bin\\";
                return false;
            }
            string setup = Path.Combine(Path.GetTempPath(), "smartmontools-" + SMART_VER + "-setup.exe");
            string url = "https://github.com/smartmontools/smartmontools/releases/download/RELEASE_" +
                SMART_VER.Replace(".", "_") + "/smartmontools-" + SMART_VER + ".win32-setup.exe";
            if (!DownloadAny(Mirrors(url), setup, progress, out err)) return false;
            try
            {
                if (Directory.Exists(SmartDir)) Directory.Delete(SmartDir, true);
                Directory.CreateDirectory(SmartDir);
                int code = -1;
                string log = Run(seven, "x \"" + setup + "\" -o\"" + SmartDir + "\" -y", 90000, out code);
                try { File.Delete(setup); } catch { }
                if (code != 0 && code != 1)
                {
                    err = "解包失败：" + Tail(log, 160);
                    return false;
                }
                string bin = Path.Combine(SmartDir, "bin");
                try { if (Directory.Exists(Path.Combine(SmartDir, "bin32"))) Directory.Delete(Path.Combine(SmartDir, "bin32"), true); } catch { }
                try { if (Directory.Exists(Path.Combine(SmartDir, "doc"))) Directory.Delete(Path.Combine(SmartDir, "doc"), true); } catch { }
                foreach (string f in Directory.GetFiles(bin))
                {
                    string n = Path.GetFileName(f).ToLowerInvariant();
                    if (n.StartsWith("smartd") || n.StartsWith("smartctl-nc") || n.StartsWith("runcmdu") || n.StartsWith("wtssendmsg"))
                    { try { File.Delete(f); } catch { } }
                }
                if (Smartctl().Length > 0)
                {
                    try
                    {
                        File.WriteAllText(Path.Combine(SmartDir, "README-COMPONENT.txt"),
                            "smartmontools " + SMART_VER + "\r\n" +
                            "来源：https://www.smartmontools.org/\r\n" +
                            "二进制发布：https://github.com/smartmontools/smartmontools/releases/tag/RELEASE_" + SMART_VER.Replace(".", "_") + "\r\n" +
                            "许可：GPLv2（见 COPYING）。本组件独立存放、由用户按需下载，不静态链接进主程序。\r\n", Encoding.UTF8);
                    }
                    catch { }
                    return true;
                }
                err = "解包后未找到 smartctl.exe";
                return false;
            }
            catch (Exception ex) { try { File.Delete(setup); } catch { } err = ex.Message; return false; }
        }

        public static bool DownloadRipgrep(Action<long, long> progress, out string err)
        {
            err = "";
            string zip = Path.Combine(RipgrepDir, "rg.zip");
            string url = "https://github.com/BurntSushi/ripgrep/releases/download/" + RG_VER +
                "/ripgrep-" + RG_VER + "-x86_64-pc-windows-msvc.zip";
            if (!DownloadAny(Mirrors(url), zip, progress, out err)) return false;
            try
            {
                string tmp = Path.Combine(RipgrepDir, "_extract");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                ZipFile.ExtractToDirectory(zip, tmp);
                string[] hits = Directory.GetFiles(tmp, "rg.exe", SearchOption.AllDirectories);
                if (hits.Length == 0) { err = "压缩包内未找到 rg.exe"; return false; }
                try { if (File.Exists(Path.Combine(RipgrepDir, "rg.exe"))) File.Delete(Path.Combine(RipgrepDir, "rg.exe")); } catch { }
                File.Copy(hits[0], Path.Combine(RipgrepDir, "rg.exe"), true);
                string dir = Path.GetDirectoryName(hits[0]);
                foreach (string n in new string[] { "LICENSE-MIT", "UNLICENSE", "COPYING" })
                {
                    string src = Path.Combine(dir, n);
                    if (File.Exists(src)) { try { File.Copy(src, Path.Combine(RipgrepDir, n), true); } catch { } }
                }
                try
                {
                    File.WriteAllText(Path.Combine(RipgrepDir, "README-COMPONENT.txt"),
                        "ripgrep " + RG_VER + "\r\n" +
                        "来源：https://github.com/BurntSushi/ripgrep\r\n" +
                        "许可：MIT / Unlicense（见 LICENSE-MIT、UNLICENSE）。本组件独立存放、由用户按需下载。\r\n", Encoding.UTF8);
                }
                catch { }
                try { Directory.Delete(tmp, true); } catch { }
                try { File.Delete(zip); } catch { }
                return Rg().Length > 0;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public static bool Download(string url, string dest, Action<long, long> progress, out string err)
        {
            err = "";
            string part = dest + ".part";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11;
                if (File.Exists(part)) { try { File.Delete(part); } catch { } }
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "MiniToolbox/" + UiKit.VER);
                    if (progress != null)
                        wc.DownloadProgressChanged += delegate (object s, DownloadProgressChangedEventArgs e)
                        {
                            try { progress(e.BytesReceived, e.TotalBytesToReceive); } catch { }
                        };
                    wc.DownloadFile(url, part);
                }
                if (File.Exists(dest)) { try { File.Delete(dest); } catch { } }
                File.Move(part, dest);
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                try { if (File.Exists(part)) File.Delete(part); } catch { }
                return false;
            }
        }

        public static bool DownloadQpdf(Action<long, long> progress, out string err)
        {
            string zip = Path.Combine(QpdfDir, "qpdf-" + QPDF_VER + ".zip");
            string url = "https://github.com/qpdf/qpdf/releases/download/v" + QPDF_VER + "/qpdf-" + QPDF_VER + "-msvc64.zip";
            if (!Download(url, zip, progress, out err)) return false;
            try
            {
                string tmp = Path.Combine(QpdfDir, "_extract");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                ZipFile.ExtractToDirectory(zip, tmp);
                string bin = "";
                string[] dirs = Directory.GetDirectories(tmp, "bin", SearchOption.AllDirectories);
                if (dirs.Length > 0) bin = dirs[0];
                if (bin.Length == 0) { err = "压缩包内未找到 bin 目录"; return false; }
                string target = Path.Combine(QpdfDir, "bin");
                if (Directory.Exists(target)) Directory.Delete(target, true);
                Directory.CreateDirectory(target);
                foreach (string f in Directory.GetFiles(bin))
                {
                    string name = Path.GetFileName(f);
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        File.Copy(f, Path.Combine(target, name), true);
                }
                try { Directory.Delete(tmp, true); } catch { }
                try { File.Delete(zip); } catch { }
                return File.Exists(Path.Combine(target, "qpdf.exe"));
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public static bool DownloadWhisperBin(Action<long, long> progress, out string err)
        {
            string zip = Path.Combine(WhisperDir, "whisper-" + WHISPER_TAG + ".zip");
            string url = "https://github.com/ggml-org/whisper.cpp/releases/download/" + WHISPER_TAG + "/whisper-bin-x64.zip";
            if (!Download(url, zip, progress, out err)) return false;
            try
            {
                string target = Path.Combine(WhisperDir, "bin");
                if (Directory.Exists(target)) Directory.Delete(target, true);
                Directory.CreateDirectory(target);
                ZipFile.ExtractToDirectory(zip, target);
                try { File.Delete(zip); } catch { }
                return WhisperCli().Length > 0;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public static bool DownloadWhisperModel(string name, Action<long, long> progress, out string err)
        {
            if (name == null || name.Length == 0) name = "ggml-tiny.bin";
            string dest = Path.Combine(WhisperDir, "models", name);
            string url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/" + name;
            return Download(url, dest, progress, out err);
        }

        public static bool DownloadLocalSend(Action<long, long> progress, out string err)
        {
            string dest = Path.Combine(LocalSendDir, "LocalSend.exe");
            string url = "https://github.com/localsend/localsend/releases/download/v" + LOCAL_SEND_VER +
                "/LocalSend-" + LOCAL_SEND_VER + "-windows-x86-64.exe";
            return Download(url, dest, progress, out err);
        }

        /// <summary>同步启动进程并收集输出；timeoutMs&lt;=0 表示不限时。</summary>
        public static string Run(string exe, string args, int timeoutMs, out int exitCode)
        {
            return Run(exe, args, timeoutMs, out exitCode, null);
        }

        public static string Run(string exe, string args, int timeoutMs, out int exitCode, Func<bool> cancelled)
        {
            exitCode = -1;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return "找不到程序：" + exe;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                Process p = new Process();
                p.StartInfo = psi;
                p.Start();
                StringBuilder sb = new StringBuilder();
                Thread t1 = new Thread(delegate ()
                {
                    try { string s = p.StandardOutput.ReadToEnd(); lock (sb) sb.Append(s); } catch { }
                });
                Thread t2 = new Thread(delegate ()
                {
                    try { string s = p.StandardError.ReadToEnd(); lock (sb) sb.Append(s); } catch { }
                });
                t1.IsBackground = true; t2.IsBackground = true;
                t1.Start(); t2.Start();
                DateTime t0 = DateTime.Now;
                while (!p.HasExited)
                {
                    if (cancelled != null && cancelled())
                    {
                        try { p.Kill(); } catch { }
                        break;
                    }
                    if (timeoutMs > 0 && (DateTime.Now - t0).TotalMilliseconds > timeoutMs)
                    {
                        try { p.Kill(); } catch { }
                        break;
                    }
                    Thread.Sleep(80);
                }
                try { p.WaitForExit(2000); } catch { }
                try { exitCode = p.ExitCode; } catch { }
                try { t1.Join(1500); t2.Join(1500); } catch { }
                lock (sb) return sb.ToString();
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string Tail(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Length <= max) return s;
            return s.Substring(s.Length - max);
        }

        [DllImport("psapi.dll")]
        static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll")]
        static extern bool SetProcessWorkingSetSize(IntPtr hProcess, int min, int max);

        public static long WorkingSetMB
        {
            get
            {
                try
                {
                    using (Process p = Process.GetCurrentProcess())
                        return p.WorkingSet64 / 1024 / 1024;
                }
                catch { return 0; }
            }
        }

        public static long ManagedMB
        {
            get
            {
                try { return GC.GetTotalMemory(false) / 1024 / 1024; }
                catch { return 0; }
            }
        }

        public static long PrivateMB
        {
            get
            {
                try
                {
                    using (Process p = Process.GetCurrentProcess())
                        return p.PrivateMemorySize64 / 1024 / 1024;
                }
                catch { return 0; }
            }
        }

        /// <summary>回收托管堆 + 把工作集还给系统；返回「之前 → 之后」。</summary>
        public static string TrimMemory()
        {
            long before = WorkingSetMB;
            try
            {
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, true);
                using (Process p = Process.GetCurrentProcess())
                {
                    IntPtr h = p.Handle;
                    try { EmptyWorkingSet(h); } catch { }
                    try { SetProcessWorkingSetSize(h, -1, -1); } catch { }
                }
            }
            catch (Exception dg) { Diag.Swallow("EnhanceRuntime.TrimMemory", dg); }
            long after = WorkingSetMB;
            return before + " MB → " + after + " MB";
        }

        public static void TrimQuiet()
        {
            try
            {
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, true);
                using (Process p = Process.GetCurrentProcess())
                    EmptyWorkingSet(p.Handle);
            }
            catch { }
        }
    }
}
