using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>
    /// v20.4.1：机械硬盘友好扫描（对齐 Tools3000 v1.6.45 的 #198 思路，按本仓库 MIT 许可独立实现）。
    ///
    /// 思路：扫描本身不改算法，只改"这条扫描线程对磁盘的压迫感"——
    /// 1) 先判断目标盘是不是机械盘（IOCTL_STORAGE_QUERY_PROPERTY + StorageDeviceSeekPenaltyProperty，
    ///    IncursSeekPenalty = true 即机械盘；SSD / 内存盘 / 判断失败一律按"不节流"处理，绝不给快盘降速）；
    /// 2) 机械盘上把当前扫描线程降到 BelowNormal，并把线程 I/O 优先级压到 Low（Win8+ SetThreadInformation）；
    /// 3) 每走 40 个目录主动让出 2ms，让资源管理器和前台程序插得进来。
    /// 这样全盘扫描时鼠标不再一顿一顿，代价是扫描总时长略增（只在机械盘上）。
    /// </summary>
    static class ScanIo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct STORAGE_PROPERTY_QUERY
        {
            public int PropertyId;
            public int QueryType;
            public byte AdditionalParameters;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DEVICE_SEEK_PENALTY_DESCRIPTOR
        {
            public int Version;
            public int Size;
            [MarshalAs(UnmanagedType.U1)] public bool IncursSeekPenalty;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, uint code, ref STORAGE_PROPERTY_QUERY inBuf, int inSize,
            out DEVICE_SEEK_PENALTY_DESCRIPTOR outBuf, int outSize, out int ret, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetThreadInformation(IntPtr thread, int infoClass, ref int info, int size);

        const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x2D1400;
        const int StorageDeviceSeekPenaltyProperty = 7;
        const int PropertyStandardQuery = 0;
        const int ThreadIoPriority = 2;     // THREAD_INFORMATION_CLASS.ThreadIoPriority
        const int IoPriorityLow = 1;        // IO_PRIORITY_HINT.IoPriorityLow

        [ThreadStatic] static bool tuned;
        [ThreadStatic] static bool hddThread;
        [ThreadStatic] static int paceCount;

        static readonly ConcurrentDictionary<string, bool> mediaCache = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        /// <summary>判断某个盘符（"C" 或 "C:\" 都行）是否为机械盘；判断失败返回 false（按快盘处理）。</summary>
        public static bool IsHdd(string pathOrDrive)
        {
            try
            {
                string letter = "";
                if (!string.IsNullOrEmpty(pathOrDrive))
                {
                    for (int i = 0; i < pathOrDrive.Length; i++)
                    {
                        char c = pathOrDrive[i];
                        if (char.IsLetter(c)) { letter = c.ToString().ToUpperInvariant(); break; }
                        if (c == '\\' || c == '/') break;
                    }
                }
                if (letter.Length == 0) return false;
                return mediaCache.GetOrAdd(letter, delegate (string key) { return Probe(@"\\.\" + key + ":"); });
            }
            catch (Exception ex) { Diag.Swallow("ScanIo.cs:IsHdd", ex); }
            return false;
        }

        static bool Probe(string volume)
        {
            IntPtr h = IntPtr.Zero;
            try
            {
                // 0 访问权限：不需要管理员也能拿到介质属性；共享读写避免和系统卷管理冲突
                h = CreateFileW(volume, 0, 3 /*FILE_SHARE_READ|WRITE*/, IntPtr.Zero, 3 /*OPEN_EXISTING*/, 0, IntPtr.Zero);
                if (h == IntPtr.Zero || h == new IntPtr(-1)) return false;

                STORAGE_PROPERTY_QUERY q = new STORAGE_PROPERTY_QUERY();
                q.PropertyId = StorageDeviceSeekPenaltyProperty;
                q.QueryType = PropertyStandardQuery;

                DEVICE_SEEK_PENALTY_DESCRIPTOR d;
                int ret = 0;
                int outSize = Marshal.SizeOf(typeof(DEVICE_SEEK_PENALTY_DESCRIPTOR));
                if (!DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, ref q, Marshal.SizeOf(typeof(STORAGE_PROPERTY_QUERY)), out d, outSize, out ret, IntPtr.Zero))
                    return false;
                return d.IncursSeekPenalty;
            }
            catch (Exception ex) { Diag.Swallow("ScanIo.cs:Probe", ex); return false; }
            finally
            {
                try { if (h != IntPtr.Zero && h != new IntPtr(-1)) CloseHandle(h); } catch (Exception ex) { Diag.Swallow("ScanIo.cs:Close", ex); }
            }
        }

        /// <summary>扫描线程入口调用一次：机械盘则降优先级 + 降线程 I/O 优先级；快盘什么都不做。</summary>
        public static void Tune(string scanRoot)
        {
            if (tuned) return;
            tuned = true;
            try
            {
                bool hdd = IsHdd(scanRoot);
                hddThread = hdd;
                if (!hdd) return;

                try { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; } catch (Exception ex) { Diag.Swallow("ScanIo.cs:prio", ex); }
                try
                {
                    int io = IoPriorityLow;
                    SetThreadInformation(GetCurrentThread(), ThreadIoPriority, ref io, sizeof(int));
                }
                catch (Exception ex) { Diag.Swallow("ScanIo.cs:ioprio", ex); }

                Diag.Info("ScanIo: 机械盘 " + scanRoot + " 已切换为后台 I/O（BelowNormal + IoPriorityLow）");
            }
            catch (Exception ex) { Diag.Swallow("ScanIo.cs:Tune", ex); }
        }

        /// <summary>目录循环里每圈调一次：仅机械盘生效，每 40 个目录让出 2ms。</summary>
        public static void Pace()
        {
            try
            {
                if (!hddThread) return;
                paceCount++;
                if (paceCount % 40 != 0) return;
                Thread.Sleep(2);
            }
            catch (Exception ex) { Diag.Swallow("ScanIo.cs:Pace", ex); }
        }

        /// <summary>给界面用的一句话介质说明。</summary>
        public static string Describe(string scanRoot)
        {
            try
            {
                return IsHdd(scanRoot)
                    ? "机械盘 · 已启用后台扫描（前台更跟手，总时长略增）"
                    : "固态盘 · 全速扫描";
            }
            catch (Exception ex) { Diag.Swallow("ScanIo.cs:Describe", ex); }
            return "";
        }
    }
}
