using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.32 新工具统一外观：深色玻璃、青色强调、紧凑企业排版。</summary>
    static class EnhanceUi
    {
        // v20：30+ 个独立工具窗不再写死深色。所有颜色跟随当前琉璃 / 云母主题，
        // 这样黑、白两套皮肤和独立工具窗是同一套语义色，不会出现“主界面白色、工具窗黑色”。
        public static Color BG { get { return Theme().BgBottom; } }
        public static Color HEAD { get { return Theme().HeadTop; } }
        public static Color CARD { get { return Theme().Surface; } }
        public static Color INPUT { get { return Theme().Input; } }
        public static Color TEXT { get { return Theme().Ink; } }
        public static Color SUB { get { return Theme().Ink2; } }
        public static Color CYAN { get { return Theme().Accent; } }
        public static Color BLUE { get { return Theme().AuraA; } }
        public static Color GREEN { get { return Theme().Success; } }
        public static Color WARN { get { return Theme().Warn; } }
        public static Color RED { get { return Theme().Danger; } }

        static ThemeProfile Theme()
        {
            try { return UiKit.Current ?? ThemeProfile.Build()[0]; }
            catch { return ThemeProfile.Build()[0]; }
        }

        public static Form Form(string title, int w, int h)
        {
            Form f = new Form();
            f.Text = title + " · 栖岚匣";
            // v20：小屏 / 125%-150% DPI 下不再强行弹 1000px 高窗口。
            // 只钳到工作区，并给需要滚动的长表单开启 AutoScroll，避免底部按钮被任务栏吃掉。
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int cw = Math.Min(w, Math.Max(640, wa.Width - 32));
            int chh = Math.Min(h, Math.Max(480, wa.Height - 48));
            bool clamped = (cw < w || chh < h);
            f.ClientSize = new Size(cw, chh);
            f.MinimumSize = new Size(Math.Min(w, cw), Math.Min(h, chh));
            if (clamped) f.AutoScroll = true;
            f.BackColor = BG;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowIcon = false;
            f.MaximizeBox = false;
            f.KeyPreview = true;
            f.Font = new Font("Microsoft YaHei UI", 9F);
            f.Shown += delegate { try { UiKit.DarkCaption(f); } catch { } };
            return f;
        }

        public static Label Head(Form f, string title, string sub)
        {
            Panel band = new Panel();
            band.BackColor = HEAD;
            band.Location = new Point(0, 0);
            band.Size = new Size(f.ClientSize.Width, 78);
            band.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            band.Paint += delegate (object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(0, 0, band.Width, 4), CYAN, BLUE, 0F))
                    g.FillRectangle(lb, 0, 0, band.Width, 3);
                using (Pen p = new Pen(UiKit.AA(40, 45, 212, 191), 1f))
                    g.DrawLine(p, 0, band.Height - 1, band.Width, band.Height - 1);
                // v20：不再依赖 Label 的 ForeColor。白琉璃主题下 UiKit.A 会把浅色映射成深墨色，
                // 页头会出现深字压深底。这里直接用 GDI+ 画死白字与冷白灰副标题，跨主题稳定。
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                using (Font tf = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(255, 255, 255)))
                    g.DrawString(title, tf, tb, new PointF(24, 10));
                using (Font sf = new Font("Microsoft YaHei UI", 8.5F))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(188, 202, 218)))
                using (StringFormat fmt = new StringFormat())
                {
                    fmt.Trimming = StringTrimming.EllipsisCharacter;
                    fmt.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(sub, sf, sb, new RectangleF(25, 46, Math.Max(100, band.Width - 50), 22), fmt);
                }
            };
            f.Controls.Add(band);

            Label t = new Label();
            t.Text = title;
            t.ForeColor = Color.White;
            t.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            t.BackColor = HEAD;
            t.Location = new Point(24, 13);
            t.AutoSize = true;
            t.Visible = false;
            band.Controls.Add(t);

            Label subLbl = new Label();
            subLbl.Text = sub;
            subLbl.ForeColor = Color.FromArgb(188, 202, 218);
            subLbl.Font = new Font("Microsoft YaHei UI", 8.5F);
            subLbl.BackColor = HEAD;
            subLbl.Location = new Point(25, 47);
            subLbl.Size = new Size(f.ClientSize.Width - 48, 20);
            subLbl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            subLbl.Visible = false;
            band.Controls.Add(subLbl);
            return t;
        }

        public static Button Btn(string text, Color bg, int x, int y, int w, int h)
        {
            Button b = V71Ui.Btn(text, bg, x, y, w, h);
            b.Font = new Font("Microsoft YaHei UI", 9F);
            // 主题映射后按钮底色可能变浅（白色琉璃下尤其明显）；此时仍用白字会直接失读。
            // 统一按实际底色重新选一次最高对比的文字色，hover 提亮后也不会掉到白底白字。
            RoundBtn rb = b as RoundBtn;
            if (rb != null)
            {
                // v20：按实际底色从「主题前景 / 白 / 墨黑」里选对比度最高的一种。
                // 黑色琉璃的 Accent 是浅冰蓝，白字会掉到 1.6:1；自动落成深墨字才可读。
                Color best = rb.Fg;
                double bestRatio = UiKit.ContrastRatio(best, rb.Bg);
                Color[] cand = new Color[] { Color.White, UiKit.Current.Ink, Color.FromArgb(12, 16, 22) };
                for (int i = 0; i < cand.Length; i++)
                {
                    double ratio = UiKit.ContrastRatio(cand[i], rb.Bg);
                    if (ratio > bestRatio + 0.2) { best = cand[i]; bestRatio = ratio; }
                }
                rb.Fg = best;
                rb.ForeColor = best;
            }
            return b;
        }

        public static TextBox Box(int x, int y, int w, int h)
        {
            return V71Ui.Box("", x, y, w, h);
        }

        public static Label Note(string text, int x, int y, int w, int h)
        {
            return V71Ui.Note(text, x, y, w, h);
        }

        public static Label Status(Form f)
        {
            Label l = new Label();
            l.Text = "就绪";
            l.ForeColor = SUB;
            l.Font = new Font("Microsoft YaHei UI", 8.5F);
            l.Location = new Point(24, f.ClientSize.Height - 32);
            l.Size = new Size(f.ClientSize.Width - 48, 20);
            l.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            f.Controls.Add(l);
            return l;
        }

        public static Panel Card(int x, int y, int w, int h)
        {
            Panel p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            p.BackColor = CARD;
            bool hot = false;
            p.MouseEnter += delegate { hot = true; p.Invalidate(); };
            p.MouseLeave += delegate { hot = false; p.Invalidate(); };
            p.Paint += delegate (object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rc = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using (GraphicsPath path = UiKit.RoundedPath(rc, 14))
                {
                    // v20：卡片渐变随主题走。黑色琉璃仍是深玻璃，白色琉璃 / 云母改成
                    // 近白到浅灰的纸面渐变，不再在浅色页里嵌一块深色“洞”。
                    ThemeProfile tp = Theme();
                    Color top = UiKit.Blend(tp.Surface, tp.AuraA, tp.Light ? 0.05f : 0.12f);
                    Color bottom = UiKit.Blend(tp.SurfaceAlt, tp.BgBottom, tp.Light ? 0.06f : 0.22f);
                    using (LinearGradientBrush lb = new LinearGradientBrush(rc, top, bottom, 90F))
                        g.FillPath(lb, path);
                    using (Pen pen = new Pen(Color.FromArgb(hot ? 220 : (tp.Light ? 176 : 96), hot ? tp.Accent : tp.Border), hot ? 1.6f : 1f))
                        g.DrawPath(pen, path);
                    // v20.1：卡片顶部加一条 2px 强调线，悬停时点亮；不改变原布局，只强化层级。
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(hot ? 220 : 90, tp.Accent)))
                        g.FillRectangle(br, new Rectangle(18, 0, Math.Max(20, p.Width - 36), 2));
                }
            };
            return p;
        }

        public static TextBox Multi(int x, int y, int w, int h)
        {
            TextBox t = new TextBox();
            t.Multiline = true;
            t.ScrollBars = ScrollBars.Vertical;
            t.BackColor = INPUT;
            t.ForeColor = TEXT;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = new Font("Microsoft YaHei UI", 9F);
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            return t;
        }

        public static ListView List(string[] cols, int[] widths, int x, int y, int w, int h)
        {
            ListView lv = V71Ui.List(cols, widths, x, y, w, h);
            lv.CheckBoxes = false;
            return lv;
        }

        public static void Tip(Control c, string text)
        {
            try
            {
                ToolTip tip = new ToolTip();
                tip.SetToolTip(c, text);
            }
            catch { }
        }

        public static void Say(Form owner, string msg)
        {
            MessageBox.Show(owner, msg, "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Bad(Form owner, string msg)
        {
            MessageBox.Show(owner, msg, "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static string PickOpen(Form owner, string filter)
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = filter;
                d.CheckFileExists = true;
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : "";
            }
        }

        public static string PickSave(Form owner, string filter, string name)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = filter;
                d.FileName = name;
                d.OverwritePrompt = true;
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : "";
            }
        }

        public static string PickFolder(Form owner, string desc)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = desc;
                d.ShowNewFolderButton = true;
                return d.ShowDialog(owner) == DialogResult.OK ? d.SelectedPath : "";
            }
        }
    }
}
