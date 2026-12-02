using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.28.0：只读大文件扫描。递归所选目录，按阈值列出大文件，
    // 跳过重解析点（junction / symlink），不删除、不移动任何文件。
    class LargeFileForm : Form
    {
        class Entry
        {
            public string Path;
            public long Size;
        }

        bool en;
        TextBox tbPath;
        ComboBox cbMin;
        ListView lv;
        Label st;
        ProgressBar bar;
        Button bScan, bPick, bCancel, bOpen, bExport, bClose;
        volatile bool cancel;
        volatile bool running;
        List<Entry> found = new List<Entry>();

        public LargeFileForm(bool eng)
        {
            en = eng;
            Text = V71Ui.TT(en, "大文件扫描 · 栖岚匣", "Large file scan · PerchMist");
            BackColor = V71Ui.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(900, 600);
            MinimumSize = new Size(900, 600);
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);

            Controls.Add(V71Ui.Title(V71Ui.TT(en, "大文件扫描", "Large file scan"), 20, 14));
            Controls.Add(V71Ui.Note(V71Ui.TT(en,
                "递归扫描所选目录，只列出大于阈值的大文件；默认跳过 junction / symlink。不会删除或移动任何文件。",
                "Recursively lists files above the threshold; skips junctions/symlinks. Read-only, nothing is deleted."),
                20, 48, 850, 34));

            Controls.Add(V71Ui.Text(V71Ui.TT(en, "目录", "Folder"), 20, 88, 70, 22, 8.5F, V71Ui.SUB));
            tbPath = V71Ui.Box(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), 94, 86, 620, 24);
            tbPath.AllowDrop = true;
            tbPath.DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            tbPath.DragDrop += delegate(object s, DragEventArgs e)
            {
                try
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                        tbPath.Text = Directory.Exists(files[0]) ? files[0] : Path.GetDirectoryName(files[0]);
                }
                catch (Exception dgDrop) { Diag.Swallow("LargeFileForm.cs:64", dgDrop); }
            };
            Controls.Add(tbPath);
            tbPath.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Scan(); }
            };

            bPick = V71Ui.Btn(V71Ui.TT(en, "选择目录", "Pick"), UiKit.A(96, 165, 250), 724, 84, 86, 28);
            bPick.Click += delegate { PickFolder(); };
            Controls.Add(bPick);

            Controls.Add(V71Ui.Text(V71Ui.TT(en, "阈值", "Min size"), 20, 124, 70, 22, 8.5F, V71Ui.SUB));
            cbMin = V71Ui.Combo(new string[] { "10 MB", "50 MB", "100 MB", "500 MB", "1 GB" }, 94, 120, 120);
            cbMin.SelectedIndex = 1;
            Controls.Add(cbMin);

            bScan = V71Ui.Btn(V71Ui.TT(en, "开始扫描", "Scan"), UiKit.A(34, 197, 94), 230, 118, 108, 30);
            bScan.Click += delegate { Scan(); };
            Controls.Add(bScan);

            bCancel = V71Ui.Btn(V71Ui.TT(en, "停止", "Stop"), UiKit.A(249, 115, 22), 348, 118, 90, 30);
            bCancel.Enabled = false;
            bCancel.Click += delegate { cancel = true; st.Text = V71Ui.TT(en, "正在停止…", "Stopping…"); };
            Controls.Add(bCancel);

            lv = V71Ui.List(new string[] { V71Ui.TT(en, "文件", "File"), V71Ui.TT(en, "大小", "Size"), V71Ui.TT(en, "完整路径", "Full path") },
                new int[] { 220, 100, 520 }, 20, 160, 850, 330);
            lv.DoubleClick += delegate { OpenSelected(); };
            Controls.Add(lv);

            st = V71Ui.Note(V71Ui.TT(en, "等待扫描。", "Ready."), 20, 498, 850, 22);
            Controls.Add(st);

            bar = new ProgressBar();
            bar.Location = new Point(20, 522);
            bar.Size = new Size(850, 8);
            bar.Style = ProgressBarStyle.Continuous;
            bar.Value = 0;
            Controls.Add(bar);

            bOpen = V71Ui.Btn(V71Ui.TT(en, "打开位置", "Open"), UiKit.A(96, 165, 250), 20, 542, 108, 34);
            bOpen.Click += delegate { OpenSelected(); };
            Controls.Add(bOpen);

            bExport = V71Ui.Btn(V71Ui.TT(en, "导出 CSV", "Export"), UiKit.A(139, 92, 246), 140, 542, 108, 34);
            bExport.Enabled = false;
            bExport.Click += delegate { Export(); };
            Controls.Add(bExport);

            bClose = V71Ui.Btn(V71Ui.TT(en, "关闭", "Close"), UiKit.A(52, 58, 70), 776, 542, 94, 34);
            bClose.Click += delegate { cancel = true; Close(); };
            Controls.Add(bClose);

            Controls.Add(V71Ui.Note(V71Ui.TT(en,
                "提示：扫描只读取目录元数据，不打开文件内容；系统目录可能需要更长时间。",
                "Tip: only metadata is read; system folders may take longer."),
                20, 580, 850, 18));

            FormClosing += delegate { cancel = true; };
        }

        void PickFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = V71Ui.TT(en, "选择要扫描的目录", "Pick a folder to scan");
                string cur = tbPath.Text.Trim();
                if (Directory.Exists(cur)) d.SelectedPath = cur;
                if (d.ShowDialog(this) == DialogResult.OK) tbPath.Text = d.SelectedPath;
            }
        }

        long Threshold()
        {
            switch (cbMin.SelectedIndex)
            {
                case 0: return 10L * 1024 * 1024;
                case 1: return 50L * 1024 * 1024;
                case 2: return 100L * 1024 * 1024;
                case 3: return 500L * 1024 * 1024;
                case 4: return 1024L * 1024 * 1024;
                default: return 50L * 1024 * 1024;
            }
        }

        void Scan()
        {
            if (running) return;
            string dir = tbPath.Text.Trim().Trim('"');
            if (!Directory.Exists(dir))
            {
                st.Text = V71Ui.TT(en, "目录不存在，请重新选择。", "Folder not found.");
                st.ForeColor = V71Ui.BAD;
                return;
            }
            cancel = false;
            running = true;
            found.Clear();
            lv.Items.Clear();
            bScan.Enabled = false;
            bPick.Enabled = false;
            bCancel.Enabled = true;
            bExport.Enabled = false;
            bar.Style = ProgressBarStyle.Marquee;
            st.ForeColor = V71Ui.SUB;
            st.Text = V71Ui.TT(en, "正在扫描…", "Scanning…");
            long min = Threshold();

            Thread th = new Thread(delegate ()
            {
                try { ScanCore(dir, min); }
                catch (Exception ex)
                {
                    Ui(delegate
                    {
                        running = false;
                        bar.Style = ProgressBarStyle.Continuous;
                        bar.Value = 0;
                        st.Text = V71Ui.TT(en, "扫描失败：", "Failed: ") + ex.Message;
                        st.ForeColor = V71Ui.BAD;
                        ResetButtons();
                    });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ScanCore(string root, long min)
        {
            long files = 0;
            long dirs = 0;
            long bytes = 0;
            DateTime last = DateTime.MinValue;
            Stack<string> stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                if (cancel) break;
                string cur = stack.Pop();
                try
                {
                    DirectoryInfo di = new DirectoryInfo(cur);
                    if ((di.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    DirectoryInfo[] subs = di.GetDirectories();
                    for (int i = 0; i < subs.Length; i++)
                    {
                        if ((subs[i].Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        stack.Push(subs[i].FullName);
                    }
                    FileInfo[] fs = di.GetFiles();
                    for (int i = 0; i < fs.Length; i++)
                    {
                        if (cancel) break;
                        files++;
                        try
                        {
                            if (fs[i].Length >= min)
                                found.Add(new Entry { Path = fs[i].FullName, Size = fs[i].Length });
                            bytes += fs[i].Length;
                        }
                        catch (Exception dgSize) { Diag.Swallow("LargeFileForm.cs:221", dgSize); }
                    }
                    dirs++;
                }
                catch (Exception dgDir) { Diag.Swallow("LargeFileForm.cs:225", dgDir); }
                if (DateTime.UtcNow - last > TimeSpan.FromMilliseconds(280))
                {
                    last = DateTime.UtcNow;
                    long nf = files;
                    long nb = bytes;
                    long nd = dirs;
                    int nhits = found.Count;
                    Ui(delegate
                    {
                        st.Text = V71Ui.TT(en, "已扫描 ", "scanned ") + nd + V71Ui.TT(en, " 个目录 / ", " dirs / ")
                            + nf + V71Ui.TT(en, " 个文件 · 命中 ", " files · hits ") + nhits
                            + " · " + SizeText(nb);
                    });
                }
            }
            if (cancel)
            {
                Ui(delegate
                {
                    running = false;
                    bar.Style = ProgressBarStyle.Continuous;
                    bar.Value = 0;
                    st.Text = V71Ui.TT(en, "已停止，保留当前 ", "Stopped. Kept ") + found.Count + V71Ui.TT(en, " 条结果。", " results.");
                    st.ForeColor = V71Ui.WARN;
                    FillList();
                    ResetButtons();
                });
                return;
            }

            found.Sort(delegate(Entry a, Entry b) { return b.Size.CompareTo(a.Size); });
            Ui(delegate
            {
                running = false;
                bar.Style = ProgressBarStyle.Continuous;
                bar.Value = 100;
                FillList();
                long total = 0;
                for (int i = 0; i < found.Count; i++) total += found[i].Size;
                st.Text = V71Ui.TT(en, "完成：", "Done: ") + found.Count + V71Ui.TT(en, " 个大文件，共 ", " files, ")
                    + SizeText(total);
                st.ForeColor = found.Count > 0 ? V71Ui.GOOD : V71Ui.SUB;
                ResetButtons();
            });
        }

        void FillList()
        {
            lv.Items.Clear();
            for (int i = 0; i < found.Count; i++)
            {
                ListViewItem it = new ListViewItem(new string[] { Path.GetFileName(found[i].Path), SizeText(found[i].Size), found[i].Path });
                it.Tag = found[i].Path;
                lv.Items.Add(it);
            }
        }

        void ResetButtons()
        {
            bScan.Enabled = true;
            bPick.Enabled = true;
            bCancel.Enabled = false;
            bExport.Enabled = found.Count > 0;
        }

        void OpenSelected()
        {
            if (lv.SelectedItems.Count == 0)
            {
                st.Text = V71Ui.TT(en, "先选中一个文件。", "Select a file first.");
                st.ForeColor = V71Ui.WARN;
                return;
            }
            try
            {
                string path = (string)lv.SelectedItems[0].Tag;
                if (File.Exists(path))
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch (Exception ex)
            {
                st.Text = V71Ui.TT(en, "打开失败：", "Open failed: ") + ex.Message;
                st.ForeColor = V71Ui.BAD;
            }
        }

        void Export()
        {
            if (found.Count == 0) return;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = V71Ui.TT(en, "导出大文件清单", "Export list");
                d.Filter = "CSV|*.csv";
                d.FileName = "大文件扫描_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("size_bytes,size,path");
                    for (int i = 0; i < found.Count; i++)
                    {
                        string p = found[i].Path.Replace("\"", "\"\"");
                        sb.Append(found[i].Size).Append(',').Append(SizeText(found[i].Size)).Append(",\"")
                          .Append(p).AppendLine("\"");
                    }
                    File.WriteAllText(d.FileName, sb.ToString(), new UTF8Encoding(true));
                    st.Text = V71Ui.TT(en, "已导出：", "Exported: ") + d.FileName;
                    st.ForeColor = V71Ui.GOOD;
                }
                catch (Exception ex)
                {
                    st.Text = V71Ui.TT(en, "导出失败：", "Export failed: ") + ex.Message;
                    st.ForeColor = V71Ui.BAD;
                }
            }
        }

        static string SizeText(long n)
        {
            if (n >= 1073741824L) return (n / 1073741824.0).ToString("0.0") + " GB";
            if (n >= 1048576L) return (n / 1048576.0).ToString("0.0") + " MB";
            if (n >= 1024L) return (n / 1024.0).ToString("0.0") + " KB";
            return n + " B";
        }

        void Ui(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) a(); })); } catch (Exception dgUi) { Diag.Swallow("LargeFileForm.cs:ui", dgUi); }
        }
    }
}
