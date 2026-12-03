using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    class TranscodeForm : Form
    {
        TextBox path;
        ComboBox mode;
        ComboBox res;
        ComboBox crf;
        NumericUpDown targetMB;
        TextBox log;
        Label status;
        volatile bool busy;

        public TranscodeForm()
        {
            Text = "转码 / 压缩 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(920, 660);
            MinimumSize = new Size(920, 660);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } CheckFfmpeg(); };

            EnhanceUi.Head(this, "转码 / 压缩", "FFmpeg 本地转码 · 视频压到指定体积 · 抽音频 · GIF；不联网、不上传");

            path = EnhanceUi.Box(24, 92, 650, 28);
            path.Text = "选择视频 / 音频，或把文件拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button pick = EnhanceUi.Btn("选择文件", EnhanceUi.BLUE, 684, 90, 96, 32);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            Button ff = EnhanceUi.Btn("组件目录", UiKit.A(148, 163, 184), 788, 90, 108, 32);
            ff.Click += delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); };
            Controls.Add(ff);

            Label lm = EnhanceUi.Note("输出", 24, 140, 40, 20);
            Controls.Add(lm);
            mode = V71Ui.Combo(new string[] { "MP4（H.264）", "MKV（H.264）", "MP3 音频", "M4A 音频", "GIF 动图", "压缩到指定 MB" }, 66, 136, 196);
            Controls.Add(mode);

            Label lr = EnhanceUi.Note("分辨率", 282, 140, 54, 20);
            Controls.Add(lr);
            res = V71Ui.Combo(new string[] { "原始", "1080p", "720p", "480p" }, 338, 136, 120);
            Controls.Add(res);

            Label lc = EnhanceUi.Note("质量", 474, 140, 40, 20);
            Controls.Add(lc);
            crf = V71Ui.Combo(new string[] { "高（CRF 20）", "标准（CRF 24）", "小体积（CRF 28）", "极小（CRF 32）" }, 516, 136, 170);
            crf.SelectedIndex = 1;
            Controls.Add(crf);

            Label lt = EnhanceUi.Note("目标 MB", 700, 140, 64, 20);
            Controls.Add(lt);
            targetMB = new NumericUpDown();
            targetMB.Minimum = 1;
            targetMB.Maximum = 10000;
            targetMB.Value = 200;
            targetMB.Location = new Point(766, 136);
            targetMB.Size = new Size(78, 26);
            targetMB.BackColor = EnhanceUi.INPUT;
            targetMB.ForeColor = EnhanceUi.TEXT;
            targetMB.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(targetMB);

            Button run = EnhanceUi.Btn("开始处理", EnhanceUi.GREEN, 852, 132, 44, 36);
            run.Text = "开始";
            run.Click += delegate { Run(); };
            Controls.Add(run);

            log = EnhanceUi.Multi(24, 188, 872, 360);
            log.ReadOnly = true;
            log.Font = new Font("Consolas", 9F);
            Controls.Add(log);

            Label tip = EnhanceUi.Note("提示：MP4/MKV 用 H.264 + AAC，兼容性最好；「压缩到指定 MB」会按目标体积算码率，适合发微信 / 邮件。",
                24, 560, 872, 22);
            Controls.Add(tip);

            Button folder = EnhanceUi.Btn("打开输出目录", UiKit.A(56, 189, 248), 24, 592, 126, 34);
            folder.Click += delegate
            {
                string p = path.Text.Trim();
                if (File.Exists(p)) EnhanceRuntime.OpenPath(Path.GetDirectoryName(p));
            };
            Controls.Add(folder);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 800, 592, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "处理中，完成后再关闭"; };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(164, 598);
            status.Size = new Size(620, 20);

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                try
                {
                    string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (fs != null && fs.Length > 0) { path.Text = fs[0]; path.ForeColor = EnhanceUi.TEXT; }
                }
                catch { }
            };
        }

        void CheckFfmpeg()
        {
            string ff = EnhanceRuntime.Ffmpeg();
            if (ff.Length > 0)
            {
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "FFmpeg 就绪 · " + Path.GetFileName(ff);
            }
            else
            {
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "未找到 FFmpeg：先到「视频下载」页下载一次高清视频，会自动部署；或把 ffmpeg.exe 放到组件目录";
            }
        }

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this, "媒体|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg|所有文件|*.*");
            if (p.Length == 0) return;
            path.Text = p;
            path.ForeColor = EnhanceUi.TEXT;
        }

        string OutputPath(string src, string ext)
        {
            return Path.Combine(Path.GetDirectoryName(src), Path.GetFileNameWithoutExtension(src) + "_转码." + ext);
        }

        void Run()
        {
            if (busy) return;
            string src = path.Text.Trim();
            if (!File.Exists(src)) { status.Text = "先选择文件"; return; }
            string ff = EnhanceRuntime.Ffmpeg();
            if (ff.Length == 0) { status.ForeColor = EnhanceUi.WARN; status.Text = "缺少 FFmpeg，先到视频页部署"; return; }
            int mi = mode.SelectedIndex;
            string dst = "";
            string args = "";
            string tag = "";
            if (mi == 0) { dst = OutputPath(src, "mp4"); tag = "MP4"; }
            else if (mi == 1) { dst = OutputPath(src, "mkv"); tag = "MKV"; }
            else if (mi == 2) { dst = OutputPath(src, "mp3"); tag = "MP3"; }
            else if (mi == 3) { dst = OutputPath(src, "m4a"); tag = "M4A"; }
            else if (mi == 4) { dst = OutputPath(src, "gif"); tag = "GIF"; }
            else { dst = OutputPath(src, "mp4"); tag = "压缩"; }

            string scale = "";
            if (res.SelectedIndex == 1) scale = ",scale=-2:1080";
            else if (res.SelectedIndex == 2) scale = ",scale=-2:720";
            else if (res.SelectedIndex == 3) scale = ",scale=-2:480";
            int q = 24;
            if (crf.SelectedIndex == 0) q = 20;
            else if (crf.SelectedIndex == 2) q = 28;
            else if (crf.SelectedIndex == 3) q = 32;

            if (mi == 0 || mi == 1)
            {
                string vf = scale.Length > 0 ? "-vf \"" + scale.TrimStart(',') + "\" " : "";
                args = "-hide_banner -y -i \"" + src + "\" " + vf + "-c:v libx264 -preset medium -crf " + q + " -c:a aac -b:a 128k \"" + dst + "\"";
            }
            else if (mi == 2)
                args = "-hide_banner -y -i \"" + src + "\" -vn -c:a libmp3lame -b:a 192k \"" + dst + "\"";
            else if (mi == 3)
                args = "-hide_banner -y -i \"" + src + "\" -vn -c:a aac -b:a 192k \"" + dst + "\"";
            else if (mi == 4)
            {
                string gifScale = res.SelectedIndex == 1 ? "scale=960:-1" : res.SelectedIndex == 2 ? "scale=640:-1" : res.SelectedIndex == 3 ? "scale=480:-1" : "scale=480:-1";
                args = "-hide_banner -y -i \"" + src + "\" -vf \"fps=12," + gifScale + ":flags=lanczos\" -loop 0 \"" + dst + "\"";
            }
            else
            {
                int mb = (int)targetMB.Value;
                busy = true;
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "正在压缩到约 " + mb + " MB…";
                log.Text = "";
                Thread t0 = new Thread(delegate ()
                {
                    string outFile = "", err = "";
                    bool ok = VideoProCore.Compress(Cfg.Dir, src, mb, out outFile, out err, delegate (string s)
                    {
                        try { BeginInvoke((MethodInvoker)delegate { AppendLog(s); status.Text = s; }); } catch { }
                    });
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            busy = false;
                            if (ok)
                            {
                                status.ForeColor = EnhanceUi.GREEN;
                                status.Text = "压缩完成：" + outFile + "（" + EnhanceRuntime.Human(new FileInfo(outFile).Length) + "）";
                                AppendLog(status.Text);
                            }
                            else
                            {
                                status.ForeColor = EnhanceUi.RED;
                                status.Text = "压缩失败：" + err;
                                AppendLog(status.Text);
                            }
                            EnhanceRuntime.TrimQuiet();
                        });
                    }
                    catch { }
                });
                t0.IsBackground = true;
                t0.Start();
                return;
            }

            if (File.Exists(dst))
            {
                try { File.Delete(dst); } catch { status.Text = "输出文件被占用：" + dst; return; }
            }
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在处理 " + tag + "…";
            log.Text = "";
            Thread t = new Thread(delegate ()
            {
                string o = VideoProCore.Run(ff, args, 0, delegate (string s)
                {
                    try { BeginInvoke((MethodInvoker)delegate { AppendLog(s); status.Text = s; }); } catch { }
                });
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        if (File.Exists(dst) && new FileInfo(dst).Length > 0)
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = tag + " 完成：" + dst + "（" + EnhanceRuntime.Human(new FileInfo(dst).Length) + "）";
                            AppendLog(status.Text);
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = tag + " 失败：" + EnhanceRuntime.Tail(o, 600);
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

        void AppendLog(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            log.Text = log.Text.Length == 0 ? s : log.Text + "\r\n" + s;
            log.SelectionStart = log.Text.Length;
            log.ScrollToCaret();
        }
    }
}
