using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace ShutdownTool
{
    static class OcrCore
    {
        /// <summary>用系统自带 Windows.Media.Ocr 识别；不额外分发语言包，离线可用。</summary>
        public static string Recognize(string path, string langTag, out string err)
        {
            err = "";
            try
            {
                if (!File.Exists(path)) { err = "图片不存在"; return ""; }
                using (Image src = ImgQrCore.LoadUnlocked(path))
                {
                    if (src == null) { err = "无法解码图片"; return ""; }
                    using (Bitmap b = Prepare(src)) return RecognizeBitmap(b, langTag, out err);
                }
            }
            catch (Exception ex) { err = ex.Message; return ""; }
        }

        public static string RecognizeBitmap(Bitmap bmp, string langTag, out string err)
        {
            err = "";
            SoftwareBitmap sb = null;
            try
            {
                if (bmp == null) { err = "空图片"; return ""; }
                using (Bitmap b = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        g.Clear(Color.White);
                        g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height);
                    }
                    BitmapData bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    byte[] buf = new byte[bd.Stride * b.Height];
                    try { Marshal.Copy(bd.Scan0, buf, 0, buf.Length); }
                    finally { b.UnlockBits(bd); }
                    sb = SoftwareBitmap.CreateCopyFromBuffer(buf.AsBuffer(), BitmapPixelFormat.Bgra8, b.Width, b.Height, BitmapAlphaMode.Premultiplied);

                    OcrEngine eng = null;
                    try
                    {
                        if (!string.IsNullOrEmpty(langTag))
                            eng = OcrEngine.TryCreateFromLanguage(new Language(langTag));
                    }
                    catch (Exception dg) { Diag.Swallow("OcrCore.lang", dg); }
                    if (eng == null) eng = OcrEngine.TryCreateFromUserProfileLanguages();
                    if (eng == null)
                    {
                        err = Lang.T("系统未安装可用的 OCR 语言包。Windows 10/11：设置 → 时间和语言 → 语言和区域 → 添加语言，勾选「光学字符识别」。",
                            "No OCR language pack. Windows 10/11: Settings → Time & Language → Language & Region → Add a language with Optical character recognition.");
                        return "";
                    }

                    IAsyncOperation<OcrResult> op = eng.RecognizeAsync(sb);
                    DateTime t0 = DateTime.Now;
                    while (op.Status == AsyncStatus.Started)
                    {
                        Thread.Sleep(15);
                        if ((DateTime.Now - t0).TotalSeconds > 60)
                        {
                            err = "识别超时";
                            return "";
                        }
                    }
                    if (op.Status != AsyncStatus.Completed) { err = "识别失败：" + op.Status; return ""; }
                    OcrResult r = op.GetResults();
                    string text = r == null ? "" : r.Text;
                    return Clean(text);
                }
            }
            catch (Exception ex) { err = ex.Message; return ""; }
            finally
            {
                try { if (sb != null) sb.Dispose(); } catch { }
            }
        }

        static Bitmap Prepare(Image src)
        {
            int w = src.Width, h = src.Height;
            int max = Math.Max(w, h);
            float k = 1f;
            if (max < 1400) k = 2f;
            else if (max < 2400) k = 1.35f;
            if (max * k > 5000) k = 5000f / max;
            int nw = Math.Max(1, (int)(w * k));
            int nh = Math.Max(1, (int)(h * k));
            Bitmap b = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(src, 0, 0, nw, nh);
            }
            return b;
        }

        /// <summary>OCR 会在汉字之间插空格；这里按中文排版习惯收掉，不改动英文单词。</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r\n", "\n").Replace('\r', '\n');
            s = Regex.Replace(s, "(?<=[\u3400-\u9fff\u3000-\u303f])[ \t]+(?=[\u3400-\u9fff\u3000-\u303f])", "");
            s = Regex.Replace(s, "(?<=[\u3400-\u9fff])[ \t]+(?=[A-Za-z0-9])", " ");
            s = Regex.Replace(s, "[ \t]{2,}", " ");
            s = Regex.Replace(s, "\n{3,}", "\n\n");
            return s.Trim();
        }
    }

    class OcrForm : Form
    {
        TextBox path;
        PictureBox preview;
        TextBox output;
        ComboBox lang;
        Label status;
        Image previewImg;
        volatile bool busy;

        public OcrForm()
        {
            Text = "OCR 取字 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(940, 650);
            MinimumSize = new Size(940, 650);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "OCR 取字", "系统离线 OCR · 中文 / 英文 · 截图、图片、拖拽都能识别");

            path = EnhanceUi.Box(24, 92, 544, 28);
            path.Text = "选择图片，或直接把图片拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button pick = EnhanceUi.Btn("选择图片", EnhanceUi.BLUE, 578, 90, 84, 32);
            pick.Click += delegate { PickImage(); };
            Controls.Add(pick);

            Button clip = EnhanceUi.Btn("粘贴截图", EnhanceUi.CYAN, 668, 90, 84, 32);
            clip.Click += delegate { PasteImage(); };
            Controls.Add(clip);

            Button region = EnhanceUi.Btn("框选截图", UiKit.A(167, 139, 250), 758, 90, 84, 32);
            region.Click += delegate { CaptureRegion(); };
            Controls.Add(region);

            Button shot = EnhanceUi.Btn("截全屏", UiKit.A(96, 165, 250), 848, 90, 84, 32);
            shot.Click += delegate { CaptureScreen(); };
            Controls.Add(shot);

            preview = new PictureBox();
            preview.Location = new Point(24, 130);
            preview.Size = new Size(360, 360);
            preview.BackColor = UiKit.A(22, 27, 35);
            preview.SizeMode = PictureBoxSizeMode.Zoom;
            preview.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(preview);

            output = EnhanceUi.Multi(396, 130, 520, 360);
            output.Font = new Font("Microsoft YaHei UI", 10.5F);
            Controls.Add(output);

            Label lc = EnhanceUi.Note("语言", 24, 506, 40, 20);
            Controls.Add(lc);
            lang = V71Ui.Combo(new string[] { "中文（简体）", "英文", "跟随系统" }, 62, 502, 170);
            Controls.Add(lang);

            Label tip = EnhanceUi.Note("识别结果可编辑；Ctrl+A 全选。图片不上传，全部在本机处理。", 246, 506, 420, 20);
            Controls.Add(tip);

            Button run = EnhanceUi.Btn("开始识别", EnhanceUi.GREEN, 396, 542, 112, 34);
            run.Click += delegate { Run(); };
            Controls.Add(run);

            Button copy = EnhanceUi.Btn("复制结果", UiKit.A(56, 189, 248), 516, 542, 104, 34);
            copy.Click += delegate
            {
                if (output.Text.Length > 0)
                {
                    try { Clipboard.SetText(output.Text); status.Text = "已复制 " + output.Text.Length + " 个字符"; }
                    catch (Exception ex) { status.Text = "复制失败：" + ex.Message; }
                }
            };
            Controls.Add(copy);

            Button save = EnhanceUi.Btn("保存 TXT", UiKit.A(148, 163, 184), 628, 542, 100, 34);
            save.Click += delegate { SaveText(); };
            Controls.Add(save);

            Button clear = EnhanceUi.Btn("清空", UiKit.A(71, 85, 105), 736, 542, 80, 34);
            clear.Click += delegate { output.Text = ""; status.Text = "已清空"; };
            Controls.Add(clear);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 844, 598, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 606);
            status.Size = new Size(800, 20);

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                try
                {
                    string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (fs != null && fs.Length > 0) LoadImage(fs[0]);
                }
                catch { }
            };
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        void PickImage()
        {
            string p = EnhanceUi.PickOpen(this, "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|所有文件|*.*");
            if (p.Length > 0) LoadImage(p);
        }

        void LoadImage(string p)
        {
            if (string.IsNullOrEmpty(p) || !File.Exists(p)) return;
            try
            {
                if (previewImg != null) { preview.Image = null; previewImg.Dispose(); previewImg = null; }
                using (Image im = ImgQrCore.LoadUnlocked(p))
                {
                    previewImg = new Bitmap(im.Width, im.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(previewImg)) g.DrawImage(im, 0, 0, im.Width, im.Height);
                }
                preview.Image = previewImg;
                path.Text = p;
                path.ForeColor = EnhanceUi.TEXT;
                status.Text = "已载入 " + Path.GetFileName(p) + " · " + previewImg.Width + "×" + previewImg.Height;
                output.Text = "";
            }
            catch (Exception ex) { status.Text = "载入失败：" + ex.Message; }
        }

        void PasteImage()
        {
            try
            {
                if (!Clipboard.ContainsImage()) { status.Text = "剪贴板里没有图片"; return; }
                using (Image im = Clipboard.GetImage())
                {
                    if (im == null) { status.Text = "剪贴板图片读取失败"; return; }
                    string p = Path.Combine(Path.GetTempPath(), "mtb_ocr_" + DateTime.Now.Ticks + ".png");
                    using (Bitmap b = new Bitmap(im.Width, im.Height, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(b)) g.DrawImage(im, 0, 0, im.Width, im.Height);
                        b.Save(p, ImageFormat.Png);
                    }
                    LoadImage(p);
                }
            }
            catch (Exception ex) { status.Text = "粘贴失败：" + ex.Message; }
        }

        void CaptureScreen()
        {
            try
            {
                Hide();
                Thread.Sleep(280);
                Rectangle rc = Screen.PrimaryScreen.Bounds;
                using (Bitmap b = new Bitmap(rc.Width, rc.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(rc.Location, Point.Empty, rc.Size);
                    string p = Path.Combine(Path.GetTempPath(), "mtb_ocr_shot_" + DateTime.Now.Ticks + ".png");
                    b.Save(p, ImageFormat.Png);
                    Show();
                    Activate();
                    LoadImage(p);
                }
            }
            catch (Exception ex) { Show(); status.Text = "截屏失败：" + ex.Message; }
        }

        void CaptureRegion()
        {
            Rectangle rc = Rectangle.Empty;
            try
            {
                Hide();
                Thread.Sleep(220);
                rc = PickRegion();
                if (rc.Width < 8 || rc.Height < 8)
                {
                    Show();
                    Activate();
                    status.Text = "没有选择区域（拖出一个矩形再松开）";
                    return;
                }
                using (Bitmap b = new Bitmap(rc.Width, rc.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(rc.Location, Point.Empty, rc.Size, CopyPixelOperation.SourceCopy);
                    string p = Path.Combine(Path.GetTempPath(), "mtb_ocr_region_" + DateTime.Now.Ticks + ".png");
                    b.Save(p, ImageFormat.Png);
                    Show();
                    Activate();
                    LoadImage(p);
                }
            }
            catch (Exception ex)
            {
                Show();
                Activate();
                status.Text = "框选截屏失败：" + ex.Message;
            }
        }

        Rectangle PickRegion()
        {
            Rectangle full = Rectangle.Empty;
            foreach (Screen s in Screen.AllScreens) full = Rectangle.Union(full, s.Bounds);
            Form ov = new Form();
            ov.FormBorderStyle = FormBorderStyle.None;
            ov.StartPosition = FormStartPosition.Manual;
            ov.Bounds = full;
            ov.BackColor = Color.Black;
            ov.Opacity = 0.35;
            ov.TopMost = true;
            ov.ShowInTaskbar = false;
            ov.Cursor = Cursors.Cross;
            Rectangle sel = Rectangle.Empty;
            Point p0 = Point.Empty;
            bool drag = false;
            ov.MouseDown += delegate (object s, MouseEventArgs e) { p0 = e.Location; drag = true; };
            ov.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!drag) return;
                sel = new Rectangle(Math.Min(p0.X, e.X), Math.Min(p0.Y, e.Y), Math.Abs(p0.X - e.X), Math.Abs(p0.Y - e.Y));
                ov.Invalidate();
            };
            ov.MouseUp += delegate
            {
                drag = false;
                ov.Close();
            };
            ov.Paint += delegate (object s, PaintEventArgs e)
            {
                if (sel.Width > 0 && sel.Height > 0)
                {
                    using (Pen pen = new Pen(UiKit.A(96, 165, 250), 2)) e.Graphics.DrawRectangle(pen, sel);
                    using (SolidBrush b = new SolidBrush(UiKit.AA(24, 165, 250, 96))) e.Graphics.FillRectangle(b, sel);
                }
            };
            ov.KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) ov.Close(); };
            ov.ShowDialog();
            return sel;
        }

        void Run()
        {
            if (busy) return;
            string p = path.Text.Trim();
            if (!File.Exists(p)) { status.Text = "先选择一张图片"; return; }
            busy = true;
            output.Text = "";
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在识别…";
            string tag = "";
            if (lang.SelectedIndex == 0) tag = "zh-Hans";
            else if (lang.SelectedIndex == 1) tag = "en-US";
            string file = p;
            Thread t = new Thread(delegate ()
            {
                string err = "";
                string text = "";
                try { text = OcrCore.Recognize(file, tag, out err); }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        if (err.Length > 0)
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = "识别失败：" + err;
                            return;
                        }
                        output.Text = text;
                        status.ForeColor = EnhanceUi.GREEN;
                        status.Text = text.Length == 0 ? "没有识别到文字，试试更清晰的图或换语言" : "识别完成 · " + text.Length + " 个字符";
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void SaveText()
        {
            if (output.Text.Length == 0) { status.Text = "没有可保存的文字"; return; }
            string p = EnhanceUi.PickSave(this, "文本|*.txt", "OCR_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            if (p.Length == 0) return;
            try
            {
                File.WriteAllText(p, output.Text, new UTF8Encoding(false));
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "已保存：" + Path.GetFileName(p);
            }
            catch (Exception ex) { status.Text = "保存失败：" + ex.Message; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { if (previewImg != null) { previewImg.Dispose(); previewImg = null; } } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
