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
    class DupCore
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct FileIdInfo
        {
            public uint VolumeSerialNumber;
            public uint FileIndexHigh;
            public uint FileIndexLow;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ByHandleFileInformation
        {
            public uint FileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint VolumeSerialNumber;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint NumberOfLinks;
            public uint FileIndexHigh;
            public uint FileIndexLow;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(IntPtr hFile, out ByHandleFileInformation lpFileInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const uint FILE_READ_ATTRIBUTES = 0x0080;
        private const uint FILE_SHARE_READ_WRITE_DELETE = 0x00000007;
        private const uint OPEN_EXISTING = 3;
        private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;

        // Windows 上硬链接指向同一物理文件，真实占用只算一份；按卷序列号 + 文件索引识别。
        public static bool SamePhysicalFile(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            string pa = Path.GetFullPath(a);
            string pb = Path.GetFullPath(b);
            if (StringComparer.OrdinalIgnoreCase.Equals(pa, pb)) return true;
            IntPtr ha = CreateFileW(pa, FILE_READ_ATTRIBUTES, FILE_SHARE_READ_WRITE_DELETE,
                IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
            if (ha == new IntPtr(-1)) return false;
            try
            {
                IntPtr hb = CreateFileW(pb, FILE_READ_ATTRIBUTES, FILE_SHARE_READ_WRITE_DELETE,
                    IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
                if (hb == new IntPtr(-1)) return false;
                try
                {
                    ByHandleFileInformation ia, ib;
                    if (!GetFileInformationByHandle(ha, out ia)) return false;
                    if (!GetFileInformationByHandle(hb, out ib)) return false;
                    return ia.VolumeSerialNumber == ib.VolumeSerialNumber
                        && ia.FileIndexHigh == ib.FileIndexHigh
                        && ia.FileIndexLow == ib.FileIndexLow;
                }
                finally { CloseHandle(hb); }
            }
            finally { CloseHandle(ha); }
        }

        private static List<string> DistinctPhysicalFiles(List<string> files)
        {
            List<string> unique = new List<string>();
            List<string> seen = new List<string>();
            foreach (string f in files)
            {
                bool duplicateLink = false;
                foreach (string s in seen)
                {
                    if (SamePhysicalFile(f, s)) { duplicateLink = true; break; }
                }
                if (!duplicateLink) { unique.Add(f); seen.Add(f); }
            }
            return unique;
        }

        public static string Md5Of(string path, int firstBytes)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 8192))
                using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
                {
                    if (firstBytes > 0)
                    {
                        int len = (int)Math.Min((long)firstBytes, fs.Length);
                        byte[] b = new byte[len];
                        int read = 0;
                        while (read < len)
                        {
                            int n = fs.Read(b, read, len - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        return BitConverter.ToString(md5.ComputeHash(b)).Replace("-", "");
                    }
                    return BitConverter.ToString(md5.ComputeHash(fs)).Replace("-", "");
                }
            }
            catch { return null; }
        }

        public static List<string> Collect(string root, long minSize, Action<string> progress, Func<bool> cancelled)
        {
            ScanIo.Tune(root);   // v20.4.1：机械盘上自动转后台 I/O
            List<string> files = new List<string>();
            Stack<string> stack = new Stack<string>();
            stack.Push(root);
            int dirs = 0;
            while (stack.Count > 0)
            {
                ScanIo.Pace();
                string d = stack.Pop();
                dirs++;
                if (dirs % 30 == 0)
                {
                    if (cancelled != null && cancelled()) return null;
                    if (progress != null) progress("扫描目录 " + dirs + " 个，文件 " + files.Count + " 个");
                }
                string[] subs = null;
                try { subs = Directory.GetDirectories(d); } catch (Exception dg67_1) { Diag.Swallow("DupCore.cs:67", dg67_1); }
                if (subs != null) foreach (string s in subs) stack.Push(s);
                string[] fs = null;
                try { fs = Directory.GetFiles(d); } catch (Exception dg70_1) { Diag.Swallow("DupCore.cs:70", dg70_1); }
                if (fs != null)
                {
                    foreach (string f in fs)
                    {
                        try { if (new FileInfo(f).Length >= minSize) files.Add(f); } catch (Exception dg75_1) { Diag.Swallow("DupCore.cs:75", dg75_1); }
                    }
                }
            }
            if (progress != null) progress("共扫到 " + files.Count + " 个候选文件，开始分组比对");
            return files;
        }

        // 返回重复分组（每组 >= 2 个文件，同组内容完全相同）
        public static List<List<string>> Group(List<string> files, Action<string> progress, Func<bool> cancelled)
        {
            Dictionary<long, List<string>> bySize = new Dictionary<long, List<string>>();
            foreach (string f in files)
            {
                long len = -1;
                try { len = new FileInfo(f).Length; } catch { continue; }
                if (len <= 0) continue;
                if (!bySize.ContainsKey(len)) bySize[len] = new List<string>();
                bySize[len].Add(f);
            }
            List<List<string>> groups = new List<List<string>>();
            int checked0 = 0;
            foreach (List<string> same in bySize.Values)
            {
                if (same.Count < 2) continue;
                checked0++;
                if (checked0 % 20 == 0)
                {
                    if (cancelled != null && cancelled()) return groups;
                    if (progress != null) progress("已比对 " + checked0 + " 组同大小文件");
                }
                // 先比首 8KB，再比全文
                Dictionary<string, List<string>> quick = new Dictionary<string, List<string>>();
                foreach (string f in same)
                {
                    string h = Md5Of(f, 8192);
                    if (h == null) continue;
                    if (!quick.ContainsKey(h)) quick[h] = new List<string>();
                    quick[h].Add(f);
                }
                foreach (List<string> q in quick.Values)
                {
                    if (q.Count < 2) continue;
                    Dictionary<string, List<string>> full = new Dictionary<string, List<string>>();
                    foreach (string f in q)
                    {
                        string h = Md5Of(f, 0);
                        if (h == null) continue;
                        if (!full.ContainsKey(h)) full[h] = new List<string>();
                        full[h].Add(f);
                    }
                    foreach (List<string> g in full.Values)
                    {
                        List<string> distinct = DistinctPhysicalFiles(g);
                        if (distinct.Count >= 2) groups.Add(distinct);
                    }
                }
            }
            return groups;
        }
    }
}

