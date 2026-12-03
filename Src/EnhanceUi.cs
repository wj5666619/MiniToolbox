using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.32 新工具统一外观：深色玻璃、青色强调、紧凑企业排版。</summary>
    static class EnhanceUi
    {
        public static readonly Color BG = UiKit.A(15, 19, 26);
        public static readonly Color HEAD = UiKit.A(21, 27, 37);
        public static readonly Color CARD = UiKit.A(28, 34, 44);
        public static readonly Color INPUT = UiKit.A(23, 28, 36);
        public static readonly Color TEXT = UiKit.A(232, 238, 248);
        public static readonly Color SUB = UiKit.A(150, 163, 182);
        public static readonly Color CYAN = UiKit.A(45, 212, 191);
        public static readonly Color BLUE = UiKit.A(96, 165, 250);
        public static readonly Color GREEN = UiKit.A(74, 222, 128);
        public static readonly Color WARN = UiKit.A(250, 190, 90);
        public static readonly Color RED = UiKit.A(248, 113, 113);

        public static Form Form(string title, int w, int h)
        {
            Form f = new Form();
            f.Text = title + " · 栖岚匣";
            f.BackColor = BG;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(w, h);
            f.MinimumSize = new Size(w, h);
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
            };
            f.Controls.Add(band);

            Label t = new Label();
            t.Text = title;
            t.ForeColor = TEXT;
            t.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            t.BackColor = HEAD;
            t.Location = new Point(24, 13);
            t.AutoSize = true;
            band.Controls.Add(t);

            Label subLbl = new Label();
            subLbl.Text = sub;
            subLbl.ForeColor = SUB;
            subLbl.Font = new Font("Microsoft YaHei UI", 8.5F);
            subLbl.BackColor = HEAD;
            subLbl.Location = new Point(25, 47);
            subLbl.Size = new Size(f.ClientSize.Width - 48, 20);
            subLbl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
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
                Color c = UiKit.ContrastRatio(UiKit.Current.Ink, rb.Bg) >= UiKit.ContrastRatio(rb.Fg, rb.Bg)
                    ? UiKit.Current.Ink : rb.Fg;
                rb.Fg = c;
                rb.ForeColor = c;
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
            p.Paint += delegate (object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle rc = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using (GraphicsPath path = UiKit.RoundedPath(rc, 14))
                {
                    using (LinearGradientBrush lb = new LinearGradientBrush(rc, UiKit.A(34, 41, 53), UiKit.A(24, 29, 37), 90F))
                        g.FillPath(lb, path);
                    using (Pen pen = new Pen(UiKit.A(49, 59, 75), 1f))
                        g.DrawPath(pen, path);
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
