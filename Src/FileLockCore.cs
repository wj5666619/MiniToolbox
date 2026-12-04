using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ShutdownTool
{
    /// <summary>v19.34 文件占用急救：Restart Manager 只读扫描 + 显式结束占用进程。</summary>
    static class FileLockCore
    {
        const int ERROR_SUCCESS = 0;
        const int ERROR_MORE_DATA = 234;
        const int ERROR_BAD_ARGUMENTS = 160;
        const int ERROR_WRITE_FAULT = 29;
        const int ERROR_ACCESS_DENIED = 5;
        const int MAX_FILES = 5000;

        [StructLayout(LayoutKind.Sequential)]
        struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strAppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string strServiceShortName;
            public uint ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

        [DllImport("rstrtmgr.dll")]
        static extern int RmEndSession(uint pSessionHandle);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmRegisterResources(uint pSessionHandle,
            uint nFiles,
            [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] rgsFilenames,
            uint nApplications,
            [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStruct)] RM_UNIQUE_PROCESS[] rgApplications,
            uint nServices,
            [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        static extern int RmGetList(uint dwSessionHandle,
            out uint pnProcInfoNeeded,
            ref uint pnProcInfo,
            [In, Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 2)] RM_PROCESS_INFO[] rgAffectedApps,
            out uint lpdwRebootReasons);

        public class LockInfo
        {
            public int Pid;
            public string Name = "";
            public string Path = "";
            public string Type = "";
            public bool Protected;
            public string ProtectedReason = "";
        }

        public static string PathLabel(string path)
        {
            if (string.IsNullOrEmpty(path)) return "未选择";
            if (path.Length <= 64) return path;
            return path.Substring(0, 28) + "…" + path.Substring(path.Length - 30);
        }

        public static List<string> CollectFiles(string path, out bool truncated, out string err)
        {
            truncated = false;
            err = "";
            List<string> files = new List<string>();
            try
            {
                if (File.Exists(path)) { files.Add(Path.GetFullPath(path)); return files; }
                if (!Directory.Exists(path)) { err = "路径不存在"; return files; }

                Stack<string> dirs = new Stack<string>();
                dirs.Push(Path.GetFullPath(path));
                while (dirs.Count > 0 && files.Count < MAX_FILES)
                {
                    string dir = dirs.Pop();
                    try
                    {
                        string[] fs = Directory.GetFiles(dir);
                        for (int i = 0; i < fs.Length && files.Count < MAX_FILES; i++)
                            files.Add(fs[i]);
                        string[] subs = Directory.GetDirectories(dir);
                        for (int i = 0; i < subs.Length; i++)
                        {
                            try
                            {
                                FileAttributes at = File.GetAttributes(subs[i]);
                                if ((at & FileAttributes.ReparsePoint) != 0) continue;
                            }
                            catch { }
                            dirs.Push(subs[i]);
                        }
                    }
                    catch { }
                }
                if (files.Count >= MAX_FILES) truncated = true;
            }
            catch (Exception ex) { err = ex.Message; }
            return files;
        }

        public static List<LockInfo> Scan(string path, out string err)
        {
            err = "";
            List<LockInfo> list = new List<LockInfo>();
            bool truncated = false;
            List<string> files = CollectFiles(path, out truncated, out err);
            if (err.Length > 0) return list;
            if (files.Count == 0) return list;

            uint session = 0;
            StringBuilder key = new StringBuilder(64);
            int r = RmStartSession(out session, 0, key);
            if (r != ERROR_SUCCESS) { err = RmError(r); return list; }
            try
            {
                r = RmRegisterResources(session, (uint)files.Count, files.ToArray(), 0, null, 0, null);
                if (r != ERROR_SUCCESS) { err = RmError(r); return list; }

                uint needed = 0;
                uint count = 0;
                uint reasons = 0;
                RM_PROCESS_INFO[] infos = null;
                r = RmGetList(session, out needed, ref count, null, out reasons);
                if (r == ERROR_MORE_DATA && needed > 0)
                {
                    count = needed;
                    infos = new RM_PROCESS_INFO[count];
                    r = RmGetList(session, out needed, ref count, infos, out reasons);
                }
                if (r != ERROR_SUCCESS)
                {
                    if (r != ERROR_MORE_DATA) err = RmError(r);
                    return list;
                }

                Dictionary<int, bool> seen = new Dictionary<int, bool>();
                for (int i = 0; i < count && i < infos.Length; i++)
                {
                    int pid = infos[i].Process.dwProcessId;
                    if (pid <= 0 || seen.ContainsKey(pid)) continue;
                    seen[pid] = true;

                    LockInfo li = new LockInfo();
                    li.Pid = pid;
                    li.Name = infos[i].strAppName;
                    li.Type = infos[i].ApplicationType == 1 ? "服务" : "应用";
                    if (string.IsNullOrEmpty(li.Name)) li.Name = "PID " + pid;

                    Process p = null;
                    try
                    {
                        p = Process.GetProcessById(pid);
                        li.Name = p.ProcessName;
                        try { li.Path = p.MainModule.FileName; } catch { li.Path = ""; }
                        CheckProtected(p, li);
                    }
                    catch (Exception ex)
                    {
                        li.Path = "无法读取进程信息：" + ex.Message;
                    }
                    finally { if (p != null) p.Dispose(); }
                    list.Add(li);
                }
            }
            catch (Exception ex) { err = ex.Message; }
            finally { try { RmEndSession(session); } catch { } }
            return list;
        }

        static void CheckProtected(Process p, LockInfo li)
        {
            string n = (p.ProcessName ?? "").ToLowerInvariant();
            if (p.Id <= 4 || n == "system" || n == "idle" || n == "csrss" || n == "wininit"
                || n == "winlogon" || n == "services" || n == "lsass" || n == "smss"
                || n == "dwm" || n == "fontdrvhost" || n == "sihost" || n == "svchost")
            {
                li.Protected = true;
                li.ProtectedReason = "系统关键进程";
                return;
            }
            try
            {
                if (p.SessionId == 0)
                {
                    li.Protected = true;
                    li.ProtectedReason = "会话 0 系统进程";
                }
            }
            catch { }
            try
            {
                if (p.Id == Process.GetCurrentProcess().Id)
                {
                    li.Protected = true;
                    li.ProtectedReason = "当前程序自身";
                }
            }
            catch { }
        }

        public static string KillProcesses(List<LockInfo> items, out int killed, out int failed)
        {
            killed = 0;
            failed = 0;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                LockInfo it = items[i];
                if (it.Protected)
                {
                    failed++;
                    sb.AppendLine(it.Name + "（PID " + it.Pid + "）：" + it.ProtectedReason + "，已跳过");
                    continue;
                }
                try
                {
                    Process p = Process.GetProcessById(it.Pid);
                    try
                    {
                        p.Kill();
                        if (!p.WaitForExit(2500))
                        {
                            failed++;
                            sb.AppendLine(it.Name + "（PID " + it.Pid + "）：结束超时");
                        }
                        else killed++;
                    }
                    finally { p.Dispose(); }
                }
                catch (Exception ex)
                {
                    failed++;
                    sb.AppendLine(it.Name + "（PID " + it.Pid + "）：" + ex.Message);
                }
            }
            return sb.ToString().Trim();
        }

        static string RmError(int code)
        {
            if (code == ERROR_ACCESS_DENIED) return "拒绝访问：请换一个文件，或以管理员身份重试";
            if (code == ERROR_BAD_ARGUMENTS) return "路径参数无效";
            if (code == ERROR_WRITE_FAULT) return "读取文件失败";
            return "Restart Manager 返回错误 " + code;
        }
    }
}
