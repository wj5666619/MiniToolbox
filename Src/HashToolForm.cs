using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.28.0：本地文件指纹工具。一次读取同时算 SHA256 / SHA1 / MD5，
    // 支持拖放、粘贴期望值比对、复制摘要；不上传文件、不发起网络请求。
    class HashToolForm : Form
    {
        bool en;
        TextBox tbPath;
        TextBox tbExpected;
        ListView lv;
        Label st;
        Label info;
        ProgressBar bar;
        Button bRun, bPick, bCompare, bCopy, bClear, bClose;
        volatile bool cancel;

        public HashToolForm(bool eng)
        {
            en = eng;
            Text = V71Ui.TT(en, "文件指纹 · 哈希校验 · 栖岚匣", "File fingerprint · PerchMist");
            BackColor = V71Ui.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 560);
            MinimumSize = new Size(820, 560);
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            AllowDrop = true;

            Controls.Add(V71Ui.Title(V71Ui.TT(en, "文件指纹 / 哈希校验", "File fingerprint / hash check"), 20, 14));
            Controls.Add(V71Ui.Note(V71Ui.TT(en,
                "拖入或选择文件，一次算出 SHA256、SHA1、MD5；把官方公布的摘要粘到下方即可比对。全程本地计算。",
                "Drop or pick a file, compute SHA256, SHA1 and MD5 in one pass; paste an expected digest to compare. All local."),
                20, 48, 780, 34));

            Controls.Add(V71Ui.Text(V71Ui.TT(en, "文件", "File"), 20, 88, 80, 22, 8.5F, V71Ui.SUB));
            tbPath = V71Ui.Box("", 100, 86, 600, 24);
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
                    if (files != null && files.Length > 0) tbPath.Text = files[0];
                }
                catch (Exception dgDrop) { Diag.Swallow("HashToolForm.cs:57", dgDrop); }
            };
            Controls.Add(tbPath);
            tbPath.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Compute(); }
            };

            bPick = V71Ui.Btn(V71Ui.TT(en, "选择文件", "Pick file"), UiKit.A(96, 165, 250), 710, 84, 90, 28);
            bPick.Click += delegate { PickFile(); };
            Controls.Add(bPick);

            Controls.Add(V71Ui.Text(V71Ui.TT(en, "期望摘要", "Expected"), 20, 124, 80, 22, 8.5F, V71Ui.SUB));
            tbExpected = V71Ui.Box("", 100, 122, 600, 24);
            Controls.Add(tbExpected);
            tbExpected.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CompareOnly(); }
            };
            bCompare = V71Ui.Btn(V71Ui.TT(en, "比对", "Compare"), UiKit.A(139, 92, 246), 710, 120, 90, 28);
            bCompare.Click += delegate { CompareOnly(); };
            Controls.Add(bCompare);

            lv = V71Ui.List(new string[] { V71Ui.TT(en, "算法", "Algorithm"), V71Ui.TT(en, "摘要", "Digest") },
                new int[] { 130, 640 }, 20, 164, 780, 230);
            lv.DoubleClick += delegate { CopySelected(); };
            Controls.Add(lv);

            st = V71Ui.Note(V71Ui.TT(en, "等待选择文件。", "Pick a file to begin."), 20, 404, 780, 24);
            Controls.Add(st);

            bar = new ProgressBar();
            bar.Location = new Point(20, 432);
            bar.Size = new Size(780, 8);
            bar.Style = ProgressBarStyle.Continuous;
            Controls.Add(bar);

            info = V71Ui.Note("", 20, 448, 780, 22);
            Controls.Add(info);

            bRun = V71Ui.Btn(V71Ui.TT(en, "开始计算", "Compute"), UiKit.A(34, 197, 94), 20, 476, 108, 34);
            bRun.Click += delegate { Compute(); };
            Controls.Add(bRun);

            bCopy = V71Ui.Btn(V71Ui.TT(en, "复制选中", "Copy"), UiKit.A(52, 58, 70), 140, 476, 108, 34);
            bCopy.Click += delegate { CopySelected(); };
            Controls.Add(bCopy);

            bClear = V71Ui.Btn(V71Ui.TT(en, "清空", "Clear"), UiKit.A(52, 58, 70), 260, 476, 90, 34);
            bClear.Click += delegate
            {
                cancel = true;
                tbPath.Text = "";
                tbExpected.Text = "";
                lv.Items.Clear();
                st.Text = V71Ui.TT(en, "已清空。", "Cleared.");
                st.ForeColor = V71Ui.SUB;
                info.Text = "";
                bar.Value = 0;
                bRun.Enabled = true;
            };
            Controls.Add(bClear);

            bClose = V71Ui.Btn(V71Ui.TT(en, "关闭", "Close"), UiKit.A(52, 58, 70), 706, 476, 94, 34);
            bClose.Click += delegate { Close(); };
            Controls.Add(bClose);

            Controls.Add(V71Ui.Note(V71Ui.TT(en,
                "提示：大文件可能需要几十秒；计算期间可点「清空」取消。摘要只在本机生成，不通过网络。",
                "Tip: large files may take a while; Clear cancels. Digests are computed locally only."),
                20, 520, 780, 24));

            FormClosing += delegate { cancel = true; };
        }

        void PickFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = V71Ui.TT(en, "选择要计算指纹的文件", "Pick a file");
                d.CheckFileExists = true;
                d.Multiselect = false;
                if (d.ShowDialog(this) == DialogResult.OK) tbPath.Text = d.FileName;
            }
        }

        void Compute()
        {
            string path = tbPath.Text.Trim().Trim('"');
            if (path.Length == 0 || !File.Exists(path))
            {
                st.Text = V71Ui.TT(en, "文件不存在，请重新选择。", "File not found.");
                st.ForeColor = V71Ui.BAD;
                return;
            }
            cancel = false;
            lv.Items.Clear();
            bRun.Enabled = false;
            bPick.Enabled = false;
            bar.Value = 0;
            st.ForeColor = V71Ui.SUB;
            st.Text = V71Ui.TT(en, "正在计算…", "Computing…");
            info.Text = "";

            Thread th = new Thread(delegate ()
            {
                try { ComputeCore(path); }
                catch (Exception ex)
                {
                    Ui(delegate
                    {
                        st.Text = V71Ui.TT(en, "计算失败：", "Failed: ") + ex.Message;
                        st.ForeColor = V71Ui.BAD;
                        bRun.Enabled = true;
                        bPick.Enabled = true;
                    });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ComputeCore(string path)
        {
            FileInfo fi = new FileInfo(path);
            long total = fi.Length;
            long read = 0;
            DateTime last = DateTime.MinValue;
            string sha256, sha1, md5;
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 s256 = SHA256.Create())
            using (SHA1 s1 = SHA1.Create())
            using (MD5 m5 = MD5.Create())
            {
                byte[] buf = new byte[1024 * 1024];
                byte[] outBuf = new byte[1024 * 1024];
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    if (cancel) return;
                    s256.TransformBlock(buf, 0, n, outBuf, 0);
                    s1.TransformBlock(buf, 0, n, outBuf, 0);
                    m5.TransformBlock(buf, 0, n, outBuf, 0);
                    read += n;
                    if (DateTime.UtcNow - last > TimeSpan.FromMilliseconds(220))
                    {
                        last = DateTime.UtcNow;
                        int pct = total > 0 ? (int)(read * 100 / total) : 0;
                        long rr = read;
                        Ui(delegate
                        {
                            bar.Value = Math.Max(0, Math.Min(100, pct));
                            st.Text = V71Ui.TT(en, "计算中 ", "Computing ") + pct + "%  ·  " + SizeText(rr) + " / " + SizeText(total);
                        });
                    }
                }
                byte[] zero = new byte[0];
                s256.TransformFinalBlock(zero, 0, 0);
                s1.TransformFinalBlock(zero, 0, 0);
                m5.TransformFinalBlock(zero, 0, 0);
                sha256 = Hex(s256.Hash);
                sha1 = Hex(s1.Hash);
                md5 = Hex(m5.Hash);
            }
            if (cancel) return;
            Ui(delegate
            {
                bar.Value = 100;
                lv.Items.Clear();
                lv.Items.Add(new ListViewItem(new string[] { "SHA256", sha256 }));
                lv.Items.Add(new ListViewItem(new string[] { "SHA1", sha1 }));
                lv.Items.Add(new ListViewItem(new string[] { "MD5", md5 }));
                foreach (ListViewItem it in lv.Items) it.Tag = it.SubItems[1].Text;
                info.Text = V71Ui.TT(en, "大小 ", "size ") + SizeText(total) + "  ·  " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss");
                st.Text = V71Ui.TT(en, "计算完成，双击任一行可复制摘要。", "Done. Double-click a row to copy.");
                st.ForeColor = V71Ui.GOOD;
                bRun.Enabled = true;
                bPick.Enabled = true;
                CompareOnly();
            });
        }

        void CompareOnly()
        {
            string expect = tbExpected.Text.Trim().Replace(" ", "").Replace("-", "").ToLowerInvariant();
            if (expect.Length == 0)
            {
                if (lv.Items.Count > 0) { st.Text = V71Ui.TT(en, "计算完成，可粘贴期望摘要进行比对。", "Done. Paste an expected digest to compare."); st.ForeColor = V71Ui.GOOD; }
                return;
            }
            string hit = "";
            for (int i = 0; i < lv.Items.Count; i++)
            {
                string v = lv.Items[i].SubItems[1].Text;
                lv.Items[i].ForeColor = V71Ui.TEXT;
                if (v == expect) { hit = lv.Items[i].SubItems[0].Text; lv.Items[i].ForeColor = V71Ui.GOOD; }
            }
            if (hit.Length > 0)
            {
                st.Text = V71Ui.TT(en, "匹配：", "Match: ") + hit;
                st.ForeColor = V71Ui.GOOD;
            }
            else
            {
                st.Text = V71Ui.TT(en, "不匹配：三个摘要都与期望值不同。", "No match: none of the digests matches.");
                st.ForeColor = V71Ui.BAD;
            }
        }

        void CopySelected()
        {
            try
            {
                if (lv.SelectedItems.Count > 0)
                {
                    Clipboard.SetText(lv.SelectedItems[0].SubItems[1].Text);
                    st.Text = V71Ui.TT(en, "已复制：", "Copied: ") + lv.SelectedItems[0].SubItems[0].Text;
                    st.ForeColor = V71Ui.GOOD;
                }
                else if (lv.Items.Count > 0)
                {
                    Clipboard.SetText(lv.Items[0].SubItems[1].Text);
                    st.Text = V71Ui.TT(en, "已复制 SHA256。", "SHA256 copied.");
                    st.ForeColor = V71Ui.GOOD;
                }
            }
            catch (Exception ex) { st.Text = V71Ui.TT(en, "复制失败：", "Copy failed: ") + ex.Message; st.ForeColor = V71Ui.BAD; }
        }

        static string Hex(byte[] b)
        {
            if (b == null) return "";
            StringBuilder sb = new StringBuilder(b.Length * 2);
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2"));
            return sb.ToString();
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
            try { BeginInvoke(new MethodInvoker(delegate { if (!IsDisposed) a(); })); } catch (Exception dgUi) { Diag.Swallow("HashToolForm.cs:ui", dgUi); }
        }
    }
}
