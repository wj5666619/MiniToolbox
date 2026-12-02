using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;

namespace ShutdownTool
{
    // v19.29 启动画面：彻底移除旧龙精灵表。
    // 10 款独立的「琉璃液态」程序化动态场景，每次启动随机一款；
    // 全部是抽象光、玻璃、液体、棱镜，不出现任何生物或左右游动的主体。
    class SplashForm : Form
    {
        System.Windows.Forms.Timer tm;
        Stopwatch sw = new Stopwatch();
        bool finished;
        public Action OnDone;

        const int W = 1000, H = 600;
        const double T_IN_END = 0.40, T_HOLD = 2.35, T_OUT = 0.38;

        // 用户选定的启动主视觉：08「星河龙环」。
        // 底图是独立美术稿（不含预览视频里烘焙的标题/进度条），
        // 真实自检文案与进度仍由本窗体绘制，避免出现两套进度。
        static Image starArt;
        static bool starArtTried;
        static readonly object starArtLock = new object();
        const int STAR_SCENE = 7;

        static readonly string[] SceneZh = new string[]
        {
            "棱镜漂移", "珍珠绸带", "液态涟漪", "玻璃花绽", "极光薄纱",
            "铬银轨道", "墨滴扩散", "焦散潮汐", "水晶雨", "丝绸漩涡"
        };
        static readonly string[] SceneEn = new string[]
        {
            "PRISM DRIFT", "PEARL RIBBON", "LIQUID RIPPLE", "GLASS BLOOM", "AURORA VEIL",
            "CHROME ORBIT", "INK BLOOM", "CAUSTIC TIDE", "CRYSTAL RAIN", "SILK VORTEX"
        };

        readonly int scene;
        readonly SplashPalette pal;

        // v19.30：启动画面不再只是计时动画。后台真实执行签名 / 指纹 / 配置 / 磁盘等自检，
        // 进度条与阶段文案由自检进度驱动；自检没结束就延长停留，最多 8 秒后放行。
        readonly object chkLock = new object();
        const int CHK_TOTAL = 7;
        int chkDone;
        int chkWarnings;
        bool chkFinished;
        bool chkAllOk = true;
        string chkStep = "正在准备启动自检…";
        string chkDetail = "";
        string chkSummary = "";
        string chkHash = "";

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, H);
            BackColor = Color.FromArgb(4, 6, 9);
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Opacity = 0;
            KeyPreview = true;
            Text = "栖岚匣启动";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            pal = SplashPalette.FromTheme(UiKit.Current);

            // v19.29.0 起固定使用用户选定的 08「星河龙环」，不再随机换款。
            scene = STAR_SCENE;

