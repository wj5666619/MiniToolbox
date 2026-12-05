using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace ShutdownTool
{
    static class PdfCore
    {
        public static string Quote(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }

        public static bool QpdfReady { get { return EnhanceRuntime.Qpdf().Length > 0; } }

        public static string QpdfRun(string args)
        {
            int code = -1;
            string log = EnhanceRuntime.Run(EnhanceRuntime.Qpdf(), args, 120000, out code);
            if (code != 0) return "qpdf 退出码 " + code + "\n" + EnhanceRuntime.Tail(log, 1200);
            return "";
        }

        public static string Merge(List<string> files, string outFile)
        {
            if (files == null || files.Count < 2) return "至少选两个 PDF";
            string q = EnhanceRuntime.Qpdf();
            if (q.Length == 0) return "缺少 qpdf 组件";
            StringBuilder sb = new StringBuilder();
            sb.Append("--empty --pages ");
            for (int i = 0; i < files.Count; i++)
            {
                sb.Append(Quote(files[i]));
                sb.Append(" 1-z ");
            }
            sb.Append("-- ");
            sb.Append(Quote(outFile));
            return QpdfRun(sb.ToString());
        }

        public static string Split(string file, string outDir)
        {
            if (EnhanceRuntime.Qpdf().Length == 0) return "缺少 qpdf 组件";
            try { Directory.CreateDirectory(outDir); } catch { }
            string pattern = Path.Combine(outDir, Path.GetFileNameWithoutExtension(file) + "_页.pdf");
            return QpdfRun("--split-pages " + Quote(file) + " " + Quote(pattern));
        }

        public static string Rotate(string file, string outFile)
        {
            if (EnhanceRuntime.Qpdf().Length == 0) return "缺少 qpdf 组件";
            return QpdfRun("--rotate=+90 -- " + Quote(file) + " " + Quote(outFile));
        }

        public static string Encrypt(string file, string outFile, string userPw, string ownerPw)
        {
            if (EnhanceRuntime.Qpdf().Length == 0) return "缺少 qpdf 组件";
            return QpdfRun("--encrypt " + Quote(userPw) + " " + Quote(ownerPw) + " 256 -- " + Quote(file) + " " + Quote(outFile));
        }

        public static string Decrypt(string file, string outFile, string pw)
        {
            if (EnhanceRuntime.Qpdf().Length == 0) return "缺少 qpdf 组件";
            return QpdfRun("--password=" + Quote(pw) + " --decrypt " + Quote(file) + " " + Quote(outFile));
        }

        public static int PageCount(string file)
        {
            string q = EnhanceRuntime.Qpdf();
            if (q.Length > 0)
            {
                int code = -1;
                string log = EnhanceRuntime.Run(q, "--show-npages " + Quote(file), 30000, out code);
                int n = 0;
                if (code == 0 && int.TryParse((log ?? "").Trim(), out n) && n > 0) return n;
            }
            try
            {
                StorageFile sf = StorageFile.GetFileFromPathAsync(file).AsTask().Result;
                PdfDocument doc = PdfDocument.LoadFromFileAsync(sf).AsTask().Result;
                return (int)doc.PageCount;
            }
            catch { return 0; }
        }

        /// <summary>把每页渲染成图再用系统 OCR 取字；不依赖第三方 PDF 文本库。</summary>
        public static string ExtractText(string file, Action<int, int, string> progress, out string err)
        {
            err = "";
            StringBuilder all = new StringBuilder();
            PdfDocument doc = null;
            try
            {
                StorageFile sf = StorageFile.GetFileFromPathAsync(file).AsTask().Result;
                doc = PdfDocument.LoadFromFileAsync(sf).AsTask().Result;
                uint count = doc.PageCount;
                for (uint i = 0; i < count; i++)
                {
                    if (progress != null) progress((int)i + 1, (int)count, "正在识别第 " + (i + 1) + " / " + count + " 页");
                    PdfPage page = null;
                    InMemoryRandomAccessStream stream = null;
                    try
                    {
                        page = doc.GetPage(i);
                        PdfPageRenderOptions opt = new PdfPageRenderOptions();
                        opt.DestinationWidth = 1800;
                        stream = new InMemoryRandomAccessStream();
                        page.RenderToStreamAsync(stream, opt).AsTask().Wait();
                        stream.Seek(0);
                        byte[] bytes;
                        using (MemoryStream ms = new MemoryStream())
                        {
                            stream.AsStreamForRead().CopyTo(ms);
                            bytes = ms.ToArray();
                        }
                        using (MemoryStream ms2 = new MemoryStream(bytes))
                        using (Bitmap bmp = new Bitmap(ms2))
                        {
                            string pageErr = "";
                            string txt = OcrCore.RecognizeBitmap(bmp, "zh-Hans", out pageErr);
                            if (pageErr.Length > 0 && txt.Length == 0) txt = "（第 " + (i + 1) + " 页识别失败：" + pageErr + "）";
                            all.AppendLine("========== 第 " + (i + 1) + " 页 ==========");
                            all.AppendLine(txt);
                            all.AppendLine();
                        }
                    }
                    catch (Exception ex)
                    {
                        all.AppendLine("========== 第 " + (i + 1) + " 页 ==========");
                        all.AppendLine("（渲染失败：" + ex.Message + "）");
                        all.AppendLine();
                    }
                    finally
                    {
                        try { if (stream != null) stream.Dispose(); } catch { }
                        try { if (page != null) page.Dispose(); } catch { }
                        EnhanceRuntime.TrimQuiet();
                    }
                }
                return all.ToString();
            }
            catch (Exception ex) { err = ex.Message; return all.ToString(); }
            finally { }
        }
    }

    /// <summary>纯托管图片 → PDF（JPEG 直嵌，不引入 PDF 库）。</summary>
    static class PdfImageWriter
    {
        public static string Write(List<string> images, string outFile)
        {
            if (images == null || images.Count == 0) return "没有图片";
            try
            {
                List<byte[]> jpegs = new List<byte[]>();
                List<int> ws = new List<int>();
                List<int> hs = new List<int>();
                for (int i = 0; i < images.Count; i++)
                {
                    using (Image src = ImgQrCore.LoadUnlocked(images[i]))
                    {
                        int w = src.Width, h = src.Height;
                        if (w < 1 || h < 1) continue;
                        using (Bitmap b = new Bitmap(w, h, PixelFormat.Format24bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(b))
                            {
                                g.Clear(Color.White);
                                g.DrawImage(src, 0, 0, w, h);
                            }
                            jpegs.Add(EncodeJpeg(b, 88));
                            ws.Add(w); hs.Add(h);
                        }
                    }
                    if ((i + 1) % 20 == 0) EnhanceRuntime.TrimQuiet();
                }
                if (jpegs.Count == 0) return "没有可用的图片";

                using (FileStream fs = new FileStream(outFile, FileMode.Create, FileAccess.Write))
                using (MemoryStream ms = new MemoryStream())
                {
                    List<long> offs = new List<long>();
                    int n = jpegs.Count;
                    int total = 2 + n * 3;
                    WriteAscii(ms, "%PDF-1.4\n");
                    long o;
                    o = ms.Position; offs.Add(o);
                    WriteAscii(ms, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

                    o = ms.Position; offs.Add(o);
                    WriteAscii(ms, "2 0 obj\n<< /Type /Pages /Count " + n + " /Kids [");
                    for (int i = 0; i < n; i++) WriteAscii(ms, ((3 + i * 3) + " 0 R "));
                    WriteAscii(ms, "] >>\nendobj\n");

                    for (int i = 0; i < n; i++)
                    {
                        int pageId = 3 + i * 3, contentId = 4 + i * 3, imgId = 5 + i * 3;
                        int w = ws[i], h = hs[i];
                        o = ms.Position; offs.Add(o);
                        WriteAscii(ms, pageId + " 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + w + " " + h +
                            "] /Resources << /XObject << /Im" + i + " " + imgId + " 0 R >> >> /Contents " + contentId + " 0 R >>\nendobj\n");

                        string content = "q\n" + w + " 0 0 " + h + " 0 0 cm\n/Im" + i + " Do\nQ\n";
                        byte[] cb = Encoding.ASCII.GetBytes(content);
                        o = ms.Position; offs.Add(o);
                        WriteAscii(ms, contentId + " 0 obj\n<< /Length " + cb.Length + " >>\nstream\n");
                        ms.Write(cb, 0, cb.Length);
                        WriteAscii(ms, "endstream\nendobj\n");

                        o = ms.Position; offs.Add(o);
                        WriteAscii(ms, imgId + " 0 obj\n<< /Type /XObject /Subtype /Image /Width " + w + " /Height " + h +
                            " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpegs[i].Length + " >>\nstream\n");
                        ms.Write(jpegs[i], 0, jpegs[i].Length);
                        WriteAscii(ms, "\nendstream\nendobj\n");
                    }

                    long xref = ms.Position;
                    WriteAscii(ms, "xref\n0 " + (total + 1) + "\n0000000000 65535 f \n");
                    for (int i = 0; i < offs.Count; i++)
                        WriteAscii(ms, offs[i].ToString("0000000000") + " 00000 n \n");
                    WriteAscii(ms, "trailer\n<< /Size " + (total + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
                    ms.Position = 0;
                    ms.CopyTo(fs);
                }
                return "";
            }
            catch (Exception ex) { return ex.Message; }
        }

        static void WriteAscii(Stream s, string text)
        {
            byte[] b = Encoding.ASCII.GetBytes(text);
            s.Write(b, 0, b.Length);
        }

        static byte[] EncodeJpeg(Image img, long quality)
        {
            ImageCodecInfo codec = null;
            ImageCodecInfo[] all = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < all.Length; i++)
                if (all[i].FormatID == ImageFormat.Jpeg.Guid) { codec = all[i]; break; }
            if (codec == null) throw new Exception("找不到 JPEG 编码器");
            EncoderParameters ps = new EncoderParameters(1);
            ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            using (MemoryStream ms = new MemoryStream())
            {
                img.Save(ms, codec, ps);
                return ms.ToArray();
            }
        }
    }

    class PdfForm : Form
    {
        ListBox files;
        TextBox log;
        Label qstatus;
        Label status;
        volatile bool busy;

        public PdfForm()
        {
            Text = "PDF 工具箱 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 690);
            MinimumSize = new Size(1000, 690);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "PDF 工具箱", "合并 · 拆分 · 旋转 · 加密 / 解密 · 提取文字 · 图片转 PDF");

            files = new ListBox();
            files.Location = new Point(24, 118);
            files.Size = new Size(480, 316);
            files.BackColor = EnhanceUi.INPUT;
            files.ForeColor = EnhanceUi.TEXT;
            files.BorderStyle = BorderStyle.FixedSingle;
            files.Font = new Font("Microsoft YaHei UI", 9F);
            files.SelectionMode = SelectionMode.MultiExtended;
            files.AllowDrop = true;
            Controls.Add(files);

            Button add = EnhanceUi.Btn("添加 PDF", EnhanceUi.BLUE, 24, 446, 104, 32);
            add.Click += delegate { AddFiles(); };
            Controls.Add(add);

            Button rm = EnhanceUi.Btn("移除", UiKit.A(148, 163, 184), 136, 446, 82, 32);
            rm.Click += delegate
            {
                if (busy) return;
                while (files.SelectedIndices.Count > 0) files.Items.RemoveAt(files.SelectedIndices[0]);
            };
            Controls.Add(rm);

            Button cl = EnhanceUi.Btn("清空", UiKit.A(71, 85, 105), 226, 446, 82, 32);
            cl.Click += delegate { if (!busy) files.Items.Clear(); };
            Controls.Add(cl);

            Button img2pdf = EnhanceUi.Btn("图片转 PDF", UiKit.A(167, 139, 250), 316, 446, 118, 32);
            img2pdf.Click += delegate { ImageToPdf(); };
            Controls.Add(img2pdf);

            Label q = EnhanceUi.Note("外部组件：qpdf（合并/拆分/旋转/加密用，首次点右侧下载）", 24, 492, 480, 20);
            Controls.Add(q);

            qstatus = EnhanceUi.Note("", 24, 512, 330, 20);
            Controls.Add(qstatus);

            Button dl = EnhanceUi.Btn("下载 qpdf", UiKit.A(56, 189, 248), 360, 506, 116, 30);
            dl.Click += delegate { DownloadQpdf(); };
            Controls.Add(dl);

            int bx = 536, by = 118, bw = 210, bh = 46, gap = 10;
            Button merge = EnhanceUi.Btn("合并 PDF", EnhanceUi.GREEN, bx, by, bw, bh);
            merge.Click += delegate { Merge(); };
            Controls.Add(merge);

            Button split = EnhanceUi.Btn("拆分（每页一个）", UiKit.A(45, 212, 191), bx + bw + gap, by, bw, bh);
            split.Click += delegate { Split(); };
            Controls.Add(split);

            Button rot = EnhanceUi.Btn("全部旋转 90°", UiKit.A(56, 189, 248), bx, by + bh + gap, bw, bh);
            rot.Click += delegate { Rotate(); };
            Controls.Add(rot);

            Button enc = EnhanceUi.Btn("加密（设密码）", UiKit.A(250, 190, 90), bx + bw + gap, by + bh + gap, bw, bh);
            enc.Click += delegate { Encrypt(); };
            Controls.Add(enc);

            Button dec = EnhanceUi.Btn("解密（去密码）", UiKit.A(148, 163, 184), bx, by + (bh + gap) * 2, bw, bh);
            dec.Click += delegate { Decrypt(); };
            Controls.Add(dec);

            Button txt = EnhanceUi.Btn("提取文字（OCR）", UiKit.A(167, 139, 250), bx + bw + gap, by + (bh + gap) * 2, bw, bh);
            txt.Click += delegate { ExtractText(); };
            Controls.Add(txt);

            Button pages = EnhanceUi.Btn("查看页数", UiKit.A(71, 85, 105), bx, by + (bh + gap) * 3, bw, bh);
            pages.Click += delegate { ShowPages(); };
            Controls.Add(pages);

            Button pageMgr = EnhanceUi.Btn("页面管理", UiKit.A(45, 212, 191), bx + bw + gap, by + (bh + gap) * 3, bw, bh);
            pageMgr.Click += delegate
            {
                List<string> fs = Selected();
                using (PdfPagesForm pf = new PdfPagesForm(fs.Count > 0 ? fs[0] : "")) pf.ShowDialog(this);
            };
            Controls.Add(pageMgr);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 856, 646, 120, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            log = EnhanceUi.Multi(24, 548, 826, 88);
            log.ReadOnly = true;
            log.Font = new Font("Consolas", 9F);
            Controls.Add(log);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 646);
            status.Size = new Size(820, 20);

            files.DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            files.DragDrop += delegate (object s, DragEventArgs e)
            {
                try
                {
                    string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (fs != null) foreach (string p in fs) if (p.ToLowerInvariant().EndsWith(".pdf")) AddOne(p);
                }
                catch { }
            };
        }

        void AddFiles()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "PDF|*.pdf|所有文件|*.*";
                d.Multiselect = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                foreach (string p in d.FileNames) AddOne(p);
            }
        }

        void AddOne(string p)
        {
            for (int i = 0; i < files.Items.Count; i++)
                if (string.Equals(Convert.ToString(files.Items[i]), p, StringComparison.OrdinalIgnoreCase)) return;
            files.Items.Add(p);
        }

        List<string> Selected()
        {
            List<string> r = new List<string>();
            for (int i = 0; i < files.Items.Count; i++) r.Add(Convert.ToString(files.Items[i]));
            return r;
        }

        void RefreshQ()
        {
            bool ok = PdfCore.QpdfReady;
            qstatus.Text = ok ? "qpdf 已就绪 · " + EnhanceRuntime.Qpdf() : "qpdf 未安装（只有合并/拆分/旋转/加密需要）";
            qstatus.ForeColor = ok ? EnhanceUi.GREEN : EnhanceUi.WARN;
        }

        void SetBusy(bool b, string msg)
        {
            busy = b;
            status.ForeColor = b ? EnhanceUi.WARN : EnhanceUi.SUB;
            status.Text = msg;
        }

        void AppendLog(string s)
        {
            if (s == null) return;
            log.Text = log.Text.Length == 0 ? s : log.Text + "\r\n" + s;
            log.SelectionStart = log.Text.Length;
            log.ScrollToCaret();
        }

        void DownloadQpdf()
        {
            if (busy) return;
            if (PdfCore.QpdfReady) { RefreshQ(); return; }
            if (MessageBox.Show(this, "下载 qpdf " + EnhanceRuntime.QPDF_VER + " Windows 组件？\r\n约 28 MB，下载后只保留 bin 目录，用于合并、拆分、旋转和加密。",
                "下载组件", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            SetBusy(true, "正在下载 qpdf…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadQpdf(delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (total > 0) status.Text = "下载 qpdf " + (got * 100 / total) + "% · " + EnhanceRuntime.Human(got) + " / " + EnhanceRuntime.Human(total);
                        });
                    }
                    catch { }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        SetBusy(false, ok ? "qpdf 已安装" : "qpdf 下载失败：" + err);
                        AppendLog(ok ? "qpdf 安装完成" : "qpdf 下载失败：" + err);
                        RefreshQ();
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Merge()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count < 2) { SetBusy(false, "至少添加两个 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "先下载 qpdf 组件"); return; }
            string outFile = EnhanceUi.PickSave(this, "PDF|*.pdf", "合并_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".pdf");
            if (outFile.Length == 0) return;
            RunJob("正在合并…", delegate
            {
                string err = PdfCore.Merge(fs, outFile);
                if (err.Length > 0) return "合并失败：" + err;
                return "合并完成：" + outFile + "（" + EnhanceRuntime.Human(new FileInfo(outFile).Length) + "，共 " + PdfCore.PageCount(outFile) + " 页）";
            });
        }

        void Split()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count == 0) { SetBusy(false, "先添加 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "先下载 qpdf 组件"); return; }
            string dir = EnhanceUi.PickFolder(this, "选择拆分输出目录");
            if (dir.Length == 0) return;
            RunJob("正在拆分…", delegate
            {
                StringBuilder sb = new StringBuilder();
                foreach (string f in fs)
                {
                    string sub = Path.Combine(dir, Path.GetFileNameWithoutExtension(f) + "_拆分");
                    string err = PdfCore.Split(f, sub);
                    if (err.Length > 0) sb.AppendLine(Path.GetFileName(f) + "：" + err);
                    else sb.AppendLine(Path.GetFileName(f) + " → " + sub);
                }
                return "拆分完成\r\n" + sb.ToString();
            });
        }

        void Rotate()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count == 0) { SetBusy(false, "先添加 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "先下载 qpdf 组件"); return; }
            RunJob("正在旋转…", delegate
            {
                StringBuilder sb = new StringBuilder();
                foreach (string f in fs)
                {
                    string o = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + "_旋转.pdf");
                    string err = PdfCore.Rotate(f, o);
                    if (err.Length > 0) sb.AppendLine(Path.GetFileName(f) + "：" + err);
                    else sb.AppendLine(Path.GetFileName(f) + " → " + o);
                }
                return "旋转完成\r\n" + sb.ToString();
            });
        }

        void Encrypt()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count == 0) { SetBusy(false, "先添加 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "先下载 qpdf 组件"); return; }
            string pw = AskPassword("设置打开密码（用户密码）");
            if (pw.Length == 0) return;
            RunJob("正在加密…", delegate
            {
                StringBuilder sb = new StringBuilder();
                foreach (string f in fs)
                {
                    string o = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + "_加密.pdf");
                    string err = PdfCore.Encrypt(f, o, pw, pw);
                    if (err.Length > 0) sb.AppendLine(Path.GetFileName(f) + "：" + err);
                    else sb.AppendLine(Path.GetFileName(f) + " → " + o);
                }
                return "加密完成\r\n" + sb.ToString();
            });
        }

        void Decrypt()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count == 0) { SetBusy(false, "先添加 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "先下载 qpdf 组件"); return; }
            string pw = AskPassword("输入原 PDF 的打开密码");
            if (pw.Length == 0) return;
            RunJob("正在解密…", delegate
            {
                StringBuilder sb = new StringBuilder();
                foreach (string f in fs)
                {
                    string o = Path.Combine(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + "_解密.pdf");
                    string err = PdfCore.Decrypt(f, o, pw);
                    if (err.Length > 0) sb.AppendLine(Path.GetFileName(f) + "：" + err);
                    else sb.AppendLine(Path.GetFileName(f) + " → " + o);
                }
                return "解密完成\r\n" + sb.ToString();
            });
        }

        void ExtractText()
        {
            if (busy) return;
            List<string> fs = Selected();
            if (fs.Count != 1) { SetBusy(false, "提取文字时只选一个 PDF"); return; }
            string f = fs[0];
            string o = EnhanceUi.PickSave(this, "文本|*.txt", Path.GetFileNameWithoutExtension(f) + "_文字.txt");
            if (o.Length == 0) return;
            if (busy) return;
            busy = true;
            SetBusy(true, "正在渲染并识别…");
            Thread t = new Thread(delegate ()
            {
                string err = "";
                string text = PdfCore.ExtractText(f, delegate (int page, int total, string msg)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate { status.Text = msg; });
                    }
                    catch { }
                }, out err);
                try
                {
                    if (text.Length > 0)
                    {
                        try { File.WriteAllText(o, text, new UTF8Encoding(false)); }
                        catch (Exception ex) { err = "写文件失败：" + ex.Message; }
                    }
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        if (err.Length > 0 && text.Length == 0) SetBusy(false, "提取失败：" + err);
                        else
                        {
                            SetBusy(false, "提取完成：" + o);
                            AppendLog("文字已保存：" + o + "（" + text.Length + " 字符）");
                        }
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void ShowPages()
        {
            List<string> fs = Selected();
            if (fs.Count == 0) { SetBusy(false, "先添加 PDF"); return; }
            if (!PdfCore.QpdfReady) { SetBusy(false, "查看页数需要 qpdf 组件"); return; }
            StringBuilder sb = new StringBuilder();
            foreach (string f in fs) sb.AppendLine(Path.GetFileName(f) + "：" + PdfCore.PageCount(f) + " 页");
            AppendLog(sb.ToString());
            SetBusy(false, "页数已读取");
        }

        void ImageToPdf()
        {
            if (busy) return;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "图片|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*";
                d.Multiselect = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string outFile = EnhanceUi.PickSave(this, "PDF|*.pdf", "图片合成_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".pdf");
                if (outFile.Length == 0) return;
                List<string> list = new List<string>(d.FileNames);
                RunJob("正在生成 PDF…", delegate
                {
                    string err = PdfImageWriter.Write(list, outFile);
                    if (err.Length > 0) return "生成失败：" + err;
                    return "已生成：" + outFile + "（" + list.Count + " 张，" + EnhanceRuntime.Human(new FileInfo(outFile).Length) + "）";
                });
            }
        }

        delegate string Job();

        void RunJob(string startMsg, Job job)
        {
            if (busy) return;
            busy = true;
            SetBusy(true, startMsg);
            Thread t = new Thread(delegate ()
            {
                string msg = "";
                try { msg = job(); }
                catch (Exception ex) { msg = "执行失败：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        SetBusy(false, msg.Length > 0 ? msg.Split('\n')[0] : "完成");
                        AppendLog(msg);
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        string AskPassword(string caption)
        {
            Form f = new Form();
            f.Text = caption;
            f.BackColor = EnhanceUi.BG;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(380, 150);
            f.MinimumSize = new Size(380, 150);
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.ShowIcon = false;
            f.Font = new Font("Microsoft YaHei UI", 9F);
            Label l = EnhanceUi.Note(caption, 20, 20, 340, 20);
            f.Controls.Add(l);
            TextBox tb = EnhanceUi.Box(20, 48, 340, 28);
            tb.UseSystemPasswordChar = true;
            f.Controls.Add(tb);
            Button ok = EnhanceUi.Btn("确定", EnhanceUi.BLUE, 180, 94, 84, 32);
            ok.DialogResult = DialogResult.OK;
            f.Controls.Add(ok);
            Button cancel = EnhanceUi.Btn("取消", UiKit.A(71, 85, 105), 276, 94, 84, 32);
            cancel.DialogResult = DialogResult.Cancel;
            f.Controls.Add(cancel);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            string r = f.ShowDialog(this) == DialogResult.OK ? tb.Text : "";
            f.Dispose();
            return r;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefreshQ();
        }
    }
}
