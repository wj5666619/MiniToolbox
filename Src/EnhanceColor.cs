using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShutdownTool
{
    class ColorRulerForm : Form
    {
        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")]
        static extern uint GetPixel(IntPtr hdc, int x, int y);

        Timer timer;
        PictureBox zoom;
        Bitmap zoomSrc, zoomBig;
        Panel swatch;
        Label hex, rgb, hsl, pos, delta, dist, angle;
        CheckBox freeze;
        Point startPoint = Point.Empty;
        bool hasStart;
        Color current = Color.Black;

        public ColorRulerForm()
        {
            Text = "屏幕取色 / 标尺 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(720, 650);
            MinimumSize = new Size(720, 650);
            ShowIcon = false;
            MaximizeBox = false;
            TopMost = true;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } Start(); };

            EnhanceUi.Head(this, "屏幕取色 / 标尺", "全局取色 · 10 倍放大镜 · HEX/RGB/HSL · 两点测距与角度");

            zoom = new PictureBox();
            zoom.Location = new Point(24, 118);
            zoom.Size = new Size(320, 320);
            zoom.BackColor = Color.Black;
            zoom.SizeMode = PictureBoxSizeMode.Normal;
            zoom.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(zoom);

            // 放大镜每帧复用两张位图，避免 60ms 一次反复分配 320×320 造成 GC 抖动。
            zoomSrc = new Bitmap(31, 31, PixelFormat.Format32bppArgb);
            zoomBig = new Bitmap(320, 320, PixelFormat.Format32bppArgb);

            Panel info = EnhanceUi.Card(360, 118, 336, 320);
            Controls.Add(info);

            swatch = new Panel();
            swatch.Location = new Point(20, 18);
            swatch.Size = new Size(84, 84);
            swatch.BackColor = Color.Black;
            swatch.BorderStyle = BorderStyle.FixedSingle;
            info.Controls.Add(swatch);

            Label lh = EnhanceUi.Note("HEX", 118, 18, 50, 18);
            info.Controls.Add(lh);
            hex = new Label();
            hex.Text = "#000000";
            hex.ForeColor = EnhanceUi.TEXT;
            hex.Font = new Font("Consolas", 16F, FontStyle.Bold);
            hex.Location = new Point(118, 38);
            hex.Size = new Size(200, 28);
            info.Controls.Add(hex);

            Label lr = EnhanceUi.Note("RGB", 118, 72, 50, 18);
            info.Controls.Add(lr);
            rgb = new Label();
            rgb.Text = "0, 0, 0";
            rgb.ForeColor = EnhanceUi.SUB;
            rgb.Font = new Font("Microsoft YaHei UI", 10F);
            rgb.Location = new Point(118, 92);
            rgb.Size = new Size(210, 22);
            info.Controls.Add(rgb);

            Label l1 = EnhanceUi.Note("HSL", 20, 128, 50, 18);
            info.Controls.Add(l1);
            hsl = new Label();
            hsl.Text = "0°, 0%, 0%";
            hsl.ForeColor = EnhanceUi.SUB;
            hsl.Font = new Font("Microsoft YaHei UI", 10F);
            hsl.Location = new Point(20, 148);
            hsl.Size = new Size(300, 22);
            info.Controls.Add(hsl);

            Label lp = EnhanceUi.Note("光标坐标", 20, 184, 120, 18);
            info.Controls.Add(lp);
            pos = new Label();
            pos.Text = "0, 0";
            pos.ForeColor = EnhanceUi.TEXT;
            pos.Font = new Font("Consolas", 11F);
            pos.Location = new Point(20, 204);
            pos.Size = new Size(300, 22);
            info.Controls.Add(pos);

            Label ld = EnhanceUi.Note("标尺：从起点到光标", 20, 240, 180, 18);
            info.Controls.Add(ld);
            delta = new Label();
            delta.Text = "ΔX 0  ΔY 0";
            delta.ForeColor = EnhanceUi.CYAN;
            delta.Font = new Font("Consolas", 10F);
            delta.Location = new Point(20, 260);
            delta.Size = new Size(300, 20);
            info.Controls.Add(delta);

            dist = new Label();
            dist.Text = "距离 0 px";
            dist.ForeColor = EnhanceUi.CYAN;
            dist.Font = new Font("Consolas", 10F);
            dist.Location = new Point(20, 282);
            dist.Size = new Size(160, 20);
            info.Controls.Add(dist);

            angle = new Label();
            angle.Text = "角度 0°";
            angle.ForeColor = EnhanceUi.CYAN;
            angle.Font = new Font("Consolas", 10F);
            angle.Location = new Point(180, 282);
            angle.Size = new Size(140, 20);
            info.Controls.Add(angle);

            Button copy = EnhanceUi.Btn("复制 HEX", EnhanceUi.CYAN, 24, 454, 110, 34);
            copy.Click += delegate
            {
                try { Clipboard.SetText(hex.Text); }
                catch { }
            };
            Controls.Add(copy);

            Button setStart = EnhanceUi.Btn("设标尺起点", UiKit.A(167, 139, 250), 146, 454, 118, 34);
            setStart.Click += delegate
            {
                POINT p;
                if (GetCursorPos(out p)) { startPoint = new Point(p.X, p.Y); hasStart = true; UpdateAll(); }
            };
            Controls.Add(setStart);

            Button clear = EnhanceUi.Btn("清除标尺", UiKit.A(71, 85, 105), 274, 454, 96, 34);
            clear.Click += delegate { hasStart = false; UpdateAll(); };
            Controls.Add(clear);

            freeze = new CheckBox();
            freeze.Text = "冻结画面（取色时按空格也行）";
            freeze.ForeColor = EnhanceUi.SUB;
            freeze.BackColor = EnhanceUi.BG;
            freeze.Location = new Point(386, 460);
            freeze.Size = new Size(260, 24);
            freeze.CheckedChanged += delegate { if (freeze.Checked) timer.Stop(); else timer.Start(); };
            Controls.Add(freeze);

            Label note = EnhanceUi.Note("把光标移到目标上即可实时取色；放大镜中心方块就是当前像素。\r\n本窗口置顶，不会挡到任务栏；按 Esc 关闭。",
                24, 504, 672, 46);
            Controls.Add(note);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 600, 594, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            timer = new Timer();
            timer.Interval = 100;
            timer.Tick += delegate { UpdateAll(); };
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                if (e.KeyCode == Keys.Space)
                {
                    freeze.Checked = !freeze.Checked;
                    e.Handled = true;
                }
            };
        }

        void Start()
        {
            Point m = Cursor.Position;
            Location = new Point(Math.Max(0, m.X - ClientSize.Width - 20), Math.Max(0, m.Y - 200));
            if (Location.X < 0) Location = new Point(20, 20);
            timer.Start();
        }

        void UpdateAll()
        {
            POINT p;
            if (!GetCursorPos(out p)) return;
            IntPtr dc = GetDC(IntPtr.Zero);
            uint v = 0;
            try { v = GetPixel(dc, p.X, p.Y); }
            finally { ReleaseDC(IntPtr.Zero, dc); }
            int r = (int)(v & 0xFF), g = (int)((v >> 8) & 0xFF), b = (int)((v >> 16) & 0xFF);
            current = Color.FromArgb(r, g, b);
            swatch.BackColor = current;
            hex.Text = "#" + r.ToString("X2") + g.ToString("X2") + b.ToString("X2");
            rgb.Text = r + ", " + g + ", " + b;
            double hh, ss, ll;
            ToHsl(current, out hh, out ss, out ll);
            hsl.Text = hh.ToString("0") + "°, " + (ss * 100).ToString("0") + "%, " + (ll * 100).ToString("0") + "%";
            pos.Text = p.X + ", " + p.Y;

            if (hasStart)
            {
                int dx = p.X - startPoint.X, dy = p.Y - startPoint.Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                if (ang < 0) ang += 360;
                delta.Text = "ΔX " + dx + "  ΔY " + dy;
                dist.Text = "距离 " + d.ToString("0.0") + " px";
                angle.Text = "角度 " + ang.ToString("0.0") + "°";
            }
            else
            {
                delta.Text = "ΔX —  ΔY —";
                dist.Text = "距离 —";
                angle.Text = "角度 —";
            }

            DrawZoom(p.X, p.Y);
        }

        void DrawZoom(int cx, int cy)
        {
            const int span = 31;
            Rectangle vs = SystemInformation.VirtualScreen;
            int sx = cx - span / 2, sy = cy - span / 2;
            if (sx < vs.Left) sx = vs.Left;
            if (sy < vs.Top) sy = vs.Top;
            if (sx > vs.Right - span) sx = vs.Right - span;
            if (sy > vs.Bottom - span) sy = vs.Bottom - span;
            using (Graphics g = Graphics.FromImage(zoomSrc))
                g.CopyFromScreen(sx, sy, 0, 0, new Size(span, span));
            using (Graphics g = Graphics.FromImage(zoomBig))
            {
                g.Clear(Color.Black);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(zoomSrc, 0, 0, 320, 320);
                int cell = 320 / span;
                using (Pen grid = new Pen(Color.FromArgb(50, 255, 255, 255), 1f))
                {
                    for (int i = 1; i < span; i++)
                    {
                        g.DrawLine(grid, i * cell, 0, i * cell, 320);
                        g.DrawLine(grid, 0, i * cell, 320, i * cell);
                    }
                }
                using (Pen cross = new Pen(Color.FromArgb(220, 255, 80, 80), 2f))
                {
                    g.DrawLine(cross, 160, 100, 160, 140);
                    g.DrawLine(cross, 100, 160, 140, 160);
                }
                using (Pen box = new Pen(Color.White, 2f))
                    g.DrawRectangle(box, 160 - cell / 2, 160 - cell / 2, cell, cell);
            }
            zoom.Image = zoomBig;
            zoom.Invalidate();
        }

        static void ToHsl(Color c, out double h, out double s, out double l)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2.0;
            if (max == min) { h = 0; s = 0; }
            else
            {
                double d = max - min;
                s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
                if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
                else if (max == g) h = (b - r) / d + 2;
                else h = (r - g) / d + 4;
                h *= 60;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { timer.Stop(); timer.Dispose(); } catch { }
            try { zoom.Image = null; } catch { }
            try { if (zoomBig != null) { zoomBig.Dispose(); zoomBig = null; } } catch { }
            try { if (zoomSrc != null) { zoomSrc.Dispose(); zoomSrc = null; } } catch { }
            base.OnFormClosed(e);
            EnhanceRuntime.TrimQuiet();
        }
    }
}
