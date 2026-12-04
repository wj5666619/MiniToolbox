using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.34 保持唤醒：SetThreadExecutionState，无服务、无驱动。</summary>
    static class AwakeCore
    {
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint esFlags);
        const uint ES_CONTINUOUS = 0x80000000;
        const uint ES_SYSTEM_REQUIRED = 0x00000001;
        const uint ES_DISPLAY_REQUIRED = 0x00000002;

        public static bool Active;

        public static bool Start(bool keepDisplay)
        {
            uint flags = ES_CONTINUOUS | ES_SYSTEM_REQUIRED;
            if (keepDisplay) flags |= ES_DISPLAY_REQUIRED;
            Active = SetThreadExecutionState(flags) != 0;
            return Active;
        }

        public static void Stop()
        {
            try { SetThreadExecutionState(ES_CONTINUOUS); } catch { }
            Active = false;
        }
    }

    class AwakeForm : Form
    {
        ComboBox preset;
        CheckBox keepDisplay;
        Label state, remaining;
        Button start, stop;
        Timer tick;
        int remainSeconds = -1;
        bool running;

        public AwakeForm()
        {
            Text = "保持唤醒 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(430, 300);
            MinimumSize = new Size(430, 300);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "保持唤醒", "临时阻止系统睡眠；关闭本窗口即恢复，不写服务、不改电源计划");

            Label lp = new Label();
            lp.Text = "保持时长";
            lp.ForeColor = EnhanceUi.SUB;
            lp.Font = new Font("Microsoft YaHei UI", 8.5F);
            lp.Location = new Point(24, 96);
            lp.AutoSize = true;
            Controls.Add(lp);

            preset = new ComboBox();
            preset.DropDownStyle = ComboBoxStyle.DropDownList;
            preset.BackColor = EnhanceUi.INPUT;
            preset.ForeColor = EnhanceUi.TEXT;
            preset.Font = new Font("Microsoft YaHei UI", 9F);
            preset.Location = new Point(24, 118);
            preset.Size = new Size(382, 28);
            preset.Items.Add("30 分钟");
            preset.Items.Add("1 小时");
            preset.Items.Add("2 小时");
            preset.Items.Add("一直保持，直到手动停止");
            preset.SelectedIndex = 0;
            Controls.Add(preset);

            keepDisplay = new RoundCheck();
            keepDisplay.Text = "屏幕也保持常亮（关闭则只阻止系统睡眠）";
            keepDisplay.ForeColor = EnhanceUi.TEXT;
            keepDisplay.Font = new Font("Microsoft YaHei UI", 9F);
            keepDisplay.Checked = true;
            keepDisplay.Location = new Point(24, 160);
            keepDisplay.Size = new Size(382, 26);
            Controls.Add(keepDisplay);

            start = EnhanceUi.Btn("开始保持", EnhanceUi.CYAN, 24, 200, 120, 36);
            start.Click += delegate { StartKeep(); };
            Controls.Add(start);

            stop = EnhanceUi.Btn("停止并恢复", UiKit.A(51, 65, 85), 156, 200, 120, 36);
            stop.Enabled = false;
            stop.Click += delegate { StopKeep("已手动停止，系统睡眠恢复。"); };
            Controls.Add(stop);

            state = new Label();
            state.Text = "未运行";
            state.ForeColor = UiKit.A(120, 210, 190);
            state.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            state.Location = new Point(24, 248);
            state.Size = new Size(382, 20);
            Controls.Add(state);

            remaining = new Label();
            remaining.Text = "关闭窗口或点「停止并恢复」即可释放。";
            remaining.ForeColor = EnhanceUi.SUB;
            remaining.Font = new Font("Microsoft YaHei UI", 8.5F);
            remaining.Location = new Point(24, 270);
            remaining.Size = new Size(382, 20);
            Controls.Add(remaining);

            tick = new Timer();
            tick.Interval = 1000;
            tick.Tick += delegate { TickSecond(); };
            FormClosed += delegate { AwakeCore.Stop(); };
        }

        static AwakeForm current;

        public static void Open(Form owner)
        {
            try
            {
                if (current != null && !current.IsDisposed)
                {
                    current.Activate();
                    return;
                }
                current = new AwakeForm();
                current.Show(owner);
            }
            catch (Exception dg)
            {
                Diag.Swallow("AwakeForm.Open", dg);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            AwakeCore.Stop();
            if (current == this) current = null;
        }

        void StartKeep()
        {
            int idx = preset.SelectedIndex;
            remainSeconds = idx == 0 ? 30 * 60 : idx == 1 ? 60 * 60 : idx == 2 ? 120 * 60 : -1;
            if (!AwakeCore.Start(keepDisplay.Checked))
            {
                state.Text = "启动失败：系统拒绝了保持唤醒请求。";
                state.ForeColor = EnhanceUi.RED;
                return;
            }
            running = true;
            start.Enabled = false;
            stop.Enabled = true;
            preset.Enabled = false;
            keepDisplay.Enabled = false;
            state.Text = "运行中：系统不会自动睡眠";
            state.ForeColor = UiKit.A(120, 210, 190);
            if (remainSeconds < 0) remaining.Text = "一直保持；关闭窗口或点停止即可恢复。";
            else remaining.Text = "剩余 " + Clock(remainSeconds);
            tick.Start();
        }

        void TickSecond()
        {
            if (!running) return;
            if (remainSeconds > 0)
            {
                remainSeconds--;
                remaining.Text = "剩余 " + Clock(remainSeconds);
                if (remainSeconds <= 0) StopKeep("时间到，系统睡眠已恢复。");
            }
        }

        void StopKeep(string message)
        {
            running = false;
            tick.Stop();
            AwakeCore.Stop();
            start.Enabled = true;
            stop.Enabled = false;
            preset.Enabled = true;
            keepDisplay.Enabled = true;
            state.Text = message;
            state.ForeColor = EnhanceUi.SUB;
            remaining.Text = "关闭窗口或点「开始保持」可再次启动。";
        }

        static string Clock(int sec)
        {
            if (sec < 0) return "—";
            int h = sec / 3600, m = (sec % 3600) / 60, s = sec % 60;
            return (h > 0 ? h.ToString("00") + ":" : "") + m.ToString("00") + ":" + s.ToString("00");
        }
    }
}
