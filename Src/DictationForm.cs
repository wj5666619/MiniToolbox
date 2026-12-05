using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    class DictationForm : Form
    {
        RoundCheck chkOn;
        RoundCheck chkPaste;
        ComboBox engine;
        NumericUpDown maxSec;
        Label status;
        Label engineState;
        TextBox history;

        public DictationForm()
        {
            Text = "全局语音听写 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 610);
            MinimumSize = new Size(836, 649);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } Reload(); };

            EnhanceUi.Head(this, "全局语音听写", "按住热键说话，松开自动转写并粘贴回当前窗口；录音与识别全部在本机完成");

            chkOn = new RoundCheck();
            chkOn.Text = "启用全局听写（关闭后热键不响应）";
            chkOn.ForeColor = EnhanceUi.TEXT;
            chkOn.BackColor = Color.Transparent;
            chkOn.Location = new Point(24, 104);
            chkOn.Size = new Size(320, 24);
            Controls.Add(chkOn);

            Label lh = EnhanceUi.Note("默认热键 Ctrl+Alt+D；可在主界面「热键中心」双击「全局语音听写」改键。", 24, 132, 760, 20);
            Controls.Add(lh);

            Label le = EnhanceUi.Note("识别引擎", 24, 178, 80, 20);
            Controls.Add(le);
            engine = V71Ui.Combo(new string[] { "自动（Whisper 优先）", "Whisper.cpp 离线", "Windows 系统听写" }, 108, 174, 230);
            Controls.Add(engine);

            engineState = EnhanceUi.Note("", 352, 178, 430, 20);
            Controls.Add(engineState);

            chkPaste = new RoundCheck();
            chkPaste.Text = "识别完成后自动粘贴到原来的输入框（关掉则只复制到剪贴板）";
            chkPaste.ForeColor = EnhanceUi.TEXT;
            chkPaste.BackColor = Color.Transparent;
            chkPaste.Location = new Point(24, 214);
            chkPaste.Size = new Size(620, 24);
            Controls.Add(chkPaste);

            Label lm = EnhanceUi.Note("单次最长录音", 24, 252, 96, 20);
            Controls.Add(lm);
            maxSec = new NumericUpDown();
            maxSec.Minimum = 10;
            maxSec.Maximum = 180;
            maxSec.Value = 60;
            maxSec.Location = new Point(122, 248);
            maxSec.Size = new Size(72, 26);
            maxSec.BackColor = EnhanceUi.INPUT;
            maxSec.ForeColor = EnhanceUi.TEXT;
            maxSec.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(maxSec);
            Label lmu = EnhanceUi.Note("秒（到时间自动停止，避免误触一直录）", 202, 252, 300, 20);
            Controls.Add(lmu);

            Button test = EnhanceUi.Btn("立即试听", EnhanceUi.CYAN, 24, 292, 120, 36);
            test.Click += delegate
            {
                if (GlobalDictation.Busy) { status.Text = "正在录音或转写，先等这次结束"; return; }
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "开始录音：对着麦克风说一句，点悬浮条或再按一次热键结束…";
                GlobalDictation.Toggle(this, Cfg.Dir, 68);
            };
            Controls.Add(test);

            Button save = EnhanceUi.Btn("保存设置", EnhanceUi.GREEN, 156, 292, 120, 36);
            save.Click += delegate { SaveCfg(); };
            Controls.Add(save);

            Button rec = EnhanceUi.Btn("打开听写记录", UiKit.A(148, 163, 184), 288, 292, 132, 36);
            rec.Click += delegate { EnhanceRuntime.OpenPath(Path.Combine(Cfg.Dir, "听写记录.txt")); };
            Controls.Add(rec);

            Button whisper = EnhanceUi.Btn("语音组件", UiKit.A(167, 139, 250), 432, 292, 112, 36);
            whisper.Click += delegate { using (SpeechForm f = new SpeechForm()) f.ShowDialog(this); };
            Controls.Add(whisper);

            Label lr = EnhanceUi.Note("最近听写", 24, 344, 120, 20);
            Controls.Add(lr);

            history = EnhanceUi.Multi(24, 370, 772, 170);
            history.ReadOnly = true;
            history.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(history);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 560);
            status.Size = new Size(650, 20);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 700, 552, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);
        }

        void Reload()
        {
            chkOn.Checked = DictationCfg.GetBool(Cfg.Dir, "enabled", true);
            chkPaste.Checked = DictationCfg.GetBool(Cfg.Dir, "paste", true);
            string e = DictationCfg.Get(Cfg.Dir, "engine", "auto");
            engine.SelectedIndex = e == "whisper" ? 1 : e == "windows" ? 2 : 0;
            int sec = 60;
            try { int.TryParse(DictationCfg.Get(Cfg.Dir, "max_sec", "60"), out sec); } catch { }
            if (sec < 10) sec = 10;
            if (sec > 180) sec = 180;
            maxSec.Value = sec;
            CheckEngine();
            LoadHistory();
        }

        void CheckEngine()
        {
            string cli = EnhanceRuntime.WhisperCli();
            string model = EnhanceRuntime.WhisperModel();
            if (cli.Length > 0 && model.Length > 0)
            {
                engineState.ForeColor = EnhanceUi.GREEN;
                engineState.Text = "Whisper 就绪 · " + Path.GetFileName(model);
            }
            else if (cli.Length > 0)
            {
                engineState.ForeColor = EnhanceUi.WARN;
                engineState.Text = "Whisper 程序在，但缺模型；可点「语音组件」下载";
            }
            else
            {
                engineState.ForeColor = EnhanceUi.WARN;
                engineState.Text = "未装 Whisper；自动模式会退回 Windows 系统听写";
            }
        }

        void LoadHistory()
        {
            try
            {
                string p = Path.Combine(Cfg.Dir, "听写记录.txt");
                if (!File.Exists(p)) { history.Text = "还没有记录。第一次听写后会写在这里。"; return; }
                string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                StringBuilder sb = new StringBuilder();
                int start = Math.Max(0, lines.Length - 18);
                for (int i = start; i < lines.Length; i++) sb.AppendLine(lines[i]);
                history.Text = sb.ToString();
                history.SelectionStart = history.Text.Length;
                history.ScrollToCaret();
            }
            catch (Exception ex) { history.Text = "读取失败：" + ex.Message; }
        }

        void SaveCfg()
        {
            DictationCfg.Set(Cfg.Dir, "enabled", chkOn.Checked ? "1" : "0");
            DictationCfg.Set(Cfg.Dir, "paste", chkPaste.Checked ? "1" : "0");
            DictationCfg.Set(Cfg.Dir, "engine", engine.SelectedIndex == 1 ? "whisper" : engine.SelectedIndex == 2 ? "windows" : "auto");
            DictationCfg.Set(Cfg.Dir, "max_sec", ((int)maxSec.Value).ToString());
            status.ForeColor = EnhanceUi.GREEN;
            status.Text = "已保存：全局听写" + (chkOn.Checked ? "已启用" : "已关闭") + "；热键见「热键中心」。";
            CheckEngine();
        }
    }
}
