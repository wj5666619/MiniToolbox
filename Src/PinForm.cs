using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// 桌面贴图：把截图钉在屏幕上，支持拖动、滚轮缩放、Ctrl+滚轮调透明度、
    /// 双击关闭、右键复制/另存/还原比例。独立实现，不依赖第三方截图库。
    /// </summary>
    class PinForm : Form
    {
        Bitmap img;
        bool en;
        float zoom = 1f;
        float opacity = 1f;
        bool dragging;
        Point dragScreen;
        Point formStart;
        Rectangle work;

        string L(string zh, string et) { return en ? et : zh; }

        public PinForm(Bitmap bmp, bool enUs)
        {
            if (bmp == null) throw new ArgumentNullException("bmp");
            img = bmp;
            en = enUs;
            work = Screen.PrimaryScreen.WorkingArea;

            Text = L("桌面贴图 · 栖岚匣", "Desktop Pin · PerchMist");
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = UiKit.A(17, 21, 27);
            Padding = new Padding(1);
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Font = new Font("Microsoft YaHei UI", 9F);

            float fit = Math.Min(1f, Math.Min((work.Width * 0.82f) / img.Width, (work.Height * 0.82f) / img.Height));
            zoom = Math.Max(0.08f, fit);
            ApplySize();

            Point at = Cursor.Position;
            Location = new Point(at.X - 48, at.Y - 40);
            ClampToWork();

            MouseDown += delegate (object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragging = true;
                dragScreen = Cursor.Position;
                formStart = Location;
                Cursor = Cursors.SizeAll;
            };
            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!dragging) return;
                Point now = Cursor.Position;
                Location = new Point(formStart.X + (now.X - dragScreen.X), formStart.Y + (now.Y - dragScreen.Y));
            };
            MouseUp += delegate
            {
                if (!dragging) return;
                dragging = false;
                Cursor = Cursors.Hand;
                ClampToWork();
            };
            MouseDoubleClick += delegate { Close(); };
            MouseWheel += delegate (object s, MouseEventArgs e)
            {
                if ((ModifierKeys & Keys.Control) == Keys.Control)
                {
                    opacity = Math.Max(0.25f, Math.Min(1f, opacity + (e.Delta > 0 ? 0.05f : -0.05f)));
                    Opacity = opacity;
                }
                else
                {
                    float old = zoom;
                    zoom = Math.Max(0.08f, Math.Min(4f, zoom * (e.Delta > 0 ? 1.1f : 0.9f)));
                    if (zoom < 0.12f) zoom = 0.12f;
                    Point anchor = PointToScreen(e.Location);
                    ApplySize();
                    // 以鼠标位置为锚点缩放，避免贴图跑出屏幕
                    Location = new Point(anchor.X - (int)(e.X * (zoom / old)), anchor.Y - (int)(e.Y * (zoom / old)));
                    ClampToWork();
                }
                Invalidate();
            };
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                if (e.Control && e.KeyCode == Keys.C) Copy();
            };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.BackColor = UiKit.A(28, 34, 43);
            menu.ForeColor = UiKit.A(228, 234, 244);
            menu.Items.Add(L("复制图片", "Copy image"), null, delegate { Copy(); });
            menu.Items.Add(L("另存为 PNG", "Save as PNG"), null, delegate { SaveAs(); });
            menu.Items.Add(L("适应屏幕", "Fit to screen"), null, delegate { Fit(); });
            menu.Items.Add(L("原始比例 100%", "Actual size 100%"), null, delegate { zoom = 1f; ApplySize(); ClampToWork(); Invalidate(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L("关闭贴图", "Close pin"), null, delegate { Close(); });
            ContextMenuStrip = menu;

            Shown += delegate { Cursor = Cursors.Hand; };
        }

        void ApplySize()
        {
            int w = Math.Max(24, (int)Math.Round(img.Width * zoom) + 2);
            int h = Math.Max(24, (int)Math.Round(img.Height * zoom) + 2);
            ClientSize = new Size(w, h);
        }

        void Fit()
        {
            float fit = Math.Min(1f, Math.Min((work.Width * 0.82f) / img.Width, (work.Height * 0.82f) / img.Height));
            zoom = Math.Max(0.08f, fit);
            ApplySize();
            ClampToWork();
            Invalidate();
        }

        void ClampToWork()
        {
            int x = Math.Max(work.Left + 4, Math.Min(Location.X, work.Right - Width - 4));
            int y = Math.Max(work.Top + 4, Math.Min(Location.Y, work.Bottom - Height - 4));
            Location = new Point(x, y);
        }

        void Copy()
        {
            try { Clipboard.SetImage(img); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void SaveAs()
        {
            SaveFileDialog sd = new SaveFileDialog();
            sd.Filter = "PNG 图片|*.png";
            sd.FileName = "pin_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            try
            {
                string dir = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "截图");
                Directory.CreateDirectory(dir);
                sd.InitialDirectory = dir;
            }
            catch { }
            if (sd.ShowDialog(this) != DialogResult.OK) return;
            try { img.Save(sd.FileName, ImageFormat.Png); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.InterpolationMode = zoom >= 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(img, new Rectangle(1, 1, ClientSize.Width - 2, ClientSize.Height - 2));

            using (Pen pen = new Pen(UiKit.A(96, 165, 250), 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            string badge = (int)Math.Round(zoom * 100) + "%";
            using (Font f = new Font("Consolas", 8.5F))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(150, 10, 14, 20)))
            using (SolidBrush fore = new SolidBrush(Color.FromArgb(220, 230, 240, 250)))
            {
                SizeF sz = g.MeasureString(badge, f);
                Rectangle br = new Rectangle(Width - (int)sz.Width - 12, Height - (int)sz.Height - 8, (int)sz.Width + 8, (int)sz.Height + 4);
                g.FillRectangle(back, br);
                g.DrawString(badge, f, fore, br.X + 4, br.Y + 2);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { if (img != null) img.Dispose(); } catch { }
            img = null;
        }
    }
}
