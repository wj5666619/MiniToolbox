using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    static class PreviewCore
    {
        public const int MaxTextBytes = 1024 * 1024;

        public static string Kind(string path)
        {
            try
            {
                if (Directory.Exists(path)) return "folder";
                if (!File.Exists(path)) return "missing";
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif" ||
                    ext == ".tif" || ext == ".tiff" || ext == ".ico") return "image";
                if (ext == ".zip" || ext == ".jar" || ext == ".docx" || ext == ".xlsx" || ext == ".pptx" ||
                    ext == ".apk" || ext == ".epub") return "archive";
                if (ext == ".pdf") return "document";
                if (ext == ".doc" || ext == ".xls" || ext == ".ppt" || ext == ".rtf") return "document";
                if (IsText(ext)) return "text";
                return "other";
            }
            catch { return "other"; }
        }

        static bool IsText(string ext)
        {
            switch (ext)
            {
                case ".txt": case ".md": case ".log": case ".ini": case ".cfg": case ".conf":
                case ".cs": case ".js": case ".ts": case ".css": case ".html": case ".htm":
                case ".xml": case ".json": case ".yml": case ".yaml": case ".ps1": case ".bat":
                case ".cmd": case ".py": case ".java": case ".c": case ".h": case ".cpp": case ".hpp":
                case ".go": case ".rs": case ".sql": case ".csv": case ".tsv": case ".properties":
                case ".gradle": case ".sln": case ".vcxproj": case ".csproj": case ".gitignore":
                    return true;
                default: return false;
            }
        }

        public static string SizeText(long n)
        {
            if (n < 1024) return n + " B";
            if (n < 1024L * 1024) return (n / 1024.0).ToString("0.0") + " KB";
            if (n < 1024L * 1024 * 1024) return (n / 1024.0 / 1024.0).ToString("0.0") + " MB";
            return (n / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
        }

        public static string ReadText(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (fi.Length > MaxTextBytes) return "文件较大（" + SizeText(fi.Length) + "），只预览前 1 MB。\r\n\r\n" + ReadHead(path, MaxTextBytes);
                return File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception ex) { return "读取失败：" + ex.Message; }
        }

        static string ReadHead(string path, int bytes)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int n = (int)Math.Min(bytes, fs.Length);
                    byte[] buf = new byte[n];
                    int got = 0;
                    while (got < n)
                    {
                        int r = fs.Read(buf, got, n - got);
                        if (r <= 0) break;
                        got += r;
                    }
                    return Encoding.UTF8.GetString(buf, 0, got);
                }
            }
            catch (Exception ex) { return "读取失败：" + ex.Message; }
        }

        public static Image LoadImage(string path)
        {
            try
            {
                using (Image src = Image.FromFile(path))
                    return new Bitmap(src);
            }
            catch { return null; }
        }

        public static List<string> ArchiveEntries(string path)
        {
            List<string> list = new List<string>();
            try
            {
                using (ZipArchive za = ZipFile.OpenRead(path))
                {
                    int n = 0;
                    foreach (ZipArchiveEntry e in za.Entries)
                    {
                        if (n++ >= 200) { list.Add("… 仅显示前 200 项"); break; }
                        list.Add((e.FullName ?? "").Replace('/', '\\') + (e.Length > 0 ? "    " + SizeText(e.Length) : ""));
                    }
                }
            }
            catch (Exception ex) { list.Add("无法读取压缩包：" + ex.Message); }
            return list;
        }

        public static List<string> FolderEntries(string path)
        {
            List<string> list = new List<string>();
            try
            {
                string[] dirs = Directory.GetDirectories(path);
                string[] files = Directory.GetFiles(path);
                int n = 0;
                for (int i = 0; i < dirs.Length && n < 120; i++, n++)
                    list.Add("[目录] " + Path.GetFileName(dirs[i]));
                for (int i = 0; i < files.Length && n < 160; i++, n++)
                {
                    long sz = 0;
                    try { sz = new FileInfo(files[i]).Length; } catch { }
                    list.Add(Path.GetFileName(files[i]) + "    " + SizeText(sz));
                }
                list.Add("共 " + dirs.Length + " 个目录，" + files.Length + " 个文件");
            }
            catch (Exception ex) { list.Add("无法读取目录：" + ex.Message); }
            return list;
        }

        public static List<string> Siblings(string path)
        {
            List<string> list = new List<string>();
            try
            {
                string dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                if (dir == null || !Directory.Exists(dir)) return list;
                string[] files = Directory.GetFiles(dir);
                Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
                for (int i = 0; i < files.Length && i < 400; i++) list.Add(files[i]);
            }
            catch { }
            return list;
        }
    }

    /// <summary>资源管理器空格预览：只在资源管理器前台、焦点不是输入框、且选中了单个项目时接管空格。</summary>
    static class FilePreviewHook
    {
        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x100;
        const int WM_SYSKEYDOWN = 0x104;
        const int VK_SPACE = 0x20;

        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern IntPtr SetWindowsHookEx(int id, KeyboardProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")]
        static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr h, StringBuilder sb, int max);

        delegate IntPtr KeyboardProc(int code, IntPtr w, IntPtr l);

        static IntPtr hook;
        static KeyboardProc proc;
        static Form host;
        static bool busy;

        public static bool Start(Form owner)
        {
            if (hook != IntPtr.Zero) return true;
            try
            {
                host = owner;
                proc = HookProc;
                hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
                return hook != IntPtr.Zero;
            }
            catch { hook = IntPtr.Zero; return false; }
        }

        static IntPtr HookProc(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code >= 0 && !busy && (w == (IntPtr)WM_KEYDOWN || w == (IntPtr)WM_SYSKEYDOWN))
                {
                    KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(KBDLLHOOKSTRUCT));
                    if (k.vkCode == VK_SPACE && (GetKeyState(0x10) & 0x8000) == 0 &&
                        (GetKeyState(0x11) & 0x8000) == 0 && (GetKeyState(0x12) & 0x8000) == 0)
                    {
                        string path = ExplorerSelectedPath();
                        if (path.Length > 0)
                        {
                            busy = true;
                            Form h = host;
                            if (h != null && !h.IsDisposed)
                            {
                                try { h.BeginInvoke((MethodInvoker)delegate { try { FilePreviewForm.OpenPreview(path); } catch { } busy = false; }); }
                                catch { busy = false; }
                            }
                            else busy = false;
                            return (IntPtr)1;
                        }
                    }
                }
            }
            catch { }
            return CallNextHookEx(hook, code, w, l);
        }

        [DllImport("user32.dll")]
        static extern short GetKeyState(int vk);

        static string ExplorerSelectedPath()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                uint pid = 0;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return "";
                string proc;
                try { proc = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); }
                catch { return ""; }
                if (proc != "explorer") return "";

                GUITHREADINFO gi = new GUITHREADINFO();
                gi.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
                uint tid = GetWindowThreadProcessId(fg, out pid);
                if (GetGUIThreadInfo(tid, ref gi) && gi.hwndFocus != IntPtr.Zero)
                {
                    StringBuilder sb = new StringBuilder(128);
                    GetClassName(gi.hwndFocus, sb, sb.Capacity);
                    string cls = sb.ToString();
                    if (cls.IndexOf("Edit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        cls.IndexOf("Search", StringComparison.OrdinalIgnoreCase) >= 0) return "";
                }

                Type t = Type.GetTypeFromProgID("Shell.Application");
                if (t == null) return "";
                object shell = Activator.CreateInstance(t);
                object wins = t.InvokeMember("Windows", BindingFlags.GetProperty, null, shell, null);
                int n = Convert.ToInt32(wins.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, wins, null));
                for (int i = 0; i < n; i++)
                {
                    object win = wins.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, wins, new object[] { i });
                    if (win == null) continue;
                    object doc = win.GetType().InvokeMember("Document", BindingFlags.GetProperty, null, win, null);
                    if (doc == null) continue;
                    object items = doc.GetType().InvokeMember("SelectedItems", BindingFlags.InvokeMethod, null, doc, null);
                    int cnt = Convert.ToInt32(items.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, items, null));
                    if (cnt != 1) continue;
                    object item = items.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, items, new object[] { 0 });
                    if (item == null) continue;
                    object p = item.GetType().InvokeMember("Path", BindingFlags.GetProperty, null, item, null);
                    string path = p == null ? "" : p.ToString();
                    if (path.Length > 0 && (File.Exists(path) || Directory.Exists(path))) return path;
                }
            }
            catch { }
            return "";
        }
    }

    class FilePreviewForm : Form
    {
        static FilePreviewForm current;

        string path = "";
        ListBox files;
        Panel stage;
        Label pathLabel;
        Label meta;
        Label state;
        List<string> siblings = new List<string>();
        bool loadingList;

        public FilePreviewForm() : this("") { }

        public FilePreviewForm(string file)
        {
            Text = "文件快速预览 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(900, 620);
            MinimumSize = new Size(760, 520);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            KeyPreview = true;
            AllowDrop = true;
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } if (path.Length > 0) LoadPath(path); else if (files.Items.Count == 0) state.Text = "选择文件，或把文件拖进窗口。"; };
            EnhanceUi.Head(this, "文件快速预览", "资源管理器选中文件按空格直接预览；方向键切换同目录文件，Esc 关闭");

            pathLabel = EnhanceUi.Note("未选择文件", 24, 90, 560, 20);
            pathLabel.AutoEllipsis = true;
            Controls.Add(pathLabel);

            Button pick = EnhanceUi.Btn("选择文件", EnhanceUi.CYAN, 724, 84, 88, 30);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            Button open = EnhanceUi.Btn("默认程序打开", UiKit.A(60, 110, 190), 596, 84, 118, 30);
            open.Click += delegate { OpenDefault(); };
            Controls.Add(open);

            files = new ListBox();
            files.BackColor = EnhanceUi.INPUT;
            files.ForeColor = EnhanceUi.TEXT;
            files.BorderStyle = BorderStyle.FixedSingle;
            files.Font = new Font("Microsoft YaHei UI", 9F);
            files.Location = new Point(24, 120);
            files.Size = new Size(218, 430);
            files.IntegralHeight = false;
            files.SelectedIndexChanged += delegate
            {
                if (loadingList || files.SelectedIndex < 0 || files.SelectedIndex >= siblings.Count) return;
                LoadPath(siblings[files.SelectedIndex]);
            };
            Controls.Add(files);

            stage = new Panel();
            stage.Location = new Point(252, 120);
            stage.Size = new Size(624, 430);
            stage.BackColor = EnhanceUi.CARD;
            stage.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(stage);

            meta = EnhanceUi.Note("", 24, 560, 800, 20);
            Controls.Add(meta);

            state = EnhanceUi.Status(this);
            state.Location = new Point(24, 584);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 820, 84, 58, 30);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            pick.BringToFront();
            open.BringToFront();
            close.BringToFront();

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (fs != null && fs.Length > 0) LoadPath(fs[0]);
            };
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Close(); }
                else if (e.KeyCode == Keys.Space) { e.SuppressKeyPress = true; Close(); }
                else if (e.KeyCode == Keys.Down && files.SelectedIndex < files.Items.Count - 1) { files.SelectedIndex++; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Up && files.SelectedIndex > 0) { files.SelectedIndex--; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { OpenDefault(); e.SuppressKeyPress = true; }
            };
            if (file.Length > 0) path = file;
        }

        public static void OpenPreview(string file)
        {
            try
            {
                if (current != null && !current.IsDisposed)
                {
                    current.LoadPath(file);
                    current.Activate();
                    return;
                }
                FilePreviewForm f = new FilePreviewForm(file);
                current = f;
                f.FormClosed += delegate { if (current == f) current = null; };
                f.Show();
            }
            catch { }
        }

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this, "所有文件|*.*");
            if (p.Length > 0) LoadPath(p);
        }

        void OpenDefault()
        {
            if (path.Length == 0) return;
            try { System.Diagnostics.Process.Start(path); }
            catch (Exception ex) { state.Text = "打开失败：" + ex.Message; }
        }

        void LoadPath(string p)
        {
            if (p == null || p.Length == 0) return;
            path = p;
            pathLabel.Text = p;
            try
            {
                FileInfo fi = new FileInfo(p);
                if (Directory.Exists(p)) meta.Text = "目录 · " + p;
                else meta.Text = PreviewCore.SizeText(fi.Length) + " · " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") + " · " + p;
            }
            catch { meta.Text = p; }
            if (Directory.Exists(p))
            {
                state.Text = "目录预览 · 空格 / Esc 关闭";
            }
            else state.Text = "空格 / Esc 关闭 · ↑↓ 切换同目录文件 · Enter 用默认程序打开";

            siblings = PreviewCore.Siblings(p);
            loadingList = true;
            files.BeginUpdate();
            files.Items.Clear();
            for (int i = 0; i < siblings.Count; i++) files.Items.Add(Path.GetFileName(siblings[i]));
            for (int i = 0; i < siblings.Count; i++)
                if (string.Equals(siblings[i], p, StringComparison.OrdinalIgnoreCase)) { files.SelectedIndex = i; break; }
            files.EndUpdate();
            loadingList = false;
            ShowStage(p);
        }

        void ShowStage(string p)
        {
            stage.SuspendLayout();
            while (stage.Controls.Count > 0)
            {
                Control c = stage.Controls[0];
                stage.Controls.RemoveAt(0);
                try { c.Dispose(); } catch { }
            }

            string kind = PreviewCore.Kind(p);
            if (kind == "image")
            {
                Image img = PreviewCore.LoadImage(p);
                if (img != null)
                {
                    PictureBox pb = new PictureBox();
                    pb.Dock = DockStyle.Fill;
                    pb.BackColor = UiKit.A(12, 16, 22);
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.Image = img;
                    stage.Controls.Add(pb);
                }
                else AddInfo("图片无法解码（格式可能不受 GDI+ 支持）。");
            }
            else if (kind == "archive")
            {
                AddList(PreviewCore.ArchiveEntries(p), "压缩包目录");
            }
            else if (kind == "folder")
            {
                AddList(PreviewCore.FolderEntries(p), "目录内容");
            }
            else if (kind == "text")
            {
                RichTextBox rt = new RichTextBox();
                rt.Dock = DockStyle.Fill;
                rt.BackColor = UiKit.A(12, 16, 22);
                rt.ForeColor = EnhanceUi.TEXT;
                rt.BorderStyle = BorderStyle.None;
                rt.Font = new Font("Consolas", 9.5F);
                rt.WordWrap = false;
                rt.ReadOnly = true;
                rt.Text = PreviewCore.ReadText(p);
                stage.Controls.Add(rt);
            }
            else if (kind == "document")
            {
                AddInfo("PDF / Office 文档不在内置引擎中展开。\n\n为避免把安装包做大，这里只显示文件信息；\n按「默认程序打开」或 Enter 用系统程序查看。\n\n" + p);
            }
            else
            {
                AddInfo("此类型暂不内置预览。\n\n" + p + "\n\n按「默认程序打开」或 Enter 查看。");
            }
            stage.ResumeLayout();
        }

        void AddInfo(string text)
        {
            Label l = new Label();
            l.Dock = DockStyle.Fill;
            l.BackColor = UiKit.A(12, 16, 22);
            l.ForeColor = EnhanceUi.SUB;
            l.Font = new Font("Microsoft YaHei UI", 10F);
            l.TextAlign = ContentAlignment.MiddleCenter;
            l.Text = text;
            stage.Controls.Add(l);
        }

        void AddList(List<string> lines, string caption)
        {
            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 28;
            head.BackColor = UiKit.A(24, 30, 39);
            Label cl = new Label();
            cl.Text = caption;
            cl.ForeColor = EnhanceUi.SUB;
            cl.Font = new Font("Microsoft YaHei UI", 8.5F);
            cl.Location = new Point(10, 6);
            cl.AutoSize = true;
            head.Controls.Add(cl);

            ListBox lb = new ListBox();
            lb.Dock = DockStyle.Fill;
            lb.BackColor = UiKit.A(12, 16, 22);
            lb.ForeColor = EnhanceUi.TEXT;
            lb.BorderStyle = BorderStyle.None;
            lb.Font = new Font("Consolas", 9F);
            lb.IntegralHeight = false;
            for (int i = 0; i < lines.Count; i++) lb.Items.Add(lines[i]);
            stage.Controls.Add(lb);
            stage.Controls.Add(head);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { if (current == this) current = null; } catch { }
        }
    }
}
