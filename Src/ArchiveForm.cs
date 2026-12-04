using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.35.1 原生 ZIP 压缩 / 解压：不依赖 7-Zip，中文名与目录结构可用。</summary>
    static class ArchiveCore
    {
        public class Item
        {
            public string Full;
            public string Entry;
            public long Size;
        }

        public class EntryInfo
        {
            public string Name;
            public long Size;
            public bool Folder;
        }

        public static List<Item> Collect(string[] sources, out long totalBytes)
        {
            List<Item> list = new List<Item>();
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            totalBytes = 0;
            for (int i = 0; i < sources.Length; i++)
            {
                string src = sources[i];
                if (Directory.Exists(src))
                {
                    string prefix = Path.GetFileName(src.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (prefix.Length == 0) prefix = "folder";
                    AddDir(list, used, src, prefix);
                }
                else if (File.Exists(src))
                {
                    AddFile(list, used, src, Path.GetFileName(src));
                }
            }
            for (int i = 0; i < list.Count; i++) totalBytes += list[i].Size;
            return list;
        }

        static void AddDir(List<Item> list, HashSet<string> used, string dir, string prefix)
        {
            string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                string rel = files[i].Substring(dir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string entry = prefix + "/" + rel.Replace('\\', '/');
                AddFile(list, used, files[i], entry);
            }
        }

        static void AddFile(List<Item> list, HashSet<string> used, string full, string entry)
        {
            entry = Unique(used, entry.Replace('\\', '/'));
            Item it = new Item();
            it.Full = full;
            it.Entry = entry;
            try { it.Size = new FileInfo(full).Length; }
            catch { it.Size = 0; }
            list.Add(it);
        }

        static string Unique(HashSet<string> used, string name)
        {
            if (!used.Contains(name)) { used.Add(name); return name; }
            string dir = "";
            string file = name;
            int slash = name.LastIndexOf('/');
            if (slash >= 0) { dir = name.Substring(0, slash + 1); file = name.Substring(slash + 1); }
            string ext = Path.GetExtension(file);
            string stem = ext.Length > 0 ? file.Substring(0, file.Length - ext.Length) : file;
            for (int n = 2; n < 10000; n++)
            {
                string candidate = dir + stem + " (" + n.ToString() + ")" + ext;
                if (!used.Contains(candidate)) { used.Add(candidate); return candidate; }
            }
            string fallback = dir + Guid.NewGuid().ToString("N") + ext;
            used.Add(fallback);
            return fallback;
        }

        public static void Compress(string[] sources, string zipPath, Action<int, int, string> progress, Func<bool> cancelled)
        {
            long totalBytes = 0;
            List<Item> list = Collect(sources, out totalBytes);
            if (list.Count == 0) throw new Exception("没有可压缩的文件。");

            bool ok = false;
            try
            {
                using (FileStream fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (ZipArchive za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    byte[] buf = new byte[81920];
                    long doneBytes = 0;
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (cancelled != null && cancelled()) throw new OperationCanceledException();
                        Item it = list[i];
                        ZipArchiveEntry entry = za.CreateEntry(it.Entry, CompressionLevel.Optimal);
                        using (Stream dst = entry.Open())
                        using (FileStream src = new FileStream(it.Full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            int n;
                            while ((n = src.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (cancelled != null && cancelled()) throw new OperationCanceledException();
                                dst.Write(buf, 0, n);
                                doneBytes += n;
                            }
                        }
                        if (progress != null) progress(i + 1, list.Count, it.Entry);
                    }
                }
                ok = true;
            }
            finally
            {
                if (!ok) { try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { } }
            }
        }

        static ZipArchive OpenRead(FileStream fs)
        {
            // 老 ZIP 常把中文名写在 GBK 里；UTF-8 标记的条目仍按 UTF-8 读取。
            try { return new ZipArchive(fs, ZipArchiveMode.Read, false, Encoding.GetEncoding(936)); }
            catch { return new ZipArchive(fs, ZipArchiveMode.Read); }
        }

        public static List<EntryInfo> ListEntries(string zipPath)
        {
            List<EntryInfo> list = new List<EntryInfo>();
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive za = OpenRead(fs))
            {
                for (int i = 0; i < za.Entries.Count; i++)
                {
                    ZipArchiveEntry e = za.Entries[i];
                    EntryInfo info = new EntryInfo();
                    info.Name = e.FullName;
                    info.Size = e.Length;
                    info.Folder = e.FullName.EndsWith("/") || e.FullName.EndsWith("\\");
                    list.Add(info);
                }
            }
            return list;
        }

        public static void Extract(string zipPath, string outDir, Action<int, int, string> progress, Func<bool> cancelled)
        {
            string root = Path.GetFullPath(outDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string rootPrefix = root + Path.DirectorySeparatorChar;
            if (!Directory.Exists(root)) Directory.CreateDirectory(root);
            using (FileStream fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (ZipArchive za = OpenRead(fs))
            {
                byte[] buf = new byte[81920];
                for (int i = 0; i < za.Entries.Count; i++)
                {
                    if (cancelled != null && cancelled()) throw new OperationCanceledException();
                    ZipArchiveEntry e = za.Entries[i];
                    string name = e.FullName.Replace('\\', '/');
                    if (name.Length == 0) continue;
                    string dest = Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar));
                    string full = Path.GetFullPath(dest);
                    if (full != root && !full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("压缩包内路径越界：" + e.FullName);
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(full);
                        continue;
                    }
                    string parent = Path.GetDirectoryName(full);
                    if (parent != null && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
                    using (Stream src = e.Open())
                    using (FileStream dst = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        int n;
                        while ((n = src.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (cancelled != null && cancelled()) throw new OperationCanceledException();
                            dst.Write(buf, 0, n);
                        }
                    }
                    try { File.SetLastWriteTime(full, e.LastWriteTime.DateTime); } catch { }
                    if (progress != null) progress(i + 1, za.Entries.Count, e.FullName);
                }
            }
        }
    }

    class ArchiveForm : Form
    {
        ListView files;
        TextBox zipOut;
        Label zipState;
        Button zipStart;
        TextBox zipLog;
        TextBox zipPath;
        TextBox extractDir;
        ListView entries;
        Label extractState;
        Button extractStart;
        volatile bool busy;
        volatile bool cancel;

        public ArchiveForm()
        {
            Text = "压缩包管理 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 660);
            MinimumSize = new Size(820, 660);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "压缩包管理", "原生 ZIP 压缩与解压；中文文件名、目录结构、覆盖确认；不捆绑 7-Zip");

            Label l1 = Lbl("要压缩的文件 / 文件夹", 24, 102, 356);
            Controls.Add(l1);
            files = EnhanceUi.List(new string[] { "文件 / 文件夹", "大小" }, new int[] { 276, 72 }, 24, 126, 356, 210);
            Controls.Add(files);

            Button addFile = EnhanceUi.Btn("添加文件", UiKit.A(51, 65, 85), 24, 344, 100, 30);
            addFile.Click += delegate { AddFiles(); };
            Controls.Add(addFile);
            Button addDir = EnhanceUi.Btn("添加文件夹", UiKit.A(51, 65, 85), 132, 344, 108, 30);
            addDir.Click += delegate { AddFolder(); };
            Controls.Add(addDir);
            Button remove = EnhanceUi.Btn("移除", UiKit.A(51, 65, 85), 248, 344, 72, 30);
            remove.Click += delegate { RemoveSelected(); };
            Controls.Add(remove);
            Button clear = EnhanceUi.Btn("清空", UiKit.A(51, 65, 85), 328, 344, 52, 30);
            clear.Click += delegate { if (!busy) files.Items.Clear(); };
            Controls.Add(clear);

            Label l2 = Lbl("输出 ZIP", 24, 386, 356);
            Controls.Add(l2);
            zipOut = EnhanceUi.Box(24, 408, 270, 28);
            zipOut.Text = Path.Combine(Application.StartupPath, "压缩包.zip");
            Controls.Add(zipOut);
            Button bOut = EnhanceUi.Btn("浏览", UiKit.A(51, 65, 85), 302, 407, 78, 30);
            bOut.Click += delegate { PickZipOut(); };
            Controls.Add(bOut);

            zipStart = EnhanceUi.Btn("开始压缩", EnhanceUi.CYAN, 24, 448, 120, 34);
            zipStart.Click += delegate { StartCompress(); };
            Controls.Add(zipStart);
            zipState = Lbl("就绪", 152, 456, 228);
            Controls.Add(zipState);

            Label n1 = Lbl("ZIP 为内置能力；7z / RAR 属于后续可选组件，不把主程序撑大。", 24, 492, 356, 42);
            n1.ForeColor = UiKit.A(120, 132, 150);
            Controls.Add(n1);

            Label l3 = Lbl("选择 ZIP 压缩包", 414, 102, 382);
            Controls.Add(l3);
            zipPath = EnhanceUi.Box(414, 126, 282, 28);
            Controls.Add(zipPath);
            Button bZip = EnhanceUi.Btn("浏览", UiKit.A(51, 65, 85), 702, 125, 94, 30);
            bZip.Click += delegate { PickZipIn(); };
            Controls.Add(bZip);

            Button list = EnhanceUi.Btn("列出内容", UiKit.A(51, 65, 85), 414, 164, 100, 30);
            list.Click += delegate { ListZip(); };
            Controls.Add(list);
            extractStart = EnhanceUi.Btn("开始解压", EnhanceUi.CYAN, 522, 164, 108, 30);
            extractStart.Click += delegate { StartExtract(); };
            Controls.Add(extractStart);
            extractState = Lbl("未选择", 638, 172, 158);
            Controls.Add(extractState);

            entries = EnhanceUi.List(new string[] { "包内文件", "大小" }, new int[] { 320, 58 }, 414, 202, 382, 200);
            Controls.Add(entries);

            Label l4 = Lbl("解压到", 414, 412, 382);
            Controls.Add(l4);
            extractDir = EnhanceUi.Box(414, 434, 282, 28);
            extractDir.Text = Path.Combine(Application.StartupPath, "解压");
            Controls.Add(extractDir);
            Button bEx = EnhanceUi.Btn("浏览", UiKit.A(51, 65, 85), 702, 433, 94, 30);
            bEx.Click += delegate { PickExtractDir(); };
            Controls.Add(bEx);
            Label n2 = Lbl("同名文件会覆盖；解压前先确认目录。路径越界的条目会被拒绝。", 414, 472, 382, 42);
            n2.ForeColor = UiKit.A(120, 132, 150);
            Controls.Add(n2);

            zipLog = EnhanceUi.Multi(24, 548, 772, 68);
            Controls.Add(zipLog);
            Label foot = Lbl("就绪", 24, 624, 772);
            foot.ForeColor = EnhanceUi.SUB;
            Controls.Add(foot);

            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (busy)
                {
                    if (MessageBox.Show(this, "压缩或解压还在进行，确定中止并退出？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        e.Cancel = true;
                        return;
                    }
                    cancel = true;
                }
            };
        }

        static Label Lbl(string text, int x, int y, int w)
        {
            return Lbl(text, x, y, w, 20);
        }

        static Label Lbl(string text, int x, int y, int w, int h)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = EnhanceUi.SUB;
            l.Font = new Font("Microsoft YaHei UI", 8.5F);
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            return l;
        }

        void AddFiles()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Multiselect = true;
                d.Filter = "所有文件|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                for (int i = 0; i < d.FileNames.Length; i++) AddRow(d.FileNames[i]);
            }
        }

        void AddFolder()
        {
            string dir = EnhanceUi.PickFolder(this, "选择要压缩的文件夹");
            if (dir.Length > 0) AddRow(dir);
        }

        void AddRow(string path)
        {
            ListViewItem it = new ListViewItem(Path.GetFileName(path));
            it.SubItems.Add(SizeText(path));
            it.Tag = path;
            files.Items.Add(it);
        }

        static string SizeText(string path)
        {
            try
            {
                if (Directory.Exists(path)) return "文件夹";
                long n = new FileInfo(path).Length;
                if (n < 1024) return n + " B";
                if (n < 1024 * 1024) return (n / 1024) + " KB";
                if (n < 1024L * 1024 * 1024) return (n / (1024 * 1024)) + " MB";
                return (n / (1024L * 1024 * 1024)) + " GB";
            }
            catch { return "-"; }
        }

        void RemoveSelected()
        {
            if (busy) return;
            for (int i = files.SelectedItems.Count - 1; i >= 0; i--) files.Items.Remove(files.SelectedItems[i]);
        }

        void PickZipOut()
        {
            string p = EnhanceUi.PickSave(this, "ZIP 压缩包|*.zip", "压缩包.zip");
            if (p.Length > 0) zipOut.Text = p;
        }

        void PickZipIn()
        {
            string p = EnhanceUi.PickOpen(this, "ZIP 压缩包|*.zip|所有文件|*.*");
            if (p.Length > 0)
            {
                zipPath.Text = p;
                ListZip();
            }
        }

        void PickExtractDir()
        {
            string p = EnhanceUi.PickFolder(this, "选择解压目录");
            if (p.Length > 0) extractDir.Text = p;
        }

        void ListZip()
        {
            string zip = zipPath.Text.Trim();
            if (!File.Exists(zip)) { MessageBox.Show(this, "先选择 ZIP 文件。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            entries.Items.Clear();
            try
            {
                List<ArchiveCore.EntryInfo> list = ArchiveCore.ListEntries(zip);
                for (int i = 0; i < list.Count; i++)
                {
                    ArchiveCore.EntryInfo e = list[i];
                    ListViewItem it = new ListViewItem(e.Name);
                    it.SubItems.Add(e.Folder ? "文件夹" : SizeText(e.Size));
                    entries.Items.Add(it);
                }
                extractState.Text = list.Count + " 个条目";
            }
            catch (Exception ex)
            {
                extractState.Text = "读取失败";
                AppendLog("读取失败：" + ex.Message);
            }
        }

        static string SizeText(long n)
        {
            if (n < 1024) return n + " B";
            if (n < 1024 * 1024) return (n / 1024) + " KB";
            if (n < 1024L * 1024 * 1024) return (n / (1024 * 1024)) + " MB";
            return (n / (1024L * 1024 * 1024)) + " GB";
        }

        void StartCompress()
        {
            if (busy) return;
            if (files.Items.Count == 0) { MessageBox.Show(this, "先添加文件或文件夹。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string zip = zipOut.Text.Trim();
            if (zip.Length == 0) { MessageBox.Show(this, "先指定输出 ZIP。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (!zip.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) zip += ".zip";
            if (File.Exists(zip) && MessageBox.Show(this, "文件已存在，覆盖？\n" + zip, "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            string[] src = new string[files.Items.Count];
            for (int i = 0; i < files.Items.Count; i++) src[i] = (string)files.Items[i].Tag;
            busy = true; cancel = false;
            zipStart.Enabled = false; extractStart.Enabled = false;
            zipState.Text = "压缩中…"; AppendLog("开始压缩：" + zip);
            Thread th = new Thread(delegate ()
            {
                try
                {
                    ArchiveCore.Compress(src, zip, delegate (int done, int total, string name)
                    {
                        Ui(delegate { zipState.Text = done + " / " + total; });
                    }, delegate { return cancel; });
                    Ui(delegate
                    {
                        zipState.Text = "完成 " + files.Items.Count + " 项";
                        AppendLog("压缩完成：" + zip + "（" + SizeText(new FileInfo(zip).Length) + "）");
                    });
                }
                catch (OperationCanceledException)
                {
                    Ui(delegate { zipState.Text = "已中止"; AppendLog("压缩已中止。"); });
                }
                catch (Exception ex)
                {
                    Ui(delegate { zipState.Text = "失败"; AppendLog("压缩失败：" + ex.Message); });
                }
                finally
                {
                    Ui(delegate { busy = false; zipStart.Enabled = true; extractStart.Enabled = true; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void StartExtract()
        {
            if (busy) return;
            string zip = zipPath.Text.Trim();
            string dir = extractDir.Text.Trim();
            if (!File.Exists(zip)) { MessageBox.Show(this, "先选择 ZIP 文件。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (dir.Length == 0) { MessageBox.Show(this, "先指定解压目录。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (MessageBox.Show(this, "同名文件会被覆盖，继续解压到？\n" + dir, "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            busy = true; cancel = false;
            zipStart.Enabled = false; extractStart.Enabled = false;
            extractState.Text = "解压中…"; AppendLog("开始解压：" + zip);
            Thread th = new Thread(delegate ()
            {
                try
                {
                    ArchiveCore.Extract(zip, dir, delegate (int done, int total, string name)
                    {
                        Ui(delegate { extractState.Text = done + " / " + total; });
                    }, delegate { return cancel; });
                    Ui(delegate
                    {
                        extractState.Text = "完成";
                        AppendLog("解压完成：" + dir);
                    });
                }
                catch (OperationCanceledException)
                {
                    Ui(delegate { extractState.Text = "已中止"; AppendLog("解压已中止。"); });
                }
                catch (Exception ex)
                {
                    Ui(delegate { extractState.Text = "失败"; AppendLog("解压失败：" + ex.Message); });
                }
                finally
                {
                    Ui(delegate { busy = false; zipStart.Enabled = true; extractStart.Enabled = true; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void AppendLog(string s)
        {
            try
            {
                zipLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s + "\r\n");
            }
            catch { }
        }

        void Ui(Action a)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch { }
        }
    }
}
