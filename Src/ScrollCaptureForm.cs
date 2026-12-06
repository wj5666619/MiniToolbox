using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// 滚动长截图：框选一块内容区域后，向目标窗口发送滚轮消息，逐帧抓取并按重叠行拼接。
    /// 独立实现，不依赖外部截图库；只在用户点击“开始”后运行，不常驻。
    /// </summary>
    class ScrollCaptureForm : Form
    {
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        const uint WM_MOUSEWHEEL = 0x020A;
        const uint GA_ROOT = 2;

        bool en;
        Rectangle region;
        IntPtr target;
        Label status;
        Button pick;
        Button start;
        Button close;
        bool busy;

        string L(string zh, string et) { return en ? et : zh; }

        public ScrollCaptureForm() : this(Lang.Id == Lang.EN) { }

        public ScrollCaptureForm(bool enUs)
        {
            en = enUs;
            Text = L("滚动长截图 · 栖岚匣", "Scrolling Capture · PerchMist");
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(640, 430);
            MinimumSize = new Size(560, 400);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, L("滚动长截图", "Scrolling capture"),
                L("框选网页或文档内容，自动滚轮抓取并拼接；本机处理，不上传", "Select content, auto-scroll and stitch locally; nothing uploaded"));

            Label tip = new Label();
            tip.Text = L(
                "用法：先把要截的网页 / 文档滚到顶部，点「框选区域」框住正文；再点「开始」。\n程序会向框选位置下的窗口发送滚轮，逐帧拼接，完成后打开标注器。",
                "Put the page at the top, click Select region and frame the content; then Start.\nThe app sends wheel messages to the window under the region, stitches frames, then opens the editor.");
            tip.ForeColor = EnhanceUi.SUB;
            tip.Location = new Point(24, 104);
            tip.Size = new Size(592, 52);
            tip.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(tip);

            pick = EnhanceUi.Btn(L("框选区域", "Select region"), UiKit.A(59, 130, 246), 24, 172, 132, 38);
            pick.Click += delegate { Pick(); };
            Controls.Add(pick);

            start = EnhanceUi.Btn(L("开始滚动截图", "Start capture"), EnhanceUi.CYAN, 168, 172, 152, 38);
            start.Click += delegate { BeginCapture(); };
            Controls.Add(start);

            close = EnhanceUi.Btn(L("关闭", "Close"), UiKit.A(51, 58, 70), 332, 172, 92, 38);
            close.Click += delegate { if (!busy) Close(); };
            Controls.Add(close);

            status = new Label();
            status.Text = L("尚未选择区域", "No region selected");
            status.ForeColor = EnhanceUi.SUB;
            status.Location = new Point(24, 230);
            status.Size = new Size(590, 110);
            status.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(status);

            Label note = new Label();
            note.Text = L(
                "边界：只对支持鼠标滚轮的内容有效；固定表头、懒加载、横向滚动页面可能拼接失败。\n失败不会覆盖原图，也不会写注册表或安装驱动。",
                "Boundary: works with wheel-scrollable content; fixed headers, lazy loading and horizontal pages may fail.\nFailure never overwrites originals, writes registry or installs drivers.");
            note.ForeColor = UiKit.A(120, 132, 148);
            note.Location = new Point(24, 350);
            note.Size = new Size(590, 52);
            note.Font = new Font("Microsoft YaHei UI", 8.5F);
            Controls.Add(note);

            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (busy) { e.Cancel = true; }
            };
        }

        void Pick()
        {
            Hide();
            Application.DoEvents();
            Rectangle r = PickRegion();
            Show();
            Activate();
            if (r.Width < 80 || r.Height < 60)
            {
                status.Text = L("区域太小，已取消。请至少框选 80×60 像素。", "Region too small; select at least 80x60.");
                return;
            }
            region = r;
            Point c = new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
            IntPtr child = WindowFromPoint(c);
            target = GetAncestor(child, GA_ROOT);
            status.Text = L("已选区域：", "Region: ") + r.X + "," + r.Y + " · " + r.Width + "×" + r.Height +
                L("\n目标窗口：", "\nTarget: ") + (target == IntPtr.Zero ? L("未识别（仍会尝试发送滚轮）", "not detected (wheel will still be sent)") : ("0x" + target.ToInt64().ToString("X")));
        }

        void BeginCapture()
        {
            if (busy) return;
            if (region.Width < 80 || region.Height < 60)
            {
                status.Text = L("请先框选区域。", "Select a region first.");
                return;
            }
            busy = true;
            pick.Enabled = start.Enabled = false;
            status.Text = L("准备中：先把目标滚到顶部…", "Preparing: scrolling target to top…");
            status.ForeColor = EnhanceUi.CYAN;
            Update();
            Application.DoEvents();

            try
            {
                Hide();
                if (target != IntPtr.Zero) SetForegroundWindow(target);
                System.Threading.Thread.Sleep(350);
                Point c = new Point(region.Left + region.Width / 2, region.Top + region.Height / 2);
                IntPtr wheelTarget = WindowFromPoint(c);
                if (wheelTarget == IntPtr.Zero) wheelTarget = target;

                // 先向上滚，尽量回到内容顶部；对已经到顶的页面无害。
                for (int i = 0; i < 12; i++)
                {
                    SendWheel(wheelTarget, c, 120);
                    System.Threading.Thread.Sleep(80);
                }
                System.Threading.Thread.Sleep(250);

                Bitmap result = Grab(region);
                if (result == null) throw new Exception(L("首帧抓取失败。", "First frame failed."));

                List<int[]> rows = new List<int[]>();
                for (int y = 0; y < result.Height; y++) rows.Add(RowSig(result, y));

                int identical = 0;
                int frames = 1;
                int maxH = 20000;
                List<int[]> last = rows;
                for (int i = 0; i < 36 && result.Height < maxH; i++)
                {
                    SendWheel(wheelTarget, c, -120);
                    System.Threading.Thread.Sleep(260);
                    Application.DoEvents();
                    Bitmap frame = Grab(region);
                    if (frame == null) break;
                    List<int[]> fs = new List<int[]>();
                    for (int y = 0; y < frame.Height; y++) fs.Add(RowSig(frame, y));

                    if (SameRows(last, fs))
                    {
                        identical++;
                        frame.Dispose();
                        if (identical >= 2) break;
                        continue;
                    }
                    identical = 0;

                    int overlap = FindOverlap(rows, fs);
                    if (overlap <= 0)
                    {
                        frame.Dispose();
                        throw new Exception(L("未找到连续重叠区域，可能页面已到底或内容为固定表头。", "No continuous overlap found; page may be at the end or has a fixed header."));
                    }
                    int append = frame.Height - overlap;
                    if (append <= 0) { frame.Dispose(); break; }
                    if (result.Height + append > maxH)
                    {
                        frame.Dispose();
                        break;
                    }

                    Bitmap merged = new Bitmap(result.Width, result.Height + append, PixelFormat.Format24bppRgb);
                    using (Graphics g = Graphics.FromImage(merged))
                    {
                        g.DrawImageUnscaled(result, 0, 0);
                        g.DrawImage(frame, new Rectangle(0, result.Height, frame.Width, append),
                            new Rectangle(0, overlap, frame.Width, append), GraphicsUnit.Pixel);
                    }
                    result.Dispose();
                    result = merged;
                    for (int y = overlap; y < frame.Height; y++) rows.Add(fs[y]);
                    last = fs;
                    frame.Dispose();
                    frames++;
                    status.Text = L("已抓取 ", "Captured ") + frames + L(" 段 · 高度 ", " frames · height ") + result.Height + " px";
                    status.ForeColor = EnhanceUi.CYAN;
                    Update();
                    Application.DoEvents();
                }

                Show();
                Activate();
                if (result.Height <= region.Height + 4)
                    status.Text = L("页面没有产生新内容；可能已到底，或该区域不支持滚轮。", "No new content; page may be at the end or the region does not scroll.");
                else
                    status.Text = L("完成：", "Done: ") + frames + L(" 段，输出高度 ", " frames, height ") + result.Height + " px。正在打开标注器…";

                string dir = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "截图");
                try { Directory.CreateDirectory(dir); } catch { }
                string file = Path.Combine(dir, "scroll_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                try { result.Save(file, ImageFormat.Png); } catch { }

                using (ShotEditForm sef = new ShotEditForm(result, en))
                {
                    sef.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                Show();
                Activate();
                status.ForeColor = UiKit.A(248, 113, 113);
                status.Text = L("失败：", "Failed: ") + ex.Message;
            }
            finally
            {
                busy = false;
                pick.Enabled = start.Enabled = true;
                Show();
                Activate();
            }
        }

        void SendWheel(IntPtr h, Point screen, int delta)
        {
            if (h == IntPtr.Zero) return;
            int wp = (delta < 0 ? -120 : 120) << 16;
            int lp = (screen.Y << 16) | (screen.X & 0xFFFF);
            PostMessage(h, WM_MOUSEWHEEL, (IntPtr)wp, (IntPtr)lp);
        }

        Bitmap Grab(Rectangle r)
        {
            try
            {
                Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
                using (Graphics g = Graphics.FromImage(b))
                    g.CopyFromScreen(r.Left, r.Top, 0, 0, r.Size, CopyPixelOperation.SourceCopy);
                return b;
            }
            catch { return null; }
        }

        public static int[] RowSig(Bitmap b, int y)
        {
            int step = Math.Max(4, b.Width / 48);
            int n = Math.Max(1, b.Width / step);
            int[] s = new int[n];
            for (int i = 0; i < n; i++)
            {
                Color c = b.GetPixel(Math.Min(b.Width - 1, i * step), y);
                s[i] = (c.R * 30 + c.G * 59 + c.B * 11) / 100;
            }
            return s;
        }

        public static bool SameRows(List<int[]> a, List<int[]> b)
        {
            if (a == null || b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                int[] x = a[i];
                int[] y = b[i];
                if (x.Length != y.Length) return false;
                for (int j = 0; j < x.Length; j++)
                    if (Math.Abs(x[j] - y[j]) > 4) return false;
            }
            return true;
        }

        public static int FindOverlap(List<int[]> result, List<int[]> frame)
        {
            int h = frame.Count;
            int resH = result.Count;
            int max = Math.Min(h - 8, Math.Min(600, resH - 4));
            int best = -1;
            long bestScore = long.MaxValue;
            for (int ov = 12; ov <= max; ov++)
            {
                long sum = 0;
                int n = 0;
                for (int i = 0; i < ov; i += 2)
                {
                    int[] a = result[resH - ov + i];
                    int[] b = frame[i];
                    if (a.Length != b.Length) { sum = long.MaxValue / 2; break; }
                    for (int j = 0; j < a.Length; j += 2)
                    {
                        sum += Math.Abs(a[j] - b[j]);
                        n++;
                    }
                }
                if (n == 0) continue;
                long score = sum / n;
                if (score < bestScore) { bestScore = score; best = ov; }
            }
            return bestScore <= 16 ? best : -1;
        }

        Rectangle PickRegion()
        {
            Rectangle full = Rectangle.Empty;
            foreach (Screen s in Screen.AllScreens) full = Rectangle.Union(full, s.Bounds);
            Form ov = new Form();
            ov.FormBorderStyle = FormBorderStyle.None;
            ov.StartPosition = FormStartPosition.Manual;
            ov.Bounds = full;
            ov.BackColor = Color.Black;
            ov.Opacity = 0.35;
            ov.TopMost = true;
            ov.ShowInTaskbar = false;
            ov.Cursor = Cursors.Cross;
            Rectangle sel = Rectangle.Empty;
            Point p0 = Point.Empty;
            bool drag = false;
            ov.MouseDown += delegate (object s, MouseEventArgs e) { p0 = e.Location; drag = true; };
            ov.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!drag) return;
                sel = new Rectangle(Math.Min(p0.X, e.X), Math.Min(p0.Y, e.Y), Math.Abs(p0.X - e.X), Math.Abs(p0.Y - e.Y));
                ov.Invalidate();
            };
            ov.MouseUp += delegate { drag = false; ov.Close(); };
            ov.Paint += delegate (object s, PaintEventArgs e)
            {
                if (sel.Width > 0 && sel.Height > 0)
                {
                    using (Pen pen = new Pen(UiKit.A(96, 165, 250), 2)) e.Graphics.DrawRectangle(pen, sel);
                    using (SolidBrush b = new SolidBrush(UiKit.AA(24, 165, 250, 96))) e.Graphics.FillRectangle(b, sel);
                }
            };
            ov.ShowDialog();
            if (sel.Width <= 0 || sel.Height <= 0) return Rectangle.Empty;
            return new Rectangle(full.Left + sel.X, full.Top + sel.Y, sel.Width, sel.Height);
        }
    }
}
