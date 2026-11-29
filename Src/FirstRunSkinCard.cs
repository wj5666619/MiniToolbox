using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    // 首次引导的皮肤选择卡：左侧名称/说明，右侧一张 86×96 的迷你界面预览。
    // 直接复用 RoundBtn 的圆角、描边和选中光环，只在上面补内容，避免再维护一套按钮底板。
    class SkinCard : RoundBtn
    {
        readonly int skin;
        readonly string title;
        readonly string desc;

        public SkinCard(Color bg, Color fg, int skinIndex, string cardTitle, string cardDesc)
            : base(bg, fg)
        {
            skin = skinIndex;
            title = cardTitle ?? "";
            desc = cardDesc ?? "";
            Text = "";
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // 卡面固定用纸白：引导窗本身是深底，若跟着按钮主题走会变成深灰，
            // 上面这行墨色标题就看不见了。
            Rectangle rc = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UiKit.RoundedPath(rc, 16))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 252, 243))) g.FillPath(bg, path);
                using (Pen edge = new Pen(Color.FromArgb(210, 198, 176), 1f)) g.DrawPath(edge, path);
            }

            bool paper = skin == 1;
            Color titleColor = UiKit.Ink;
            Color descColor = Color.FromArgb(92, 80, 62);

            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (Font tf = new Font(Ui2.FamilyName, 10.2F, FontStyle.Bold))
                using (SolidBrush tb = new SolidBrush(titleColor))
                    g.DrawString(title, tf, tb, new RectangleF(18, 18, 144, 24), sf);
                using (StringFormat df = new StringFormat())
                {
                    df.Trimming = StringTrimming.EllipsisWord;
                    df.FormatFlags = StringFormatFlags.LineLimit;
                    using (Font dfont = new Font(Ui2.FamilyName, 8.3F, FontStyle.Regular))
                    using (SolidBrush db = new SolidBrush(descColor))
                        g.DrawString(desc, dfont, db, new RectangleF(18, 46, 138, 70), df);
                }
            }

            Rectangle pv = new Rectangle(170, 18, 92, 100);
            DrawPreview(g, pv, paper);
            if (Mark)
            {
                using (GraphicsPath path = UiKit.RoundedPath(new Rectangle(1, 1, Width - 2, Height - 2), 18))
                using (Pen p = new Pen(Color.FromArgb(196, 145, 62), 2.2f))
                    g.DrawPath(p, path);
            }
        }

        void DrawPreview(Graphics g, Rectangle r, bool paper)
        {
            Color bg = paper ? UiKit.PaperBg : Color.FromArgb(10, 15, 12);
            Color head = paper ? Color.FromArgb(44, 38, 29) : Color.FromArgb(27, 38, 33);
            Color card = paper ? UiKit.PaperCard : Color.FromArgb(33, 44, 38);
            Color accent = paper ? Color.FromArgb(196, 145, 62) : Color.FromArgb(63, 183, 154);
            Color edge = paper ? Color.FromArgb(176, 162, 138) : Color.FromArgb(52, 74, 62);

            using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, r);
            using (SolidBrush b = new SolidBrush(head)) g.FillRectangle(b, r.X, r.Y, r.Width, 16);
            using (Pen p = new Pen(edge, 1f)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
            using (SolidBrush b = new SolidBrush(accent)) g.FillRectangle(b, r.X + 8, r.Y + 7, 18, 2);

            Rectangle[] cr = new Rectangle[]
            {
                new Rectangle(r.X + 7, r.Y + 25, 38, 28),
                new Rectangle(r.X + 50, r.Y + 25, 36, 28),
                new Rectangle(r.X + 7, r.Y + 58, 38, 28),
                new Rectangle(r.X + 50, r.Y + 58, 36, 28)
            };
            for (int i = 0; i < cr.Length; i++)
            {
                using (SolidBrush b = new SolidBrush(card)) g.FillRectangle(b, cr[i]);
                using (Pen p = new Pen(edge, 1f)) g.DrawRectangle(p, cr[i].X, cr[i].Y, cr[i].Width - 1, cr[i].Height - 1);
                using (SolidBrush b = new SolidBrush(accent))
                    g.FillRectangle(b, cr[i].X + 4, cr[i].Y + 4, 8, 8);
            }
            using (SolidBrush b = new SolidBrush(accent))
                g.FillRectangle(b, r.X + 8, r.Bottom - 11, 34, 2);
            using (Pen p = new Pen(paper ? Color.FromArgb(150, 96, 78) : accent, 1f))
                g.DrawLine(p, r.X + 60, r.Bottom - 13, r.Right - 10, r.Bottom - 13);
        }
    }
}
