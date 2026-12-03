using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text;
using System.Media;
using Microsoft.Win32;
using System.Reflection;
using System.Collections.Generic;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Accessibility;

namespace ShutdownTool
{
    static class PortCore
    {
        public class Row
        {
            public string Proto;
            public string Local;
            public int LPort;
            public string Remote;
            public string State;
            public int Pid;
            public string Proc;
            public string Exe;
        }

        static Dictionary<int, string[]> cache = new Dictionary<int, string[]>();

        public static string ExecText(string exe, string args, int timeoutMs)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                StringBuilder so = new StringBuilder();
                StringBuilder se = new StringBuilder();
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate (object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) so.AppendLine(e.Data);
                    };
                    p.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) se.AppendLine(e.Data);
                    };
                    if (!p.Start()) return "ERR 无法启动进程";
                    // 异步读管道：避免子进程不退出且写满 stdout 时，ReadToEnd 把超时机制彻底卡死。
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    bool exited;
                    if (timeoutMs > 0) exited = p.WaitForExit(timeoutMs);
                    else { p.WaitForExit(); exited = true; }
                    if (!exited)
                    {
                        try { p.Kill(); } catch (Exception dgKillTimeout) { Diag.Swallow("PortCore.ExecText.kill", dgKillTimeout); }
                        try { p.WaitForExit(2000); } catch (Exception dgKillWait) { Diag.Swallow("PortCore.ExecText.wait", dgKillWait); }
                        return "ERR 命令超时";
                    }
                    // 等异步事件把最后几行冲完；WaitForExit() 无参版本会等待 OutputDataReceived 结束。
                    try { p.WaitForExit(); } catch (Exception dgFlush) { Diag.Swallow("PortCore.ExecText.flush", dgFlush); }
                    string o = so.ToString();
                    if (se.Length > 0) o += (o.Length > 0 ? "\n" : "") + se.ToString();
                    return o;
                }
            }
            catch (Exception ex) { return "ERR " + ex.Message; }
        }

        static int ParseInt(string s)
        {
            int v = 0;
            int.TryParse(s.Trim(), out v);
            return v;
        }

        public static int PortOf(string addr)
        {
            if (addr == null || addr.Length == 0) return 0;
            int i = addr.LastIndexOf(':');
            if (i < 0 || i + 1 >= addr.Length) return 0;
            return ParseInt(addr.Substring(i + 1));
        }

        static string[] ProcInfo(int pid)
        {
            if (pid <= 0 || pid == 4) return new string[] { pid == 4 ? "System" : "-", "" };
            if (cache.ContainsKey(pid)) return cache[pid];
            string[] r = new string[] { "?", "" };
            try
            {
                Process p = Process.GetProcessById(pid);
                r[0] = p.ProcessName;
                try { r[1] = p.MainModule.FileName; } catch (Exception) { r[1] = ""; }
            }
            catch (Exception) { r[0] = "已退出"; }
            cache[pid] = r;
            return r;
        }

        public static void ClearCache() { cache.Clear(); }

        public static List<Row> Scan()
        {
            List<Row> rows = new List<Row>();
            string text = ExecText("netstat.exe", "-ano", 15000);
            string[] lines = text.Split('\n');
            foreach (string raw in lines)
            {
                string ln = raw.Trim();
                if (ln.Length == 0) continue;
                if (!(ln.StartsWith("TCP", StringComparison.OrdinalIgnoreCase) || ln.StartsWith("UDP", StringComparison.OrdinalIgnoreCase))) continue;
                string[] f = ln.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 4) continue;
                Row r = new Row();
                r.Proto = f[0].ToUpperInvariant();
                r.Local = f[1];
                r.Remote = f[2];
                if (f.Length >= 5) { r.State = f[3]; r.Pid = ParseInt(f[4]); }
                else { r.State = "-"; r.Pid = ParseInt(f[3]); }
                r.LPort = PortOf(r.Local);
                string[] pi = ProcInfo(r.Pid);
                r.Proc = pi[0];
                r.Exe = pi[1];
                rows.Add(r);
            }
            return rows;
        }

        public static int ListenCount(List<Row> rows)
        {
            int n = 0;
            foreach (Row r in rows) if (string.Equals(r.State, "LISTENING", StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        public static int DistinctPortCount(List<Row> rows)
        {
            Dictionary<int, bool> seen = new Dictionary<int, bool>();
            foreach (Row r in rows)
            {
                if (r.LPort > 0) seen[r.LPort] = true;
            }
            return seen.Count;
        }

        public static bool KillPid(int pid, out string err)
        {
            err = "";
            if (pid <= 0 || pid == 4) { err = "系统进程不能结束"; return false; }
            try
            {
                string o = ExecText("taskkill.exe", "/PID " + pid + " /F", 10000);
                if (o.StartsWith("ERR ", StringComparison.Ordinal)) { err = o; return false; }
                cache.Remove(pid);
                if (IsAlive(pid))
                {
                    err = CleanTaskkill(o);
                    if (err.Length == 0) err = "结束进程失败（可能需要管理员权限）";
                    return false;
                }
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        public static bool KillTree(int pid, out string err)
        {
            err = "";
            if (pid <= 0 || pid == 4) { err = "系统进程不能结束"; return false; }
            try
            {
                string o = ExecText("taskkill.exe", "/PID " + pid + " /T /F", 12000);
                if (o.StartsWith("ERR ", StringComparison.Ordinal)) { err = o; return false; }
                cache.Remove(pid);
                if (IsAlive(pid))
                {
                    err = CleanTaskkill(o);
                    if (err.Length == 0) err = "结束进程树失败（可能需要管理员权限）";
                    return false;
                }
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        static string CleanTaskkill(string o)
        {
            string s = (o ?? "").Trim();
            if (s.Length > 260) s = s.Substring(0, 260);
            return s.Replace("\r", " ").Replace("\n", " ");
        }

        static bool IsAlive(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    try { return !p.HasExited; }
                    catch (Exception) { return true; }
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (Exception) { return true; }
        }

        // 自测用：不依赖窗体的纯逻辑
        public static string SelfTestText()
        {
            StringBuilder sb = new StringBuilder();
            List<Row> rows = Scan();
            sb.AppendLine("rows=" + rows.Count);
            sb.AppendLine("listen=" + ListenCount(rows));
            sb.AppendLine("ports=" + DistinctPortCount(rows));
            int n = 0;
            foreach (Row r in rows)
            {
                if (string.Equals(r.State, "LISTENING", StringComparison.OrdinalIgnoreCase) && r.LPort > 0)
                {
                    if (n++ >= 6) break;
                    sb.AppendLine(r.LPort + " | " + r.Proto + " | pid=" + r.Pid + " | " + r.Proc + " | " + r.Exe);
                }
            }
            sb.AppendLine("portof_ok=" + (PortOf("0.0.0.0:135") == 135 && PortOf("[::]:445") == 445 && PortOf("bad") == 0));
            return sb.ToString();
        }
    }
}

