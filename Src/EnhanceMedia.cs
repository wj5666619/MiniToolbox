using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ShutdownTool
{
    static class MediaInfoCore
    {
        public class Row
        {
            public string Key;
            public string Value;
            public Row(string k, string v) { Key = k; Value = v; }
        }

        public static List<Row> Read(string path)
        {
            List<Row> rows = new List<Row>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return rows;
            FileInfo fi = new FileInfo(path);
            Add(rows, "文件名", fi.Name);
            Add(rows, "类型", TypeText(path));
            Add(rows, "大小", EnhanceRuntime.Human(fi.Length) + "（" + fi.Length.ToString("N0") + " 字节）");
            Add(rows, "修改时间", fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"));
            Add(rows, "完整路径", fi.FullName);

            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                if (t != null)
                {
                    dynamic sh = Activator.CreateInstance(t);
                    dynamic folder = sh.Namespace(fi.DirectoryName);
                    dynamic item = folder.ParseName(fi.Name);
                    object v;

                    v = item.ExtendedProperty("System.Media.Duration");
                    long ticks = ToLong(v);
                    if (ticks > 0) Add(rows, "时长", EnhanceRuntime.DurationText(ticks));

                    int w = (int)ToLong(item.ExtendedProperty("System.Video.FrameWidth"));
                    int h = (int)ToLong(item.ExtendedProperty("System.Video.FrameHeight"));
                    if (w > 0 && h > 0) Add(rows, "分辨率", w + " × " + h + "（" + Ratio(w, h) + "）");

                    int fps = (int)ToLong(item.ExtendedProperty("System.Video.FrameRate"));
                    if (fps > 0) Add(rows, "帧率", (fps > 1000 ? (fps / 1000.0).ToString("0.##") : fps.ToString()) + " fps");

                    long vb = ToLong(item.ExtendedProperty("System.Video.EncodingBitrate"));
                    long ab = ToLong(item.ExtendedProperty("System.Audio.EncodingBitrate"));
                    long tb = ToLong(item.ExtendedProperty("System.Video.TotalBitrate"));
                    if (vb > 0) Add(rows, "视频码率", (vb / 1000) + " kbps");
                    if (ab > 0) Add(rows, "音频码率", (ab / 1000) + " kbps");
                    if (tb > 0 && vb <= 0 && ab <= 0) Add(rows, "总码率", (tb / 1000) + " kbps");

                    int ch = (int)ToLong(item.ExtendedProperty("System.Audio.ChannelCount"));
                    if (ch > 0) Add(rows, "声道", ch + " 声道");
                    int sr = (int)ToLong(item.ExtendedProperty("System.Audio.SampleRate"));
                    if (sr > 0) Add(rows, "采样率", sr + " Hz");

                    string fourcc = FourCC(item.ExtendedProperty("System.Video.FourCC"));
                    if (fourcc.Length > 0) Add(rows, "视频 FourCC", fourcc);
                    string afmt = ToStr(item.ExtendedProperty("System.Audio.Format"));
                    if (afmt.Length > 0) Add(rows, "音频格式", afmt);
                    string comp = ToStr(item.ExtendedProperty("System.Video.Compression"));
                    if (comp.Length > 0) Add(rows, "视频编码", comp);

                    ReleaseCom(item); ReleaseCom(folder); ReleaseCom(sh);
                }
            }
            catch (Exception dg) { Diag.Swallow("MediaInfoCore.shell", dg); }

            // Shell 对 mkv / flac / 部分封装读不全时，用 ffmpeg 的流信息兜底
            bool hasDur = false, hasDim = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Key == "时长") hasDur = true;
                if (rows[i].Key == "分辨率") hasDim = true;
            }
            if (!hasDur || !hasDim)
            {
                string ff = EnhanceRuntime.Ffmpeg();
                if (ff.Length > 0)
                {
                    int code = -1;
                    string log = EnhanceRuntime.Run(ff, "-hide_banner -i \"" + path + "\"", 30000, out code);
                    List<Row> more = ParseFfmpeg(log);
                    for (int i = 0; i < more.Count; i++)
                    {
                        bool exists = false;
                        for (int j = 0; j < rows.Count; j++) if (rows[j].Key == more[i].Key) { exists = true; break; }
                        if (!exists) rows.Add(more[i]);
                    }
                }
            }
            if (fi.Length > 0)
            {
                long total = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].Key == "视频码率" || rows[i].Key == "音频码率" || rows[i].Key == "总码率")
                    {
                        Match m = Regex.Match(rows[i].Value, "(\\d+)");
                        if (m.Success) total += long.Parse(m.Groups[1].Value) * 1000;
                    }
                }
                if (total > 0) Add(rows, "估算文件码率", (total / 1000) + " kbps");
            }
            return rows;
        }

        static void Add(List<Row> rows, string k, string v)
        {
            if (v == null) v = "";
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Key == k) { rows[i].Value = v; return; }
            rows.Add(new Row(k, v));
        }

        static void ReleaseCom(object o)
        {
            try { System.Runtime.InteropServices.Marshal.ReleaseComObject(o); } catch { }
        }

        static long ToLong(object v)
        {
            if (v == null) return 0;
            try { return Convert.ToInt64(v); } catch { return 0; }
        }

        static string ToStr(object v) { return v == null ? "" : Convert.ToString(v); }

        // Shell 的 System.Video.FourCC 返回 0x34363248 这类小端整数；直接 ToString 会显示成 875967048。
        static string FourCC(object v)
        {
            long n = ToLong(v);
            if (n <= 0) return "";
            uint u = (uint)n;
            char[] c = new char[4];
            for (int i = 0; i < 4; i++) c[i] = (char)((u >> (i * 8)) & 0xFF);
            for (int i = 0; i < 4; i++)
                if (c[i] < 32 || c[i] > 126) return "";
            return new string(c);
        }

        static string TypeText(string path)
        {
            string ext = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
            if (ext.Length == 0) return "文件";
            return ext + " 文件";
        }

        static string Ratio(int w, int h)
        {
            int a = w, b = h;
            while (b != 0) { int t = a % b; a = b; b = t; }
            if (a <= 0) return "?";
            int rw = w / a, rh = h / a;
            if (rw > 50 || rh > 50) return (w / (double)h).ToString("0.###");
            return rw + ":" + rh;
        }

        static List<Row> ParseFfmpeg(string log)
        {
            List<Row> rows = new List<Row>();
            if (string.IsNullOrEmpty(log)) return rows;
            Match dm = Regex.Match(log, @"Duration:\s*([0-9:.]+)");
            if (dm.Success)
            {
                string[] seg = dm.Groups[1].Value.Split(':');
                if (seg.Length == 3)
                {
                    double sec = 0;
                    // v20.8.5：同上，ffmpeg 日志里的时间码只认「点」小数点
                    double m = 0, s = 0;
                    System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
                    double.TryParse(seg[0], System.Globalization.NumberStyles.Float, inv, out sec);
                    double.TryParse(seg[1], System.Globalization.NumberStyles.Float, inv, out m);
                    double.TryParse(seg[2], System.Globalization.NumberStyles.Float, inv, out s);
                    sec = sec * 3600 + m * 60 + s;
                    Add(rows, "时长", TimeSpan.FromSeconds(sec).ToString(@"hh\:mm\:ss\.ff"));
                }
            }
            Match vm = Regex.Match(log, @"Video:[^\r\n]*?(\d{2,5})x(\d{2,5})[^\r\n]*?(\d+(?:\.\d+)?)\s*fps");
            if (vm.Success)
            {
                int w = int.Parse(vm.Groups[1].Value), h = int.Parse(vm.Groups[2].Value);
                Add(rows, "分辨率", w + " × " + h + "（" + Ratio(w, h) + "）");
                Add(rows, "帧率", vm.Groups[3].Value + " fps");
            }
            Match ab = Regex.Match(log, @"Audio:[^\r\n]*?(\d+)\s*kb/s");
            if (ab.Success) Add(rows, "音频码率", ab.Groups[1].Value + " kbps");
            Match vb = Regex.Match(log, @"Video:[^\r\n]*?(\d+)\s*kb/s");
            if (vb.Success) Add(rows, "视频码率", vb.Groups[1].Value + " kbps");
            Match am = Regex.Match(log, @"Audio:.*?(\d+)\s*Hz");
            if (am.Success) Add(rows, "采样率", am.Groups[1].Value + " Hz");
            Match ac = Regex.Match(log, @"Audio:.*?(mono|stereo|5\.1|7\.1)");
            if (ac.Success) Add(rows, "声道", ac.Groups[1].Value);
            return rows;
        }
    }

    class MediaForm : Form
    {
        TextBox path;
        ListView info;
        Label badge;
        Label hint;
        Label status;

        public MediaForm()
        {
            Text = "媒体信息 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(920, 640);
            MinimumSize = new Size(920, 640);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "媒体信息", "读取视频 / 音频 / 图片的时长、分辨率、码率、声道；优先系统属性，缺失时用 ffmpeg 兜底");

            path = EnhanceUi.Box(24, 92, 650, 28);
            path.Text = "选择文件，或把媒体拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button brow = EnhanceUi.Btn("选择文件", EnhanceUi.BLUE, 684, 90, 104, 32);
            brow.Click += delegate { Pick(); };
            Controls.Add(brow);

            Button open = EnhanceUi.Btn("打开所在目录", UiKit.A(148, 163, 184), 796, 90, 100, 32);
            open.Click += delegate
            {
                string p = path.Text.Trim();
                if (File.Exists(p)) EnhanceRuntime.SelectInExplorer(p);
            };
            Controls.Add(open);

            badge = new Label();
            badge.Location = new Point(24, 132);
            badge.Size = new Size(120, 120);
            badge.BackColor = UiKit.A(24, 30, 39);
            badge.ForeColor = EnhanceUi.CYAN;
            badge.Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold);
            badge.TextAlign = ContentAlignment.MiddleCenter;
            badge.Text = "媒体";
            Controls.Add(badge);

            hint = EnhanceUi.Note("支持 mp4 / mkv / avi / mov / mp3 / flac / wav / jpg / png 等。\r\n\r\n读取的是本机文件属性，不上传、不联网。", 160, 138, 730, 80);
            Controls.Add(hint);

            info = new ListView();
            info.View = View.Details;
            info.FullRowSelect = true;
            info.GridLines = false;
            info.BorderStyle = BorderStyle.None;
            info.BackColor = EnhanceUi.INPUT;
            info.ForeColor = EnhanceUi.TEXT;
            info.Font = new Font("Microsoft YaHei UI", 9.5F);
            info.Location = new Point(24, 252);
            info.Size = new Size(872, 320);
            info.Columns.Add("属性", 180);
            info.Columns.Add("值", 670);
            Controls.Add(info);

            Button copy = EnhanceUi.Btn("复制全部", EnhanceUi.CYAN, 24, 584, 110, 34);
            copy.Click += delegate { CopyAll(); };
            Controls.Add(copy);

            Button refresh = EnhanceUi.Btn("重新读取", UiKit.A(56, 189, 248), 146, 584, 110, 34);
            refresh.Click += delegate { ReadFile(); };
            Controls.Add(refresh);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 796, 584, 100, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(280, 590);
            status.Size = new Size(500, 20);

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                try
                {
                    string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (fs != null && fs.Length > 0) { path.Text = fs[0]; path.ForeColor = EnhanceUi.TEXT; ReadFile(); }
                }
                catch { }
            };
        }

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this,
                "媒体|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.mp3;*.flac;*.wav;*.aac;*.m4a;*.ogg;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|所有文件|*.*");
            if (p.Length == 0) return;
            path.Text = p;
            path.ForeColor = EnhanceUi.TEXT;
            ReadFile();
        }

        void ReadFile()
        {
            string p = path.Text.Trim();
            if (!File.Exists(p)) { status.Text = "文件不存在"; return; }
            info.Items.Clear();
            try
            {
                badge.Text = Path.GetExtension(p).TrimStart('.').ToUpperInvariant();
                if (badge.Text.Length == 0) badge.Text = "文件";
                List<MediaInfoCore.Row> rows = MediaInfoCore.Read(p);
                for (int i = 0; i < rows.Count; i++)
                {
                    ListViewItem li = new ListViewItem(new string[] { rows[i].Key, rows[i].Value });
                    if (rows[i].Key == "时长" || rows[i].Key == "分辨率") li.ForeColor = EnhanceUi.TEXT;
                    else li.ForeColor = UiKit.A(198, 210, 226);
                    info.Items.Add(li);
                }
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = rows.Count + " 项属性 · " + EnhanceRuntime.Human(new FileInfo(p).Length);
                EnhanceRuntime.TrimQuiet();
            }
            catch (Exception ex)
            {
                status.ForeColor = EnhanceUi.RED;
                status.Text = "读取失败：" + ex.Message;
            }
        }

        void CopyAll()
        {
            if (info.Items.Count == 0) return;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < info.Items.Count; i++)
            {
                sb.Append(info.Items[i].SubItems[0].Text);
                sb.Append("：");
                sb.AppendLine(info.Items[i].SubItems[1].Text);
            }
            try { Clipboard.SetText(sb.ToString()); status.Text = "已复制全部属性"; }
            catch (Exception ex) { status.Text = "复制失败：" + ex.Message; }
        }
    }
}
