using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    class PdfPageRef
    {
        public int Source;
        public int Rot;
        public bool Selected;
    }

    class PdfPageCard : Panel
    {
        Bitmap src;
        Bitmap disp;
        int rot;
        bool selected;
        bool hot;
        int index;

        public event EventHandler SelectedChanged;

        public PdfPageCard(Bitmap source, int index)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(142, 190);
            Margin = new Padding(6);
            Cursor = Cursors.Hand;
            BackColor = EnhanceUi.CARD;
            this.index = index;
            SetSource(source);
            Click += delegate { Selected = !Selected; };
            MouseEnter += delegate { hot = true; Invalidate(); };
            MouseLeave += delegate { hot = false; Invalidate(); };
        }

        public int PageIndex { get { return index; } set { index = value; Invalidate(); } }

        public bool Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
                if (SelectedChanged != null) SelectedChanged(this, EventArgs.Empty);
            }
        }

        public int Rotation { get { return rot; } }

        public void SetSource(Bitmap source)
        {
            src = source;
            SetRotation(0);
        }

        public void SetRotation(int degrees)
        {
            rot = ((degrees % 360) + 360) % 360;
            if (disp != null && disp != src) { try { disp.Dispose(); } catch { } }
            disp = src;
            if (src != null && rot != 0)
            {
                try
                {
                    Bitmap b = new Bitmap(src);
                    b.RotateFlip(rot == 90 ? RotateFlipType.Rotate90FlipNone : rot == 180 ? RotateFlipType.Rotate180FlipNone : RotateFlipType.Rotate270FlipNone);
                    disp = b;
                }
                catch { disp = src; }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 12))
            {
                using (SolidBrush bg = new SolidBrush(selected ? UiKit.A(31, 42, 51) : (hot ? UiKit.A(35, 43, 55) : EnhanceUi.CARD)))
                    g.FillPath(bg, path);
                using (Pen pen = new Pen(selected ? EnhanceUi.CYAN : UiKit.A(49, 59, 75), selected ? 2f : 1f))
                    g.DrawPath(pen, path);
            }

            if (disp != null)
            {
                int maxW = 120, maxH = 148;
                float sc = Math.Min((float)maxW / disp.Width, (float)maxH / disp.Height);
                int dw = Math.Max(1, (int)(disp.Width * sc));
                int dh = Math.Max(1, (int)(disp.Height * sc));
                g.DrawImage(disp, (Width - dw) / 2, 10 + (maxH - dh) / 2, dw, dh);
            }
            else
            {
                using (SolidBrush b = new SolidBrush(UiKit.A(90, 100, 116))) g.FillRectangle(b, 12, 12, Width - 24, 148);
            }

            using (SolidBrush nb = new SolidBrush(selected ? EnhanceUi.CYAN : UiKit.A(150, 163, 182)))
                g.DrawString("第 " + index + " 页" + (rot != 0 ? " · 已旋转 " + rot + "°" : ""), new Font("Microsoft YaHei UI", 8F),
                    nb, new PointF(12, Height - 26));

            if (selected)
            {
                using (SolidBrush cb = new SolidBrush(EnhanceUi.CYAN))
                    g.FillEllipse(cb, Width - 26, 10, 14, 14);
                using (Pen cp = new Pen(Color.FromArgb(15, 19, 26), 1.6f))
                    g.DrawLines(cp, new Point[] { new Point(Width - 22, 17), new Point(Width - 19, 20), new Point(Width - 14, 13) });
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { if (disp != null && disp != src) disp.Dispose(); } catch { }
                disp = null;
            }
            base.Dispose(disposing);
        }
    }

    class PdfPagesForm : Form
    {
        TextBox path;
        FlowLayoutPanel flow;
        Label qstatus;
        Label status;
        Label progress;
        List<PdfPageRef> pages = new List<PdfPageRef>();
        Dictionary<int, Bitmap> thumbs = new Dictionary<int, Bitmap>();
        List<PdfPageCard> cards = new List<PdfPageCard>();
        int total;
        bool loading;
        volatile bool busy;

        public PdfPagesForm(string initial)
        {
            Text = "PDF 页面管理 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1180, 760);
            MinimumSize = new Size(1196, 799);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } RefreshQ(); if (initial != null && initial.Length > 0) LoadFile(initial); };

            EnhanceUi.Head(this, "PDF 页面管理", "缩略图排序 · 删页 · 旋转 · 拆分 · 压缩；只另存新文件，原 PDF 不动");

            path = EnhanceUi.Box(24, 92, 780, 28);
            path.Text = "选择 PDF，或把文件拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button open = EnhanceUi.Btn("打开 PDF", EnhanceUi.BLUE, 814, 90, 104, 32);
            open.Click += delegate { Pick(); };
            Controls.Add(open);

            Button dl = EnhanceUi.Btn("下载 qpdf", UiKit.A(56, 189, 248), 926, 90, 104, 32);
            dl.Click += delegate { DownloadQpdf(); };
            Controls.Add(dl);

            qstatus = EnhanceUi.Note("", 24, 128, 900, 20);
            Controls.Add(qstatus);

            flow = new FlowLayoutPanel();
            flow.Location = new Point(24, 164);
            flow.Size = new Size(800, 510);
            flow.AutoScroll = true;
            flow.WrapContents = true;
            flow.BackColor = EnhanceUi.INPUT;
            flow.Padding = new Padding(8);
            flow.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(flow);

            int sx = 844, sy = 164, sw = 312;
            Panel side = EnhanceUi.Card(sx, sy, sw, 510);
            Controls.Add(side);

            Label st = new Label();
            st.Text = "页面操作";
            st.ForeColor = EnhanceUi.TEXT;
            st.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            st.Location = new Point(18, 16);
            st.Size = new Size(270, 24);
            side.Controls.Add(st);

            Button all = EnhanceUi.Btn("全选 / 反选", UiKit.A(56, 189, 248), 18, 54, 132, 34);
            all.Click += delegate { ToggleAll(); };
            side.Controls.Add(all);
            Button up = EnhanceUi.Btn("上移", UiKit.A(71, 85, 105), 162, 54, 64, 34);
            up.Click += delegate { MovePage(-1); };
            side.Controls.Add(up);
            Button down = EnhanceUi.Btn("下移", UiKit.A(71, 85, 105), 232, 54, 64, 34);
            down.Click += delegate { MovePage(1); };
            side.Controls.Add(down);

            Button rot = EnhanceUi.Btn("旋转选中 90°", UiKit.A(167, 139, 250), 18, 102, 132, 34);
            rot.Click += delegate { Rotate(); };
            side.Controls.Add(rot);
            Button del = EnhanceUi.Btn("删除选中", UiKit.A(248, 113, 113), 162, 102, 134, 34);
            del.Click += delegate { Delete(); };
            side.Controls.Add(del);

            Button save = EnhanceUi.Btn("另存为新 PDF", EnhanceUi.GREEN, 18, 154, 278, 38);
            save.Click += delegate { SaveAs(); };
            side.Controls.Add(save);

            Button split = EnhanceUi.Btn("拆分选中页 / 全部页", UiKit.A(45, 212, 191), 18, 202, 278, 34);
            split.Click += delegate { Split(); };
            side.Controls.Add(split);

            Button comp = EnhanceUi.Btn("压缩（qpdf 重压缩）", UiKit.A(250, 190, 90), 18, 246, 278, 34);
            comp.Click += delegate { Compress(); };
            side.Controls.Add(comp);

            Label tip = EnhanceUi.Note("提示：缩略图只用于预览；保存时按当前页序、删除、旋转生成新 PDF。", 18, 304, 276, 40);
            side.Controls.Add(tip);

            progress = EnhanceUi.Note("", 18, 404, 276, 40);
            side.Controls.Add(progress);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 704);
            status.Size = new Size(930, 20);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 1056, 696, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "处理中，完成后再关闭"; };
            Controls.Add(close);

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                try
                {
                    string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (fs != null && fs.Length > 0 && fs[0].ToLowerInvariant().EndsWith(".pdf")) LoadFile(fs[0]);
                }
                catch { }
            };
        }

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this, "PDF|*.pdf|所有文件|*.*");
            if (p.Length > 0) LoadFile(p);
        }

        void RefreshQ()
        {
            bool ok = PdfPagesCore.QpdfReady;
            qstatus.Text = ok ? "qpdf 已就绪 · " + EnhanceRuntime.Qpdf() : "qpdf 未安装：预览可用，保存 / 拆分 / 压缩前先点右上角「下载 qpdf」";
            qstatus.ForeColor = ok ? EnhanceUi.GREEN : EnhanceUi.WARN;
        }

        void ClearAll()
        {
            flow.Controls.Clear();
            foreach (PdfPageCard c in cards) { try { c.Dispose(); } catch { } }
            cards.Clear();
            foreach (Bitmap b in thumbs.Values) { try { b.Dispose(); } catch { } }
            thumbs.Clear();
            pages.Clear();
            total = 0;
            progress.Text = "";
        }

        void LoadFile(string file)
        {
            if (loading || busy) { status.Text = "正在处理，稍后再打开"; return; }
            if (!File.Exists(file) || !file.ToLowerInvariant().EndsWith(".pdf")) { status.Text = "请选择 PDF 文件"; return; }
            path.Text = file;
            path.ForeColor = EnhanceUi.TEXT;
            ClearAll();
            loading = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在读取 PDF 并渲染缩略图…";
            string f = file;
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = PdfPagesCore.RenderAll(f, 200, 180, delegate (int idx, int count, Bitmap bmp)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (IsDisposed) { try { bmp.Dispose(); } catch { } return; }
                            total = count;
                            thumbs[idx] = bmp;
                            PdfPageRef p = new PdfPageRef();
                            p.Source = idx + 1;
                            pages.Add(p);
                            AddCard(idx, p.Source, bmp, 0);
                            progress.Text = "渲染 " + (idx + 1) + " / " + Math.Min(count, 200) + " 页";
                            status.Text = "共 " + count + " 页" + (count > 200 ? "（仅预览前 200 页）" : "");
                        });
                    }
                    catch { try { bmp.Dispose(); } catch { } }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        loading = false;
                        if (!ok)
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = "读取失败：" + err;
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "已加载 " + pages.Count + " 页" + (total > pages.Count ? "（原文件共 " + total + " 页，仅预览前 " + pages.Count + " 页）" : "") + "；点选页面后可排序、删除、旋转或另存。";
                        }
                        progress.Text = "";
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void AddCard(int sourceIndex, int displayIndex, Bitmap bmp, int rot)
        {
            PdfPageCard c = new PdfPageCard(bmp, displayIndex);
            c.SetRotation(rot);
            c.SelectedChanged += delegate { UpdateStatus(); };
            flow.Controls.Add(c);
            cards.Add(c);
        }

        void Rebuild()
        {
            flow.SuspendLayout();
            flow.Controls.Clear();
            foreach (PdfPageCard c in cards) { try { c.Dispose(); } catch { } }
            cards.Clear();
            for (int i = 0; i < pages.Count; i++)
            {
                PdfPageRef p = pages[i];
                Bitmap b;
                if (!thumbs.TryGetValue(p.Source - 1, out b)) b = null;
                PdfPageCard c = new PdfPageCard(b, i + 1);
                c.SetRotation(p.Rot);
                c.Selected = p.Selected;
                c.SelectedChanged += delegate { UpdateStatus(); };
                flow.Controls.Add(c);
                cards.Add(c);
            }
            flow.ResumeLayout();
            UpdateStatus();
        }

        void UpdateStatus()
        {
            int sel = 0;
            for (int i = 0; i < pages.Count; i++) if (pages[i].Selected) sel++;
            if (!loading)
            {
                status.ForeColor = EnhanceUi.SUB;
                status.Text = "共 " + pages.Count + " 页 · 已选 " + sel + " 页" + (PdfPagesCore.QpdfReady ? "" : " · qpdf 未安装，保存前请先下载");
            }
        }

        List<int> Selected()
        {
            List<int> r = new List<int>();
            for (int i = 0; i < pages.Count; i++) if (pages[i].Selected) r.Add(i);
            return r;
        }

        void ToggleAll()
        {
            bool all = pages.Count > 0;
            for (int i = 0; i < pages.Count; i++) if (!pages[i].Selected) { all = false; break; }
            for (int i = 0; i < pages.Count; i++) pages[i].Selected = !all;
            Rebuild();
        }

        void MovePage(int dir)
        {
            List<int> sel = Selected();
            if (sel.Count == 0) { status.Text = "先点选要移动的页面"; return; }
            if (dir < 0)
            {
                for (int i = 1; i < pages.Count; i++)
                {
                    if (pages[i].Selected && !pages[i - 1].Selected)
                    {
                        PdfPageRef t = pages[i - 1]; pages[i - 1] = pages[i]; pages[i] = t;
                    }
                }
            }
            else
            {
                for (int i = pages.Count - 2; i >= 0; i--)
                {
                    if (pages[i].Selected && !pages[i + 1].Selected)
                    {
                        PdfPageRef t = pages[i + 1]; pages[i + 1] = pages[i]; pages[i] = t;
                    }
                }
            }
            Rebuild();
        }

        void Delete()
        {
            List<int> sel = Selected();
            if (sel.Count == 0) { status.Text = "先点选要删除的页面"; return; }
            for (int i = sel.Count - 1; i >= 0; i--) pages.RemoveAt(sel[i]);
            Rebuild();
            status.Text = "已删除 " + sel.Count + " 页（只影响当前列表，原 PDF 不动）";
        }

        void Rotate()
        {
            List<int> sel = Selected();
            if (sel.Count == 0) { status.Text = "先点选要旋转的页面"; return; }
            for (int i = 0; i < sel.Count; i++) pages[sel[i]].Rot = (pages[sel[i]].Rot + 90) % 360;
            Rebuild();
            status.Text = "已旋转 " + sel.Count + " 页 90°";
        }

        void SaveAs()
        {
            if (busy || loading) return;
            if (!PdfPagesCore.QpdfReady) { status.Text = "先下载 qpdf 组件"; return; }
            if (pages.Count == 0) { status.Text = "先打开 PDF"; return; }
            List<int> sel = Selected();
            List<int> use = sel.Count > 0 ? sel : AllIndices();
            string outFile = EnhanceUi.PickSave(this, "PDF|*.pdf", Path.GetFileNameWithoutExtension(path.Text) + "_页面管理.pdf");
            if (outFile.Length == 0) return;
            List<int> srcPages = new List<int>();
            List<int> rots = new List<int>();
            for (int i = 0; i < use.Count; i++)
            {
                srcPages.Add(pages[use[i]].Source);
                rots.Add(pages[use[i]].Rot);
            }
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在生成新 PDF…";
            string err = PdfPagesCore.Save(path.Text.Trim(), outFile, srcPages, rots);
            busy = false;
            if (err.Length > 0) { status.ForeColor = EnhanceUi.RED; status.Text = "保存失败：" + err; }
            else
            {
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "已保存：" + outFile + "（" + srcPages.Count + " 页）";
                if (MessageBox.Show(this, "新 PDF 已生成，打开所在文件夹？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    EnhanceRuntime.SelectInExplorer(outFile);
            }
        }

        List<int> AllIndices()
        {
            List<int> r = new List<int>();
            for (int i = 0; i < pages.Count; i++) r.Add(i);
            return r;
        }

        void Split()
        {
            if (busy || loading) return;
            if (!PdfPagesCore.QpdfReady) { status.Text = "先下载 qpdf 组件"; return; }
            List<int> sel = Selected();
            List<int> use = sel.Count > 0 ? sel : AllIndices();
            if (use.Count == 0) { status.Text = "先打开 PDF"; return; }
            string dir = EnhanceUi.PickFolder(this, "选择拆分输出目录");
            if (dir.Length == 0) return;
            string src = path.Text.Trim();
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在拆分…";
            Thread t = new Thread(delegate ()
            {
                int ok = 0; string last = "";
                for (int i = 0; i < use.Count; i++)
                {
                    List<int> one = new List<int>();
                    one.Add(pages[use[i]].Source);
                    List<int> zero = new List<int>();
                    zero.Add(0);
                    string o = Path.Combine(dir, Path.GetFileNameWithoutExtension(src) + "_页" + (i + 1).ToString("000") + ".pdf");
                    string err = PdfPagesCore.Save(src, o, one, zero);
                    if (err.Length == 0) ok++; else last = err;
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        status.ForeColor = ok > 0 ? EnhanceUi.GREEN : EnhanceUi.RED;
                        status.Text = ok > 0 ? "拆分完成：" + ok + " 个 PDF → " + dir : "拆分失败：" + last;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Compress()
        {
            if (busy || loading) return;
            if (!PdfPagesCore.QpdfReady) { status.Text = "先下载 qpdf 组件"; return; }
            string src = path.Text.Trim();
            if (!File.Exists(src)) { status.Text = "先打开 PDF"; return; }
            string outFile = EnhanceUi.PickSave(this, "PDF|*.pdf", Path.GetFileNameWithoutExtension(src) + "_压缩.pdf");
            if (outFile.Length == 0) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在压缩…";
            string err = PdfPagesCore.Compress(src, outFile);
            busy = false;
            if (err.Length > 0) { status.ForeColor = EnhanceUi.RED; status.Text = "压缩失败：" + err; }
            else
            {
                long a = new FileInfo(src).Length, b = 0;
                try { b = new FileInfo(outFile).Length; } catch { }
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "压缩完成：" + outFile + "（" + EnhanceRuntime.Human(a) + " → " + EnhanceRuntime.Human(b) + "）";
            }
        }

        void DownloadQpdf()
        {
            if (busy || loading) return;
            if (PdfPagesCore.QpdfReady) { RefreshQ(); return; }
            if (MessageBox.Show(this, "下载 qpdf " + EnhanceRuntime.QPDF_VER + " Windows 组件？\r\n约 28 MB，用于页面另存、拆分和压缩。", "下载组件",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 qpdf…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadQpdf(delegate (long got, long totalBytes)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (totalBytes > 0) status.Text = "下载 qpdf " + (got * 100 / totalBytes) + "% · " + EnhanceRuntime.Human(got);
                        });
                    }
                    catch { }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        status.ForeColor = ok ? EnhanceUi.GREEN : EnhanceUi.RED;
                        status.Text = ok ? "qpdf 已安装" : "qpdf 下载失败：" + err;
                        RefreshQ();
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