            tm = new System.Windows.Forms.Timer();
            tm.Interval = 20;
            tm.Tick += (s2, e2) => Step();
            tm.Start();
            sw.Start();
            try { System.Threading.ThreadPool.QueueUserWorkItem(delegate { RunStartupChecks(); }); }
            catch (Exception dgChkStart) { Diag.Swallow("SplashForm.cs:checks", dgChkStart); }
            MouseDown += (s2, e2) => { if (sw.Elapsed.TotalSeconds > 0.12) Finish(); };
            KeyDown += (s2, e2) =>
            {
                if (e2.KeyCode == Keys.Escape || e2.KeyCode == Keys.Space || e2.KeyCode == Keys.Enter) Finish();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                using (GraphicsPath gp = RoundRect(new Rectangle(0, 0, Width, Height), 24))
                    Region = new Region(gp);
            }
            catch (Exception dg62_1) { Diag.Swallow("SplashForm.cs:62", dg62_1); }
        }

        static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad < 3) rad = 3;
            int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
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
            else if (T < T_HOLD || (!CheckFinished() && T < 8.0)) Opacity = 1;
            else
            {
                double k = (T - T_HOLD) / T_OUT;
                Opacity = Math.Max(0.0, 1.0 - k);
                if (k >= 1) { Finish(); return; }
            }
            Invalidate();
        }

        // ---------------- v19.30 启动自检 ----------------
        bool CheckFinished()
        {
            lock (chkLock) return chkFinished;
        }

        double CheckProgress()
        {
            lock (chkLock)
            {
                if (chkFinished) return 1.0;
                return Math.Min(0.94, 0.04 + 0.90 * chkDone / CHK_TOTAL);
            }
        }

        string CheckLine()
        {
            lock (chkLock) return chkFinished ? chkSummary : chkStep;
        }

        string CheckDetail()
        {
            lock (chkLock) return chkDetail;
        }

        bool CheckOk()
        {
            lock (chkLock) return chkAllOk;
        }

        int CheckWarnings()
        {
            lock (chkLock) return chkWarnings;
        }

        void Touch()
        {
            try
            {
                if (IsHandleCreated && !IsDisposed)
                    BeginInvoke(new Action(delegate { try { Invalidate(); } catch (Exception) { } }));
            }
            catch (Exception) { }
        }

        void SetStep(string step)
        {
            lock (chkLock) { chkStep = step; chkDetail = ""; }
            Touch();
        }

        void AddWarning()
        {
            lock (chkLock) chkWarnings++;
        }

        void CheckDone(bool ok, string detail)
        {
            lock (chkLock)
            {
                chkDone++;
                chkDetail = detail ?? "";
                if (!ok) chkAllOk = false;
            }
            Touch();
        }

        void FinishChecks(bool fatal)
        {
            lock (chkLock)
            {
                chkFinished = true;
                chkDone = CHK_TOTAL;
                if (fatal) chkAllOk = false;
                chkSummary = !chkAllOk
                    ? "启动自检未通过 · 详见 error.log"
                    : (chkWarnings > 0 ? "启动自检完成 · " + chkWarnings + " 项提醒" : "启动自检通过 · 签名有效");
                chkStep = chkSummary;
                chkDetail = chkHash.Length > 0 ? "SHA-256 " + chkHash.Substring(0, Math.Min(16, chkHash.Length)) + "…" : "";
            }
            try { Diag.Info("启动自检完成：" + CheckLine() + "（提醒 " + CheckWarnings() + " 项）"); } catch (Exception) { }
            Touch();
        }

        void RunStartupChecks()
        {
            string exe = Application.ExecutablePath;
            string signer = "";
            DateTime expiry = DateTime.MinValue;
            bool fatal = false;
            try
            {
                // 1/7 Authenticode：WinVerifyTrust 会重新哈希整份 PE，能发现被替换/篡改的 exe。
                SetStep("正在校验应用签名…");
                string signNote = "";
                bool sigOk = Sign.VerifyAuthenticode(exe, out signNote);
                signer = Sign.Signer(exe, out expiry);
                if (sigOk)
                {
                    string who = signer.IndexOf("CN=MiniToolbox", StringComparison.OrdinalIgnoreCase) >= 0 ? "MiniToolbox" : "证书已签名";
                    string trust = signNote.IndexOf("未被系统信任", StringComparison.Ordinal) >= 0 ? " · 自签名证书" : "";
                    Diag.Info("启动完整性：Authenticode 通过（" + signNote + "）");
                    CheckDone(true, "签名完整 · " + who + trust);
                }
                else if (signNote == "文件没有数字签名")
                {
                    AddWarning();
                    Diag.Warn("启动完整性：未签名构建，跳过 Authenticode 强校验");
                    CheckDone(true, "未签名 · 已计算文件指纹");
                }
                else
                {
                    fatal = true;
                    Diag.Warn("启动完整性：签名校验失败：" + signNote);
                    CheckDone(false, signNote);
                }

                // 2/7 SHA-256：记录实际文件指纹，企业排障时可与发布清单比对。
                SetStep("正在计算文件指纹…");
                string hash = Sign.Sha256(exe);
                lock (chkLock) chkHash = hash ?? "";
                if (string.IsNullOrEmpty(hash))
                {
                    AddWarning();
                    CheckDone(true, "文件指纹不可用");
                }
                else
                {
                    Diag.Info("启动完整性：SHA-256 " + hash);
                    CheckDone(true, "SHA-256 " + hash.Substring(0, Math.Min(16, hash.Length)) + "…");
                }

                // 3/7 配置目录：真实建目录、写探针、删探针，不是只判断路径存在。
                SetStep("正在校验配置目录…");
                string dir = Cfg.Dir;
                bool cfgOk = false;
                if (string.IsNullOrEmpty(dir))
                {
                    AddWarning();
                    Diag.Warn("启动完整性：配置目录未初始化");
                }
                else
                {
                    try
                    {
                        Directory.CreateDirectory(dir);
                        string probe = Path.Combine(dir, ".startup_chk_" + Guid.NewGuid().ToString("N") + ".tmp");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        cfgOk = true;
                        Diag.Info("启动完整性：配置目录可读写 " + dir);
                    }
                    catch (Exception exCfg)
                    {
                        AddWarning();
                        Diag.Warn("启动完整性：配置目录不可写 " + exCfg.Message);
                    }
                }
                CheckDone(true, cfgOk ? "配置目录可读写" : "配置目录不可写");

                // 4/7 磁盘余量：低于 500 MB 只提醒，不阻断启动。
                SetStep("正在检查磁盘余量…");
                string freeText = "磁盘信息不可用";
                try
                {
                    string root = !string.IsNullOrEmpty(dir) ? Path.GetPathRoot(dir) : Path.GetPathRoot(exe);
                    DriveInfo di = new DriveInfo(root);
                    long free = di.AvailableFreeSpace;
                    freeText = (free / 1024.0 / 1024.0 / 1024.0).ToString("0.0") + " GB 可用";
                    if (free < 500L * 1024 * 1024)
                    {
                        AddWarning();
                        Diag.Warn("启动完整性：磁盘剩余空间偏低 " + freeText);
                    }
                }
                catch (Exception exDisk)
                {
                    AddWarning();
                    Diag.Swallow("SplashForm.cs:disk", exDisk);
                }
                CheckDone(true, freeText);

                // 5/7 系统时间：时间错乱会直接影响定时任务与更新证书判断。
                SetStep("正在校验系统时间…");
                int year = DateTime.Now.Year;
                bool timeOk = year >= 2020 && year <= 2100;
                if (!timeOk)
                {
                    AddWarning();
                    Diag.Warn("启动完整性：系统时间异常 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                }
                CheckDone(true, timeOk ? DateTime.Now.ToString("yyyy-MM-dd") : "系统时间异常");

                // 6/7 启动位置：临时目录会被清理，提示配置与日志风险。
                SetStep("正在校验启动位置…");
                bool tempRun = exe.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0
                    || exe.IndexOf("\\Windows\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0;
                if (tempRun)
                {
                    AddWarning();
                    Diag.Warn("启动完整性：程序从临时目录启动 " + exe);
                }
                CheckDone(true, tempRun ? "临时目录运行" : "非临时目录");

                // 7/7 运行环境与签名证书有效期：只做可解释的本地检查。
                SetStep("正在校验运行环境…");
                string arch = Environment.Is64BitOperatingSystem ? "64 位系统" : "32 位系统";
                string certText = expiry == DateTime.MinValue ? "证书信息不可用" : "证书至 " + expiry.ToString("yyyy-MM-dd");
                if (expiry != DateTime.MinValue && expiry < DateTime.Now)
                {
                    AddWarning();
                    Diag.Warn("启动完整性：签名证书已过期 " + expiry.ToString("yyyy-MM-dd"));
                }
                CheckDone(true, arch + " · " + certText);
            }
            catch (Exception ex)
            {
                fatal = true;
                try { Diag.Warn("启动完整性自检异常：" + ex.Message); } catch (Exception) { }
                lock (chkLock) { chkDetail = "自检异常，详见 error.log"; }
            }
            finally
            {
                FinishChecks(fatal);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Rectangle rc = ClientRectangle;
            double T = sw.Elapsed.TotalSeconds;

            Image art = StarArtImage();
            if (art != null)
            {
                DrawStarDragon(g, rc, T, art);
                DrawStarChrome(g, T);
                DrawStarFooter(g, T);
                return;
            }

            // 资源缺失时的兜底：保持深色启动底，不再退回旧小尺寸玻璃卡布局。
            using (LinearGradientBrush bg = new LinearGradientBrush(rc,
                Color.FromArgb(9, 13, 21), Color.FromArgb(2, 3, 6), 90f))
                g.FillRectangle(bg, rc);
            DrawChrome(g, T, rc);
            DrawFooter(g, T);
        }

        static Image StarArtImage()
        {
            lock (starArtLock)
            {
                if (starArtTried) return starArt;
                starArtTried = true;
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    using (Stream s = asm.GetManifestResourceStream("SplashStarDragon.jpg"))
                    {
                        if (s != null)
                        {
                            using (Image tmp = Image.FromStream(s))
                                starArt = new Bitmap(tmp);
                        }
                    }
                }
                catch (Exception dgArt) { Diag.Swallow("SplashForm.cs:starArt", dgArt); }
                return starArt;
            }
        }

        // 08 星河龙环：整幅美术底图 + 缓慢推进镜头 + 星屑上浮 + 赤红晶核呼吸光。
        void DrawStarDragon(Graphics g, Rectangle rc, double T, Image art)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.CompositingQuality = CompositingQuality.HighQuality;

            double z = 1.035 + 0.040 * (0.5 + 0.5 * Math.Sin(T * 2.15));
            int nw = (int)(W * z);
            int nh = (int)(H * z);
            int ox = (W - nw) / 2 + (int)(Math.Sin(T * 1.05) * 7);
            int oy = (H - nh) / 2 + (int)(Math.Cos(T * 1.22) * 5);
            g.DrawImage(art, ox, oy, nw, nh);

            // 整幅轻微压暗，保证顶部小字与底部标题的对比。
            using (SolidBrush tint = new SolidBrush(Color.FromArgb(18, 2, 4, 8)))
                g.FillRectangle(tint, rc);

            // 顶部暗场
            using (LinearGradientBrush top = new LinearGradientBrush(
                new Rectangle(0, 0, W, 118), Color.FromArgb(132, 2, 4, 8),
                Color.FromArgb(0, 2, 4, 8), 90f))
                g.FillRectangle(top, 0, 0, W, 118);

            // 星屑：不是随机闪烁，而是每颗有固定轨道与速度，整体缓慢上浮。
            for (int i = 0; i < 46; i++)
            {
                double seed = (i * 0.6180339887) % 1.0;
                double span = H * 0.74;
                double speed = 0.032 + (i % 5) * 0.011;
                double y = (seed * span - T * speed * span) % span;
                if (y < 0) y += span;
                float x = (float)(seed * W + Math.Sin(T * 0.55 + i * 0.9) * 7);
                float yy = (float)y;
                int a = (int)(34 + 62 * (0.5 + 0.5 * Math.Sin(T * 2.6 + i * 1.7)));
                Color c = (i % 4 == 0) ? Color.FromArgb(246, 190, 132) : Color.FromArgb(196, 218, 255);
                float sz = 1.0f + (i % 3) * 0.7f;
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(a, c)))
                    g.FillEllipse(sb, x, yy, sz, sz);
            }

            // 赤红晶核呼吸光
            float cx = W / 2f;
            float cy = H * 0.47f;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(T * 1.7);
            GlowSpot(g, cx, cy, 46f + 16f * pulse, Color.FromArgb(255, 92, 48), (int)(58 + 54 * pulse));

            // 底部暗场
            int sy = (int)(H * 0.49);
            using (LinearGradientBrush scrim = new LinearGradientBrush(
                new Rectangle(0, sy, W, H - sy), Color.FromArgb(0, 2, 4, 8),
                Color.FromArgb(246, 2, 4, 8), 90f))
                g.FillRectangle(scrim, 0, sy, W, H - sy);
        }

        void GlowSpot(Graphics g, float cx, float cy, float r, Color c, int alpha)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                using (PathGradientBrush b = new PathGradientBrush(p))
                {
                    b.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c);
                    b.SurroundColors = new Color[] { Color.FromArgb(0, c) };
                    b.CenterPoint = new PointF(cx, cy);
                    b.FocusScales = new PointF(0.18f, 0.18f);
                    g.FillPath(b, p);
                }
            }
        }

        void DrawStarChrome(Graphics g, double T)
        {
            double inK = Math.Min(1.0, T / 0.55);
            int aIn = (int)(212 * Math.Min(1.0, inK * 1.2));
            using (Font sf = new Font("Segoe UI", 8.2F, FontStyle.Bold))
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(aIn, 214, 226, 240)))
                    g.DrawString("PERCHMIST  /  DRAGON SPLASH", sf, sb, 36, 24);

                string right = "08 / 10   ·   " + "星河龙环";
                int rw = TextRenderer.MeasureText(right, sf).Width;
                using (SolidBrush rb = new SolidBrush(Color.FromArgb(aIn, 214, 226, 240)))
                    g.DrawString(right, sf, rb, W - 36 - rw, 24);
            }
        }

        void DrawStarFooter(Graphics g, double T)
        {
            double inK = Math.Min(1.0, (T - 0.12) / 0.52);
            double ease = 1 - Math.Pow(1 - Math.Max(0, inK), 3);
            float rise = (float)(10 * (1 - ease));
            int aIn = (int)(255 * Math.Min(1.0, inK * 1.2));

            using (Font tf = new Font("Microsoft YaHei UI", 34F, FontStyle.Bold))
            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                RectangleF tr = new RectangleF(0, 434 + rise, W, 52);
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb((int)(aIn * 0.55), 0, 0, 0)))
                using (SolidBrush main = new SolidBrush(Color.FromArgb(aIn, 250, 252, 255)))
                {
                    RectangleF trShadow = new RectangleF(1, tr.Y + 3, W, 52);
                    g.DrawString("栖岚匣", tf, shadow, trShadow, center);
                    g.DrawString("栖岚匣", tf, main, tr, center);
                }
            }

            using (Font sf = new Font("Segoe UI", 9F))
            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(aIn * 0.80), 206, 220, 236)))
                    g.DrawString("PERCHMIST  ·  STAR DRAGON", sf, sb,
                        new RectangleF(0, 486 + rise, W, 22), center);
            }

            int lineW = 96;
            using (LinearGradientBrush lb = new LinearGradientBrush(
                new Rectangle((W - lineW) / 2, 0, lineW, 2), Color.FromArgb(0, 238, 122, 74),
                Color.FromArgb((int)(aIn * 0.75), 238, 122, 74), 0f))
                g.FillRectangle(lb, (W - lineW) / 2, 509 + (int)rise, lineW, 2);

            double p = CheckProgress();
            string step = CheckLine();
            Color stepColor = CheckFinished()
                ? (CheckOk() && CheckWarnings() == 0 ? Color.FromArgb(144, 234, 188) : Color.FromArgb(244, 184, 104))
                : Color.FromArgb(216, 226, 238);

            int px = 285, py = 531, pw = W - 570, ph = 4;
            using (SolidBrush bb = new SolidBrush(Color.FromArgb((int)(aIn * 0.22), 255, 255, 255)))
                g.FillRectangle(bb, px, py, pw, ph);
            using (LinearGradientBrush fb = new LinearGradientBrush(
                new Rectangle(px, py, Math.Max(2, pw), ph), Color.FromArgb(255, 232, 106, 62),
                Color.FromArgb(255, 247, 188, 120), 0f))
                g.FillRectangle(fb, px, py, (int)(pw * p), ph);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb((int)(aIn * 0.95), 255, 206, 146)))
                g.FillRectangle(dot, px + (int)(pw * p) - 2, py - 3, 5, ph + 6);

            using (Font sf = new Font("Microsoft YaHei UI", 9F))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(aIn * 0.92), stepColor)))
                g.DrawString(step, sf, sb, px, 544);

            using (Font pf = new Font("Segoe UI", 8.4F, FontStyle.Bold))
            {
                string pct = ((int)(p * 100)).ToString() + "%";
                int ptw = TextRenderer.MeasureText(pct, pf).Width;
                using (SolidBrush pb = new SolidBrush(Color.FromArgb((int)(aIn * 0.78), 226, 234, 244)))
                    g.DrawString(pct, pf, pb, px + pw - ptw, 545);
            }

            string detail = CheckDetail();
            if (!string.IsNullOrEmpty(detail))
            {
                using (Font df = new Font("Segoe UI", 7.2F))
                using (SolidBrush db = new SolidBrush(Color.FromArgb((int)(aIn * 0.56), stepColor)))
                    g.DrawString(detail, df, db, px, 562);
            }

            using (Font bf = new Font("Segoe UI", 7.3F))
            {
                using (SolidBrush bb = new SolidBrush(Color.FromArgb((int)(aIn * 0.48), 200, 212, 228)))
                    g.DrawString("PERCHMIST  ·  v" + UiKit.VER + "  ·  DRAGON 08", bf, bb, px, 579);

                string hint = "点击或按 Esc 跳过";
                int hw = TextRenderer.MeasureText(hint, bf).Width;
                using (SolidBrush hb = new SolidBrush(Color.FromArgb((int)(aIn * 0.48), 200, 212, 228)))
                    g.DrawString(hint, bf, hb, px + pw - hw, 579);
            }
        }

        // ================= 背景：烟熏 / 乳白玻璃 + 两团折射光 =================
        void DrawBackground(Graphics g, Rectangle rc, double T)
        {
            using (LinearGradientBrush bg = new LinearGradientBrush(rc, pal.Bg1, pal.Bg2, 100f))
                g.FillRectangle(bg, rc);

            float drift = (float)Math.Sin(T * 0.35) * 18f;
            Orb(g, W - 150 + drift, 40, 300, pal.AuraA, pal.Light ? 50 : 64, false);
            Orb(g, 60 - drift, H - 80, 260, pal.AuraB, pal.Light ? 42 : 54, false);
            Orb(g, W / 2, H / 2, 180, pal.Accent, pal.Light ? 18 : 26, false);

            // 两层斜向玻璃反光
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(W / 2, H / 2);
                g.RotateTransform(-18f);
                using (LinearGradientBrush b1 = new LinearGradientBrush(
                    new Rectangle(-W, -60, W * 2, 120), Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(pal.Light ? 30 : 18, 255, 255, 255), 90f))
                    g.FillRectangle(b1, new Rectangle(-W, -60, W * 2, 120));
                using (Pen p = new Pen(Color.FromArgb(pal.Light ? 40 : 26, 255, 255, 255), 1f))
                    g.DrawLine(p, -W, 60, W, 60);
            }
            finally { g.Restore(st); }
        }

        void DrawGlassPane(Graphics g, Rectangle pane)
        {
            using (GraphicsPath path = RoundRect(pane, 22))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(pane,
                    Color.FromArgb(pal.Light ? 208 : 112, pal.Glass1),
                    Color.FromArgb(pal.Light ? 170 : 74, pal.Glass2), 105f))
                    g.FillPath(fill, path);

                // 顶缘高光 + 底缘薄折射
                using (Pen hi = new Pen(Color.FromArgb(pal.Light ? 120 : 70, 255, 255, 255), 1.4f))
                    g.DrawLine(hi, pane.X + 24, pane.Y + 1, pane.Right - 24, pane.Y + 1);
                using (LinearGradientBrush bottom = new LinearGradientBrush(
                    new Rectangle(pane.X, pane.Bottom - 34, pane.Width, 34),
                    Color.FromArgb(0, pal.AuraA), Color.FromArgb(pal.Light ? 26 : 34, pal.AuraA), 90f))
                    g.FillRectangle(bottom, pane.X, pane.Bottom - 34, pane.Width, 34);

                using (Pen edge = new Pen(Color.FromArgb(pal.Light ? 120 : 96, pal.Line), 1.2f))
                    g.DrawPath(edge, path);
                using (Pen inner = new Pen(Color.FromArgb(pal.Light ? 70 : 48, 255, 255, 255), 1f))
                {
                    Rectangle innerR = new Rectangle(pane.X + 5, pane.Y + 5, pane.Width - 10, pane.Height - 10);
                    using (GraphicsPath ip = RoundRect(innerR, 18))
                        g.DrawPath(inner, ip);
                }
            }
        }

        // ================= 10 个场景 =================
        void DrawScene(Graphics g, Rectangle p, double T, int sc)
        {
            switch (sc)
            {
                case 0: ScenePrism(g, p, T); break;
                case 1: SceneRibbon(g, p, T); break;
                case 2: SceneRipple(g, p, T); break;
                case 3: SceneBloom(g, p, T); break;
                case 4: SceneAurora(g, p, T); break;
                case 5: SceneOrbit(g, p, T); break;
                case 6: SceneInk(g, p, T); break;
                case 7: SceneCaustic(g, p, T); break;
                case 8: SceneCrystal(g, p, T); break;
                default: SceneVortex(g, p, T); break;
            }
        }

        // 01 棱镜漂移：七团玻璃光球互相穿过，中心一道细棱镜。
        void ScenePrism(Graphics g, Rectangle p, double T)
        {
            for (int i = 0; i < 7; i++)
            {
                float cx = p.X + p.Width * (i + 1) / 8f
                    + (float)Math.Sin(T * 0.85 + i * 1.7) * 42f;
                float cy = p.Y + p.Height / 2f
                    + (float)Math.Cos(T * 1.1 + i * 1.2) * 52f;
                float rr = 34f + 18f * (float)Math.Sin(T * 0.9 + i);
                Color c = (i % 2 == 0) ? pal.AuraA : pal.AuraB;
                Orb(g, cx, cy, rr, c, pal.Light ? 106 : 96);
                using (Pen rim = new Pen(Color.FromArgb(pal.Light ? 94 : 46, c), 1f))
                    g.DrawEllipse(rim, cx - rr, cy - rr, rr * 2, rr * 2);
                using (SolidBrush gl = new SolidBrush(Color.FromArgb(pal.Light ? 150 : 110, 255, 255, 255)))
                    g.FillEllipse(gl, cx - rr * 0.34f, cy - rr * 0.38f, rr * 0.28f, rr * 0.20f);
            }

            PointF[] tri = new PointF[]
            {
                new PointF(p.X + p.Width / 2f, p.Y + 52),
                new PointF(p.X + p.Width / 2f - 62, p.Y + p.Height - 48),
                new PointF(p.X + p.Width / 2f + 62, p.Y + p.Height - 48)
            };
            using (GraphicsPath tp = new GraphicsPath())
            {
                tp.AddPolygon(tri);
                using (LinearGradientBrush tb = new LinearGradientBrush(
                    new Rectangle(p.X + p.Width / 2 - 70, p.Y + 48, 140, p.Height - 96),
                    Color.FromArgb(pal.Light ? 158 : 82, pal.AuraA),
                    Color.FromArgb(pal.Light ? 126 : 56, pal.AuraB), 90f))
                    g.FillPath(tb, tp);
                using (Pen te = new Pen(Color.FromArgb(pal.Light ? 170 : 90, 255, 255, 255), 1.2f))
                    g.DrawPath(te, tp);
                using (Pen facet = new Pen(Color.FromArgb(pal.Light ? 120 : 70, pal.AuraB), 1f))
                    g.DrawLine(facet, tri[0].X, tri[0].Y + 6, tri[0].X, tri[1].Y - 4);
                using (SolidBrush shine = new SolidBrush(Color.FromArgb(pal.Light ? 120 : 70, 255, 255, 255)))
                    g.FillPolygon(shine, new PointF[]
                    {
                        new PointF(tri[0].X, tri[0].Y + 8),
                        new PointF(tri[0].X - 14, tri[0].Y + 64),
                        new PointF(tri[0].X - 4, tri[0].Y + 66)
                    });
            }
        }

        // 02 珍珠绸带：三条液态绸带横向流动，带珍珠高光。
        void SceneRibbon(Graphics g, Rectangle p, double T)
        {
            for (int k = 0; k < 3; k++)
            {
                float baseY = p.Y + p.Height * (k + 1) / 4f;
                using (GraphicsPath path = new GraphicsPath())
                {
                    PointF prev = new PointF(p.X - 70, baseY);
                    for (int i = 1; i <= 8; i++)
                    {
                        float x = p.X - 70 + (p.Width + 140) * i / 8f;
                        float y = baseY + (float)Math.Sin(T * 1.5 + i * 0.9 + k * 1.8) * (28f + k * 6f);
                        PointF mid = new PointF((prev.X + x) / 2f, (prev.Y + y) / 2f);
                        path.AddBezier(prev, new PointF(mid.X, prev.Y), new PointF(mid.X, y), new PointF(x, y));
                        prev = new PointF(x, y);
                    }
                    Color c = (k == 1) ? pal.AuraB : pal.AuraA;
                    using (Pen sh = new Pen(Color.FromArgb(pal.Light ? 26 : 46, 0, 0, 0), 42f))
                        g.DrawPath(sh, path);
                    GlassTube(g, path, c, 40f - k * 3f, pal.Light ? 96 : 78);
                    using (Pen caustic = new Pen(Color.FromArgb(pal.Light ? 74 : 46, Color.White), 1.1f))
                        g.DrawPath(caustic, path);
                }
            }

            for (int i = 0; i < 9; i++)
            {
                float x = p.X + 30 + (p.Width - 60) * ((i + 0.25f + (float)Math.Sin(T * 0.7 + i) * 0.1f) / 9f);
                float y = p.Y + p.Height / 2f + (float)Math.Sin(T * 1.1 + i * 0.8) * 54f;
                float rr = 5f + (i % 3) * 3f;
                Orb(g, x, y, rr * 2.2f, Color.White, pal.Light ? 90 : 72);
                using (SolidBrush w = new SolidBrush(Color.FromArgb(pal.Light ? 190 : 150, 255, 255, 255)))
                    g.FillEllipse(w, x - rr * 0.5f, y - rr * 0.6f, rr * 0.9f, rr * 0.7f);
            }
        }

        // 03 液态涟漪：不规则玻璃环从中心一圈圈推开。
        void SceneRipple(Graphics g, Rectangle p, double T)
        {
            float cx = p.X + p.Width / 2f, cy = p.Y + p.Height / 2f;
            for (int i = 0; i < 8; i++)
            {
                double age = (T * 0.42 + i / 8.0) % 1.0;
                float rr = 26f + (float)age * 150f;
                int a = (int)((pal.Light ? 112 : 96) * (1.0 - age));
                Color c = (i % 2 == 0) ? pal.AuraA : pal.AuraB;
                using (GraphicsPath ring = new GraphicsPath())
                {
                    ring.AddEllipse(-rr * 1.35f, -rr * 0.62f, rr * 2.7f, rr * 1.24f);
                    GraphicsState st = g.Save();
                    try
                    {
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(-12f + i * 2f);
                        GlassTube(g, ring, c, 13f + 7f * (1.0f - (float)age), a);
                    }
                    finally { g.Restore(st); }
                }
            }
            Orb(g, cx, cy, 48, pal.Accent, pal.Light ? 120 : 140);
            using (SolidBrush core = new SolidBrush(Color.FromArgb(pal.Light ? 200 : 170, 255, 255, 255)))
                g.FillEllipse(core, cx - 16, cy - 18, 22, 12);
        }

        // 04 玻璃花绽：十片半透明玻璃花瓣呼吸旋转。
        void SceneBloom(Graphics g, Rectangle p, double T)
        {
            float cx = p.X + p.Width / 2f, cy = p.Y + p.Height / 2f;
            for (int i = 0; i < 10; i++)
            {
                float ang = (float)(i * 36 + T * 26);
                float len = 92f + 24f * (float)Math.Sin(T * 1.3 + i * 0.7);
                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform(ang);
                    Rectangle petal = new Rectangle(-26, -(int)len, 52, (int)len);
                    using (GraphicsPath pp = RoundRect(petal, 24))
                    {
                        Color c = (i % 2 == 0) ? pal.AuraA : pal.AuraB;
                        using (LinearGradientBrush pb = new LinearGradientBrush(petal,
                            Color.FromArgb(pal.Light ? 148 : 104, 255, 255, 255),
                            Color.FromArgb(pal.Light ? 104 : 82, c), 90f))
                            g.FillPath(pb, pp);
                        using (SolidBrush vein = new SolidBrush(Color.FromArgb(pal.Light ? 96 : 58, 255, 255, 255)))
                            g.FillEllipse(vein, -7, -(int)(len * 0.72f), 14, (int)(len * 0.48f));
                        using (Pen pe = new Pen(Color.FromArgb(pal.Light ? 148 : 96, pal.Light ? pal.AuraB : Color.White), 1.2f))
                            g.DrawPath(pe, pp);
                    }
                }
                finally { g.Restore(st); }
            }
            Orb(g, cx, cy, 42, pal.Accent, pal.Light ? 140 : 160);
            using (SolidBrush h = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                g.FillEllipse(h, cx - 12, cy - 14, 18, 10);
        }

        // 05 极光薄纱：六道纵向光帘以不同相位摆动。
        void SceneAurora(Graphics g, Rectangle p, double T)
        {
            for (int k = 0; k < 6; k++)
            {
                float x = p.X + 40 + (p.Width - 80) * (k + 1) / 7f;
                float sway = (float)Math.Sin(T * 0.8 + k * 1.1) * 20f;
                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddBezier(x + sway, p.Y - 70,
                        x - 30 + sway, p.Y + p.Height / 3,
                        x + 26 + sway, p.Y + p.Height * 2 / 3,
                        x - sway, p.Y + p.Height + 70);
                    using (Pen shadow = new Pen(Color.FromArgb(pal.Light ? 20 : 34, 0, 0, 0), 58f))
                        g.DrawPath(shadow, path);
                    GlassTube(g, path, (k % 2 == 0) ? pal.AuraA : pal.AuraB, 46f, pal.Light ? 84 : 60);
                    using (Pen fold = new Pen(Color.FromArgb(pal.Light ? 112 : 66, Color.White), 1.2f))
                        g.DrawPath(fold, path);
                }
            }

            // 横向一道很薄的极光带
            float cy = p.Y + p.Height / 2f + (float)Math.Sin(T * 0.9) * 20f;
            using (LinearGradientBrush band = new LinearGradientBrush(
                new Rectangle(p.X, (int)cy - 30, p.Width, 60), Color.FromArgb(0, pal.AuraB),
                Color.FromArgb(pal.Light ? 68 : 40, pal.AuraB), 90f))
                g.FillRectangle(band, p.X, cy - 30, p.Width, 60);
        }

        // 06 铬银轨道：两圈倾斜轨道，玻璃球沿轨道移动。
        void SceneOrbit(Graphics g, Rectangle p, double T)
        {
            float cx = p.X + p.Width / 2f, cy = p.Y + p.Height / 2f;
            using (Pen ring1 = new Pen(Color.FromArgb(pal.Light ? 96 : 70, pal.AuraA), 2f))
            using (Pen ring2 = new Pen(Color.FromArgb(pal.Light ? 80 : 58, pal.AuraB), 1.4f))
            {
                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform(-18f);
                    g.DrawEllipse(ring1, -190, -68, 380, 136);
                    g.DrawEllipse(ring2, -150, -98, 300, 196);
                }
                finally { g.Restore(st); }
            }

            for (int i = 0; i < 3; i++)
            {
                double a = T * 0.9 + i * 2.1;
                float x = cx + (float)Math.Cos(a) * 155f;
                float y = cy + (float)Math.Sin(a) * 54f - 8f;
                float rr = 20f + i * 4f;
                Orb(g, x, y, rr, (i == 1) ? pal.AuraB : pal.AuraA, pal.Light ? 120 : 140);
                using (Pen rim = new Pen(Color.FromArgb(pal.Light ? 120 : 90, 255, 255, 255), 1f))
                    g.DrawEllipse(rim, x - rr, y - rr, rr * 2, rr * 2);
                using (SolidBrush gl = new SolidBrush(Color.FromArgb(190, 255, 255, 255)))
                    g.FillEllipse(gl, x - rr * 0.42f, y - rr * 0.46f, rr * 0.34f, rr * 0.24f);
            }
            Orb(g, cx, cy, 34, pal.Accent, pal.Light ? 120 : 150);
        }

        // 07 墨滴扩散：一滴深色玻璃墨落入乳白/烟熏液体，涟漪推开。
        // 深色主题下墨滴必须是「黑玻璃」而不是白球：核心近黑，只留银蓝折射线与一小块镜面高光。
        void SceneInk(Graphics g, Rectangle p, double T)
        {
            float cx = p.X + p.Width / 2f, cy = p.Y + p.Height / 2f;
            float drop = 26f + 18f * (float)Math.Sin(T * 1.4);
            Color ink = pal.Light ? pal.Ink : Color.FromArgb(11, 16, 26);
            Color rim = pal.Light ? pal.AuraB : pal.AuraA;
            for (int i = 0; i < 5; i++)
            {
                double age = (T * 0.5 + i / 5.0) % 1.0;
                float rr = 40f + (float)age * 130f;
                int a = (int)((pal.Light ? 70 : 58) * (1.0 - age));
                using (Pen pen = new Pen(Color.FromArgb(a, rim), 2f))
                {
                    GraphicsState st = g.Save();
                    try
                    {
                        g.TranslateTransform(cx, cy);
                        g.RotateTransform(8f);
                        g.DrawEllipse(pen, -rr, -rr * 0.62f, rr * 2, rr * 1.24f);
                    }
                    finally { g.Restore(st); }
                }
            }

            // 外圈暗色液体阴影 + 内圈墨核，边缘用极细虹彩线勾出玻璃厚度。
            Orb(g, cx, cy, drop * 2.9f, ink, pal.Light ? 34 : 46, false);
            using (SolidBrush core = new SolidBrush(Color.FromArgb(pal.Light ? 220 : 232, ink)))
                g.FillEllipse(core, cx - drop, cy - drop, drop * 2, drop * 2);
            using (Pen edge = new Pen(Color.FromArgb(pal.Light ? 120 : 96, rim), 1.2f))
                g.DrawEllipse(edge, cx - drop, cy - drop, drop * 2, drop * 2);
            using (Pen inner = new Pen(Color.FromArgb(pal.Light ? 90 : 60, 255, 255, 255), 1f))
                g.DrawArc(inner, cx - drop + 3, cy - drop + 3, drop * 2 - 6, drop * 2 - 6, 200, 110);
            using (SolidBrush shine = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
                g.FillEllipse(shine, cx - drop * 0.40f, cy - drop * 0.58f, drop * 0.36f, drop * 0.13f);
            using (Pen lower = new Pen(Color.FromArgb(pal.Light ? 90 : 54, rim), 1f))
                g.DrawArc(lower, cx - drop + 5, cy - drop + 5, drop * 2 - 10, drop * 2 - 10, 20, 100);

            for (int i = 0; i < 8; i++)
            {
                double a = T * 1.2 + i * 0.78;
                float rr = 60f + (i % 3) * 24f;
                float x = cx + (float)Math.Cos(a) * rr * 1.5f;
                float y = cy + (float)Math.Sin(a) * rr * 0.8f;
                Color dot = pal.Light ? ink : Color.FromArgb(176, 198, 224);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(pal.Light ? 120 : 86, dot)))
                    g.FillEllipse(b, x, y, 3 + (i % 3) * 2, 3 + (i % 3) * 2);
            }
        }

        // 08 焦散潮汐：密集水波焦散线缓慢错位流动。
        void SceneCaustic(Graphics g, Rectangle p, double T)
        {
            GlassPlate(g, new Rectangle(p.X + 36, p.Y + 42, p.Width - 72, p.Height - 96), -18f, pal.Light ? 94 : 52);

            for (int row = 0; row < 9; row++)
            {
                float y0 = p.Y + 24 + row * (p.Height - 48) / 8f;
                using (GraphicsPath path = new GraphicsPath())
                {
                    PointF prev = new PointF(p.X - 20, y0);
                    for (int i = 1; i <= 10; i++)
                    {
                        float x = p.X - 20 + (p.Width + 40) * i / 10f;
                        float y = y0 + (float)Math.Sin(T * 1.4 + i * 0.7 + row * 0.6) * 11f;
                        PointF mid = new PointF((prev.X + x) / 2f, (prev.Y + y) / 2f);
                        path.AddBezier(prev, new PointF(mid.X, prev.Y), new PointF(mid.X, y), new PointF(x, y));
                        prev = new PointF(x, y);
                    }
                    Color c = (row % 3 == 0) ? pal.AuraB : pal.AuraA;
                    using (Pen glow = new Pen(Color.FromArgb(pal.Light ? 54 : 24, c), 3.2f))
                        g.DrawPath(glow, path);
                    using (Pen line = new Pen(Color.FromArgb(pal.Light ? 136 : 74, pal.Light ? pal.AuraA : Color.White), 1f))
                        g.DrawPath(line, path);
                }
            }

            // 斜向光柱
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(p.X + p.Width / 2, p.Y + p.Height / 2);
                g.RotateTransform(-22f);
                for (int i = -2; i <= 2; i++)
                {
                    int x = i * 78;
                    using (LinearGradientBrush shaft = new LinearGradientBrush(
                        new Rectangle(x, -p.Height / 2, 38, p.Height), Color.FromArgb(0, 255, 255, 255),
                        Color.FromArgb(pal.Light ? 58 : 28, 255, 255, 255), 90f))
                        g.FillRectangle(shaft, x, -p.Height / 2, 38, p.Height);
                }
            }
            finally { g.Restore(st); }
        }

        // 09 水晶雨：半透明玻璃碎片带着反光下落，像一场慢速水晶雨。
        void SceneCrystal(Graphics g, Rectangle p, double T)
        {
            for (int i = 0; i < 15; i++)
            {
                double seed = (i * 0.6180339887) % 1.0;
                float x = p.X + 18 + (float)(seed * (p.Width - 36));
                double speed = 0.34 + (i % 4) * 0.11;
                float yy = p.Y - 30 + (float)(((T * speed + seed) % 1.0) * (p.Height + 60));
                float sz = 14f + (i % 5) * 6f;
                float rot = (float)(T * (40 + i % 3 * 12) + i * 37);
                Color c = (i % 2 == 0) ? pal.AuraA : pal.AuraB;

                GraphicsState st = g.Save();
                try
                {
                    g.TranslateTransform(x, yy);
                    g.RotateTransform(rot);
                    PointF[] shard = new PointF[]
                    {
                        new PointF(0, -sz),
                        new PointF(sz * 0.42f, 0),
                        new PointF(0, sz),
                        new PointF(-sz * 0.36f, 0)
                    };
                    using (GraphicsPath sp = new GraphicsPath())
                    {
                        sp.AddPolygon(shard);
                        using (LinearGradientBrush sb = new LinearGradientBrush(
                            new Rectangle((int)-sz, (int)-sz, (int)(sz * 2), (int)(sz * 2)),
                            Color.FromArgb(pal.Light ? 210 : 122, 255, 255, 255),
                            Color.FromArgb(pal.Light ? 158 : 64, c), 118f))
                            g.FillPath(sb, sp);
                        PointF[] facet = new PointF[]
                        {
                            new PointF(0, -sz), new PointF(sz * 0.42f, 0), new PointF(0, 0)
                        };
                        using (SolidBrush fb = new SolidBrush(Color.FromArgb(pal.Light ? 120 : 62, 255, 255, 255)))
                            g.FillPolygon(fb, facet);
                        using (Pen edge = new Pen(Color.FromArgb(pal.Light ? 196 : 126, pal.Light ? pal.Line : Color.White), 1.1f))
                            g.DrawPath(edge, sp);
                    }
                    using (Pen trail = new Pen(Color.FromArgb(pal.Light ? 62 : 26, c), 1f))
                        g.DrawLine(trail, 0, -sz * 3.2f, 0, -sz);
                }
                finally { g.Restore(st); }
            }
            Orb(g, p.X + p.Width / 2f, p.Y + p.Height * 0.72f, 120, pal.AuraA, pal.Light ? 40 : 54);
        }

        // 10 丝绸漩涡：六条丝带螺旋向中心收拢，中心一颗玻璃核。
        void SceneVortex(Graphics g, Rectangle p, double T)
        {
            float cx = p.X + p.Width / 2f, cy = p.Y + p.Height / 2f;
            for (int arm = 0; arm < 6; arm++)
            {
                using (GraphicsPath path = new GraphicsPath())
                {
                    for (int i = 0; i <= 110; i++)
                    {
                        double q = i / 110.0;
                        double rad = 8 + q * 280;
                        double ang = arm * Math.PI / 3.0 + q * 4.0 + T * 1.4;
                        float x = cx + (float)(Math.Cos(ang) * rad * 1.35);
                        float y = cy + (float)(Math.Sin(ang) * rad * 0.72);
                        if (i == 0) path.AddLine(x, y, x, y);
                        else path.AddLine(x, y, x, y);
                    }
                    Color c = (arm % 2 == 0) ? pal.AuraA : pal.AuraB;
                    using (Pen sh = new Pen(Color.FromArgb(pal.Light ? 20 : 40, 0, 0, 0), 18f))
                        g.DrawPath(sh, path);
                    GlassTube(g, path, c, 17f + (arm % 3) * 3f, pal.Light ? 92 : 74);
                    using (Pen edge = new Pen(Color.FromArgb(pal.Light ? 110 : 64, Color.White), 1f))
                        g.DrawPath(edge, path);
                }
            }
            Orb(g, cx, cy, 62, pal.Accent, pal.Light ? 150 : 180);
            using (SolidBrush core = new SolidBrush(Color.FromArgb(pal.Light ? 210 : 180, 255, 255, 255)))
                g.FillEllipse(core, cx - 15, cy - 17, 20, 11);
        }

        // ================= 文本 / 进度 =================
        void DrawChrome(Graphics g, double T, Rectangle pane)
        {
            double inK = Math.Min(1.0, T / 0.5);
            int aIn = (int)(230 * Math.Min(1.0, inK * 1.2));
            using (Font sf = new Font("Segoe UI", 7.6F, FontStyle.Bold))
            {
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(aIn, pal.Ink2)))
                    g.DrawString(pal.PatternEn + "  /  " + (scene + 1).ToString("00") + " OF 10", sf, sb, pane.X + 4, 20);
                string right = SceneZh[scene] + "  ·  " + SceneEn[scene];
                int rw = TextRenderer.MeasureText(right, sf).Width;
                using (SolidBrush rb = new SolidBrush(Color.FromArgb(aIn, pal.Ink2)))
                    g.DrawString(right, sf, rb, W - 32 - rw, 20);
            }
        }

        void DrawFooter(Graphics g, double T)
        {
            double inK = Math.Min(1.0, (T - 0.10) / 0.48);
            double ease = 1 - Math.Pow(1 - Math.Max(0, inK), 3);
            int aIn = (int)(255 * Math.Min(1.0, inK * 1.2));
            float rise = (float)(8 * (1 - ease));

            // 左侧琉璃标
            Rectangle icon = new Rectangle(36, 344 + (int)rise, 30, 30);
            using (GraphicsPath ip = RoundRect(icon, 11))
            {
                using (LinearGradientBrush ib = new LinearGradientBrush(icon,
                    Color.FromArgb(210, pal.Glass1), Color.FromArgb(180, pal.Glass2), 90f))
                    g.FillPath(ib, ip);
                using (Pen ie = new Pen(Color.FromArgb(150, pal.Accent), 1f))
                    g.DrawPath(ie, ip);
            }
            using (Font jf = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
                TextRenderer.DrawText(g, "栖", jf, icon, pal.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using (Font tf = new Font("Microsoft YaHei UI", 20F, FontStyle.Bold))
            using (LinearGradientBrush tb = new LinearGradientBrush(
                new Rectangle(78, (int)(338 + rise), 240, 34),
                Color.FromArgb(aIn, pal.Ink), Color.FromArgb(aIn, pal.Ink2), 90f))
                g.DrawString("栖岚匣", tf, tb, 78, 336 + rise);

            using (Font ef = new Font("Segoe UI", 7.4F))
            using (SolidBrush eb = new SolidBrush(Color.FromArgb((int)(aIn * 0.72), pal.Ink2)))
                g.DrawString("PERCHMIST  ·  " + pal.PatternEn + " DESKTOP TOOLBOX", ef, eb, 80, 369 + rise);

            using (Font vf = new Font("Segoe UI", 8.2F, FontStyle.Bold))
            {
                string ver = "v" + UiKit.VER;
                int vw = TextRenderer.MeasureText(ver, vf).Width;
                using (SolidBrush vb = new SolidBrush(Color.FromArgb(aIn, pal.Ink2)))
                    g.DrawString(ver, vf, vb, W - 36 - vw, 348);
            }

            // 进度条 + 阶段文案：p 与文案都由后台真实自检驱动，不再按时长假装扫描。
            double p = CheckProgress();
            string step = CheckLine();
            Color stepColor = CheckFinished()
                ? (CheckOk() && CheckWarnings() == 0 ? pal.Accent : Color.FromArgb(236, 178, 104))
                : pal.Ink2;
            int px = 80, py = 396, pw = W - 116, ph = 2;
            using (SolidBrush bb = new SolidBrush(Color.FromArgb((int)(aIn * 0.24), pal.Ink)))
                g.FillRectangle(bb, px, py, pw, ph);
            using (LinearGradientBrush fb = new LinearGradientBrush(
                new Rectangle(px, py, Math.Max(2, pw), ph + 1), pal.AuraA, pal.AuraB, 0f))
                g.FillRectangle(fb, px, py, (int)(pw * p), ph);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(aIn, pal.Accent)))
                g.FillRectangle(dot, px + (int)(pw * p) - 1, py - 3, 3, ph + 6);

            using (Font sf = new Font("Microsoft YaHei UI", 8F))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(aIn * 0.86), stepColor)))
                g.DrawString(step, sf, sb, px, 404);
            string detail = CheckDetail();
            if (!string.IsNullOrEmpty(detail))
            {
                using (Font df = new Font("Segoe UI", 7F))
                using (SolidBrush db = new SolidBrush(Color.FromArgb((int)(aIn * 0.58), stepColor)))
                    g.DrawString(detail, df, db, px, 416);
            }
            using (Font kf = new Font("Segoe UI", 7.2F))
            using (SolidBrush kb = new SolidBrush(Color.FromArgb((int)(aIn * 0.46), pal.Ink2)))
            {
                string hint = "点击或按 Esc 跳过";
                int hw = TextRenderer.MeasureText(hint, kf).Width;
                g.DrawString(hint, kf, kb, W - 36 - hw, 404);
            }
        }

        // 一条有厚度的玻璃管：外晕 → 实体 → 内亮 → 镜面高光，四层叠出体积。
        void GlassTube(Graphics g, GraphicsPath path, Color c, float w, int a)
        {
            int a1 = Math.Max(8, (int)(a * 0.34));
            Color bodyC = UiKit.Blend(c, pal.Glass1, 0.58f);
            Color inner = UiKit.Blend(c, Color.White, 0.52f);
            using (Pen halo = new Pen(Color.FromArgb(a1, c), w * 2.0f)) g.DrawPath(halo, path);
            using (Pen body = new Pen(Color.FromArgb(a, bodyC), w)) g.DrawPath(body, path);
            using (Pen lit = new Pen(Color.FromArgb(Math.Min(255, (int)(a * 0.58)), inner), Math.Max(2f, w * 0.56f))) g.DrawPath(lit, path);
            using (Pen spec = new Pen(Color.FromArgb(Math.Min(255, a + 68), 255, 255, 255), Math.Max(1.2f, w * 0.11f))) g.DrawPath(spec, path);
        }

        // 一块倾斜的厚玻璃板：底色渐变 + 内阴影 + 斜向高光 + 双色边，用来承载焦散线。
        void GlassPlate(Graphics g, Rectangle r, float angle, int alpha)
        {
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                g.RotateTransform(angle);
                Rectangle pr = new Rectangle(-r.Width / 2, -r.Height / 2, r.Width, r.Height);
                using (GraphicsPath path = RoundRect(pr, 28))
                {
                    using (LinearGradientBrush b = new LinearGradientBrush(pr,
                        Color.FromArgb(alpha, pal.Glass1), Color.FromArgb((int)(alpha * 0.55), pal.Glass2), 100f))
                        g.FillPath(b, path);

                    g.SetClip(path);
                    Rectangle sh = new Rectangle(pr.X, pr.Bottom - 30, pr.Width, 30);
                    using (LinearGradientBrush sb = new LinearGradientBrush(sh, Color.FromArgb(0, 0, 0, 0),
                        Color.FromArgb(pal.Light ? 20 : 42, 0, 0, 0), 90f))
                        g.FillRectangle(sb, sh);
                    using (LinearGradientBrush sheen = new LinearGradientBrush(
                        new Rectangle(pr.X - 40, pr.Y - 40, pr.Width + 80, pr.Height + 80),
                        Color.FromArgb(0, 255, 255, 255), Color.FromArgb(pal.Light ? 76 : 48, 255, 255, 255), -34f))
                        g.FillRectangle(sheen, pr);
                    g.ResetClip();

                    using (Pen edge = new Pen(Color.FromArgb(Math.Min(255, alpha + 46), pal.AuraA), 1.3f))
                        g.DrawPath(edge, path);
                    using (Pen hi = new Pen(Color.FromArgb(pal.Light ? 150 : 100, 255, 255, 255), 1.1f))
                        g.DrawLine(hi, pr.X + 26, pr.Y + 2, pr.Right - 26, pr.Y + 2);
                }
            }
            finally { g.Restore(st); }
        }

        // 玻璃球：外晕 + 折射体 + 底缘焦散 + 顶缘镜面光斑。
        void Orb(Graphics g, float cx, float cy, float r, Color c, int alpha, bool detailed = true)
        {
            if (r <= 1) return;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(cx - r, cy - r, r * 2, r * 2);

                using (PathGradientBrush body = new PathGradientBrush(p))
                {
                    body.CenterColor = Color.FromArgb(detailed ? (int)(alpha * (pal.Light ? 0.16 : 0.26)) : alpha, c);
                    body.SurroundColors = new Color[] { Color.FromArgb(detailed ? (int)(alpha * 0.88) : 0, c) };
                    body.CenterPoint = new PointF(cx - r * 0.30f, cy - r * 0.34f);
                    body.FocusScales = new PointF(0.55f, 0.55f);
                    g.FillPath(body, p);
                }

                if (!detailed) return;

                g.SetClip(p);
                Rectangle sh = new Rectangle((int)(cx - r), (int)(cy + r * 0.18f), (int)(r * 2), (int)(r * 0.82f));
                using (LinearGradientBrush sb = new LinearGradientBrush(sh, Color.FromArgb(0, 0, 0, 0),
                    Color.FromArgb(pal.Light ? 30 : 60, 0, 0, 0), 90f))
                    g.FillRectangle(sb, sh);
                g.ResetClip();

                using (Pen rim = new Pen(Color.FromArgb(pal.Light ? 150 : 110, 255, 255, 255), 1f))
                    g.DrawEllipse(rim, cx - r, cy - r, r * 2, r * 2);
                using (Pen caustic = new Pen(Color.FromArgb(pal.Light ? 90 : 70, c), 1.4f))
                    g.DrawArc(caustic, cx - r + 2, cy - r + 2, r * 2 - 4, r * 2 - 4, 34, 96);
                using (SolidBrush gl = new SolidBrush(Color.FromArgb(pal.Light ? 92 : 108, 255, 255, 255)))
                    g.FillEllipse(gl, cx - r * 0.30f, cy - r * 0.40f, r * 0.22f, r * 0.10f);
            }
        }
    }

    // 启动画面专属调色：跟随当前黑 / 白琉璃主题，但比工作台更亮、更梦幻。
    class SplashPalette
    {
        public bool Light;
        public string PatternEn = "LIQUID GLASS";
        public Color Bg1, Bg2, Glass1, Glass2, Ink, Ink2, Line, Accent, AuraA, AuraB;

        public static SplashPalette FromTheme(ThemeProfile t)
        {
            SplashPalette p = new SplashPalette();
            p.Light = (t != null && t.Light);
            if (t != null && !string.IsNullOrEmpty(t.PatternEn)) p.PatternEn = t.PatternEn;
            if (p.Light)
            {
                p.Bg1 = Color.FromArgb(249, 252, 255);
                p.Bg2 = Color.FromArgb(219, 231, 242);
                p.Glass1 = Color.FromArgb(255, 255, 255);
                p.Glass2 = Color.FromArgb(232, 241, 250);
                p.Ink = Color.FromArgb(14, 19, 27);
                p.Ink2 = Color.FromArgb(71, 86, 104);
                p.Line = Color.FromArgb(185, 202, 220);
                p.Accent = Color.FromArgb(74, 104, 255);
                p.AuraA = Color.FromArgb(72, 184, 238);
                p.AuraB = Color.FromArgb(240, 126, 186);
            }
            else
            {
                p.Bg1 = Color.FromArgb(10, 14, 21);
                p.Bg2 = Color.FromArgb(2, 4, 7);
                p.Glass1 = Color.FromArgb(34, 46, 60);
                p.Glass2 = Color.FromArgb(12, 17, 24);
                p.Ink = Color.FromArgb(247, 252, 255);
                p.Ink2 = Color.FromArgb(158, 177, 195);
                p.Line = Color.FromArgb(70, 91, 112);
                p.Accent = Color.FromArgb(168, 236, 255);
                p.AuraA = Color.FromArgb(112, 205, 255);
                p.AuraB = Color.FromArgb(186, 154, 255);
            }
            // v19.30：云母的启动画面跟随材质色，而不是套黑白琉璃的冷蓝调。
            if (t != null && t.Pattern == 8)
            {
                p.Bg1 = t.BgTop;
                p.Bg2 = t.BgBottom;
                p.Glass1 = UiKit.Blend(t.Surface, Color.White, t.Light ? 0.14f : 0.20f);
                p.Glass2 = t.SurfaceAlt;
                p.Ink = t.Ink;
                p.Ink2 = t.Ink2;
                p.Line = t.BorderSoft;
                p.Accent = t.Accent;
                p.AuraA = t.AuraA;
                p.AuraB = t.AuraB;
            }
            return p;
        }
    }
}
