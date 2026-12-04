using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 图片元数据清理：JPEG 去 APP1/APP13/COM，PNG 去文本/eXIf/tIME；不二次编码。</summary>
    static class ExifCleanCore
    {
        public class Result
        {
            public string Input = "";
            public string Output = "";
            public int Removed;
            public long Before;
            public long After;
            public string Error = "";
        }

        static int U16(byte[] b, int p) { return (b[p] << 8) | b[p + 1]; }
        static int U32(byte[] b, int p) { return (b[p] << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3]; }

        public static bool Supported(string path)
        {
            string e = Path.GetExtension(path).ToLowerInvariant();
            return e == ".jpg" || e == ".jpeg" || e == ".png";
        }

        static string OutPath(string input, string outDir)
        {
            string name = Path.GetFileNameWithoutExtension(input);
            string ext = Path.GetExtension(input);
            string dir = outDir;
            if (dir == null || dir.Trim().Length == 0) dir = Path.GetDirectoryName(input);
            return Path.Combine(dir, name + "_clean" + ext);
        }

        public static Result Clean(string input, string outDir)
        {
            Result r = new Result(); r.Input = input;
            try
            {
                if (!File.Exists(input)) throw new Exception("文件不存在。");
                string ext = Path.GetExtension(input).ToLowerInvariant();
                if (ext == ".jpg" || ext == ".jpeg") return CleanJpeg(input, outDir);
                if (ext == ".png") return CleanPng(input, outDir);
                throw new Exception("只支持 JPG / JPEG / PNG。");
            }
            catch (Exception ex) { r.Error = ex.Message; return r; }
        }

        static Result CleanJpeg(string input, string outDir)
        {
            Result r = new Result(); r.Input = input;
            byte[] src = File.ReadAllBytes(input);
            r.Before = src.Length;
            if (src.Length < 4 || src[0] != 0xFF || src[1] != 0xD8) throw new Exception("不是有效的 JPEG（缺少 SOI）。");
            MemoryStream ms = new MemoryStream();
            ms.Write(src, 0, 2);
            int pos = 2;
            int removed = 0;
            while (pos < src.Length)
            {
                if (src[pos] != 0xFF)
                {
                    // 熵编码数据不应该在 SOS 前出现；保守起见把剩余内容原样写回。
                    ms.Write(src, pos, src.Length - pos);
                    pos = src.Length;
                    break;
                }
                int start = pos;
                while (pos < src.Length && src[pos] == 0xFF) pos++;
                if (pos >= src.Length) { ms.Write(src, start, src.Length - start); break; }
                byte marker = src[pos++];
                if (marker == 0xD8) { ms.Write(src, start, pos - start); continue; }
                if (marker == 0xD9) { ms.Write(src, start, pos - start); break; }
                if (marker == 0xDA)
                {
                    ms.Write(src, start, pos - start);
                    if (pos < src.Length) ms.Write(src, pos, src.Length - pos);
                    break;
                }
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    ms.Write(src, start, pos - start);
                    continue;
                }
                if (pos + 2 > src.Length) throw new Exception("JPEG 段长度损坏。");
                int len = U16(src, pos);
                if (len < 2 || pos + len > src.Length) throw new Exception("JPEG 段越过文件末尾。");
                bool drop = marker == 0xE1 || marker == 0xED || marker == 0xFE;
                if (drop) removed++;
                else ms.Write(src, start, (pos - start) + len);
                pos += len;
            }
            byte[] dst = ms.ToArray();
            string output = OutPath(input, outDir);
            if (string.Equals(Path.GetFullPath(output), Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase))
                output = Path.Combine(Path.GetDirectoryName(input), Path.GetFileNameWithoutExtension(input) + "_clean" + Path.GetExtension(input));
            File.WriteAllBytes(output, dst);
            r.Output = output; r.After = dst.Length; r.Removed = removed;
            return r;
        }

        static Result CleanPng(string input, string outDir)
        {
            Result r = new Result(); r.Input = input;
            byte[] src = File.ReadAllBytes(input);
            r.Before = src.Length;
            byte[] sig = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (src.Length < 8) throw new Exception("不是有效的 PNG。");
            for (int i = 0; i < 8; i++) if (src[i] != sig[i]) throw new Exception("不是有效的 PNG（签名不符）。");
            MemoryStream ms = new MemoryStream();
            ms.Write(src, 0, 8);
            int pos = 8;
            int removed = 0;
            while (pos + 12 <= src.Length)
            {
                int len = U32(src, pos);
                if (len < 0 || pos + 12 + len > src.Length) throw new Exception("PNG 块越过文件末尾。");
                string type = Encoding.ASCII.GetString(src, pos + 4, 4);
                bool drop = type == "tEXt" || type == "zTXt" || type == "iTXt" || type == "eXIf" || type == "tIME";
                if (drop) removed++;
                else ms.Write(src, pos, 12 + len);
                pos += 12 + len;
                if (type == "IEND") break;
            }
            byte[] dst = ms.ToArray();
            string output = OutPath(input, outDir);
            if (string.Equals(Path.GetFullPath(output), Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase))
                output = Path.Combine(Path.GetDirectoryName(input), Path.GetFileNameWithoutExtension(input) + "_clean" + Path.GetExtension(input));
            File.WriteAllBytes(output, dst);
            r.Output = output; r.After = dst.Length; r.Removed = removed;
            return r;
        }

        public static string SelfTest(string tempDir)
        {
            string jpg = Path.Combine(tempDir, "exif_test.jpg");
            string jpgClean = Path.Combine(tempDir, "exif_clean.jpg");
            using (Bitmap b = new Bitmap(64, 48))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.FromArgb(20, 40, 70));
                    g.FillRectangle(Brushes.Orange, 8, 8, 30, 24);
                }
                b.Save(jpg, ImageFormat.Jpeg);
            }
            byte[] src = File.ReadAllBytes(jpg);
            byte[] app1 = new byte[] { 0xFF, 0xE1, 0x00, 0x08, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0 };
            byte[] com = new byte[] { 0xFF, 0xFE, 0x00, 0x08, (byte)'s', (byte)'e', (byte)'c', (byte)'r', (byte)'e', (byte)'t' };
            byte[] injected = new byte[src.Length + app1.Length + com.Length];
            injected[0] = src[0]; injected[1] = src[1];
            Array.Copy(app1, 0, injected, 2, app1.Length);
            Array.Copy(com, 0, injected, 2 + app1.Length, com.Length);
            Array.Copy(src, 2, injected, 2 + app1.Length + com.Length, src.Length - 2);
            File.WriteAllBytes(jpg, injected);
            Result r = Clean(jpg, tempDir);
            if (r.Error.Length > 0) return "exif_jpg_fail " + r.Error;
            if (r.Removed < 2) return "exif_jpg_segments " + r.Removed;
            if (!File.Exists(r.Output)) return "exif_jpg_no_output";
            using (Bitmap a = new Bitmap(jpg)) using (Bitmap c = new Bitmap(r.Output))
            {
                if (a.Width != c.Width || a.Height != c.Height) return "exif_jpg_size";
                if (a.GetPixel(10, 10).ToArgb() != c.GetPixel(10, 10).ToArgb()) return "exif_jpg_pixel";
            }

            string png = Path.Combine(tempDir, "exif_test.png");
            using (Bitmap b = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.Teal);
                b.Save(png, ImageFormat.Png);
            }
            byte[] p = File.ReadAllBytes(png);
            // 一个 tEXt 块：长度 5，类型 4 字节，数据 "key\0v" 5 字节，CRC 4 字节。
            byte[] chunk = new byte[] { 0, 0, 0, 5, (byte)'t', (byte)'E', (byte)'X', (byte)'t', (byte)'k', (byte)'e', (byte)'y', 0, (byte)'v', 0, 0, 0, 0 };
            byte[] pinj = new byte[p.Length + chunk.Length];
            Array.Copy(p, 0, pinj, 0, p.Length - 12);
            Array.Copy(chunk, 0, pinj, p.Length - 12, chunk.Length);
            Array.Copy(p, p.Length - 12, pinj, p.Length - 12 + chunk.Length, 12);
            File.WriteAllBytes(png, pinj);
            Result pr = Clean(png, tempDir);
            if (pr.Error.Length > 0) return "exif_png_fail " + pr.Error;
            if (pr.Removed < 1) return "exif_png_segments " + pr.Removed;
            if (!File.Exists(pr.Output)) return "exif_png_no_output";
            try { File.Delete(jpg); File.Delete(png); File.Delete(r.Output); File.Delete(pr.Output); } catch { }
            return "exif_ok jpg_removed=" + r.Removed + " png_removed=" + pr.Removed;
        }
    }

    class ExifCleanForm : Form
    {
        TextBox outBox;
        ListView list;
        Label status;
        CheckBox sub;
        List<string> files = new List<string>();

        public ExifCleanForm()
        {
            Text = "图片元数据清理 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(940, 620);
            MinimumSize = new Size(940, 620);
            ShowIcon = false; MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "图片元数据清理", "删除 JPEG 的 EXIF/XMP/IPTC/注释、PNG 的文本/eXIf；不重新编码，像素不变");

            Label l1 = EnhanceUi.Note("输出目录", 24, 92, 100, 20); Controls.Add(l1);
            outBox = ToolUi.Field(this, 24, 114, 700, 34, "留空 = 原图同目录，文件名加 _clean");
            Button b1 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 734, 114, 76, 34); b1.Click += delegate { PickFolder(); }; Controls.Add(b1);

            Button addF = EnhanceUi.Btn("添加图片", EnhanceUi.CYAN, 24, 162, 108, 34);
            addF.Click += delegate { AddFiles(); }; Controls.Add(addF);
            Button addD = EnhanceUi.Btn("添加文件夹", UiKit.A(96, 165, 250), 142, 162, 116, 34);
            addD.Click += delegate { AddFolder(); }; Controls.Add(addD);
            sub = new CheckBox();
            sub.Text = "包含子文件夹";
            sub.ForeColor = EnhanceUi.SUB; sub.BackColor = EnhanceUi.BG;
            sub.Location = new Point(274, 168); sub.Size = new Size(130, 22);
            Controls.Add(sub);
            Button clear = EnhanceUi.Btn("清空列表", UiKit.A(51, 65, 85), 420, 162, 96, 34);
            clear.Click += delegate { files.Clear(); list.Items.Clear(); status.Text = "列表已清空。"; };
            Controls.Add(clear);

            list = EnhanceUi.List(new string[] { "状态", "文件", "清理段" }, new int[] { 110, 650, 120 }, 24, 210, 892, 300);
            Controls.Add(list);

            Button run = EnhanceUi.Btn("开始清理", EnhanceUi.CYAN, 24, 526, 128, 36);
            run.Click += delegate { Run(); }; Controls.Add(run);
            Button open = EnhanceUi.Btn("打开输出目录", UiKit.A(51, 65, 85), 166, 526, 140, 36);
            open.Click += delegate
            {
                string d = outBox.Text.Trim();
                if (d.Length == 0) d = files.Count > 0 ? Path.GetDirectoryName(files[0]) : "";
                try { if (d.Length > 0 && Directory.Exists(d)) System.Diagnostics.Process.Start("explorer.exe", "\"" + d + "\""); } catch { }
            };
            Controls.Add(open);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 586);
            Label note = EnhanceUi.Note("说明：EXIF 方向标记也会被移除；如照片方向异常，请先备份原图。", 24, 566, 892, 20);
            note.ForeColor = EnhanceUi.WARN; Controls.Add(note);
        }

        void PickFolder()
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                if (fd.ShowDialog(this) == DialogResult.OK) outBox.Text = fd.SelectedPath;
            }
        }

        void AddFiles()
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = "选择 JPG / PNG";
                od.Filter = "图片|*.jpg;*.jpeg;*.png|所有文件|*.*";
                od.Multiselect = true;
                if (od.ShowDialog(this) != DialogResult.OK) return;
                for (int i = 0; i < od.FileNames.Length; i++) AddOne(od.FileNames[i]);
                status.Text = "已加入 " + files.Count + " 个文件。";
            }
        }

        void AddFolder()
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                if (fd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SearchOption so = sub.Checked ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
                    string[] all = Directory.GetFiles(fd.SelectedPath, "*.*", so);
                    for (int i = 0; i < all.Length; i++) if (ExifCleanCore.Supported(all[i])) AddOne(all[i]);
                    status.Text = "已加入 " + files.Count + " 个文件。";
                }
                catch (Exception ex) { status.Text = "扫描失败：" + ex.Message; }
            }
        }

        void AddOne(string path)
        {
            for (int i = 0; i < files.Count; i++) if (string.Equals(files[i], path, StringComparison.OrdinalIgnoreCase)) return;
            files.Add(path);
            list.Items.Add(new ListViewItem(new string[] { "待处理", path, "" }));
        }

        void Run()
        {
            if (files.Count == 0) { status.Text = "请先添加图片。"; return; }
            string outDir = outBox.Text.Trim();
            if (outDir.Length > 0 && !Directory.Exists(outDir)) { try { Directory.CreateDirectory(outDir); } catch (Exception ex) { status.Text = "输出目录不可用：" + ex.Message; return; } }
            int ok = 0, bad = 0, removed = 0;
            for (int i = 0; i < files.Count; i++)
            {
                ExifCleanCore.Result r = ExifCleanCore.Clean(files[i], outDir);
                ListViewItem it = list.Items[i];
                if (r.Error.Length == 0)
                {
                    ok++; removed += r.Removed;
                    it.SubItems[0].Text = "完成"; it.SubItems[2].Text = r.Removed + " 段";
                    it.ForeColor = r.Removed > 0 ? EnhanceUi.GREEN : EnhanceUi.SUB;
                }
                else
                {
                    bad++; it.SubItems[0].Text = "失败"; it.SubItems[2].Text = r.Error;
                    it.ForeColor = EnhanceUi.RED;
                }
                status.Text = "处理中 " + (i + 1) + " / " + files.Count + "…";
                Application.DoEvents();
            }
            status.Text = "完成：成功 " + ok + "，失败 " + bad + "，共移除 " + removed + " 个元数据段。";
        }
    }
}
