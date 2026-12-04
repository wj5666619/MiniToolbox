using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.34 新机硬件验收：屏幕、键鼠、电池三项只读检查。</summary>
    class HardwareCheckForm : Form
    {
        Panel screenPanel, inputPanel, batteryPanel, inputArea;

        Button[] tabs;
        ComboBox monitors;
        Label screenStatus;
        Label keyLast, keyCount, mouseLast;
        Label batteryStatus, batteryDesign, batteryFull, batteryHealth, batteryCycle, batteryName;
        Button btnBattery, btnReport;
        HashSet<Keys> pressed = new HashSet<Keys>();
        int keyDowns;
        string reportPath = "";
        bool batteryBusy;

        public HardwareCheckForm()
        {
            Text = "新机硬件验收 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(920, 650);
            MinimumSize = new Size(920, 650);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            ImeMode = ImeMode.Disable;
            KeyPreview = true;
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "新机硬件验收", "屏幕坏点 · 键盘鼠标 · 电池健康；全部只读，不装驱动、不改系统设置");

            tabs = new Button[3];
            string[] tabText = { "屏幕检测", "键盘 / 鼠标", "电池健康" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int idx = i;
                tabs[i] = EnhanceUi.Btn(tabText[i], i == 0 ? EnhanceUi.CYAN : UiKit.A(51, 65, 85), 24 + i * 128, 96, 120, 34);
                tabs[i].Click += delegate { ShowTab(idx); };
                Controls.Add(tabs[i]);
            }

            screenPanel = MakePanel();
            inputPanel = MakePanel();
            batteryPanel = MakePanel();
            screenPanel.Visible = true;

            BuildScreen();
            BuildInput();
            BuildBattery();

            Label note = new Label();
            note.Text = "边界：屏幕与键鼠只在本窗口内检测；电池报告由 Windows powercfg 生成，台式机没有电池时会明确显示不可用。";
            note.ForeColor = UiKit.A(120, 134, 154);
            note.Font = new Font("Microsoft YaHei UI", 8F);
            note.Location = new Point(24, 616);
            note.Size = new Size(872, 20);
            Controls.Add(note);
        }

        Panel MakePanel()
        {
            Panel p = EnhanceUi.Card(24, 142, 872, 462);
            Controls.Add(p);
            p.Visible = false;
            return p;
        }

        void ShowTab(int idx)
        {            for (int i = 0; i < tabs.Length; i++) tabs[i].Visible = true;
            screenPanel.Visible = idx == 0;
            inputPanel.Visible = idx == 1;
            batteryPanel.Visible = idx == 2;
            for (int i = 0; i < tabs.Length; i++)
            {
                RoundBtn rb = tabs[i] as RoundBtn;
                if (rb != null)
                {
                    rb.Bg = i == idx ? EnhanceUi.CYAN : UiKit.A(51, 65, 85);
                    rb.Fg = i == idx ? Color.White : EnhanceUi.TEXT;
                    rb.Invalidate();
                }
            }
            if (idx == 1 && inputArea != null) inputArea.Focus();
        }

        void BuildScreen()
        {
            Label l = Title(screenPanel, "屏幕检测", "纯色 / 渐变 / 棋盘 / 文字");
            l.Location = new Point(20, 16);

            Label lm = new Label();
            lm.Text = "目标显示器";
            lm.ForeColor = EnhanceUi.SUB;
            lm.Font = new Font("Microsoft YaHei UI", 8.5F);
            lm.Location = new Point(22, 62);
            lm.AutoSize = true;
            screenPanel.Controls.Add(lm);

            monitors = new ComboBox();
            monitors.DropDownStyle = ComboBoxStyle.DropDownList;
            monitors.BackColor = EnhanceUi.INPUT;
            monitors.ForeColor = EnhanceUi.TEXT;
            monitors.Font = new Font("Microsoft YaHei UI", 9F);
            monitors.Location = new Point(22, 84);
            monitors.Size = new Size(380, 26);
            for (int i = 0; i < Screen.AllScreens.Length; i++)
            {
                Screen s = Screen.AllScreens[i];
                monitors.Items.Add((i + 1) + " · " + (s.Primary ? "主屏 " : "") + s.Bounds.Width + "×" + s.Bounds.Height);
            }
            if (monitors.Items.Count > 0) monitors.SelectedIndex = 0;
            screenPanel.Controls.Add(monitors);

            Button go = EnhanceUi.Btn("开始全屏检测", EnhanceUi.CYAN, 22, 126, 150, 36);
            go.Click += delegate
            {
                int idx = monitors.SelectedIndex;
                if (idx < 0 || idx >= Screen.AllScreens.Length) { EnhanceUi.Bad(this, "没有检测到显示器。"); return; }
                MessageBox.Show(this, "下一页会全屏显示纯色、渐变和棋盘。\r\n纯白页亮度较高，请先调低屏幕亮度。\r\n按 Esc 退出，点击或空格切换。",
                    "屏幕检测", MessageBoxButtons.OK, MessageBoxIcon.Information);
                using (ScreenTestForm f = new ScreenTestForm(Screen.AllScreens[idx])) f.ShowDialog(this);
                screenStatus.Text = "检测结束。若发现亮点、暗点或偏色，请记录颜色页与位置。";
            };
            screenPanel.Controls.Add(go);

            Label steps = new Label();
            steps.Text = "检测页顺序：黑 → 白 → 红 → 绿 → 蓝 → 灰 → 渐变 → 棋盘 → 文字网格\r\n"
                + "看点：坏点 / 亮点 / 暗点、边缘漏光、色彩均匀性、文字边缘是否发虚。\r\n"
                + "提示：纯白页不要长时间停留，避免残影；多屏时先在左侧选择目标屏。";
            steps.ForeColor = EnhanceUi.SUB;
            steps.Font = new Font("Microsoft YaHei UI", 9F);
            steps.Location = new Point(22, 186);
            steps.Size = new Size(820, 120);
            screenPanel.Controls.Add(steps);

            screenStatus = new Label();
            screenStatus.Text = "就绪：选择显示器后开始。";
            screenStatus.ForeColor = UiKit.A(120, 210, 190);
            screenStatus.Font = new Font("Microsoft YaHei UI", 8.5F);
            screenStatus.Location = new Point(22, 322);
            screenStatus.Size = new Size(820, 42);
            screenPanel.Controls.Add(screenStatus);
        }

        void BuildInput()
        {
            Label l = Title(inputPanel, "键盘 / 鼠标", "窗口内检测，不装全局钩子");
            l.Location = new Point(20, 16);

            Label tip = new Label();
            tip.Text = "点击下方区域后按键、滚轮、点击鼠标；窗口会显示最后输入与已检测键数。";
            tip.ForeColor = EnhanceUi.SUB;
            tip.Font = new Font("Microsoft YaHei UI", 9F);
            tip.Location = new Point(22, 54);
            tip.Size = new Size(800, 24);
            inputPanel.Controls.Add(tip);

            Panel area = new Panel();
            area.BackColor = EnhanceUi.INPUT;
            area.Location = new Point(22, 86);
            area.Size = new Size(826, 214);
            area.TabStop = true;
            area.ImeMode = ImeMode.Disable;
            area.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(UiKit.A(55, 70, 88), 1))
                    e.Graphics.DrawRectangle(p, 0, 0, area.Width - 1, area.Height - 1);
            };
            area.Click += delegate { area.Focus(); };
            area.MouseDown += delegate (object s, MouseEventArgs e)
            {
                area.Focus();
                mouseLast.Text = "鼠标：" + MouseName(e.Button) + " 按下 · X=" + e.X + " Y=" + e.Y;
            };
            area.MouseUp += delegate (object s, MouseEventArgs e)
            {
                mouseLast.Text = "鼠标：" + MouseName(e.Button) + " 松开 · X=" + e.X + " Y=" + e.Y;
            };
            area.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (area.Focused) mouseLast.Text = "鼠标坐标：X=" + e.X + " Y=" + e.Y;
            };
            area.MouseWheel += delegate (object s, MouseEventArgs e)
            {
                mouseLast.Text = "滚轮：" + (e.Delta > 0 ? "上滚 " : "下滚 ") + Math.Abs(e.Delta);
            };
            inputPanel.Controls.Add(area);
            inputArea = area;

            Label ka = new Label();
            ka.Text = "最后按键";
            ka.ForeColor = EnhanceUi.SUB;
            ka.Font = new Font("Microsoft YaHei UI", 8.5F);
            ka.Location = new Point(24, 100);
            ka.AutoSize = true;
            ka.BackColor = EnhanceUi.INPUT;
            inputPanel.Controls.Add(ka);

            keyLast = new Label();
            keyLast.Text = "—";
            keyLast.ForeColor = EnhanceUi.CYAN;
            keyLast.Font = new Font("Microsoft YaHei UI", 26F, FontStyle.Bold);
            keyLast.Location = new Point(24, 124);
            keyLast.Size = new Size(440, 58);
            keyLast.BackColor = EnhanceUi.INPUT;
            inputPanel.Controls.Add(keyLast);

            keyCount = new Label();
            keyCount.Text = "已检测按键：0 种 / 0 次";
            keyCount.ForeColor = EnhanceUi.TEXT;
            keyCount.Font = new Font("Microsoft YaHei UI", 10F);
            keyCount.Location = new Point(24, 196);
            keyCount.Size = new Size(440, 28);
            keyCount.BackColor = EnhanceUi.INPUT;
            inputPanel.Controls.Add(keyCount);

            mouseLast = new Label();
            mouseLast.Text = "鼠标：等待输入";
            mouseLast.ForeColor = EnhanceUi.SUB;
            mouseLast.Font = new Font("Microsoft YaHei UI", 9F);
            mouseLast.Location = new Point(24, 232);
            mouseLast.Size = new Size(760, 28);
            mouseLast.BackColor = EnhanceUi.INPUT;
            inputPanel.Controls.Add(mouseLast);

            Button reset = EnhanceUi.Btn("重置计数", UiKit.A(51, 65, 85), 24, 288, 110, 32);
            reset.Click += delegate
            {
                pressed.Clear(); keyDowns = 0;
                keyLast.Text = "—"; mouseLast.Text = "鼠标：等待输入";
                keyCount.Text = "已检测按键：0 种 / 0 次";
                area.Focus();
            };
            inputPanel.Controls.Add(reset);

            Label kbTip = new Label();
            kbTip.Text = "说明：只检测本窗口获得焦点时的输入；系统快捷键、游戏手柄和全局钩子不在本页范围。";
            kbTip.ForeColor = UiKit.A(120, 134, 154);
            kbTip.Font = new Font("Microsoft YaHei UI", 8F);
            kbTip.Location = new Point(148, 294);
            kbTip.Size = new Size(690, 24);
            inputPanel.Controls.Add(kbTip);
        }

        void BuildBattery()
        {
            Label l = Title(batteryPanel, "电池健康", "Windows 电池报告，只读");
            l.Location = new Point(20, 16);

            Label tip = new Label();
            tip.Text = "读取设计容量、满充容量、健康度与循环次数；报告由系统 powercfg 生成。台式机没有电池时会明确显示不可用。";
            tip.ForeColor = EnhanceUi.SUB;
            tip.Font = new Font("Microsoft YaHei UI", 9F);
            tip.Location = new Point(22, 56);
            tip.Size = new Size(820, 42);
            batteryPanel.Controls.Add(tip);

            btnBattery = EnhanceUi.Btn("读取电池报告", EnhanceUi.CYAN, 22, 108, 140, 36);
            btnBattery.Click += delegate { ReadBattery(); };
            batteryPanel.Controls.Add(btnBattery);

            btnReport = EnhanceUi.Btn("打开报告", UiKit.A(51, 65, 85), 174, 108, 100, 36);
            btnReport.Enabled = false;
            btnReport.Click += delegate { if (reportPath.Length > 0) EnhanceRuntime.OpenPath(reportPath); };
            batteryPanel.Controls.Add(btnReport);

            batteryName = BatteryLine("电池", "尚未读取", 22, 172);
            batteryDesign = BatteryLine("设计容量", "—", 22, 214);
            batteryFull = BatteryLine("满充容量", "—", 22, 256);
            batteryHealth = BatteryLine("健康度", "—", 22, 298);
            batteryCycle = BatteryLine("循环次数", "—", 22, 340);

            batteryStatus = new Label();
            batteryStatus.Text = "就绪：点「读取电池报告」。";
            batteryStatus.ForeColor = UiKit.A(120, 210, 190);
            batteryStatus.Font = new Font("Microsoft YaHei UI", 8.5F);
            batteryStatus.Location = new Point(22, 388);
            batteryStatus.Size = new Size(820, 46);
            batteryPanel.Controls.Add(batteryStatus);
        }

        Label BatteryLine(string name, string value, int x, int y)
        {
            Label k = new Label();
            k.Text = name;
            k.ForeColor = EnhanceUi.SUB;
            k.Font = new Font("Microsoft YaHei UI", 9F);
            k.Location = new Point(x, y);
            k.Size = new Size(120, 24);
            batteryPanel.Controls.Add(k);

            Label v = new Label();
            v.Text = value;
            v.ForeColor = EnhanceUi.TEXT;
            v.Font = new Font("Microsoft YaHei UI", 10F);
            v.Location = new Point(x + 132, y - 2);
            v.Size = new Size(690, 28);
            batteryPanel.Controls.Add(v);
            return v;
        }

        Label Title(Panel p, string title, string sub)
        {
            Label t = new Label();
            t.Text = title;
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 13F, FontStyle.Bold);
            t.AutoSize = true;
            p.Controls.Add(t);

            Label s = new Label();
            s.Text = sub;
            s.ForeColor = EnhanceUi.SUB;
            s.Font = new Font("Microsoft YaHei UI", 8.5F);
            s.Location = new Point(20, 40);
            s.AutoSize = true;
            p.Controls.Add(s);
            return t;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!inputPanel.Visible) return;
            if (e.KeyCode == Keys.Escape) return;
            if (e.KeyCode == Keys.ProcessKey || (int)e.KeyCode == 229 || (int)e.KeyCode == 231 || e.KeyCode == Keys.None) return;
            pressed.Add(e.KeyCode);
            keyDowns++;
            keyLast.Text = KeyName(e.KeyCode);
            keyCount.Text = "已检测按键：" + pressed.Count + " 种 / " + keyDowns + " 次";
            e.SuppressKeyPress = true;
        }

        static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (int)k - (int)Keys.D0)).ToString();
            if (k >= Keys.A && k <= Keys.Z) return ((char)('A' + (int)k - (int)Keys.A)).ToString();
            switch (k)
            {
                case Keys.Space: return "空格";
                case Keys.Enter: return "回车";
                case Keys.Escape: return "Esc";
                case Keys.Tab: return "Tab";
                case Keys.Back: return "退格";
                case Keys.Delete: return "Delete";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.ShiftKey: return "Shift";
                case Keys.ControlKey: return "Ctrl";
                case Keys.Menu: return "Alt";
                case Keys.LWin: return "Win";
            }
            return k.ToString();
        }

        static string MouseName(MouseButtons b)
        {
            if (b == MouseButtons.Left) return "左键";
            if (b == MouseButtons.Right) return "右键";
            if (b == MouseButtons.Middle) return "中键";
            return b.ToString();
        }

        void ReadBattery()
        {
            if (batteryBusy) return;
            batteryBusy = true;
            btnBattery.Enabled = false;
            btnReport.Enabled = false;
            batteryStatus.Text = "正在生成电池报告，通常 5–20 秒…";
            batteryName.Text = "读取中…";
            Thread t = new Thread(delegate ()
            {
                BatteryCore.BatteryInfo bi = BatteryCore.Read();
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke((MethodInvoker)delegate { ApplyBattery(bi); });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void ApplyBattery(BatteryCore.BatteryInfo bi)
        {
            batteryBusy = false;
            btnBattery.Enabled = true;
            reportPath = bi.ReportPath;
            btnReport.Enabled = bi.ReportPath.Length > 0 && File.Exists(bi.ReportPath);
            batteryName.Text = !bi.Present ? "无电池" : (bi.Name.Length > 0 ? bi.Name : "未识别");
            batteryDesign.Text = bi.DesignMah > 0 ? bi.DesignMah.ToString("N0") + " mWh" : "—";
            batteryFull.Text = bi.FullMah > 0 ? bi.FullMah.ToString("N0") + " mWh" : "—";
            batteryHealth.Text = bi.HealthPercent > 0 ? bi.HealthPercent.ToString("0.0") + "%" : "—";
            batteryCycle.Text = bi.CycleCount >= 0 ? bi.CycleCount.ToString() : "—";
            batteryStatus.Text = bi.Message;
            if (!bi.Present) batteryStatus.ForeColor = EnhanceUi.WARN;
            else if (bi.HealthPercent > 0 && bi.HealthPercent < 80) batteryStatus.ForeColor = EnhanceUi.WARN;
            else batteryStatus.ForeColor = UiKit.A(120, 210, 190);
        }
    }

    class ScreenTestForm : Form
    {
        Screen target;
        int step;
        string[] names = { "黑", "白", "红", "绿", "蓝", "灰", "渐变", "棋盘", "文字网格" };

        public ScreenTestForm(Screen screen)
        {
            target = screen;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = screen.Bounds;
            BackColor = Color.Black;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Default;
            DoubleBuffered = true;
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { Close(); return; }
                if (e.KeyCode == Keys.Left) { step = Math.Max(0, step - 1); Invalidate(); return; }
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Right)
                {
                    step++;
                    if (step >= names.Length) { Close(); return; }
                    Invalidate();
                }
            };
            MouseClick += delegate
            {
                step++;
                if (step >= names.Length) { Close(); return; }
                Invalidate();
            };
            Shown += delegate { try { UiKit.DarkCaption(this); Cursor.Hide(); } catch { } };
            FormClosed += delegate { try { Cursor.Show(); Cursor = Cursors.Default; } catch { } };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Rectangle r = ClientRectangle;
            if (step == 0) g.Clear(Color.Black);
            else if (step == 1) g.Clear(Color.White);
            else if (step == 2) g.Clear(Color.FromArgb(255, 0, 0));
            else if (step == 3) g.Clear(Color.FromArgb(0, 255, 0));
            else if (step == 4) g.Clear(Color.FromArgb(0, 0, 255));
            else if (step == 5) g.Clear(Color.FromArgb(128, 128, 128));
            else if (step == 6)
            {
                using (LinearGradientBrush lb = new LinearGradientBrush(r, Color.Black, Color.White, 0F))
                    g.FillRectangle(lb, r);
            }
            else if (step == 7)
            {
                int cell = 32;
                for (int y = 0; y < Height; y += cell)
                    for (int x = 0; x < Width; x += cell)
                    {
                        bool dark = ((x / cell + y / cell) & 1) == 0;
                        using (SolidBrush b = new SolidBrush(dark ? Color.Black : Color.White))
                            g.FillRectangle(b, x, y, cell, cell);
                    }
            }
            else
            {
                g.Clear(Color.Black);
                using (Font f = new Font("Microsoft YaHei UI", 10F))
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    for (int i = 0; i < 12; i++)
                        g.DrawString("栖岚匣 Quick brown fox 0123456789", f, b, 40 + (i % 3) * 260, 40 + (i / 3) * 50);
                }
            }

            if (step == 0)
            {
                using (Font f = new Font("Microsoft YaHei UI", 14F))
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    g.DrawString("屏幕检测：点击 / 空格切换，Esc 退出", f, b, 40, 40);
                    g.DrawString("第 1/9 页 · 黑", new Font("Microsoft YaHei UI", 10F), b, 40, 82);
                }
            }
        }
    }

    static class BatteryCore
    {
        public class BatteryInfo
        {
            public bool Present;
            public string Name = "";
            public int DesignMah = 0;
            public int FullMah = 0;
            public int CycleCount = -1;
            public double HealthPercent = 0;
            public string ReportPath = "";
            public string Message = "";
        }

        public static BatteryInfo Read()
        {
            BatteryInfo bi = new BatteryInfo();
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string dir = Path.Combine(Cfg.Dir, "日志");
            try { Directory.CreateDirectory(dir); } catch { dir = Path.GetTempPath(); }
            string path = Path.Combine(dir, "电池报告_" + stamp + ".html");
            bi.ReportPath = path;

            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "powercfg.exe");
            if (!File.Exists(exe)) exe = "powercfg.exe";
            int code = -1;
            string output = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, "/batteryreport /output \"" + path + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(30000))
                    {
                        try { p.Kill(); } catch { }
                        bi.Message = "生成电池报告超时（30 秒），请稍后重试。";
                        return bi;
                    }
                    code = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                bi.Message = "调用 powercfg 失败：" + ex.Message;
                return bi;
            }

            if (!File.Exists(path))
            {
                bi.Message = "电池报告未生成（powercfg 退出码 " + code + "）：" + Clean(output);
                return bi;
            }

            try
            {
                string html = File.ReadAllText(path);
                string plain = Regex.Replace(html, "(?s)<script.*?</script>", " ");
                plain = Regex.Replace(plain, "(?s)<style.*?</style>", " ");
                plain = Regex.Replace(plain, "<[^>]+>", " ");
                plain = Regex.Replace(plain, "&nbsp;", " ");
                plain = Regex.Replace(plain, "\\s+", " ").Trim();

                if (Regex.IsMatch(plain, "(?i)No batteries are currently installed|当前未安装电池|没有安装电池"))
                {
                    bi.Present = false;
                    bi.Message = "本机没有可读取的电池（台式机或虚拟机）；报告已保留。";
                    return bi;
                }

                bi.Present = true;
                string name = First(plain, "(?i)(?:NAME|名称)\\s*[:：]?\\s*([^\\s]+(?:\\s+[A-Za-z0-9._-]+){0,4})");
                if (name.Length > 0) bi.Name = name;
                bi.DesignMah = Number(First(plain, "(?i)(?:DESIGN CAPACITY|设计容量)\\s*[:：]?\\s*([0-9,]+)\\s*mWh"));
                bi.FullMah = Number(First(plain, "(?i)(?:FULL CHARGE CAPACITY|完全充电容量|满充容量)\\s*[:：]?\\s*([0-9,]+)\\s*mWh"));
                bi.CycleCount = (int)Number(First(plain, "(?i)(?:CYCLE COUNT|循环计数|循环次数)\\s*[:：]?\\s*([0-9,]+)"));
                if (bi.DesignMah > 0 && bi.FullMah > 0)
                    bi.HealthPercent = Math.Round(bi.FullMah * 100.0 / bi.DesignMah, 1);
                if (bi.DesignMah <= 0 && bi.FullMah <= 0)
                    bi.Message = "已检测到电池，但本次报告没有给出容量字段；可打开完整报告核对。";
                else
                    bi.Message = "读取完成；健康度低于 80% 时建议关注续航与更换计划。";
            }
            catch (Exception ex) { bi.Message = "解析电池报告失败：" + ex.Message; }
            return bi;
        }

        static string First(string text, string pattern)
        {
            Match m = Regex.Match(text ?? "", pattern);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        static int Number(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Replace(",", "").Replace("，", "").Trim();
            int v = 0;
            int.TryParse(s, out v);
            return v;
        }

        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            s = Regex.Replace(s, "\\s+", " ").Trim();
            return s.Length > 160 ? s.Substring(0, 160) + "…" : s;
        }
    }
}
