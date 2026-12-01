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
    class SplashForm : Form
    {
        System.Windows.Forms.Timer tm;
        System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
        bool finished;
        static Image splashFrames;
        static Image splashArt;
        static bool splashLoaded;
        public Action OnDone;

        const int W = 600, H = 360;
        const int FrameCols = 6, FrameRows = 5, FrameW = 600, FrameH = 360;
        const double FrameFps = 15.0;
        const double T_IN_END = 0.32, T_HOLD = 2.35, T_OUT = 0.35;

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, H);
            BackColor = UiKit.A(9, 11, 15);
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Opacity = 0;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            tm = new System.Windows.Forms.Timer();
            tm.Interval = 20;
            tm.Tick += (s2, e2) => Step();
            tm.Start();
            sw.Start();
            MouseDown += (s2, e2) => { if (sw.Elapsed.TotalSeconds > 0.12) Finish(); };
            KeyDown += (s2, e2) => { if (e2.KeyCode == Keys.Escape || e2.KeyCode == Keys.Space || e2.KeyCode == Keys.Enter) Finish(); };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                using (System.Drawing.Drawing2D.GraphicsPath gp = RoundRect(new Rectangle(0, 0, Width, Height), 22))
                    Region = new Region(gp);
            }
            catch (Exception dg62_1) { Diag.Swallow("SplashForm.cs:62", dg62_1); }
        }

        static System.Drawing.Drawing2D.GraphicsPath RoundRect(Rectangle r, int rad)
        {
            System.Drawing.Drawing2D.GraphicsPath p = new System.Drawing.Drawing2D.GraphicsPath();
            rad = (int)Math.Round(rad * UiKit.SkinRadScale);
            if (rad < 3) rad = 3;
            int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void DrawTracked(Graphics g, string txt, Font f, Brush br, float centerY, float tracking)
        {
            if (txt == null || txt.Length == 0) return;
            float[] w = new float[txt.Length];
            float total = 0;
            for (int i = 0; i < txt.Length; i++)
            {
                w[i] = g.MeasureString(txt.Substring(i, 1), f, new PointF(0, 0), StringFormat.GenericTypographic).Width;
                if (txt[i] == ' ') w[i] += f.Size * 0.34f;      // 逐字画时空格宽度会被算成 0，这里补回来
                total += w[i];
            }
            total += tracking * (txt.Length - 1);
            float x = (W - total) / 2f;
            for (int i = 0; i < txt.Length; i++)
            {
                if (txt[i] != ' ')
                    g.DrawString(txt.Substring(i, 1), f, br, new PointF(x, centerY), StringFormat.GenericTypographic);
                x += w[i] + tracking;
            }
        }

        void DrawTracked(Graphics g, string txt, Font f, Color c, float centerY, float tracking)
        {
            using (SolidBrush b = new SolidBrush(c)) DrawTracked(g, txt, f, b, centerY, tracking);
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            try { tm.Stop(); } catch (Exception dg131_1) { Diag.Swallow("SplashForm.cs:131", dg131_1); }
            try { Close(); } catch (Exception dg132_1) { Diag.Swallow("SplashForm.cs:132", dg132_1); }
            Action d = OnDone;
            OnDone = null;
            if (d != null) { try { d(); } catch (Exception dg135_1) { Diag.Swallow("SplashForm.cs:135", dg135_1); } }
        }

        void Step()
        {
            double T = sw.Elapsed.TotalSeconds;
            if (T < T_IN_END) Opacity = T / T_IN_END;
            else if (T < T_HOLD) Opacity = 1;
            else
            {
                double k = (T - T_HOLD) / T_OUT;
                Opacity = Math.Max(0.0, 1.0 - k);
                if (k >= 1) { Finish(); return; }
            }
            Invalidate();
        }

        static void LoadSplash()
        {
            if (splashLoaded) return;
            splashLoaded = true;
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShutdownTool.SplashFrames.jpg"))
                {
                    if (s != null)
                        using (Image tmp = Image.FromStream(s))
                            splashFrames = new Bitmap(tmp);
                }
            }
            catch (Exception dgFrames) { Diag.Swallow("SplashForm.cs:frames", dgFrames); }
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ShutdownTool.SplashArt.jpg"))
                {
                    if (s != null)
                        using (Image tmp = Image.FromStream(s))
                            splashArt = new Bitmap(tmp);
                }
            }
            catch (Exception dgArt) { Diag.Swallow("SplashForm.cs:art", dgArt); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Rectangle rc = ClientRectangle;
            double T = sw.Elapsed.TotalSeconds;
            int cx = W / 2;

            LoadSplash();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (splashFrames != null)
            {
                int total = FrameCols * FrameRows;
                int fi = ((int)(T * FrameFps)) % total;
                Rectangle src = new Rectangle((fi % FrameCols) * FrameW, (fi / FrameCols) * FrameH, FrameW, FrameH);
                g.DrawImage(splashFrames, rc, src, GraphicsUnit.Pixel);
            }
            else if (splashArt != null) g.DrawImage(splashArt, rc);
            else
            {
                using (LinearGradientBrush lb = new LinearGradientBrush(rc, UiKit.A(18, 27, 23), UiKit.A(5, 7, 7), 90f))
                    g.FillRectangle(lb, rc);
            }

            // 底部极轻压暗，保证文字在 125%/150% DPI 下仍可读
            int scrimY = (int)(H * 0.64);
            using (LinearGradientBrush sb = new LinearGradientBrush(
                new Rectangle(0, scrimY, W, H - scrimY), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(26, 0, 0, 0), 90f))
                g.FillRectangle(sb, 0, scrimY, W, H - scrimY);

            double inK = Math.Min(1.0, T / 0.46);
            double ease = 1 - Math.Pow(1 - inK, 3);
            int aIn = (int)(255 * Math.Min(1.0, inK * 1.15));
            float rise = (float)(9 * (1 - ease));

            float titleY = (float)(H * 0.681) + rise;
            using (Font f = new Font("Microsoft YaHei UI", 23F, FontStyle.Bold))
            using (LinearGradientBrush tb = new LinearGradientBrush(
                new Rectangle(cx - 150, (int)titleY - 4, 300, 44),
                Color.FromArgb(aIn, 246, 244, 238), Color.FromArgb(aIn, 168, 180, 198), 90f))
                DrawTracked(g, "栖岚匣", f, tb, titleY, 3.6f);

            using (Font f = new Font("Segoe UI", 9.5F, FontStyle.Regular))
                DrawTracked(g, "DESKTOP TOOLBOX", f, Color.FromArgb(aIn, 186, 192, 190), (float)(H * 0.772) + rise * 0.7f, 2.6f);

            int dy = (int)(H * 0.839);
            using (SolidBrush db = new SolidBrush(Color.FromArgb((int)(aIn * 0.9), 198, 166, 96)))
                g.FillRectangle(db, cx - 30, dy, 60, 2);

            double p = Math.Max(0, Math.Min(1, (T - 0.50) / 1.82));
            string step = p < 0.24 ? "正在唤醒工具集…"
                : p < 0.52 ? "正在加载界面偏好…"
                : p < 0.82 ? "正在校验本地组件…"
                : "准备进入工作台…";
            int pw = (int)(W * 0.45), ph = 3;
            int px = cx - pw / 2, py = (int)(H * 0.878);
            using (SolidBrush bb = new SolidBrush(Color.FromArgb((int)(aIn * 0.20), 238, 235, 226)))
                g.FillRectangle(bb, px, py, pw, ph);
            using (SolidBrush fb = new SolidBrush(Color.FromArgb(aIn, 198, 166, 96)))
                g.FillRectangle(fb, px, py, (int)(pw * p), ph);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(aIn, 232, 214, 164)))
                g.FillRectangle(dot, px + (int)(pw * p) - 1, py - 1, 3, ph + 2);

            using (Font f = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular))
            using (SolidBrush stb = new SolidBrush(Color.FromArgb(aIn, 154, 160, 156)))
                g.DrawString(step, f, stb, new RectangleF(px, py + 9, pw - 56, 18));
            using (Font f = new Font("Consolas", 8F, FontStyle.Bold))
            using (SolidBrush pcb = new SolidBrush(Color.FromArgb(aIn, 198, 166, 96)))
            using (StringFormat sfp = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(((int)(p * 100)) + "%", f, pcb, new RectangleF(px + pw - 52, py + 9, 52, 18), sfp);

            using (Font f = new Font("Consolas", 7F, FontStyle.Regular))
            using (SolidBrush fb2 = new SolidBrush(Color.FromArgb((int)(aIn * 0.55), 150, 156, 150)))
                g.DrawString("PERCHMIST  ·  LONG  ·  v" + UiKit.VER, f, fb2, new PointF(14, H - 15));

            if (finished) g.Clear(Color.Black);
        }

    }
}


