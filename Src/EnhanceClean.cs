using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    static class CleanCore
    {
        public static readonly string[] ImgExt = new string[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff" };

        public static bool IsImage(string p)
        {
            string e = Path.GetExtension(p).ToLowerInvariant();
            foreach (string s in ImgExt) if (s == e) return true;
            return false;
        }

        public static ulong Hash(string path, out string err)
        {
            err = "";
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (Image src = Image.FromStream(fs, false, false))
                using (Bitmap small = new Bitmap(8, 8, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(src, 0, 0, 8, 8);
                    }
                    int[] gray = new int[64];
                    int sum = 0;
                    for (int y = 0; y < 8; y++)
                    {
                        for (int x = 0; x < 8; x++)
                        {
                            Color c = small.GetPixel(x, y);
                            int v = (c.R * 299 + c.G * 587 + c.B * 114) / 1000;
                            gray[y * 8 + x] = v;
                            sum += v;
                        }
                    }
                    int avg = sum / 64;
                    ulong h = 0;
                    for (int i = 0; i < 64; i++)
                        if (gray[i] >= avg) h |= (1UL << i);
                    return h;
                }
            }
            catch (Exception ex) { err = ex.Message; return 0; }
        }

        public static int Distance(ulong a, ulong b)
        {
            ulong x = a ^ b;
            int n = 0;
            while (x != 0) { x &= (x - 1); n++; }
            return n;
        }

        public static List<string> Files(string folder, bool sub, int limit, Action<int> progress, Func<bool> cancel)
        {
            List<string> list = new List<string>();
            try
            {
                SearchOption so = sub ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (string f in Directory.EnumerateFiles(folder, "*", so))
                {
                    if (cancel != null && cancel()) break;
                    if (!IsImage(f)) continue;
                    list.Add(f);
                    if (progress != null && list.Count % 50 == 0) progress(list.Count);
                    if (list.Count >= limit) break;
                }
            }
            catch (Exception dg) { Diag.Swallow("CleanCore.Files", dg); }
            return list;
        }

        public static List<string> AllFiles(string folder, bool sub, int limit, Action<int> progress, Func<bool> cancel)
        {
            List<string> list = new List<string>();
            try
            {
                SearchOption so = sub ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (string f in Directory.EnumerateFiles(folder, "*", so))
                {
                    if (cancel != null && cancel()) break;
                    list.Add(f);
                    if (progress != null && list.Count % 200 == 0) progress(list.Count);
                    if (limit > 0 && list.Count >= limit) break;
                }
            }
            catch (Exception dg) { Diag.Swallow("CleanCore.AllFiles", dg); }
            return list;
        }

        public static List<string> Large(string folder, bool sub, int limit, long minBytes,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string> files = AllFiles(folder, sub, 40000, progress, cancel);
            List<FileInfo> hits = new List<FileInfo>();
            for (int i = 0; i < files.Count; i++)
            {
                if (cancel != null && cancel()) break;
                try
                {
                    FileInfo fi = new FileInfo(files[i]);
                    if (fi.Length >= minBytes) hits.Add(fi);
                }
                catch { }
            }
            hits.Sort(delegate (FileInfo a, FileInfo b) { return b.Length.CompareTo(a.Length); });
            List<string> res = new List<string>();
            for (int i = 0; i < hits.Count && i < limit; i++) res.Add(hits[i].FullName);
            return res;
        }

        public static List<string> EmptyDirs(string folder, bool sub, int limit,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string> empty = new List<string>();
            Stack<string> stack = new Stack<string>();
            stack.Push(folder);
            int seen = 0;
            while (stack.Count > 0)
            {
                if (cancel != null && cancel()) break;
                string d = stack.Pop();
                seen++;
                if (progress != null && seen % 200 == 0) progress(seen);
                try
                {
                    FileAttributes at = File.GetAttributes(d);
                    if ((at & FileAttributes.ReparsePoint) != 0) continue;
                    bool hasChild = false;
                    foreach (string e in Directory.EnumerateFileSystemEntries(d))
                    {
                        hasChild = true;
                        break;
                    }
                    if (!hasChild) empty.Add(d);
                    if (sub)
                    {
                        foreach (string cd in Directory.EnumerateDirectories(d))
                            stack.Push(cd);
                    }
                }
                catch { }
                if (empty.Count >= limit) break;
            }
            return empty;
        }

        public static List<string[]> Duplicates(string folder, bool sub, int limit,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string[]> groups = new List<string[]>();
            List<string> files = AllFiles(folder, sub, 40000, progress, cancel);
            Dictionary<long, List<string>> bySize = new Dictionary<long, List<string>>();
            for (int i = 0; i < files.Count; i++)
            {
                if (cancel != null && cancel()) return groups;
                try
                {
                    long len = new FileInfo(files[i]).Length;
                    if (len < 1024) continue;
                    List<string> g;
                    if (!bySize.TryGetValue(len, out g)) { g = new List<string>(); bySize[len] = g; }
                    g.Add(files[i]);
                }
                catch { }
            }
            using (SHA256 sha = SHA256.Create())
            {
                int n = 0;
                foreach (KeyValuePair<long, List<string>> kv in bySize)
                {
                    if (kv.Value.Count < 2) continue;
                    Dictionary<string, List<string>> byHash = new Dictionary<string, List<string>>();
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        if (cancel != null && cancel()) return groups;
                        n++;
                        if (progress != null && n % 10 == 0) progress(n);
                        string hash = "";
                        try
                        {
                            using (FileStream fs = new FileStream(kv.Value[i], FileMode.Open, FileAccess.Read, FileShare.Read))
                            {
                                byte[] h = sha.ComputeHash(fs);
                                hash = BitConverter.ToString(h).Replace("-", "");
                            }
                        }
                        catch { }
                        if (hash.Length == 0) continue;
                        List<string> g;
                        if (!byHash.TryGetValue(hash, out g)) { g = new List<string>(); byHash[hash] = g; }
                        g.Add(kv.Value[i]);
                    }
                    foreach (KeyValuePair<string, List<string>> hg in byHash)
                    {
                        if (hg.Value.Count < 2) continue;
                        hg.Value.Sort(delegate (string a, string b)
                        {
                            try { return new FileInfo(a).Length.CompareTo(new FileInfo(b).Length); }
                            catch { return 0; }
                        });
                        groups.Add(hg.Value.ToArray());
                        if (groups.Count >= limit) return groups;
                    }
                }
            }
            return groups;
        }

        public static List<string> Temp(string folder, bool sub, int limit,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string> res = new List<string>();
            List<string> files = AllFiles(folder, sub, 40000, progress, cancel);
            for (int i = 0; i < files.Count; i++)
            {
                if (cancel != null && cancel()) break;
                string name = Path.GetFileName(files[i]);
                string low = name.ToLowerInvariant();
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                bool hit = ext == ".tmp" || ext == ".temp" || ext == ".crdownload" || ext == ".part"
                    || low == "thumbs.db" || low == ".ds_store" || low.StartsWith("~$");
                if (hit) res.Add(files[i]);
                if (res.Count >= limit) break;
            }
            return res;
        }

        public static List<string[]> Similar(string folder, bool sub, int threshold, int limit,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string> files = Files(folder, sub, limit, progress, cancel);
            List<string[]> groups = new List<string[]>();
            if (files.Count < 2) return groups;
            ulong[] hs = new ulong[files.Count];
            int ok = 0;
            for (int i = 0; i < files.Count; i++)
            {
                if (cancel != null && cancel()) return groups;
                if (progress != null && i % 10 == 0) progress(i);
                string e;
                ulong h = Hash(files[i], out e);
                if (e.Length == 0 && h != 0) { hs[i] = h; ok++; }
                else hs[i] = 0;
            }
            if (ok < 2) return groups;
            bool[] used = new bool[files.Count];
            for (int i = 0; i < files.Count; i++)
            {
                if (hs[i] == 0 || used[i]) continue;
                List<string> g = new List<string>();
                g.Add(files[i]);
                used[i] = true;
                for (int j = i + 1; j < files.Count; j++)
                {
                    if (hs[j] == 0 || used[j]) continue;
                    if (Distance(hs[i], hs[j]) <= threshold)
                    {
                        g.Add(files[j]);
                        used[j] = true;
                    }
                }
                if (g.Count > 1)
                {
                    g.Sort(delegate (string a, string b)
                    {
                        try { return new FileInfo(b).Length.CompareTo(new FileInfo(a).Length); }
                        catch { return 0; }
                    });
                    groups.Add(g.ToArray());
                }
                if (groups.Count >= 400) break;
            }
            return groups;
        }

        public static List<string> Broken(string folder, bool sub, int limit,
            Action<int> progress, Func<bool> cancel, out string err)
        {
            err = "";
            List<string> bad = new List<string>();
            List<string> files = new List<string>();
            try
            {
                SearchOption so = sub ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                foreach (string f in Directory.EnumerateFiles(folder, "*", so))
                {
                    if (cancel != null && cancel()) break;
                    string e = Path.GetExtension(f).ToLowerInvariant();
                    if (IsImage(f) || e == ".zip" || e == ".docx" || e == ".xlsx" || e == ".pptx" || e == ".pdf" || e == ".jar" || e == ".apk")
                        files.Add(f);
                    if (files.Count >= limit) break;
                }
            }
            catch (Exception dg) { Diag.Swallow("CleanCore.Broken.list", dg); }
            for (int i = 0; i < files.Count; i++)
            {
                if (cancel != null && cancel()) break;
                if (progress != null && i % 10 == 0) progress(i);
                if (Check(files[i])) bad.Add(files[i]);
            }
            return bad;
        }

        static bool Check(string f)
        {
            try
            {
                if (new FileInfo(f).Length < 4) return true;
                string e = Path.GetExtension(f).ToLowerInvariant();
                if (IsImage(f))
                {
                    using (FileStream fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (Image img = Image.FromStream(fs, true, true))
                    {
                        int w = img.Width;
                        if (w <= 0) return true;
                    }
                    return false;
                }
                if (e == ".zip" || e == ".docx" || e == ".xlsx" || e == ".pptx" || e == ".jar" || e == ".apk")
                {
                    using (ZipArchive z = ZipFile.OpenRead(f))
                    {
                        int n = 0;
                        foreach (ZipArchiveEntry en in z.Entries) { n++; if (n > 3) break; }
                        return false;
                    }
                }
                if (e == ".pdf")
                {
                    return PdfCore.PageCount(f) <= 0;
                }
                return false;
            }
            catch { return true; }
        }
    }

    class CleanForm : Form
    {
        TextBox folder;
        ComboBox mode;
        ComboBox threshold;
        CheckBox sub;
        ListView list;
        Label status;
        volatile bool busy;
        volatile bool cancel;

        delegate List<string> CleanWork(Action<int> progress, Func<bool> cancel, out string err);

        public CleanForm()
        {
            Text = "清理第二季 · 六类扫描 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 690);
            MinimumSize = new Size(980, 690);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "清理第二季 · 六类扫描", "相似图、大文件、空文件夹、重复文件、临时文件、损坏文件；删除统一走回收站");

            folder = EnhanceUi.Box(24, 92, 620, 28);
            folder.Text = "";
            Ui2.Cue(folder, "选择要清理的文件夹");
            Controls.Add(folder);

            Button pick = EnhanceUi.Btn("选择文件夹", EnhanceUi.BLUE, 654, 90, 108, 32);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            sub = new CheckBox();
            sub.Text = "包含子文件夹";
            sub.ForeColor = EnhanceUi.SUB;
            sub.BackColor = EnhanceUi.BG;
            sub.Checked = true;
            sub.Location = new Point(776, 94);
            sub.Size = new Size(120, 24);
            Controls.Add(sub);

            Label lm = EnhanceUi.Note("扫描类型", 24, 140, 60, 20);
            Controls.Add(lm);
            mode = V71Ui.Combo(new string[] {
                "相似图（感知哈希）",
                "损坏文件",
                "大文件（≥ 10 MB）",
                "空文件夹",
                "重复文件（SHA-256）",
                "临时文件"
            }, 88, 136, 170);
            mode.SelectedIndex = 0;
            mode.SelectedIndexChanged += delegate { ModeChanged(); };
            Controls.Add(mode);

            Label lt = EnhanceUi.Note("相似阈值", 264, 140, 62, 20);
            Controls.Add(lt);
            threshold = V71Ui.Combo(new string[] { "极相似（距离 ≤ 3）", "相似（≤ 5）", "较松（≤ 8）" }, 328, 136, 160);
            threshold.SelectedIndex = 1;
            Controls.Add(threshold);

            Button scan = EnhanceUi.Btn("开始扫描", EnhanceUi.CYAN, 500, 132, 100, 36);
            scan.Click += delegate { StartScan(); };
            Controls.Add(scan);

            Button checkAll = EnhanceUi.Btn("全选", UiKit.A(71, 85, 105), 608, 132, 60, 36);
            checkAll.Click += delegate { foreach (ListViewItem it in list.Items) it.Checked = true; };
            Controls.Add(checkAll);

            Button checkNone = EnhanceUi.Btn("全不选", UiKit.A(71, 85, 105), 674, 132, 70, 36);
            checkNone.Click += delegate { foreach (ListViewItem it in list.Items) it.Checked = false; };
            Controls.Add(checkNone);

            Button del = EnhanceUi.Btn("删除选中（回收站）", EnhanceUi.RED, 752, 132, 160, 36);
            del.Click += delegate { DeleteChecked(); };
            Controls.Add(del);

            list = new ListView();
            list.Location = new Point(24, 184);
            list.Size = new Size(932, 396);
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.GridLines = false;
            list.BackColor = EnhanceUi.INPUT;
            list.ForeColor = EnhanceUi.TEXT;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Font = new Font("Microsoft YaHei UI", 9F);
            list.Columns.Add("组", 60);
            list.Columns.Add("文件名", 300);
            list.Columns.Add("大小", 90);
            list.Columns.Add("目录", 460);
            Controls.Add(list);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 596);
            status.Size = new Size(700, 20);

            Button stop = EnhanceUi.Btn("停止", UiKit.A(71, 85, 105), 760, 590, 76, 32);
            stop.Click += delegate { cancel = true; status.Text = "正在停止…"; };
            Controls.Add(stop);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 860, 590, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "扫描中，先停止"; };
            Controls.Add(close);

            ModeChanged();
        }

        void ModeChanged()
        {
            if (mode == null || threshold == null || list == null) return;
            bool similar = mode.SelectedIndex == 0;
            threshold.Enabled = similar;
            if (mode.SelectedIndex == 3)
            {
                list.Columns[0].Text = "序号";
                list.Columns[1].Text = "文件夹";
            }
            else if (mode.SelectedIndex == 4)
            {
                list.Columns[0].Text = "组";
                list.Columns[1].Text = "文件名";
            }
            else
            {
                list.Columns[0].Text = "序号";
                list.Columns[1].Text = "文件名";
            }
            ClearList();
            status.ForeColor = EnhanceUi.SUB;
            status.Text = similar ? "选文件夹后开始；每组保留第一张，其余默认勾选" : "选文件夹后开始；删除前会二次确认，全部进回收站";
        }

        void Pick()
        {
            string p = EnhanceUi.PickFolder(this, "选择要扫描的文件夹");
            if (p.Length == 0) return;
            folder.Text = p;
            folder.ForeColor = EnhanceUi.TEXT;
        }

        void ClearList()
        {
            if (list != null) list.Items.Clear();
        }

        void StartScan()
        {
            if (busy) return;
            string dir = folder.Text.Trim();
            if (!Directory.Exists(dir)) { status.Text = "先选择文件夹"; return; }
            int m = mode.SelectedIndex;
            if (m == 0) StartSimilar(dir);
            else if (m == 1) StartBroken(dir);
            else if (m == 2) StartLarge(dir);
            else if (m == 3) StartEmpty(dir);
            else if (m == 4) StartDup(dir);
            else if (m == 5) StartTemp(dir);
        }

        void Begin(string text)
        {
            busy = true;
            cancel = false;
            ClearList();
            status.ForeColor = EnhanceUi.WARN;
            status.Text = text;
        }

        void FillFiles(List<string> files, bool dirMode)
        {
            int i = 0;
            foreach (string f in files)
            {
                i++;
                string name = dirMode ? new DirectoryInfo(f).Name : Path.GetFileName(f);
                string size = dirMode ? "—" : EnhanceRuntime.Human(new FileInfo(f).Length);
                ListViewItem it = new ListViewItem(i.ToString());
                it.SubItems.Add(name);
                it.SubItems.Add(size);
                it.SubItems.Add(Path.GetDirectoryName(f));
                it.Tag = f;
                it.Checked = true;
                list.Items.Add(it);
            }
            busy = false;
            EnhanceRuntime.TrimQuiet();
        }

        void StartLarge(string dir)
        {
            Begin("正在扫描大文件…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string> files = CleanCore.Large(dir, sub.Checked, 400, 10L * 1024 * 1024,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "已检查 " + n + " 个文件…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        FillFiles(files, false);
                        status.ForeColor = files.Count > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
                        status.Text = files.Count > 0 ? "找到 " + files.Count + " 个 ≥ 10 MB 的文件，按大小倒序；已勾选" : "没有 ≥ 10 MB 的文件";
                        if (files.Count == 0 && err.Length > 0) status.Text = err;
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void StartEmpty(string dir)
        {
            Begin("正在查找空文件夹…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string> dirs = CleanCore.EmptyDirs(dir, sub.Checked, 2000,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "已检查 " + n + " 个目录…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        FillFiles(dirs, true);
                        status.ForeColor = dirs.Count > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
                        status.Text = dirs.Count > 0 ? "找到 " + dirs.Count + " 个空文件夹，已勾选；空文件夹本身无内容，删除仅移除目录" : "没有空文件夹";
                        if (dirs.Count == 0 && err.Length > 0) status.Text = err;
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void StartTemp(string dir)
        {
            Begin("正在查找临时文件…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string> files = CleanCore.Temp(dir, sub.Checked, 5000,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "已检查 " + n + " 个文件…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        FillFiles(files, false);
                        status.ForeColor = files.Count > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
                        status.Text = files.Count > 0 ? "找到 " + files.Count + " 个临时/残留文件，已勾选" : "没有发现临时文件";
                        if (files.Count == 0 && err.Length > 0) status.Text = err;
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void StartDup(string dir)
        {
            Begin("正在扫描重复文件…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string[]> groups = CleanCore.Duplicates(dir, sub.Checked, 400,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "已计算 " + n + " 个文件…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        int idx = 0, total = 0;
                        foreach (string[] g in groups)
                        {
                            idx++;
                            for (int i = 0; i < g.Length; i++)
                            {
                                FileInfo fi = new FileInfo(g[i]);
                                ListViewItem it = new ListViewItem("组 " + idx);
                                it.SubItems.Add(Path.GetFileName(g[i]));
                                it.SubItems.Add(EnhanceRuntime.Human(fi.Length));
                                it.SubItems.Add(Path.GetDirectoryName(g[i]));
                                it.Tag = g[i];
                                it.Checked = i > 0;
                                list.Items.Add(it);
                                total++;
                            }
                        }
                        busy = false;
                        status.ForeColor = groups.Count > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
                        status.Text = groups.Count > 0 ? "找到 " + groups.Count + " 组重复文件，共 " + total + " 个；每组保留第一个，其余已勾选" : "没有发现重复文件";
                        if (groups.Count == 0 && err.Length > 0) status.Text = err;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void StartSimilar(string dir)
        {
            Begin("正在扫描相似图片…");
            int th = threshold.SelectedIndex == 0 ? 3 : threshold.SelectedIndex == 2 ? 8 : 5;
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string[]> groups = CleanCore.Similar(dir, sub.Checked, th, 4000,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "正在分析第 " + n + " 张…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        int idx = 0, total = 0;
                        foreach (string[] g in groups)
                        {
                            idx++;
                            for (int i = 0; i < g.Length; i++)
                            {
                                FileInfo fi = new FileInfo(g[i]);
                                ListViewItem it = new ListViewItem("组 " + idx);
                                it.SubItems.Add(Path.GetFileName(g[i]));
                                it.SubItems.Add(EnhanceRuntime.Human(fi.Length));
                                it.SubItems.Add(Path.GetDirectoryName(g[i]));
                                it.Tag = g[i];
                                it.Checked = i > 0;
                                list.Items.Add(it);
                                total++;
                            }
                        }
                        busy = false;
                        status.ForeColor = groups.Count > 0 ? EnhanceUi.GREEN : EnhanceUi.SUB;
                        status.Text = "找到 " + groups.Count + " 组相似图，共 " + total + " 个文件；每组保留第一个，其余已勾选";
                        if (groups.Count == 0 && err.Length > 0) status.Text = err;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void StartBroken(string dir)
        {
            Begin("正在检查损坏文件…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                List<string> bad = CleanCore.Broken(dir, sub.Checked, 6000,
                    delegate (int n) { try { BeginInvoke((MethodInvoker)delegate { status.Text = "已检查 " + n + " 个文件…"; }); } catch { } },
                    delegate { return cancel; }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        int i = 0;
                        foreach (string f in bad)
                        {
                            i++;
                            FileInfo fi = new FileInfo(f);
                            ListViewItem it = new ListViewItem(i.ToString());
                            it.SubItems.Add(Path.GetFileName(f));
                            it.SubItems.Add(EnhanceRuntime.Human(fi.Length));
                            it.SubItems.Add(Path.GetDirectoryName(f));
                            it.Tag = f;
                            it.Checked = true;
                            list.Items.Add(it);
                        }
                        busy = false;
                        status.ForeColor = bad.Count > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
                        status.Text = bad.Count > 0 ? "发现 " + bad.Count + " 个无法正常打开的文件，已勾选" : "没有发现损坏文件";
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void DeleteChecked()
        {
            if (busy) return;
            int n = 0;
            foreach (ListViewItem it in list.Items) if (it.Checked) n++;
            if (n == 0) { status.Text = "没有勾选项目"; return; }
            if (MessageBox.Show(this, "把勾选的 " + n + " 个项目移到回收站？\r\n（回收站可还原；空文件夹本身没有内容）",
                "确认删除", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            int ok = 0, fail = 0;
            List<ListViewItem> done = new List<ListViewItem>();
            foreach (ListViewItem it in list.Items)
            {
                if (!it.Checked) continue;
                string f = it.Tag as string;
                if (f == null || f.Length == 0) continue;
                bool r = false;
                try { r = RecycleHelper.Delete(f); } catch { }
                if (r) { ok++; done.Add(it); }
                else fail++;
            }
            foreach (ListViewItem it in done) list.Items.Remove(it);
            status.ForeColor = fail == 0 ? EnhanceUi.GREEN : EnhanceUi.WARN;
            status.Text = "已移入回收站 " + ok + " 个" + (fail > 0 ? "，失败 " + fail + " 个" : "");
            EnhanceRuntime.TrimQuiet();
        }
    }
}
