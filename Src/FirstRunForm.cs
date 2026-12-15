using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text;
using System.Media;
using Microsoft.Win32;
using System.Reflection;
using System.Collections.Generic;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Accessibility;

namespace ShutdownTool
{
    class FirstRunForm : Form
    {
        const string MARK = "首次引导.txt";
        public static int StartStep = 0;
        int step = 0, pickSkin = 0, pickPack = 1;
        int pickLevel = 0, pickGoal = 0, pickPain = 3;
        bool soundOn = true;
        readonly Panel[] pages = new Panel[3];
        readonly Label[] dots = new Label[3];
        Label cap, sub;
        Button bBack, bNext, bSkip;

        public static bool Needed()
        {
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                return !File.Exists(Path.Combine(dir, MARK));
            }
            catch { return false; }
        }

        void MarkDone()
        {
            try
            {
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), MARK),
                    "done", new UTF8Encoding(false));
            }
            catch (Exception dg51_1) { Diag.Swallow("FirstRunForm.cs:51", dg51_1); }
        }

        public FirstRunForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(660, 470);
            BackColor = UiKit.A(16, 20, 27);
            ShowInTaskbar = false;
            // v20.8.5：首启引导是模态窗，之前只设了无边框 + 不进任务栏，
            // 结果在「浏览器/播放器全屏或最大化」的机器上会被压在后面，
            // 用户以为程序没启动（实测可复现：窗口存在但被别的窗口盖住，主界面一直等它）。
            // 这里先置前 1.2 秒再放开 TopMost，既不挡住用户后面要看的窗口，也不会「开了没反应」。
            try
            {
                Shown += delegate
                {
                    try
                    {
                        TopMost = true;
                        Activate();
                        BringToFront();
                        System.Windows.Forms.Timer tk = new System.Windows.Forms.Timer();
                        tk.Interval = 1200;
                        tk.Tick += delegate
                        {
                            try { tk.Stop(); tk.Dispose(); } catch (Exception dgTop) { Diag.Swallow("FirstRunForm.cs:topmost", dgTop); }
                            try { TopMost = false; } catch (Exception dgTop2) { Diag.Swallow("FirstRunForm.cs:topmost2", dgTop2); }
                        };
                        tk.Start();
                    }
                    catch (Exception dgShow) { Diag.Swallow("FirstRunForm.cs:bringfront", dgShow); }
                };
            }
            catch (Exception dgHook) { Diag.Swallow("FirstRunForm.cs:shown-hook", dgHook); }
            KeyPreview = true;
            DoubleBuffered = true;
            pickSkin = UiKit.SkinIdx;
            soundOn = Sfx.On;
            pickPack = Sfx.Pack;
            // v19.24：首屏三问读上次答案；没有就默认「完全新手 / 办公学习 / 先体检」。
            pickLevel = BeginnerProfile.Level;
            pickGoal = BeginnerProfile.Goal;
            pickPain = BeginnerProfile.Pain;
            if (pickLevel < 0 || pickLevel > 2) pickLevel = 0;
            if (pickGoal < 0 || pickGoal > 3) pickGoal = 0;
            if (pickPain < 0 || pickPain > 3) pickPain = 3;

            cap = new Label();
            cap.Text = "";
            cap.ForeColor = UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White;
            cap.Font = new Font(Ui2.FamilyName, 16F, FontStyle.Bold);
            cap.BackColor = Color.Transparent;
            cap.Location = new Point(32, 26);
            cap.AutoSize = true;
            Controls.Add(cap);

            sub = new Label();
            sub.Text = "";
            sub.ForeColor = UiKit.A(140, 152, 170);
            sub.Font = new Font(Ui2.FamilyName, 9F);
            sub.BackColor = Color.Transparent;
            sub.Location = new Point(34, 58);
            sub.Size = new Size(560, 22);
            Controls.Add(sub);

            Button bx = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            bx.Text = "✕";
            bx.Font = new Font(Ui2.FamilyName, 8.5F, FontStyle.Bold);
            bx.Size = new Size(30, 26);
            bx.Location = new Point(ClientSize.Width - 44, 18);
            bx.Click += delegate { Finish(false); };
            Controls.Add(bx);

            for (int i = 0; i < 3; i++)
            {
                Label d = new Label();
                d.Size = new Size(10, 10);
                d.Location = new Point(26, 122 + i * 22);
                d.BackColor = UiKit.A(70, 82, 100);
                Controls.Add(d);
                dots[i] = d;
            }

            for (int i = 0; i < 3; i++)
            {
                Panel p = new Panel();
                p.Location = new Point(48, 108);
                p.Size = new Size(576, 268);
                p.BackColor = Color.Transparent;
                p.Visible = false;
                Controls.Add(p);
                pages[i] = p;
            }

            BuildPage0();
            BuildPage1();
            BuildPage2();

            bBack = new RoundBtn(UiKit.A(36, 44, 56), Color.White);
            bBack.Text = Lang.T("上一步", "Back");
            bBack.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            bBack.Size = new Size(96, 36);
            bBack.Location = new Point(48, 396);
            bBack.Click += delegate { if (step > 0) ShowStep(step - 1); };
            Controls.Add(bBack);

            bSkip = new RoundBtn(UiKit.A(36, 44, 56), Color.White);
            bSkip.Text = Lang.T("跳过", "Skip");
            bSkip.Font = new Font(Ui2.FamilyName, 9F);
            bSkip.Size = new Size(88, 36);
            bSkip.Location = new Point(ClientSize.Width - 260, 396);
            bSkip.Click += delegate { Finish(false); };
            Controls.Add(bSkip);

            bNext = new RoundBtn(UiKit.A(30, 120, 106), Color.White);
            bNext.Text = Lang.T("下一步", "Next");
            bNext.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            bNext.Size = new Size(150, 36);
            bNext.Location = new Point(ClientSize.Width - 156, 396);
            bNext.Click += delegate
            {
                if (step < 2) ShowStep(step + 1);
                else Finish(true);
            };
            Controls.Add(bNext);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Finish(false);
            };
            // 顶部留白可拖动
            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && e.Y < 72) DragWindow();
            };

            ShowStep(Math.Max(0, Math.Min(2, StartStep)));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern int SendMessage(IntPtr hWnd, int wMsg, int wParam, int lParam);
        void DragWindow()
        {
            try { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); } catch (Exception dg165_1) { Diag.Swallow("FirstRunForm.cs:165", dg165_1); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                using (GraphicsPath p = UiKit.RoundedPath(new Rectangle(0, 0, Width, Height), 18))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception dg180_1) { Diag.Swallow("FirstRunForm.cs:180", dg180_1); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle rc = ClientRectangle;
            using (System.Drawing.Drawing2D.LinearGradientBrush br = new System.Drawing.Drawing2D.LinearGradientBrush(
                rc, UiKit.Paper ? UiKit.PaperBg : UiKit.A(24, 30, 40),
                UiKit.Paper ? UiKit.Current.SurfaceAlt : UiKit.A(14, 18, 24), 90f))
                g.FillRectangle(br, rc);
            using (Pen edge = new Pen(UiKit.Paper ? UiKit.Current.Border : UiKit.A(70, 88, 112), 1f))
                g.DrawRectangle(edge, 0, 0, rc.Width - 1, rc.Height - 1);
            using (SolidBrush ac = new SolidBrush(UiKit.Paper ? UiKit.Current.Accent : UiKit.A(52, 200, 176)))
                g.FillRectangle(ac, 32, 88, 56, 3);
            base.OnPaint(e);
        }

        void ClearPage(Panel p) { p.Controls.Clear(); }

        Button Chip(string text, int x, int y, int w, int h, Color bg, bool mark, EventHandler onClick)
        {
            RoundBtn b = new RoundBtn(bg, Color.White);
            b.Text = text;
            b.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            b.Size = new Size(w, h);
            b.Location = new Point(x, y);
            b.Mark = mark;
            b.Click += onClick;
            return b;
        }

        Label Line(Panel p, int x, int y, int w, string title, string desc, Color c)
        {
            Panel box = new Panel();
            box.Location = new Point(x, y);
            box.Size = new Size(w, 62);
            box.BackColor = Color.Transparent;
            p.Controls.Add(box);
            Panel bar = new Panel();
            bar.Location = new Point(0, 12);
            bar.Size = new Size(4, 38);
            bar.BackColor = c;
            box.Controls.Add(bar);
            Label t = new Label();
            t.Text = title;
            t.ForeColor = UiKit.Txt(Color.White);
            t.Font = new Font(Ui2.FamilyName, 10.5F, FontStyle.Bold);
            t.BackColor = Color.Transparent;
            t.Location = new Point(16, 8);
            t.AutoSize = true;
            box.Controls.Add(t);
            Label d = new Label();
            d.Text = desc;
            d.ForeColor = UiKit.A(142, 154, 172);
            d.Font = new Font(Ui2.FamilyName, 8.5F);
            d.BackColor = Color.Transparent;
            d.Location = new Point(16, 32);
            d.Size = new Size(w - 24, 26);
            box.Controls.Add(d);
            return d;
        }

        readonly RoundBtn[] skinBtns = new RoundBtn[3];

        readonly RoundBtn[] levelBtns = new RoundBtn[3];
        readonly RoundBtn[] goalBtns = new RoundBtn[4];
        readonly RoundBtn[] painBtns = new RoundBtn[4];

        void MarkGroup(RoundBtn[] arr, int idx)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == null) continue;
                arr[i].Mark = (i == idx);
                arr[i].Invalidate();
            }
        }

        Label QLabel(Panel p, int y, string text)
        {
            Label q = new Label();
            q.Text = text;
            q.ForeColor = UiKit.Txt(Color.White);
            q.Font = new Font(Ui2.FamilyName, 9.5F, FontStyle.Bold);
            q.BackColor = Color.Transparent;
            q.Location = new Point(0, y);
            q.AutoSize = true;
            p.Controls.Add(q);
            return q;
        }

        RoundBtn QChoice(Panel p, string text, int x, int y, int w, bool mark, EventHandler click)
        {
            RoundBtn b = new RoundBtn(UiKit.A(38, 46, 58), Color.White);
            b.Text = text;
            b.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            b.Size = new Size(w, 32);
            b.Location = new Point(x, y);
            b.Mark = mark;
            b.Click += click;
            p.Controls.Add(b);
            return b;
        }

        void BuildPage0()
        {
            Panel p = pages[0];

            QLabel(p, 0, Lang.T("1 · 你对电脑有多熟？", "1 · How comfortable are you with PCs?"));
            string[] lv = new string[]
            {
                Lang.T("完全新手", "Just starting"),
                Lang.T("会装软件", "Can install apps"),
                Lang.T("能自己排障", "Can troubleshoot")
            };
            for (int i = 0; i < 3; i++)
            {
                int vi = i;
                levelBtns[i] = QChoice(p, lv[i], i * 184, 24, 176, i == pickLevel, delegate
                {
                    pickLevel = vi;
                    MarkGroup(levelBtns, vi);
                });
            }

            QLabel(p, 72, Lang.T("2 · 这台电脑主要用来做什么？", "2 · What do you mainly use this PC for?"));
            string[] gl = new string[]
            {
                Lang.T("办公学习", "Work / study"),
                Lang.T("游戏娱乐", "Gaming"),
                Lang.T("家用共享", "Family use"),
                Lang.T("电脑店 / 维护", "Repair shop")
            };
            for (int i = 0; i < 4; i++)
            {
                int vi = i;
                goalBtns[i] = QChoice(p, gl[i], i * 138, 96, 130, i == pickGoal, delegate
                {
                    pickGoal = vi;
                    MarkGroup(goalBtns, vi);
                });
            }

            QLabel(p, 144, Lang.T("3 · 现在最想先解决什么？", "3 · What should we tackle first?"));
            string[] pl = new string[]
            {
                Lang.T("电脑卡 / 空间满", "Slow / low space"),
                Lang.T("软件装不上", "App won't install"),
                Lang.T("网络连不上", "Network trouble"),
                Lang.T("先做一次体检", "Run a first check")
            };
            for (int i = 0; i < 4; i++)
            {
                int vi = i;
                painBtns[i] = QChoice(p, pl[i], i * 138, 168, 130, i == pickPain, delegate
                {
                    pickPain = vi;
                    MarkGroup(painBtns, vi);
                });
            }

            Label note = new Label();
            note.Text = Lang.T("答案只保存在本机，用来决定首页先推荐哪张任务卡；之后可在设置里重做。",
                "Answers stay on this PC and only decide which task card is shown first. You can redo it later.");
            note.ForeColor = UiKit.A(120, 132, 150);
            note.Font = new Font(Ui2.FamilyName, 8.5F);
            note.BackColor = Color.Transparent;
            note.Location = new Point(0, 212);
            note.Size = new Size(560, 34);
            p.Controls.Add(note);
        }

        void BuildPage1()
        {
            Panel p = pages[1];
            int n = skinBtns.Length;
            int gap = 12;
            int cw = (560 - gap * (n - 1)) / n;
            for (int i = 0; i < skinBtns.Length; i++)
            {
                int si = i;
                ThemeProfile tp = UiKit.THEMES[i];
                int x = 4 + i * (cw + gap), y = 0;
                RoundBtn b = new SkinCard(tp.Surface, tp.Ink, i, tp.Zh, tp.TagZh);
                b.Font = new Font(Ui2.FamilyName, 10F, FontStyle.Bold);
                b.Size = new Size(cw, 140);
                b.Location = new Point(x, y);
                b.Mark = (i == pickSkin);
                b.TextAlign = ContentAlignment.MiddleCenter;
                b.Click += delegate
                {
                    pickSkin = si;
                    for (int k = 0; k < skinBtns.Length; k++)
                    {
                        skinBtns[k].Mark = (k == si);
                        skinBtns[k].Invalidate();
                    }
                };
                skinBtns[i] = b;
                p.Controls.Add(b);
            }
            Label note = new Label();
            note.Text = Lang.T("3 套材质主题任选其一；现在先进入也可以，之后在外观中心随时切换。",
                "Pick one of 3 material themes. You can also enter first and switch later in Appearance.");
            note.ForeColor = UiKit.A(120, 132, 150);
            note.Font = new Font(Ui2.FamilyName, 8.5F);
            note.BackColor = Color.Transparent;
            note.Location = new Point(4, 152);
            note.Size = new Size(560, 22);
            p.Controls.Add(note);
        }

        readonly RoundBtn[] packBtns = new RoundBtn[3];
        Button bSound;

        void BuildPage2()
        {
            Panel p = pages[2];
            bSound = new RoundBtn(soundOn ? UiKit.A(44, 82, 70) : UiKit.A(60, 40, 44), Color.White);
            bSound.Text = soundOn ? Lang.T("界面音效：开", "Sounds: on") : Lang.T("界面音效：关", "Sounds: off");
            bSound.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
            bSound.Size = new Size(150, 34);
            bSound.Location = new Point(0, 0);
            bSound.Click += delegate
            {
                soundOn = !soundOn;
                bSound.Text = soundOn ? Lang.T("界面音效：开", "Sounds: on") : Lang.T("界面音效：关", "Sounds: off");
                bSound.BackColor = soundOn ? UiKit.A(44, 82, 70) : UiKit.A(60, 40, 44);
                if (soundOn) Sfx.Preview(0);
            };
            p.Controls.Add(bSound);

            Label pc = new Label();
            pc.Text = Lang.T("音色", "Tone");
            pc.ForeColor = UiKit.A(196, 206, 222);
            pc.Font = new Font(Ui2.FamilyName, 9F);
            pc.BackColor = Color.Transparent;
            pc.Location = new Point(176, 8);
            pc.AutoSize = true;
            p.Controls.Add(pc);

            for (int i = 0; i < 3; i++)
            {
                int pi = i;
                RoundBtn b = new RoundBtn(UiKit.A(44, 52, 66), Color.White);
                b.Text = new string[] { Lang.T("清亮", "Bright"), Lang.T("标准", "Normal"), Lang.T("沉稳", "Deep") }[i];
                b.Font = new Font(Ui2.FamilyName, 9F, FontStyle.Bold);
                b.Size = new Size(76, 32);
                b.Location = new Point(220 + i * 84, 1);
                b.BackColor = (i == pickPack) ? UiKit.A(72, 92, 62) : UiKit.A(44, 52, 66);
                b.Click += delegate
                {
                    pickPack = pi;
                    for (int k = 0; k < 3; k++) packBtns[k].BackColor = (k == pi) ? UiKit.A(72, 92, 62) : UiKit.A(44, 52, 66);
                    Sfx.SetPack(pi);
                    Sfx.Preview(0);
                };
                packBtns[i] = b;
                p.Controls.Add(b);
            }

            Line(p, 0, 64, 576,
                Lang.T("关闭窗口 = 进托盘", "Closing hides to the tray"),
                Lang.T("点右上角 ✕ 不是退出；在托盘图标右键「退出」才真正结束，倒计时任务继续跑。", "The X hides it; use tray → Exit to quit. Timers keep running."),
                UiKit.A(52, 200, 176));

            Line(p, 0, 142, 576,
                Lang.T("键盘直接走完全程", "Everything reachable by keyboard"),
                Lang.T("Alt+1…9 切页，Ctrl+Tab 循环，Esc 关弹窗，Tab 有清楚的焦点环。", "Alt+1…9 pages, Ctrl+Tab cycles, Esc closes popups, Tab shows a focus ring."),
                UiKit.A(70, 130, 220));
        }

        void ShowStep(int s)
        {
            step = s;
            string[] caps = new string[]
            {
                Lang.T("先回答三个问题", "Three quick questions"),
                Lang.T("挑一个顺眼的界面风格", "Pick a look that fits you"),
                Lang.T("音效，以及它的脾气", "Sounds, and how it behaves")
            };
            string[] subs = new string[]
            {
                Lang.T("只用来给你排首页的任务卡，答案不会上传。", "Only used to order your task cards. Nothing is uploaded."),
                Lang.T("3 套材质主题：墨海、霜白与云母，表面颗粒与圆角一起换。", "3 material themes: Ink Sea, Frost and Mica, with surface grain and radii shifting together."),
                Lang.T("声音很轻，但关键时刻有存在感；夜间自动收敛。", "Soft by default, present when it matters, quiet at night.")
            };
            cap.Text = caps[s];
            sub.Text = subs[s];
            for (int i = 0; i < 3; i++) pages[i].Visible = (i == s);
            for (int i = 0; i < 3; i++)
                dots[i].BackColor = (i == s) ? UiKit.A(52, 200, 176) : UiKit.A(70, 82, 100);
            bBack.Visible = s > 0;
            bSkip.Visible = s < 2;
            bNext.Text = s < 2 ? Lang.T("下一步", "Next") : Lang.T("开始使用", "Start");
            bSkip.Location = new Point(ClientSize.Width - 260, 396);
            Invalidate();
        }

        void Finish(bool apply)
        {
            bool skinChanged = false;
            try
            {
                if (apply)
                {
                    BeginnerProfile.Save(pickLevel, pickGoal, pickPain);
                    skinChanged = pickSkin != UiKit.SkinIdx;
                    if (skinChanged) UiKit.SetSkin(UiKit.SKIN_NAMES[pickSkin], true);
                    Sfx.SetOn(soundOn);
                    Sfx.SetPack(pickPack);
                }
                MarkDone();
            }
            catch (Exception dg404_1) { Diag.Swallow("FirstRunForm.cs:404", dg404_1); }
            Close();
            if (skinChanged)
            {
                try
                {
                    if (MessageBox.Show("界面风格已保存。整站配色要重新绘一遍才会生效，现在重启吗？\n（选“否”也可以稍后自己重启）",
                        "界面风格", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                        Application.Restart();
                }
                catch (Exception dg414_1) { Diag.Swallow("FirstRunForm.cs:414", dg414_1); }
            }
        }
    }
}


