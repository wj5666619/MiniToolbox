using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    class VideoCutForm : Form
    {
        TextBox path;
        Label info;
        TextBox start;
        TextBox end;
        Label lStart;
        Label lEnd;
        ComboBox mode;
        RoundCheck reencode;
        ListBox parts;
        TextBox log;
        Label status;
        Button cut;
        volatile bool busy;
        double total;

        public VideoCutForm(string initial)
        {
            Text = "无损视频剪切 / 拼接 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 700);
            MinimumSize = new Size(996, 739);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } if (initial != null && initial.Length > 0) LoadFile(initial); };

            EnhanceUi.Head(this, "无损视频剪切 / 拼接", "FFmpeg stream copy：不重编码，画质不掉；剪切点不在关键帧时会贴到最近关键帧，并明确提示");

            path = EnhanceUi.Box(24, 92, 690, 28);
            path.Text = "选择视频，或把文件拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button pick = EnhanceUi.Btn("选择视频", EnhanceUi.BLUE, 722, 90, 104, 32);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            Button folder = EnhanceUi.Btn("输出目录", UiKit.A(148, 163, 184), 834, 90, 104, 32);
            folder.Click += delegate
            {
                string p = path.Text.Trim();
                if (File.Exists(p)) EnhanceRuntime.OpenPath(Path.GetDirectoryName(p));
            };
            Controls.Add(folder);

            info = EnhanceUi.Note("", 24, 128, 914, 20);
            Controls.Add(info);

            Label lm = EnhanceUi.Note("模式", 24, 168, 40, 20);
            Controls.Add(lm);
            mode = V71Ui.Combo(new string[] { "保留选中段", "删除中间段（保留前后）" }, 66, 164, 220);
            mode.SelectedIndex = 0;
            Controls.Add(mode);

            lStart = EnhanceUi.Note("入点", 24, 210, 40, 20);
            Controls.Add(lStart);
            start = EnhanceUi.Box(66, 206, 120, 28);
            start.Text = "00:00:00.000";
            Controls.Add(start);
            Label ls = EnhanceUi.Note("格式 时:分:秒.毫秒，也可直接写 12.5", 196, 210, 290, 20);
            Controls.Add(ls);

            lEnd = EnhanceUi.Note("出点", 500, 210, 40, 20);
            Controls.Add(lEnd);
            end = EnhanceUi.Box(542, 206, 120, 28);
            end.Text = "00:00:00.000";
            Controls.Add(end);
            Label le = EnhanceUi.Note("留空则到视频结尾", 670, 210, 200, 20);
            Controls.Add(le);

            mode.SelectedIndexChanged += delegate
            {
                bool del = mode.SelectedIndex == 1;
                lStart.Text = del ? "删除起点" : "入点";
                lEnd.Text = del ? "删除终点" : "出点";
                le.Text = del ? "删除这两点之间的片段" : "留空则到视频结尾";
            };

            reencode = new RoundCheck();
            reencode.Text = "无损拼接失败时允许重编码（默认不自动降级）";
            reencode.ForeColor = EnhanceUi.TEXT;
            reencode.BackColor = Color.Transparent;
            reencode.Location = new Point(24, 250);
            reencode.Size = new Size(420, 24);
            Controls.Add(reencode);

            cut = EnhanceUi.Btn("开始无损剪切", EnhanceUi.GREEN, 24, 286, 150, 38);
            cut.Click += delegate { RunCut(); };
            Controls.Add(cut);

            Button add = EnhanceUi.Btn("加入拼接列表", UiKit.A(56, 189, 248), 186, 286, 132, 38);
            add.Click += delegate
            {
                if (!File.Exists(path.Text.Trim())) { status.Text = "先选视频"; return; }
                parts.Items.Add(path.Text.Trim());
                status.Text = "已加入拼接列表：" + Path.GetFileName(path.Text.Trim());
            };
            Controls.Add(add);

            Button clear = EnhanceUi.Btn("清空列表", UiKit.A(71, 85, 105), 330, 286, 100, 38);
            clear.Click += delegate { parts.Items.Clear(); status.Text = "拼接列表已清空"; };
            Controls.Add(clear);

            Button join = EnhanceUi.Btn("拼接列表全部", UiKit.A(250, 190, 90), 442, 286, 140, 38);
            join.Click += delegate { RunJoin(); };
            Controls.Add(join);

            Label lp = EnhanceUi.Note("拼接列表（同一编码参数可无损拼接；不同参数请勾选重编码）", 24, 338, 500, 20);
            Controls.Add(lp);

            parts = new ListBox();
            parts.Location = new Point(24, 364);
            parts.Size = new Size(430, 196);
            parts.BackColor = EnhanceUi.INPUT;
            parts.ForeColor = EnhanceUi.TEXT;
            parts.BorderStyle = BorderStyle.FixedSingle;
            parts.SelectionMode = SelectionMode.MultiExtended;
            Controls.Add(parts);

            Button rm = EnhanceUi.Btn("移除选中", UiKit.A(148, 163, 184), 466, 364, 100, 32);
            rm.Click += delegate { while (parts.SelectedIndices.Count > 0) parts.Items.RemoveAt(parts.SelectedIndices[0]); };
            Controls.Add(rm);

            Button up = EnhanceUi.Btn("上移", UiKit.A(71, 85, 105), 466, 404, 100, 32);
            up.Click += delegate { MovePage(-1); };
            Controls.Add(up);
            Button down = EnhanceUi.Btn("下移", UiKit.A(71, 85, 105), 466, 444, 100, 32);
            down.Click += delegate { MovePage(1); };
            Controls.Add(down);

            log = EnhanceUi.Multi(582, 364, 372, 196);
            log.ReadOnly = true;
            log.Font = new Font("Consolas", 9F);
            Controls.Add(log);

            Label ltip = EnhanceUi.Note("说明：mp4 / mkv / mov 的视音频、字幕轨默认全部保留；剪切点不在关键帧时，FFmpeg 会从最近关键帧开始，实际时长以日志为准。", 24, 578, 930, 22);
            Controls.Add(ltip);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 626);
            status.Size = new Size(820, 20);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 856, 618, 96, 34);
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
                    if (fs != null && fs.Length > 0) LoadFile(fs[0]);
                }
                catch { }
            };
        }

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this, "视频|*.mp4;*.mkv;*.mov;*.avi;*.flv;*.ts;*.wmv;*.webm;*.m4v|所有文件|*.*");
            if (p.Length > 0) LoadFile(p);
        }

        void LoadFile(string p)
        {
            path.Text = p;
            path.ForeColor = EnhanceUi.TEXT;
            info.ForeColor = EnhanceUi.SUB;
            info.Text = "正在读取时长…";
            Thread t = new Thread(delegate ()
            {
                double d = VideoCutCore.Duration(p);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        total = d;
                        if (d <= 0)
                        {
                            info.ForeColor = EnhanceUi.WARN;
                            info.Text = "读不出时长：确认是视频文件，且 ffmpeg 组件已部署。";
                            end.Text = "";
                        }
                        else
                        {
                            info.ForeColor = EnhanceUi.GREEN;
                            info.Text = "时长 " + d.ToString("0.00") + " 秒 · " + EnhanceRuntime.Human(new FileInfo(p).Length) + " · " + Path.GetFileName(p);
                            end.Text = d.ToString("0.000");
                            start.Text = "0.000";
                            log.Text = "";
                            AppendLog("已载入：" + p);
                        }
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void AppendLog(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            log.Text = log.Text.Length == 0 ? s : log.Text + "\r\n" + s;
            log.SelectionStart = log.Text.Length;
            log.ScrollToCaret();
        }

        void RunCut()
        {
            if (busy) return;
            string src = path.Text.Trim();
            if (!File.Exists(src)) { status.Text = "先选择视频"; return; }
            if (!VideoCutCore.Ready) { status.Text = "缺少 ffmpeg：先到「视频下载」页下载一次高清视频自动部署"; return; }
            double s = VideoCutCore.ParseTime(start.Text, total);
            double e = VideoCutCore.ParseTime(end.Text, total);
            if (s < 0) { status.Text = "入点格式不对，例如 00:01:30.500"; return; }
            if (string.IsNullOrEmpty(end.Text.Trim())) e = total;
            if (e <= s) { status.Text = "出点必须大于入点"; return; }

            string ext = Path.GetExtension(src);
            string def = Path.GetFileNameWithoutExtension(src) + (mode.SelectedIndex == 1 ? "_删中段" : "_剪切") + ext;
            string dst = EnhanceUi.PickSave(this, "视频|*" + ext + "|所有文件|*.*", def);
            if (dst.Length == 0) return;
            if (string.Equals(Path.GetFullPath(dst), Path.GetFullPath(src), StringComparison.OrdinalIgnoreCase))
            {
                status.Text = "输出不能覆盖原视频，请换一个名字"; return;
            }

            string err = "";
            bool del = mode.SelectedIndex == 1;
            busy = true;
            cut.Enabled = false;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = del ? "正在删除中间段…" : "正在无损剪切…";
            log.Text = "";
            AppendLog(del ? "删除中间段：保留 0–" + s.ToString("0.00") + " 和 " + e.ToString("0.00") + "–" + total.ToString("0.00") : "保留 " + s.ToString("0.00") + "–" + e.ToString("0.00") + " 秒");

            Thread t = new Thread(delegate ()
            {
                bool ok;
                if (del) ok = VideoCutCore.CutRemoveMiddle(src, dst, s, e, reencode.Checked, out err, delegate (string line) { AppendUi(line); });
                else ok = VideoCutCore.CutKeep(src, dst, s, e, out err, delegate (string line) { AppendUi(line); });
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        cut.Enabled = true;
                        if (ok)
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "完成：" + Path.GetFileName(dst) + " · " + EnhanceRuntime.Human(new FileInfo(dst).Length);
                            AppendLog(status.Text);
                            if (!parts.Items.Contains(dst)) parts.Items.Add(dst);
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = "失败：" + err;
                            AppendLog(status.Text);
                        }
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void AppendUi(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            try { BeginInvoke((MethodInvoker)delegate { AppendLog(line); status.Text = line; }); } catch { }
        }

        void RunJoin()
        {
            if (busy) return;
            if (parts.Items.Count < 2) { status.Text = "拼接列表至少需要两个视频"; return; }
            List<string> files = new List<string>();
            foreach (object o in parts.Items) files.Add(Convert.ToString(o));
            string ext = Path.GetExtension(files[0]);
            string dst = EnhanceUi.PickSave(this, "视频|*" + ext + "|所有文件|*.*", "无损拼接_" + DateTime.Now.ToString("HHmmss") + ext);
            if (dst.Length == 0) return;
            busy = true;
            cut.Enabled = false;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在无损拼接…";
            string err = "";
            Thread t = new Thread(delegate ()
            {
                bool ok = VideoCutCore.Concat(files, dst, reencode.Checked, out err, delegate (string line) { AppendUi(line); });
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        cut.Enabled = true;
                        if (ok)
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "拼接完成：" + Path.GetFileName(dst) + " · " + EnhanceRuntime.Human(new FileInfo(dst).Length);
                            AppendLog(status.Text);
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = "拼接失败：" + err;
                            AppendLog(status.Text);
                        }
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void MovePage(int dir)
        {
            if (parts.SelectedIndices.Count == 0) return;
            int idx = parts.SelectedIndices[0];
            int to = idx + dir;
            if (to < 0 || to >= parts.Items.Count) return;
            object a = parts.Items[idx];
            object b = parts.Items[to];
            parts.Items[idx] = b;
            parts.Items[to] = a;
            parts.SelectedIndex = to;
        }
    }
}
