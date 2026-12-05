using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Speech.Recognition;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    static class SpeechCore
    {
        public static string ToWav(string src, out string err)
        {
            err = "";
            string wav = Path.Combine(Path.GetTempPath(), "mtb_stt_" + DateTime.Now.Ticks + ".wav");
            string ff = EnhanceRuntime.Ffmpeg();
            if (ff.Length == 0)
            {
                if (src.ToLowerInvariant().EndsWith(".wav"))
                {
                    try { File.Copy(src, wav, true); return wav; }
                    catch (Exception ex) { err = "复制音频失败：" + ex.Message; return ""; }
                }
                err = "非 WAV 文件需要 ffmpeg 组件（先到视频页下载一次高清视频即可自动部署）";
                return "";
            }
            int code = -1;
            string log = EnhanceRuntime.Run(ff, "-hide_banner -y -i \"" + src + "\" -vn -ar 16000 -ac 1 -c:a pcm_s16le \"" + wav + "\"", 300000, out code);
            if (code != 0 || !File.Exists(wav) || new FileInfo(wav).Length < 1000)
            {
                err = "音频转换失败：" + EnhanceRuntime.Tail(log, 500);
                try { if (File.Exists(wav)) File.Delete(wav); } catch { }
                return "";
            }
            return wav;
        }

        public static string Whisper(string audio, string cli, string model, Action<string> progress, Func<bool> cancel, out string err)
        {
            err = "";
            try
            {
                string wav = ToWav(audio, out err);
                if (wav.Length == 0) return "";
                string outBase = Path.Combine(Path.GetTempPath(), "mtb_whisper_" + DateTime.Now.Ticks);
                string args = "-m \"" + model + "\" -f \"" + wav + "\" -l auto -otxt -of \"" + outBase + "\"";
                if (progress != null) progress("Whisper 正在转写…");
                int code = -1;
                string log = EnhanceRuntime.Run(cli, args, 0, out code);
                string txtFile = outBase + ".txt";
                string text = "";
                if (File.Exists(txtFile))
                {
                    try { text = File.ReadAllText(txtFile, Encoding.UTF8); } catch { }
                    try { File.Delete(txtFile); } catch { }
                }
                try { if (wav != audio && File.Exists(wav)) File.Delete(wav); } catch { }
                if (text.Trim().Length == 0)
                {
                    err = "Whisper 没有输出文字（退出码 " + code + "）：" + EnhanceRuntime.Tail(log, 700);
                    return "";
                }
                return text.Trim();
            }
            catch (Exception ex) { err = ex.Message; return ""; }
        }

        public static string WindowsSpeech(string audio, Action<string> progress, Func<bool> cancel, out string err)
        {
            err = "";
            string wav = "";
            try
            {
                wav = ToWav(audio, out err);
                if (wav.Length == 0) return "";
                SpeechRecognitionEngine eng = null;
                try { eng = new SpeechRecognitionEngine(new CultureInfo("zh-CN")); }
                catch (Exception dg) { Diag.Swallow("SpeechCore.zh", dg); }
                if (eng == null)
                {
                    RecognizerInfo info = null;
                    foreach (RecognizerInfo ri in SpeechRecognitionEngine.InstalledRecognizers())
                    {
                        if (ri.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) { info = ri; break; }
                    }
                    if (info == null) { err = "系统没有安装中文语音识别引擎"; return ""; }
                    eng = new SpeechRecognitionEngine(info);
                }
                eng.LoadGrammar(new DictationGrammar());
                eng.SetInputToWaveFile(wav);
                StringBuilder sb = new StringBuilder();
                int seg = 0;
                while (true)
                {
                    if (cancel != null && cancel()) break;
                    RecognitionResult r = null;
                    try { r = eng.Recognize(); }
                    catch (InvalidOperationException) { break; }
                    catch (Exception ex) { err = ex.Message; break; }
                    if (r == null) break;
                    if (r.Text != null && r.Text.Trim().Length > 0)
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append(r.Text.Trim());
                        seg++;
                        if (progress != null) progress("已识别 " + seg + " 段 · " + sb.Length + " 字");
                    }
                    if (seg > 5000) break;
                }
                try { eng.Dispose(); } catch { }
                if (sb.Length == 0 && err.Length == 0) err = "没有识别到语音（确认是 16k 单声道 WAV，或改用 Whisper 组件）";
                return sb.ToString();
            }
            catch (Exception ex) { err = ex.Message; return ""; }
            finally
            {
                try { if (wav.Length > 0 && wav != audio && File.Exists(wav)) File.Delete(wav); } catch { }
            }
        }
    }

    class SpeechForm : Form
    {
        TextBox path;
        TextBox output;
        ComboBox engine;
        Label status;
        Label compStatus;
        volatile bool busy;
        volatile bool cancel;

        public SpeechForm()
        {
            Text = "本地语音转文字 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(940, 680);
            MinimumSize = new Size(940, 680);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } RefreshComp(); };

            EnhanceUi.Head(this, "本地语音转文字", "Whisper.cpp（离线）优先，未安装时用 Windows 离线听写兜底；音频不上传");

            path = EnhanceUi.Box(24, 92, 600, 28);
            path.Text = "选择音频 / 视频，或把文件拖进来";
            path.ForeColor = EnhanceUi.SUB;
            Controls.Add(path);

            Button pick = EnhanceUi.Btn("选择文件", EnhanceUi.BLUE, 634, 90, 96, 32);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            Button open = EnhanceUi.Btn("打开目录", UiKit.A(148, 163, 184), 740, 90, 90, 32);
            open.Click += delegate { string p = path.Text.Trim(); if (File.Exists(p)) EnhanceRuntime.SelectInExplorer(p); };
            Controls.Add(open);

            Button save = EnhanceUi.Btn("保存 TXT", UiKit.A(56, 189, 248), 838, 90, 84, 32);
            save.Click += delegate { SaveText(); };
            Controls.Add(save);

            output = EnhanceUi.Multi(24, 136, 892, 360);
            output.Font = new Font("Microsoft YaHei UI", 10.5F);
            Controls.Add(output);

            Label le = EnhanceUi.Note("引擎", 24, 512, 40, 20);
            Controls.Add(le);
            engine = V71Ui.Combo(new string[] { "自动（Whisper 优先）", "Whisper.cpp", "Windows 离线听写" }, 62, 508, 196);
            Controls.Add(engine);

            compStatus = EnhanceUi.Note("", 270, 512, 390, 20);
            Controls.Add(compStatus);

            Button run = EnhanceUi.Btn("开始转写", EnhanceUi.GREEN, 666, 504, 116, 36);
            run.Click += delegate { Run(); };
            Controls.Add(run);

            Button stop = EnhanceUi.Btn("停止", EnhanceUi.RED, 790, 504, 74, 36);
            stop.Click += delegate { cancel = true; status.Text = "正在停止（当前片段结束后生效）…"; };
            Controls.Add(stop);

            Button copy = EnhanceUi.Btn("复制", UiKit.A(71, 85, 105), 872, 504, 44, 36);
            copy.Click += delegate
            {
                if (output.Text.Length > 0) { try { Clipboard.SetText(output.Text); status.Text = "已复制"; } catch { } }
            };
            Controls.Add(copy);

            Button bin = EnhanceUi.Btn("下载 Whisper 组件（9 MB）", UiKit.A(167, 139, 250), 24, 552, 214, 32);
            bin.Click += delegate { DownloadBin(); };
            Controls.Add(bin);

            Button tiny = EnhanceUi.Btn("下载 tiny 模型（75 MB）", UiKit.A(250, 190, 90), 246, 552, 190, 32);
            tiny.Click += delegate { DownloadModel("ggml-tiny.bin"); };
            Controls.Add(tiny);

            Button baseM = EnhanceUi.Btn("下载 base 模型（142 MB）", UiKit.A(250, 190, 90), 444, 552, 196, 32);
            baseM.Click += delegate { DownloadModel("ggml-base.bin"); };
            Controls.Add(baseM);

            Button folder = EnhanceUi.Btn("组件目录", UiKit.A(148, 163, 184), 648, 552, 90, 32);
            folder.Click += delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.WhisperDir); };
            Controls.Add(folder);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 820, 634, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "转写中，先点停止"; };
            Controls.Add(close);

            Button dict = EnhanceUi.Btn("全局听写", EnhanceUi.CYAN, 694, 634, 112, 34);
            dict.Click += delegate { using (DictationForm df = new DictationForm()) df.ShowDialog(this); };
            Controls.Add(dict);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 596);
            status.Size = new Size(892, 26);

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

        void Pick()
        {
            string p = EnhanceUi.PickOpen(this,
                "音频 / 视频|*.wav;*.mp3;*.m4a;*.aac;*.flac;*.ogg;*.wma;*.mp4;*.mkv;*.mov;*.avi;*.webm|所有文件|*.*");
            if (p.Length == 0) return;
            path.Text = p;
            path.ForeColor = EnhanceUi.TEXT;
        }

        void RefreshComp()
        {
            string cli = EnhanceRuntime.WhisperCli();
            string model = EnhanceRuntime.WhisperModel();
            if (cli.Length > 0 && model.Length > 0)
            {
                compStatus.ForeColor = EnhanceUi.GREEN;
                compStatus.Text = "Whisper 就绪 · " + Path.GetFileName(model) + "（" + EnhanceRuntime.Human(new FileInfo(model).Length) + "）";
            }
            else if (cli.Length > 0)
            {
                compStatus.ForeColor = EnhanceUi.WARN;
                compStatus.Text = "Whisper 程序已就绪，但还缺模型（下载 tiny / base）";
            }
            else
            {
                compStatus.ForeColor = EnhanceUi.SUB;
                compStatus.Text = "Whisper 未安装；自动模式会走 Windows 离线听写";
            }
        }

        void DownloadBin()
        {
            if (busy) return;
            if (EnhanceRuntime.WhisperCli().Length > 0) { RefreshComp(); return; }
            if (MessageBox.Show(this, "下载 whisper.cpp Windows CPU 组件？\r\n约 9 MB，来自 ggml-org/whisper.cpp 官方 Release，解压到组件目录。",
                "下载 Whisper", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 Whisper 组件…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadWhisperBin(delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (total > 0) status.Text = "下载 Whisper 组件 " + (got * 100 / total) + "% · " + EnhanceRuntime.Human(got);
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
                        status.Text = ok ? "Whisper 组件安装完成，接着下载模型" : "下载失败：" + err;
                        RefreshComp();
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void DownloadModel(string name)
        {
            if (busy) return;
            if (MessageBox.Show(this, "下载 " + name + "？\r\n来自 huggingface.co/ggerganov/whisper.cpp，下载后离线可用。",
                "下载模型", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 " + name + "…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadWhisperModel(name, delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (total > 0) status.Text = "下载 " + name + " " + (got * 100 / total) + "% · " + EnhanceRuntime.Human(got) + " / " + EnhanceRuntime.Human(total);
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
                        status.Text = ok ? name + " 下载完成" : "下载失败：" + err;
                        RefreshComp();
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void Run()
        {
            if (busy) return;
            string p = path.Text.Trim();
            if (!File.Exists(p)) { status.Text = "先选择音频或视频文件"; return; }
            string cli = EnhanceRuntime.WhisperCli();
            string model = EnhanceRuntime.WhisperModel();
            int mode = engine.SelectedIndex;
            bool useWhisper = false;
            if (mode == 1) useWhisper = true;
            else if (mode == 0) useWhisper = cli.Length > 0 && model.Length > 0;

            if (useWhisper && (cli.Length == 0 || model.Length == 0))
            {
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "Whisper 未就绪：先下载组件和模型，或把引擎切到「Windows 离线听写」";
                return;
            }
            busy = true;
            cancel = false;
            output.Text = "";
            status.ForeColor = EnhanceUi.WARN;
            status.Text = useWhisper ? "Whisper 正在转写…（首次加载模型会慢一点）" : "Windows 离线听写中…";
            string file = p;
            Thread t = new Thread(delegate ()
            {
                string err = "";
                string text = "";
                try
                {
                    if (useWhisper)
                    {
                        text = SpeechCore.Whisper(file, cli, model, delegate (string s)
                        {
                            try { BeginInvoke((MethodInvoker)delegate { status.Text = s; }); } catch { }
                        }, delegate { return cancel; }, out err);
                        // 组件损坏 / 模型不兼容时，自动模式不让用户卡死：转系统听写再试一次
                        if (text.Length == 0 && !cancel && mode == 0)
                        {
                            try { BeginInvoke((MethodInvoker)delegate { status.Text = "Whisper 失败，改用 Windows 离线听写…"; }); } catch { }
                            string e2 = "";
                            text = SpeechCore.WindowsSpeech(file, delegate (string s)
                            {
                                try { BeginInvoke((MethodInvoker)delegate { status.Text = s; }); } catch { }
                            }, delegate { return cancel; }, out e2);
                            if (text.Length > 0) err = "";
                            else if (e2.Length > 0) err = e2;
                        }
                    }
                    else
                        text = SpeechCore.WindowsSpeech(file, delegate (string s)
                        {
                            try { BeginInvoke((MethodInvoker)delegate { status.Text = s; }); } catch { }
                        }, delegate { return cancel; }, out err);
                }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        output.Text = text;
                        if (err.Length > 0 && text.Length == 0)
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = "转写失败：" + err;
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "完成 · " + text.Length + " 字符" + (cancel ? "（已停止）" : "");
                        }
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
            string p = EnhanceUi.PickSave(this, "文本|*.txt", "转写_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            if (p.Length == 0) return;
            try { File.WriteAllText(p, output.Text, new UTF8Encoding(false)); status.Text = "已保存：" + p; }
            catch (Exception ex) { status.Text = "保存失败：" + ex.Message; }
        }
    }
}
