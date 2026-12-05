using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>全局听写设置：只存纯文本键值，不写注册表。</summary>
    static class DictationCfg
    {
        public static string CfgPath(string baseDir) { return Path.Combine(baseDir, "听写设置.txt"); }

        public static string Get(string baseDir, string key, string def)
        {
            try
            {
                string p = CfgPath(baseDir);
                if (!File.Exists(p)) return def;
                foreach (string ln in File.ReadAllLines(p, Encoding.UTF8))
                {
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    if (ln.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                        return ln.Substring(eq + 1).Trim();
                }
            }
            catch { }
            return def;
        }

        public static bool GetBool(string baseDir, string key, bool def)
        {
            string v = Get(baseDir, key, def ? "1" : "0");
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase);
        }

        public static void Set(string baseDir, string key, string val)
        {
            try
            {
                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string p = CfgPath(baseDir);
                if (File.Exists(p))
                {
                    foreach (string ln in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        int eq = ln.IndexOf('=');
                        if (eq <= 0) continue;
                        map[ln.Substring(0, eq).Trim()] = ln.Substring(eq + 1).Trim();
                    }
                }
                map[key] = val == null ? "" : val;
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, string> kv in map) sb.AppendLine(kv.Key + "=" + kv.Value);
                File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }
    }

    /// <summary>winmm 麦克风录音：16k / 单声道 / 16bit PCM，直接写 WAV，不依赖 ffmpeg。</summary>
    class WaveRecorder
    {
        [StructLayout(LayoutKind.Sequential)]
        struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInGetNumDevs();
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInOpen(out IntPtr hwi, uint device, ref WAVEFORMATEX fmt, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInPrepareHeader(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInAddBuffer(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInStart(IntPtr hwi);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInStop(IntPtr hwi);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInReset(IntPtr hwi);
        [DllImport("winmm.dll", SetLastError = true)]
        static extern int waveInClose(IntPtr hwi);

        const uint WAVE_MAPPER = 0xFFFFFFFF;
        const uint CALLBACK_NULL = 0;
        const uint WHDR_DONE = 0x00000001;
        const int SAMPLE_RATE = 16000;
        const int CHANNELS = 1;
        const int BITS = 16;

        class Buf
        {
            public IntPtr Data;
            public IntPtr Hdr;
            public int Size;
        }

        IntPtr hwi;
        List<Buf> bufs = new List<Buf>();
        MemoryStream pcm = new MemoryStream();
        Thread worker;
        volatile bool running;
        int hdrSize;

        public bool Recording { get { return running; } }
        public string FilePath { get; private set; }
        public double Seconds
        {
            get { return pcm.Length / (double)(SAMPLE_RATE * CHANNELS * (BITS / 8)); }
        }

        public bool Start(out string err)
        {
            err = "";
            try
            {
                if (waveInGetNumDevs() <= 0) { err = "系统没有可用的麦克风（或录音权限被关闭）"; return false; }
                WAVEFORMATEX fmt = new WAVEFORMATEX();
                fmt.wFormatTag = 1;
                fmt.nChannels = (ushort)CHANNELS;
                fmt.nSamplesPerSec = (uint)SAMPLE_RATE;
                fmt.nBlockAlign = (ushort)(CHANNELS * (BITS / 8));
                fmt.nAvgBytesPerSec = (uint)(SAMPLE_RATE * fmt.nBlockAlign);
                fmt.wBitsPerSample = (ushort)BITS;
                fmt.cbSize = 0;

                int rc = waveInOpen(out hwi, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, CALLBACK_NULL);
                if (rc != 0 || hwi == IntPtr.Zero) { err = "打开麦克风失败（错误码 " + rc + "），可能被其他程序占用"; hwi = IntPtr.Zero; return false; }

                hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                int bufSize = SAMPLE_RATE * CHANNELS * (BITS / 8);
                for (int i = 0; i < 4; i++)
                {
                    Buf b = new Buf();
                    b.Size = bufSize;
                    b.Data = Marshal.AllocHGlobal(bufSize);
                    b.Hdr = Marshal.AllocHGlobal(hdrSize);
                    WAVEHDR h = new WAVEHDR();
                    h.lpData = b.Data;
                    h.dwBufferLength = (uint)bufSize;
                    Marshal.StructureToPtr(h, b.Hdr, false);
                    if (waveInPrepareHeader(hwi, b.Hdr, (uint)hdrSize) != 0) { err = "准备录音缓冲失败"; Cleanup(); return false; }
                    if (waveInAddBuffer(hwi, b.Hdr, (uint)hdrSize) != 0) { err = "挂载录音缓冲失败"; Cleanup(); return false; }
                    bufs.Add(b);
                }
                if (waveInStart(hwi) != 0) { err = "启动录音失败"; Cleanup(); return false; }

                FilePath = Path.Combine(Path.GetTempPath(), "mtb_dict_" + DateTime.Now.Ticks + ".wav");
                running = true;
                worker = new Thread(Loop);
                worker.IsBackground = true;
                worker.Priority = ThreadPriority.AboveNormal;
                worker.Start();
                return true;
            }
            catch (Exception ex) { err = "录音初始化失败：" + ex.Message; Cleanup(); return false; }
        }

        void Loop()
        {
            while (running)
            {
                bool got = false;
                for (int i = 0; i < bufs.Count; i++)
                {
                    Buf b = bufs[i];
                    WAVEHDR h = (WAVEHDR)Marshal.PtrToStructure(b.Hdr, typeof(WAVEHDR));
                    if ((h.dwFlags & WHDR_DONE) == 0) continue;
                    uint n = h.dwBytesRecorded;
                    if (n > 0 && n <= (uint)b.Size)
                    {
                        byte[] tmp = new byte[n];
                        Marshal.Copy(b.Data, tmp, 0, (int)n);
                        lock (pcm) { pcm.Write(tmp, 0, tmp.Length); }
                        got = true;
                    }
                    h.dwFlags &= ~WHDR_DONE;
                    h.dwBytesRecorded = 0;
                    Marshal.StructureToPtr(h, b.Hdr, false);
                    try { waveInAddBuffer(hwi, b.Hdr, (uint)hdrSize); } catch { }
                }
                if (!got) Thread.Sleep(35);
            }
        }

        public bool Stop(out string wavFile, out string err)
        {
            wavFile = "";
            err = "";
            try
            {
                if (!running && hwi == IntPtr.Zero) { err = "没有在录音"; return false; }
                running = false;
                if (hwi != IntPtr.Zero)
                {
                    try { waveInStop(hwi); } catch { }
                    try { waveInReset(hwi); } catch { }
                }
                if (worker != null) { try { worker.Join(900); } catch { } }
                worker = null;
                DrainBuffers();
                Cleanup();
                if (pcm.Length < 8000) { err = "说话时间太短（不足 0.4 秒）"; return false; }
                WriteWav();
                wavFile = FilePath;
                return true;
            }
            catch (Exception ex) { err = "停止录音失败：" + ex.Message; Cleanup(); return false; }
        }

        void DrainBuffers()
        {
            foreach (Buf b in bufs)
            {
                try
                {
                    WAVEHDR h = (WAVEHDR)Marshal.PtrToStructure(b.Hdr, typeof(WAVEHDR));
                    uint n = h.dwBytesRecorded;
                    if (n > 0 && n <= (uint)b.Size)
                    {
                        byte[] tmp = new byte[n];
                        Marshal.Copy(b.Data, tmp, 0, (int)n);
                        lock (pcm) { pcm.Write(tmp, 0, tmp.Length); }
                    }
                }
                catch { }
            }
        }

        void Cleanup()
        {
            foreach (Buf b in bufs)
            {
                try { if (hwi != IntPtr.Zero && b.Hdr != IntPtr.Zero) waveInUnprepareHeader(hwi, b.Hdr, (uint)hdrSize); } catch { }
                try { if (b.Data != IntPtr.Zero) Marshal.FreeHGlobal(b.Data); } catch { }
                try { if (b.Hdr != IntPtr.Zero) Marshal.FreeHGlobal(b.Hdr); } catch { }
            }
            bufs.Clear();
            try { if (hwi != IntPtr.Zero) waveInClose(hwi); } catch { }
            hwi = IntPtr.Zero;
        }

        void WriteWav()
        {
            byte[] data;
            lock (pcm) { data = pcm.ToArray(); }
            using (FileStream fs = new FileStream(FilePath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                int block = CHANNELS * (BITS / 8);
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + data.Length);
                bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                bw.Write(16);
                bw.Write((ushort)1);
                bw.Write((ushort)CHANNELS);
                bw.Write((uint)SAMPLE_RATE);
                bw.Write((uint)(SAMPLE_RATE * block));
                bw.Write((ushort)block);
                bw.Write((ushort)BITS);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(data.Length);
                bw.Write(data);
            }
        }
    }

    /// <summary>只监听目标键的松开，用来做“按住说话，松开转写”。</summary>
    static class KeyUpHook
    {
        delegate int HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT { public uint vkCode; public uint scanCode; public uint flags; public uint time; public IntPtr extra; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetModuleHandle(string name);

        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYUP = 0x0101;
        const int WM_SYSKEYUP = 0x0105;
        static IntPtr hook;
        static HookProc proc;
        static int target;
        static Action callback;

        public static void Install(int vk, Action onUp)
        {
            Uninstall();
            target = vk;
            callback = onUp;
            proc = Hook;
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
        }

        public static void Uninstall()
        {
            try { if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook); } catch { }
            hook = IntPtr.Zero;
            callback = null;
        }

        static int Hook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && ((int)wParam == WM_KEYUP || (int)wParam == WM_SYSKEYUP))
                {
                    KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                    if ((int)k.vkCode == target)
                    {
                        Action cb = callback;
                        callback = null;
                        Uninstall();
                        if (cb != null) cb();
                    }
                }
            }
            catch { }
            return (int)CallNextHookEx(hook, nCode, wParam, lParam);
        }
    }

    /// <summary>不抢焦点的听写状态条：显示录音 / 转写状态，点一下可提前结束。</summary>
    class DictationOverlay : Form
    {
        Label title;
        Label hint;
        System.Windows.Forms.Timer tick;
        DateTime started;

        public event EventHandler StopClicked;

        public DictationOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(380, 78);
            BackColor = Color.FromArgb(17, 22, 30);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            title = new Label();
            title.Text = "正在听写…";
            title.ForeColor = Color.FromArgb(235, 242, 250);
            title.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            title.Location = new Point(18, 12);
            title.Size = new Size(344, 24);
            title.BackColor = Color.Transparent;
            Controls.Add(title);

            hint = new Label();
            hint.Text = "松开热键结束 · 点这里也可停止";
            hint.ForeColor = Color.FromArgb(150, 163, 182);
            hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            hint.Location = new Point(18, 40);
            hint.Size = new Size(344, 20);
            hint.BackColor = Color.Transparent;
            Controls.Add(hint);

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 1000;
            tick.Tick += delegate { UpdateElapsed(); };
            Shown += delegate { Position(); started = DateTime.Now; tick.Start(); UpdateElapsed(); };
            Click += delegate { if (StopClicked != null) StopClicked(this, EventArgs.Empty); };
            title.Click += delegate { if (StopClicked != null) StopClicked(this, EventArgs.Empty); };
            hint.Click += delegate { if (StopClicked != null) StopClicked(this, EventArgs.Empty); };
            Paint += delegate (object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath path = UiKit.RoundedPath(rc, 14))
                {
                    using (Pen p = new Pen(Color.FromArgb(70, 45, 212, 191), 1.4f)) g.DrawPath(p, path);
                }
                using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(12, 0, Width - 24, 3), Color.FromArgb(45, 212, 191), Color.FromArgb(96, 165, 250), 0F))
                    g.FillRectangle(lb, 14, 0, Width - 28, 2);
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        void Position()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 54);
        }

        public void State(string t, string h, bool ticking)
        {
            title.Text = t;
            hint.Text = h;
            if (ticking && !tick.Enabled) { started = DateTime.Now; tick.Start(); }
            if (!ticking) tick.Stop();
        }

        void UpdateElapsed()
        {
            try
            {
                int sec = (int)(DateTime.Now - started).TotalSeconds;
                if (sec < 0) sec = 0;
                hint.Text = "录音中 " + sec + " 秒 · 松开热键结束 · 点这里停止";
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { tick.Stop(); tick.Dispose(); } catch { }
            base.OnFormClosed(e);
        }
    }

    /// <summary>全局听写：热键按下开始，松开转写并粘贴回原窗口。</summary>
    static class GlobalDictation
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr h, int cmd);

        const int SW_RESTORE = 9;

        static WaveRecorder rec;
        static DictationOverlay overlay;
        static Form ownerForm;
        static string root;
        static IntPtr target;
        static bool recording;
        static bool transcribing;
        static System.Windows.Forms.Timer maxTimer;

        public static bool Busy { get { return recording || transcribing; } }

        public static void Toggle(Form owner, string baseDir, int vk)
        {
            if (owner == null || owner.IsDisposed) return;
            if (recording) { StopAndTranscribe(); return; }
            if (transcribing) { Ui2.Toast(owner, "正在转写，请稍等", UiKit.A(250, 190, 90), 2600); return; }
            if (!DictationCfg.GetBool(baseDir, "enabled", true))
            {
                Ui2.Toast(owner, "全局听写已关闭：到「语音」页打开开关", UiKit.A(250, 190, 90), 3200);
                return;
            }
            Start(owner, baseDir, vk);
        }

        static void Start(Form owner, string baseDir, int vk)
        {
            try
            {
                ownerForm = owner;
                root = baseDir;
                target = GetForegroundWindow();
                if (target == owner.Handle) target = IntPtr.Zero; // 从主窗口触发时不回贴到主窗口

                WaveRecorder r = new WaveRecorder();
                string err = "";
                if (!r.Start(out err))
                {
                    Ui2.Toast(owner, "麦克风打不开：" + err, UiKit.A(248, 113, 113), 4200);
                    return;
                }
                rec = r;
                recording = true;
                overlay = new DictationOverlay();
                overlay.StopClicked += delegate { StopAndTranscribe(); };
                overlay.Show();
                overlay.State("正在听写…", "松开热键结束 · 点这里也可停止", true);

                int maxSec = 60;
                try { int.TryParse(DictationCfg.Get(baseDir, "max_sec", "60"), out maxSec); } catch { maxSec = 60; }
                if (maxSec < 10) maxSec = 10;
                if (maxSec > 180) maxSec = 180;
                maxTimer = new System.Windows.Forms.Timer();
                maxTimer.Interval = maxSec * 1000;
                maxTimer.Tick += delegate { StopAndTranscribe(); };
                maxTimer.Start();

                KeyUpHook.Install(vk, delegate
                {
                    try { if (owner != null && !owner.IsDisposed) owner.BeginInvoke((Action)StopAndTranscribe); }
                    catch { }
                });
            }
            catch (Exception ex)
            {
                recording = false;
                try { if (overlay != null) overlay.Close(); } catch { }
                Ui2.Toast(owner, "听写启动失败：" + ex.Message, UiKit.A(248, 113, 113), 4200);
            }
        }

        static void StopAndTranscribe()
        {
            if (!recording) return;
            recording = false;
            try { KeyUpHook.Uninstall(); } catch { }
            try { if (maxTimer != null) { maxTimer.Stop(); maxTimer.Dispose(); } } catch { }
            maxTimer = null;

            WaveRecorder r = rec;
            rec = null;
            string wav = "";
            string err = "";
            if (r == null || !r.Stop(out wav, out err))
            {
                try { if (overlay != null) { overlay.State("没有录到声音", err, false); CloseOverlay(2200); } } catch { }
                return;
            }
            double seconds = 0;
            try { seconds = new FileInfo(wav).Length / 32000.0; } catch { }
            if (seconds < 0.4)
            {
                try { if (overlay != null) { overlay.State("说话太短", "按住热键说完整一句，再松开", false); CloseOverlay(1800); } } catch { }
                try { File.Delete(wav); } catch { }
                return;
            }

            transcribing = true;
            try { if (overlay != null) overlay.State("正在转写…", "本地引擎处理中，不上传", false); } catch { }

            string baseDir = root;
            Form owner = ownerForm;
            IntPtr pasteTarget = target;
            bool paste = DictationCfg.GetBool(baseDir, "paste", true);
            string engine = DictationCfg.Get(baseDir, "engine", "auto");
            string cli = EnhanceRuntime.WhisperCli();
            string model = EnhanceRuntime.WhisperModel();

            Thread t = new Thread(delegate ()
            {
                string text = "";
                string e2 = "";
                try
                {
                    bool useWhisper = engine == "whisper" || (engine == "auto" && cli.Length > 0 && model.Length > 0);
                    if (useWhisper)
                    {
                        text = SpeechCore.Whisper(wav, cli, model, null, null, out e2);
                        if (text.Length == 0 && engine == "auto")
                        {
                            string e3 = "";
                            text = SpeechCore.WindowsSpeech(wav, null, null, out e3);
                            if (text.Length > 0) e2 = "";
                            else if (e3.Length > 0) e2 = e3;
                        }
                    }
                    else
                    {
                        text = SpeechCore.WindowsSpeech(wav, null, null, out e2);
                        if (text.Length == 0 && e2.Length == 0)
                            e2 = "Whisper 未安装，系统听写也没认出内容；可到「语音」页下载 Whisper 组件与模型";
                    }
                }
                catch (Exception ex) { e2 = ex.Message; }
                finally { try { File.Delete(wav); } catch { } }

                try
                {
                    if (owner != null && !owner.IsDisposed)
                    {
                        owner.BeginInvoke((Action)delegate
                        {
                            transcribing = false;
                            if (text.Length == 0)
                            {
                                try { if (overlay != null) { overlay.State("没有听清", e2.Length > 0 ? e2 : "靠近麦克风再说一次", false); CloseOverlay(3000); } } catch { }
                                return;
                            }
                            string preview = text.Length > 34 ? text.Substring(0, 34) + "…" : text;
                            bool pasted = PasteText(pasteTarget, text, paste);
                            SaveHistory(baseDir, text);
                            try { if (overlay != null) { overlay.State(pasted ? "已粘贴" : "已复制到剪贴板", preview, false); CloseOverlay(1600); } } catch { }
                            Sfx.Copy();
                        });
                    }
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        static bool PasteText(IntPtr h, string text, bool paste)
        {
            try { Clipboard.SetText(text); } catch { return false; }
            if (!paste || h == IntPtr.Zero) return false;
            try
            {
                ShowWindow(h, SW_RESTORE);
                SetForegroundWindow(h);
                Thread.Sleep(120);
                SendKeys.SendWait("^v");
                return true;
            }
            catch { return false; }
        }

        static void SaveHistory(string baseDir, string text)
        {
            try
            {
                string p = Path.Combine(baseDir, "听写记录.txt");
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + text.Replace("\r", " ").Replace("\n", " ") + "\r\n";
                File.AppendAllText(p, line, new UTF8Encoding(false));
                if (new FileInfo(p).Length > 512000)
                {
                    string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                    int keep = Math.Max(0, lines.Length - 800);
                    StringBuilder sb = new StringBuilder();
                    for (int i = keep; i < lines.Length; i++) sb.AppendLine(lines[i]);
                    File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
                }
            }
            catch { }
        }

        static void CloseOverlay(int ms)
        {
            try
            {
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                t.Interval = Math.Max(600, ms);
                t.Tick += delegate
                {
                    try { t.Stop(); t.Dispose(); } catch { }
                    try { if (overlay != null) { overlay.Close(); overlay = null; } } catch { }
                };
                t.Start();
            }
            catch { }
        }
    }
}
