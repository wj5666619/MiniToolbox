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
    // v19.8：从 MainForm.cs 原样迁出（工作台首页与 Steam 价值），仅为拆分文件，逻辑未改
    partial class MainForm
    {
        // ================= v14.2 工作台首页 =================
        Panel[] homeCards;
        Label[] homeVals, homeSubs;
        double[] homePct = new double[] { 0, 0, 0 };
        // v14.5：三卡的 60 秒迷你走势（每 2 秒一个点，保留 30 个）
        List<double>[] homeHist = new List<double>[] { new List<double>(), new List<double>(), new List<double>() };
        ulong homePrevIdle, homePrevKernel, homePrevUser;
        bool homePrevInit = false;
        bool homeCpuReady = false;
        long homeMemTotal, homeMemUsed, homeDiskTotal, homeDiskFree;
        Label homeClock;
        Panel homeRecent;          // v14.3：最近使用区容器
        Panel homeScenarioHost;    // v19.24：四张新手场景任务卡
        Label homeScenarioHint;    // v19.24：按三问答案解释排序
        // v17.9：chips 原来是子控件，动态壁纸每 80ms 重绘一次，它们没开双缓冲就一直闪；
        // 改成容器自绘（一次 blit，不再有子窗口重绘），悬停/点击用命中测试处理。
        System.Collections.Generic.List<string> homeRecentItems = new System.Collections.Generic.List<string>();
        int homeRecentHover = -1;
        Panel homeTaskChip;        // v14.4：标题行任务胶囊
        System.Windows.Forms.Timer homeTimer;
        // v19.17：磁贴悬停改为缓动过渡（0–1 的浮点值存在 Tag 里），
        // 不再让渐变/描边在 MouseEnter 那一刻硬切，视觉上更顺。
        Dictionary<Control, float> homeHoverTarget = new Dictionary<Control, float>();
        System.Windows.Forms.Timer homeHoverTimer;

        float TileHoverK(Control c)
        {
            try { return (c != null && c.Tag is float) ? (float)c.Tag : 0f; }
            catch { return 0f; }
        }

        void SetTileHover(Control c, bool on)
        {
            if (c == null) return;
            try
            {
                homeHoverTarget[c] = on ? 1f : 0f;
                if (homeHoverTimer == null)
                {
                    homeHoverTimer = new System.Windows.Forms.Timer();
                    homeHoverTimer.Interval = 16;
                    homeHoverTimer.Tick += delegate
                    {
                        bool alive = false;
                        foreach (KeyValuePair<Control, float> kv in homeHoverTarget)
                        {
                            Control cc = kv.Key;
                            if (cc == null || cc.IsDisposed) continue;
                            float cur = TileHoverK(cc);
                            float target = kv.Value;
                            float next = cur + (target - cur) * 0.22f;
                            if (Math.Abs(target - next) < 0.012f) next = target;
                            else alive = true;
                            cc.Tag = next;
                            cc.Invalidate();
                        }
                        if (!alive) homeHoverTimer.Stop();
                    };
                }
                if (Math.Abs(TileHoverK(c) - (on ? 1f : 0f)) > 0.001f && !homeHoverTimer.Enabled)
                    homeHoverTimer.Start();
            }
            catch (Exception dgHov1) { Diag.Swallow("MainForm.HomeValue.cs:hover", dgHov1); }
        }

        // 鼠标从磁贴移到磁贴内的文字时，父容器也会收到 MouseLeave；先确认指针确实离开了整块磁贴。
        EventHandler TileHoverLeave(Control tile)
        {
            return delegate
            {
                try
                {
                    if (!tile.ClientRectangle.Contains(tile.PointToClient(Cursor.Position)))
                        SetTileHover(tile, false);
                }
                catch { SetTileHover(tile, false); }
            };
        }

        void BuildHomePage()
        {
            if (pageHome == null) return;

            Label hTitle = new Label();
            hTitle.Text = T("系统概况", "Overview");
            hTitle.ForeColor = UiKit.Paper ? Color.FromArgb(31, 29, 24) : C_TEXT;
            hTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            hTitle.Location = new Point(30, 24);
            hTitle.AutoSize = true;
            pageHome.Controls.Add(hTitle);

            Label hSub = new Label();
            hSub.Text = T("先看状态，再决定做什么：下面是这台机器现在的样子，和常用的几个入口。",
                "Status first: what this machine looks like now, plus the shortcuts you use most.");
            hSub.ForeColor = UiKit.Paper ? Color.FromArgb(96, 87, 72) : C_SUB;
            hSub.Font = new Font("Microsoft YaHei UI", 9F);
            hSub.Location = new Point(30, 68);
            hSub.AutoSize = true;
            pageHome.Controls.Add(hSub);

            homeClock = new Label();
            homeClock.Text = "--";
            homeClock.ForeColor = UiKit.Paper ? Color.FromArgb(92, 84, 70) : UiKit.A(170, 184, 207);
            homeClock.Font = new Font("Microsoft YaHei UI", 9F);
            homeClock.Location = new Point(732, 50);
            homeClock.Size = new Size(140, 18);
            homeClock.TextAlign = ContentAlignment.MiddleRight;
            pageHome.Controls.Add(homeClock);

            // v14.4：标题行右侧的任务胶囊——有任务时显示动作与剩余时间，点一下去定时页
            Panel taskChip = new Panel();
            taskChip.BackColor = Color.Transparent;
            taskChip.Location = new Point(330, 18);
            taskChip.Size = new Size(250, 26);
            taskChip.Cursor = Cursors.Hand;
            taskChip.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool on = taskActive;
                bool over = taskChip.Tag != null;
                Rectangle cr = new Rectangle(0, 0, taskChip.Width - 1, taskChip.Height - 1);
                using (GraphicsPath path = UiKit.RoundedPath(cr, 13))
                {
                    Color ct = UiKit.Paper
                        ? (over ? UiKit.Current.Surface : UiKit.Current.Surface)
                        : (over ? UiKit.A(52, 62, 82) : UiKit.A(34, 40, 52));
                    Color cb = UiKit.Paper
                        ? (over ? UiKit.Current.SurfaceAlt : UiKit.Current.SurfaceAlt)
                        : (over ? UiKit.A(38, 46, 61) : UiKit.A(26, 31, 41));
                    using (LinearGradientBrush br = new LinearGradientBrush(cr, ct, cb, 90F))
                        e.Graphics.FillPath(br, path);
                    Color bd = UiKit.Paper
                        ? (on ? Color.FromArgb(190, 214, 176, 86) : Color.FromArgb(255, 205, 194, 174))
                        : (on ? Color.FromArgb(170, curActionColor) : UiKit.AA(56, 255, 255, 255));
                    using (Pen pp = new Pen(bd, 1f))
                        e.Graphics.DrawPath(pp, path);
                }
                Color dotC = on ? (UiKit.Paper ? Color.FromArgb(198, 150, 45) : curActionColor) : (UiKit.Paper ? Color.FromArgb(174, 163, 143) : UiKit.A(104, 116, 134));
                using (SolidBrush db = new SolidBrush(dotC))
                    e.Graphics.FillEllipse(db, 12, 10, 7, 7);
                string txt;
                if (on)
                {
                    int leftS = (int)Math.Max(0, (endTime - DateTime.Now).TotalSeconds);
                    txt = curAction + T(" · 剩余 ", " · left ") + Fmt(leftS);
                }
                else txt = T("当前没有进行中的任务", "No task running");
                using (Font f = new Font(Ui2.FamilyName, 9F))
                {
                    StringFormat sf = new StringFormat(StringFormatFlags.NoWrap);
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Alignment = StringAlignment.Near;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    using (SolidBrush tb = new SolidBrush(on ? (UiKit.Paper ? Color.FromArgb(45, 40, 32) : Color.White)
                           : (UiKit.Paper ? Color.FromArgb(48, 42, 33) : UiKit.A(158, 170, 188))))
                        e.Graphics.DrawString(txt, f, tb, new RectangleF(26, 0, taskChip.Width - 36, taskChip.Height), sf);
                }
            };
            taskChip.MouseEnter += delegate { taskChip.Tag = "1"; taskChip.Invalidate(); };
            taskChip.MouseLeave += delegate { taskChip.Tag = null; taskChip.Invalidate(); };
            taskChip.Click += delegate
            {
                try { Sfx.Switch(); } catch (Exception dg9731_1) { Diag.Swallow("MainForm.HomeValue.cs:114", dg9731_1); }
                try { SelectAction(Array.IndexOf(SLOT, "power")); } catch (Exception dg9732_1) { Diag.Swallow("MainForm.HomeValue.cs:115", dg9732_1); }
            };
            pageHome.Controls.Add(taskChip);
            homeTaskChip = taskChip;

            // —— 三张实时状态卡（沿用电脑配置页的卡片画法）——
            homeCards = new Panel[3];
            homeVals = new Label[3];
            homeSubs = new Label[3];
            string[] hz = { "CPU 使用率", "内存占用", "C 盘可用" };
            string[] he = { "CPU usage", "Memory", "C: free" };
            Color[] hc = { UiKit.A(96, 165, 250), UiKit.A(16, 185, 129), UiKit.A(249, 115, 22) };
            for (int i = 0; i < 3; i++)
            {
                Panel cd = new Panel();
                cd.BackColor = Color.Transparent;
                cd.Location = new Point(30 + i * 252, 96);
                cd.Size = new Size(238, 96);
                cd.Name = "homeStat" + i;
                int ci = i;
                cd.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle cr = new Rectangle(0, 0, cd.Width - 1, cd.Height - 1);
                    Color gt = UiKit.Blend(UiKit.Current.Surface, hc[ci], UiKit.Paper ? 0.14f : 0.22f);
                    Color gb = UiKit.Paper
                        ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.10f)
                        : UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.BgBottom, 0.48f);
                    UiKit.PaintLiquidGlass(e.Graphics, cr, 12, gt, gb, 96);
                    Rectangle tr = new Rectangle(0, 0, cd.Width, UiKit.Paper ? 2 : 3);
                    using (LinearGradientBrush tb = new LinearGradientBrush(tr, hc[ci], UiKit.Lighten(hc[ci], 65), 0F))
                        e.Graphics.FillRectangle(tb, tr);
                        int barW = cd.Width - 28;
                        double pv = homePct[ci];
                        if (pv < 0) pv = 0; if (pv > 100) pv = 100;
                        int fill = (int)Math.Round(barW * pv / 100.0);
                        using (SolidBrush bgB = new SolidBrush(UiKit.Paper ? Color.FromArgb(219, 210, 192) : UiKit.A(40, 48, 60)))
                            e.Graphics.FillRectangle(bgB, 14, cd.Height - 10, barW, 5);
                        using (SolidBrush fgB = new SolidBrush(hc[ci]))
                            e.Graphics.FillRectangle(fgB, 14, cd.Height - 10, Math.Max(2, fill), 5);
                        // v14.5：右侧 60 秒迷你走势（最多 30 个点，每点 2 秒）
                        List<double> hs = homeHist[ci];
                        if (hs.Count >= 2)
                        {
                            Rectangle hr = new Rectangle(170, 24, 56, 32);
                            double mx = hs[0], mn = hs[0];
                            for (int k = 0; k < hs.Count; k++) { if (hs[k] > mx) mx = hs[k]; if (hs[k] < mn) mn = hs[k]; }
                            // 自适应刻度：稳定数值也给足高度，但不夸大小抖动（最小跨度取量值的 3%）
                            double floor = Math.Max(mx * 0.03, 0.6);
                            if (mx - mn < floor) { double mid = (mx + mn) / 2; mn = mid - floor / 2; mx = mid + floor / 2; }
                            PointF[] pts = new PointF[hs.Count];
                            for (int k = 0; k < hs.Count; k++)
                            {
                                float px = hr.Left + (float)hr.Width * k / (hs.Count - 1);
                                float py = hr.Bottom - (float)(hr.Height * (hs[k] - mn) / (mx - mn));
                                pts[k] = new PointF(px, py);
                            }
                            using (Pen pl = new Pen(Color.FromArgb(160, hc[ci]), 1.3f))
                                e.Graphics.DrawLines(pl, pts);
                            PointF last = pts[hs.Count - 1];
                            using (SolidBrush d2 = new SolidBrush(hc[ci]))
                                e.Graphics.FillEllipse(d2, last.X - 2, last.Y - 2, 4, 4);
                            using (Pen bl = new Pen(UiKit.AA(40, 255, 255, 255), 1f))
                                e.Graphics.DrawLine(bl, hr.Left, hr.Bottom + 2, hr.Right, hr.Bottom + 2);
                        }
                };
                Label cap = new Label();
                cap.Text = T(hz[i], he[i]);
                cap.BackColor = Color.Transparent;
                cap.ForeColor = UiKit.Paper ? Color.FromArgb(88, 80, 66) : UiKit.A(166, 180, 200);
                cap.Font = new Font("Microsoft YaHei UI", 8.5F);
                cap.Location = new Point(14, 8);
                cap.AutoSize = true;
                cd.Controls.Add(cap);
                Label vv = new Label();
                vv.Text = "--";
                vv.BackColor = Color.Transparent;
                vv.ForeColor = UiKit.Paper ? Color.FromArgb(34, 31, 26) : UiKit.A(238, 244, 255);
                vv.Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
                vv.Location = new Point(13, 30);
                vv.Size = new Size(150, 28);
                cd.Controls.Add(vv);
                Label sm = new Label();
                sm.Text = T("采样中", "sampling");
                sm.BackColor = Color.Transparent;
                sm.ForeColor = UiKit.Paper ? Color.FromArgb(108, 98, 82) : UiKit.A(126, 140, 160);
                sm.Font = new Font("Microsoft YaHei UI", 8F);
                sm.Location = new Point(14, 60);
                sm.Size = new Size(200, 16);
                cd.Controls.Add(sm);
                if (UiKit.Paper)
                {
                    foreach (Control c0 in cd.Controls) if (c0 is Label) c0.Visible = false;
                    cd.Paint += delegate (object s3, PaintEventArgs e3)
                    {
                        Graphics g3 = e3.Graphics;
                        g3.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        foreach (Control c0 in cd.Controls)
                        {
                            Label l0 = c0 as Label; if (l0 == null) continue;
                            Color lc = (l0 == vv) ? Color.FromArgb(30, 27, 23)
                                     : (l0 == sm) ? Color.FromArgb(96, 86, 70)
                                     : Color.FromArgb(78, 70, 58);
                            using (StringFormat lsf = new StringFormat(StringFormatFlags.NoWrap))
                            {
                                lsf.LineAlignment = StringAlignment.Center;
                                lsf.Alignment = StringAlignment.Near;
                                lsf.Trimming = StringTrimming.EllipsisCharacter;
                                using (SolidBrush lb = new SolidBrush(lc))
                                    g3.DrawString(l0.Text, l0.Font, lb, new RectangleF(l0.Left, l0.Top, l0.Width, l0.Height), lsf);
                            }
                        }
                    };
                }
                pageHome.Controls.Add(cd);
                homeCards[i] = cd;
                homeVals[i] = vv;
                homeSubs[i] = sm;
            }

            // —— v19.24：新手任务区。四张场景卡替换原来的快捷关机条，关机仍在「关机」页 ——
            Label scCap = new Label();
            scCap.Text = T("新手任务", "Start here");
            scCap.BackColor = Color.Transparent;
            scCap.ForeColor = UiKit.Paper ? Color.FromArgb(40, 36, 30) : UiKit.A(166, 180, 200);
            scCap.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            scCap.Location = new Point(30, 198);
            scCap.AutoSize = true;
            pageHome.Controls.Add(scCap);

            homeScenarioHint = new Label();
            homeScenarioHint.Text = "";
            homeScenarioHint.BackColor = Color.Transparent;
            homeScenarioHint.ForeColor = UiKit.Paper ? Color.FromArgb(102, 92, 76) : UiKit.A(118, 132, 150);
            homeScenarioHint.Font = new Font("Microsoft YaHei UI", 8F);
            homeScenarioHint.Location = new Point(106, 198);
            homeScenarioHint.Size = new Size(520, 18);
            homeScenarioHint.AutoEllipsis = true;
            pageHome.Controls.Add(homeScenarioHint);

            RoundBtn checkBtn = new RoundBtn(UiKit.Current.Accent, UiKit.Current.AccentInk);
            checkBtn.Text = T("一键体检", "Check-up");
            checkBtn.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            checkBtn.Size = new Size(108, 26);
            checkBtn.Location = new Point(880, 16);
            checkBtn.Ghost = false;
            checkBtn.Click += delegate
            {
                try { Sfx.Click(); } catch (Exception dgSc1) { Diag.Swallow("MainForm.HomeValue.cs:sc1", dgSc1); }
                OpenBeginnerHealth(-1);
            };
            pageHome.Controls.Add(checkBtn);
            // v19.25：体检入口归位到页面标题右侧，避免压住统计卡与场景卡
            pageHome.Resize += delegate
            {
                try
                {
                    int cx = pageHome.ClientSize.Width - checkBtn.Width - 20;
                    if (cx > 260) checkBtn.Left = cx;
                    checkBtn.Top = 16;
                    // v19.26.7：日期叠到体检按钮正下方，与按钮右边缘对齐，彻底避开任务胶囊。
                    if (homeClock != null)
                    {
                        homeClock.Left = checkBtn.Left + checkBtn.Width - homeClock.Width;
                        homeClock.Top = checkBtn.Top + checkBtn.Height + 8;
                    }
                }
                catch (Exception dgScPos) { Diag.Swallow("MainForm.HomeValue.cs:scpos", dgScPos); }
            };

            homeScenarioHost = new Panel();
            homeScenarioHost.BackColor = Color.Transparent;
            homeScenarioHost.Location = new Point(30, 220);
            homeScenarioHost.Size = new Size(770, 78);
            homeScenarioHost.Name = "homeScenarioHost";
            pageHome.Controls.Add(homeScenarioHost);
            BuildScenarioCards();

            if (UiKit.Paper)
            {
                // 纸感下透明 Label 会被卡片盖住；用不透明纸底并置顶，保证分区标题完整可读
                scCap.Visible = true;
                scCap.BackColor = UiKit.PaperBg;
                scCap.ForeColor = UiKit.Ink;
                scCap.BringToFront();
            }

            // —— 全部功能：九宫格入口 ——
            Label fCap = new Label();
            fCap.Text = T("全部功能", "All features");
            // v20.8.6：分区标题与「新手任务」同级，字号/颜色统一，别和卡片标题抢同一种重量。
            fCap.ForeColor = UiKit.Paper ? Color.FromArgb(40, 36, 30) : UiKit.A(166, 180, 200);
            fCap.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            if (UiKit.Paper) fCap.BackColor = UiKit.PaperBg;   // 透明标签在自绘纸上会出白边空心字
            fCap.Location = new Point(30, 314);
            fCap.AutoSize = true;
            pageHome.Controls.Add(fCap);

            // v20.3：工作台磁贴只列「日常会用」的页，系统激活这类维护页只在侧栏出现，磁贴数保持 9 项三列
            int nTiles = 0;
            for (int i = 1; i < SLOT.Length; i++) if (SLOT[i] != "act") nTiles++;
            int tileCols = (nTiles % 3 == 0) ? 3 : 4;   // v17.9：8 项时按四列排，正好两行铺满
            int tileIdx = 0;
            for (int i = 1; i < SLOT.Length; i++)
            {
                if (SLOT[i] == "act") continue;
                int si = i;
                int col = tileIdx % tileCols;
                int row = tileIdx / tileCols;
                tileIdx++;
                Panel tile = new Panel();
                tile.BackColor = Color.Transparent;
                tile.Location = new Point(30 + col * 258, 344 + row * 74);
                tile.Size = new Size(244, 64);
                tile.Name = "homeTile" + (i - 1);
                tile.Cursor = Cursors.Hand;
                Color tc = ACTION_COLOR[i];
                tile.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle wr = new Rectangle(0, 0, tile.Width - 1, tile.Height - 1);
                    float hk = TileHoverK(tile);
                    bool over = hk > 0.45f;
                    Color topFill = UiKit.Paper
                        ? UiKit.Blend(UiKit.Current.Surface, tc, 0.12f + 0.05f * hk)
                        : UiKit.Blend(UiKit.Current.Surface, tc, 0.16f + 0.12f * hk);
                    Color botFill = UiKit.Paper
                        ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.10f)
                        : UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.BgBottom, 0.45f);
                    UiKit.PaintLiquidGlass(e.Graphics, wr, 11, topFill, botFill, (int)(78 + 18 * hk));
                    Rectangle ar = new Rectangle(12, 15, 34, 34);
                    Color ic = UiKit.Paper ? UiKit.Darken(tc, 52) : tc;
                    using (GraphicsPath ap = UiKit.RoundedPath(ar, 9))
                    {
                        using (LinearGradientBrush ab = new LinearGradientBrush(ar, UiKit.Lighten(ic, 10), UiKit.Darken(ic, 26), 90F))
                            e.Graphics.FillPath(ab, ap);
                    }
                    UiKit.Glyph(e.Graphics, new Rectangle(12, 15, 34, 34), si);
                    if (UiKit.Paper)
                    {
                        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        using (Font ft = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
                        using (SolidBrush tb = new SolidBrush(Color.FromArgb(36, 32, 27)))
                            e.Graphics.DrawString(ACTIONS[si], ft, tb, new PointF(56f, 12f));
                        using (Font fs = new Font("Microsoft YaHei UI", 8F))
                        using (SolidBrush sb2 = new SolidBrush(Color.FromArgb(82, 73, 60)))
                            e.Graphics.DrawString(ACTION_SUB[si], fs, sb2, new PointF(56f, 36f));
                    }
                    if (over)
                    {
                        using (Font fu = new Font(Ui2.FamilyName, 9F))
                            TextRenderer.DrawText(e.Graphics, "›", fu, new Rectangle(tile.Width - 28, 16, 18, 28),
                                Color.FromArgb(220, tc), TextFormatFlags.NoPadding | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                    }
                };
                Label tl = new Label();
                tl.Text = ACTIONS[i];
                tl.BackColor = Color.Transparent;
                tl.Visible = !UiKit.Paper;   // 纸感改由卡片自绘文字，绕开透明 Label 的白边空心字
                tl.ForeColor = UiKit.Paper ? Color.FromArgb(36, 32, 27) : C_TEXT;
                tl.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
                tl.Location = new Point(54, 15);
                tl.AutoSize = true;
                tl.Cursor = Cursors.Hand;
                tile.Controls.Add(tl);
                Label tsub = new Label();
                tsub.Text = ACTION_SUB[i];
                tsub.BackColor = Color.Transparent;
                tsub.ForeColor = UiKit.Paper ? Color.FromArgb(98, 88, 73) : C_SUB;
                tsub.BackColor = Color.Transparent;
                tsub.Visible = !UiKit.Paper;
                tsub.Font = new Font("Microsoft YaHei UI", 8F);
                tsub.Location = new Point(54, 37);
                tsub.Size = new Size(180, 16);
                tsub.AutoEllipsis = true;
                tsub.Cursor = Cursors.Hand;
                tile.Controls.Add(tsub);
                EventHandler go = delegate
                {
                    try { Sfx.Click(); } catch (Exception dg9962_1) { Diag.Swallow("MainForm.HomeValue.cs:345", dg9962_1); }
                    try { SelectAction(si); } catch (Exception dg9963_1) { Diag.Swallow("MainForm.HomeValue.cs:346", dg9963_1); }
                };
                tile.Click += go;
                tl.Click += go;
                tsub.Click += go;
                EventHandler hoverOn = delegate { SetTileHover(tile, true); };
                EventHandler hoverOff = TileHoverLeave(tile);
                tile.MouseEnter += hoverOn; tile.MouseLeave += hoverOff;
                tl.MouseEnter += hoverOn; tl.MouseLeave += hoverOff;
                tsub.MouseEnter += hoverOn; tsub.MouseLeave += hoverOff;
                if (navTip != null)
                {
                    string tip = T(ACTIONS[i] + "，" + ACTION_SUB[i] + "。点击进入",
                        ACTIONS[i] + " — " + ACTION_SUB[i] + ". Click to open");
                    navTip.SetToolTip(tile, tip + "\nAlt+" + (i + 1) + T(" 直达", " to jump"));
                    navTip.SetToolTip(tl, tip);
                    navTip.SetToolTip(tsub, tip);
                }
                pageHome.Controls.Add(tile);
            }

            // —— v14.3：最近使用
            Label rCap = new Label();
            rCap.Text = T("最近使用", "Recently used");
            rCap.ForeColor = UiKit.Paper ? UiKit.Ink : UiKit.A(166, 180, 200);
            rCap.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            rCap.Location = new Point(30, 566);
            rCap.AutoSize = true;
            pageHome.Controls.Add(rCap);

            homeRecent = new Panel();
            homeRecent.BackColor = Color.Transparent;
            homeRecent.Location = new Point(30, 592);
            homeRecent.Size = new Size(770, 64);
            MakeDoubleBuffered(homeRecent);
            homeRecent.Paint += (s2, e2) => PaintHomeRecent(e2.Graphics);
            homeRecent.MouseMove += delegate (object s2, MouseEventArgs e2)
            {
                int idx = HomeRecentHit(e2.X, e2.Y);
                if (idx != homeRecentHover)
                {
                    homeRecentHover = idx;
                    homeRecent.Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                    homeRecent.Invalidate();
                }
            };
            homeRecent.MouseLeave += delegate
            {
                if (homeRecentHover != -1)
                {
                    homeRecentHover = -1;
                    homeRecent.Cursor = Cursors.Default;
                    homeRecent.Invalidate();
                }
            };
            homeRecent.Click += delegate
            {
                if (homeRecentHover < 0 || homeRecentHover >= homeRecentItems.Count) return;
                string txt = homeRecentItems[homeRecentHover];
                try { Sfx.Click(); } catch (Exception dg10011_1) { Diag.Swallow("MainForm.HomeValue.cs:394", dg10011_1); }
                try
                {
                    PaletteForm pf = ShowPalette();
                    if (pf != null) { pf.SetQueryForTest(txt); pf.Activate(); }
                }
                catch (Exception dg10017_1) { Diag.Swallow("MainForm.HomeValue.cs:400", dg10017_1); }
            };
            pageHome.Controls.Add(homeRecent);
            RefreshHomeRecent();

            // v14.3：提示改成自绘面板，Right + EndEllipsis，宁可省略也不越出右边界
            Panel tipP = new Panel();
            tipP.BackColor = Color.Transparent;
            tipP.Location = new Point(140, 568);
            tipP.Size = new Size(600, 16);
            tipP.Paint += (s, e) =>
            {
                if (UiKit.Paper)
                {
                    e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    using (Font f = new Font(Ui2.FamilyName, 9F))
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(68, 60, 48)))
                    using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
                    {
                        sf.Trimming = StringTrimming.EllipsisCharacter;
                        sf.LineAlignment = StringAlignment.Center;
                        e.Graphics.DrawString(
                            T("Ctrl+K 全程序搜索 · 状态两秒刷新一次", "Ctrl+K searches all · stats refresh every 2s"),
                            f, br, new RectangleF(0, 0, tipP.Width, 16), sf);
                    }
                }
                else
                {
                    using (Font f = new Font(Ui2.FamilyName, 8F))
                        TextRenderer.DrawText(e.Graphics,
                            T("Ctrl+K 全程序搜索 · 状态两秒刷新一次", "Ctrl+K searches all · stats refresh every 2s"),
                            f, new Rectangle(0, 0, tipP.Width, 16), UiKit.A(146, 162, 186),
                            TextFormatFlags.NoPadding | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            };
            pageHome.Controls.Add(tipP);

            if (UiKit.Paper)
            {
                // 「全部功能」在纸感下用不透明纸底 + 置顶，避免被首行卡片压掉下半截。
                fCap.Visible = true;
                fCap.BackColor = UiKit.PaperBg;
                fCap.ForeColor = UiKit.Ink;
                fCap.Location = new Point(30, 307);
                fCap.BringToFront();
            }

            homeTimer = new System.Windows.Forms.Timer();
            homeTimer.Interval = 2000;
            homeTimer.Tick += delegate { try { UpdateHomeStats(); } catch (Exception dg10039_1) { Diag.Swallow("MainForm.HomeValue.cs:422", dg10039_1); } };
            homeTimer.Start();
            UpdateHomeStats();
        }

        // v19.24：四张场景卡。卡片的顺序由首启三问里的“最想先解决”决定，
        // 但所有卡片都只打开只读体检，不会自动清理、改设置或下载。
        void BuildScenarioCards()
        {
            if (homeScenarioHost == null) return;
            try
            {
                while (homeScenarioHost.Controls.Count > 0)
                {
                    Control old = homeScenarioHost.Controls[0];
                    homeScenarioHost.Controls.RemoveAt(0);
                    try { old.Dispose(); } catch (Exception dgSc2) { Diag.Swallow("MainForm.HomeValue.cs:sc2", dgSc2); }
                }

                string[] titles = new string[]
                {
                    T("新机开荒", "New PC setup"),
                    T("C 盘满了", "C: is full"),
                    T("软件装不上", "Install fails"),
                    T("网络连不上", "No network")
                };
                string[] subs = new string[]
                {
                    T("系统、内存、驱动先看一遍", "OS, RAM and drivers"),
                    T("缓存、临时文件、启动项", "Cache, temp and startup"),
                    T("安装环境与下载链路", "Installer and downloads"),
                    T("网卡、网关、DNS、代理", "Adapter, gateway, proxy")
                };
                // v20.8.6：四张场景卡按「语义」上色，不再按序号随机取色。
                // 01 常规入口＝品牌色，02 空间不足＝警告琥珀，03 装不上＝信息蓝，04 连不上＝故障红。
                Color[] cols = new Color[]
                {
                    UiKit.ThemeColor,
                    UiKit.A(245, 158, 11),
                    UiKit.A(59, 130, 246),
                    UiKit.A(239, 68, 68)
                };

                if (homeScenarioHint != null)
                {
                    homeScenarioHint.Text = BeginnerProfile.HasProfile
                        ? T("已按「" + BeginnerProfile.PainLabel() + "」把相关卡片排到最前；可重新做三问。",
                            "Ordered around “" + BeginnerProfile.PainLabel() + "”; you can redo the three questions.")
                        : T("不确定从哪开始？先点右侧「一键体检」，只读检查，不改任何设置。",
                            "Not sure where to start? Run the read-only check-up first.");
                }

                int[] order = BeginnerProfile.ScenarioOrder();
                for (int k = 0; k < order.Length; k++)
                {
                    int scenario = order[k];
                    int displayNo = k + 1;   // 捕获循环变量的副本，避免闭包读到循环结束后的值
                    Panel card = new Panel();
                    card.BackColor = Color.Transparent;
                    card.Location = new Point(10 + k * 190, 2);
                    card.Size = new Size(180, 74);
                    card.Name = "homeScenario" + scenario;
                    card.Cursor = Cursors.Hand;
                    Color col = cols[scenario];
                    card.Paint += delegate (object sCard, PaintEventArgs eCard)
                    {
                        Graphics g = eCard.Graphics;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        float hk = TileHoverK(card);
                        Rectangle cr = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                        Color top = UiKit.Paper
                            ? UiKit.Blend(UiKit.Current.Surface, col, 0.13f + 0.05f * hk)
                            : UiKit.Blend(UiKit.Current.Surface, col, 0.17f + 0.13f * hk);
                        Color bot = UiKit.Paper
                            ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.10f)
                            : UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.BgBottom, 0.46f);
                        UiKit.PaintLiquidGlass(g, cr, 10, top, bot, (int)(80 + 18 * hk));
                        Rectangle badge = new Rectangle(10, 12, 30, 30);
                        using (GraphicsPath bp = UiKit.RoundedPath(badge, 8))
                        using (LinearGradientBrush bb = new LinearGradientBrush(badge, UiKit.Lighten(col, 12), UiKit.Darken(col, 30), 90F))
                            g.FillPath(bb, bp);
                        using (Font nf = new Font(Ui2.FamilyName, 8.5F, FontStyle.Bold))
                            TextRenderer.DrawText(g, displayNo.ToString("00"), nf, badge,
                                Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                        using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
                        {
                            sf.Trimming = StringTrimming.EllipsisCharacter;
                            sf.LineAlignment = StringAlignment.Near;
                            using (Font tf = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
                            using (SolidBrush tb = new SolidBrush(UiKit.Paper ? Color.FromArgb(34, 30, 25) : Color.White))
                                g.DrawString(titles[scenario], tf, tb, new RectangleF(48f, 8f, Math.Max(70f, card.Width - 72f), 20f), sf);
                            using (Font sf2 = new Font("Microsoft YaHei UI", 7.8F))
                            using (SolidBrush sb = new SolidBrush(UiKit.Paper ? Color.FromArgb(96, 86, 71) : UiKit.A(146, 160, 180)))
                                g.DrawString(subs[scenario], sf2, sb, new RectangleF(48f, 30f, Math.Max(70f, card.Width - 72f), 18f), sf);
                        }
                        using (Font ar = new Font(Ui2.FamilyName, 9F))
                            TextRenderer.DrawText(g, "›", ar, new Rectangle(card.Width - 24, 40, 16, 22),
                                UiKit.Paper ? UiKit.Darken(col, 40) : col,
                                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    };
                    EventHandler on = delegate { SetTileHover(card, true); };
                    EventHandler off = TileHoverLeave(card);
                    card.MouseEnter += on; card.MouseLeave += off;
                    card.Click += delegate
                    {
                        try { Sfx.Click(); } catch (Exception dgSc3) { Diag.Swallow("MainForm.HomeValue.cs:sc3", dgSc3); }
                        OpenBeginnerHealth(BeginnerProfile.FocusForScenario(scenario));
                    };
                    if (navTip != null)
                    {
                        string tip = T(titles[scenario] + "：" + subs[scenario] + "。点击做只读体检",
                            titles[scenario] + ": " + subs[scenario] + ". Runs a read-only check.");
                        navTip.SetToolTip(card, tip);
                    }
                    homeScenarioHost.Controls.Add(card);
                }
            }
            catch (Exception dgSc4) { Diag.Warn("构建新手场景卡失败：" + dgSc4.Message); }
        }

        // 首启三问结束后由 Program.cs 调用：只重建卡片顺序，不重建整页，避免状态卡/计时器被复制。
        public void RefreshBeginnerProfile()
        {
            try { BuildScenarioCards(); } catch (Exception dgSc5) { Diag.Swallow("MainForm.HomeValue.cs:sc5", dgSc5); }
        }

        void OpenBeginnerHealth(int focus)
        {
            string go = "";
            try
            {
                using (BeginnerHealthForm hf = new BeginnerHealthForm(focus))
                {
                    hf.ShowDialog(this);
                    go = hf.GoSlot;
                }
                if (go == "winget") { OpenWingetDialog(); return; }
                if (go == "startup") { ShowStartupManager(); return; }
                if (go.Length > 0) JumpToSlot(go);
            }
            catch (Exception dgSc6)
            {
                Diag.Warn("打开一键体检失败：" + dgSc6.Message);
                Ui2.Toast(this, T("一键体检没有打开，已记录日志。", "The check-up could not open; logged."),
                    Color.FromArgb(255, 120, 100), 3200);
            }
        }

        // v14.3：首页「最近使用」——只读 指令历史.txt，不写任何东西；点击只把原话预填进指令舱，不自动执行
        string[] LoadRecentCmds(int n)
        {
            List<string> ls = new List<string>();
            try
            {
                string hf = Path.Combine(BASE_DIR, "指令历史.txt");
                if (File.Exists(hf))
                {
                    string[] hl = File.ReadAllLines(hf, Encoding.UTF8);
                    for (int i = hl.Length - 1; i >= 0 && ls.Count < n; i--)
                    {
                        string ln = hl[i] == null ? "" : hl[i].Trim();
                        ln = NormalizeRecentLabel(ln);
                        if (ln.Length == 0) continue;
                        if (ls.Contains(ln)) continue;
                        ls.Add(ln);
                    }
                }
            }
            catch (Exception dg10063_1) { Diag.Swallow("MainForm.HomeValue.cs:446", dg10063_1); }
            return ls.ToArray();
        }

        void RefreshHomeRecent()
        {
            if (homeRecent == null) return;
            try
            {
                homeRecentItems.Clear();
                homeRecentHover = -1;
                string[] rc = LoadRecentCmds(6);
                for (int i = 0; i < rc.Length && i < 6; i++) homeRecentItems.Add(rc[i]);
                if (homeRecent.Cursor != Cursors.Default) homeRecent.Cursor = Cursors.Default;
                homeRecent.Invalidate();
            }
            catch (Exception dg10079_1) { Diag.Swallow("MainForm.HomeValue.cs:462", dg10079_1); }
        }

        Rectangle HomeRecentRect(int i)
        {
            int cw4 = Math.Max(200, (homeRecent.Width - 28) / 3);
            int col = i % 3, row = i / 3;
            return new Rectangle(col * (cw4 + 14), row * 34, cw4, 28);
        }

        int HomeRecentHit(int x, int y)
        {
            for (int i = 0; i < homeRecentItems.Count; i++)
                if (HomeRecentRect(i).Contains(x, y)) return i;
            return -1;
        }

        void PaintHomeRecent(Graphics g)
        {
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (homeRecentItems.Count == 0)
                {
                    if (UiKit.Paper)
                    {
                        Rectangle er = new Rectangle(2, 2, homeRecent.Width - 4, 26);
                        using (GraphicsPath ep = UiKit.RoundedPath(er, 9))
                        {
                            using (SolidBrush eb = new SolidBrush(UiKit.Current.Surface))
                                g.FillPath(eb, ep);
                            using (Pen epen = new Pen(Color.FromArgb(222, 210, 188), 1f))
                                g.DrawPath(epen, ep);
                        }
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                        using (Font f0 = new Font(Ui2.FamilyName, 9.5F))
                        using (SolidBrush br0 = new SolidBrush(Color.FromArgb(64, 56, 45)))
                        using (StringFormat sf0 = new StringFormat(StringFormatFlags.NoWrap))
                        {
                            sf0.Trimming = StringTrimming.EllipsisCharacter;
                            sf0.LineAlignment = StringAlignment.Center;
                            g.DrawString(T("还没有记录：在指令舱（Ctrl+K）里执行过的指令，会按时间倒序出现在这里。",
                                "Nothing yet: commands you run in the palette (Ctrl+K) show up here, newest first."),
                                f0, br0, new RectangleF(12, 2, homeRecent.Width - 24, 26), sf0);
                        }
                    }
                    else
                    {
                        using (Font f0 = new Font(Ui2.FamilyName, 8.5F))
                        using (SolidBrush br0 = new SolidBrush(UiKit.A(120, 134, 154)))
                        {
                            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            g.DrawString(T("还没有记录：在指令舱（Ctrl+K）里执行过的指令，会按时间倒序出现在这里。",
                                "Nothing yet: commands you run in the palette (Ctrl+K) show up here, newest first."),
                                f0, br0, new RectangleF(4, 6, homeRecent.Width - 12, 20));
                        }
                    }
                    return;
                }
                Color cc = UiKit.Paper ? UiKit.Current.Accent : UiKit.A(129, 140, 248);
                using (Font f = new Font(Ui2.FamilyName, UiKit.Paper ? 8.5F : 8.5F))
                using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
                {
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.LineAlignment = StringAlignment.Center;
                    for (int i = 0; i < homeRecentItems.Count; i++)
                    {
                        Rectangle cr = HomeRecentRect(i);
                        bool over = (i == homeRecentHover);
                        Color rt = UiKit.Paper
                            ? UiKit.Blend(UiKit.Current.Surface, cc, 0.10f + 0.04f * (over ? 1 : 0))
                            : UiKit.Blend(UiKit.Current.Surface, cc, 0.14f + 0.10f * (over ? 1 : 0));
                        Color rb = UiKit.Paper
                            ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.08f)
                            : UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.BgBottom, 0.38f);
                        UiKit.PaintLiquidGlass(g, cr, 8, rt, rb, over ? 68 : 52);
                        if (UiKit.Paper)
                        {
                            // 真正的“最近使用”图标：金底小钟表，替代原来那颗看不出含义的圆点
                            Rectangle ir = new Rectangle(cr.X + 9, cr.Y + 7, 14, 14);
                            using (GraphicsPath ip = UiKit.RoundedPath(ir, 7))
                            {
                                using (SolidBrush ib = new SolidBrush(UiKit.Blend(UiKit.Current.Accent, UiKit.Current.AuraA, 0.28f)))
                                    g.FillPath(ib, ip);
                                using (Pen ipn = new Pen(Color.FromArgb(150, UiKit.Current.Accent), 1f))
                                    g.DrawPath(ipn, ip);
                            }
                            using (Pen hp = new Pen(Color.FromArgb(52, 45, 35), 1.2f))
                            {
                                g.DrawLine(hp, ir.X + 7, ir.Y + 4, ir.X + 7, ir.Y + 7);
                                g.DrawLine(hp, ir.X + 7, ir.Y + 7, ir.X + 10, ir.Y + 9);
                            }
                        }
                        else
                        {
                            using (SolidBrush dot = new SolidBrush(cc))
                                g.FillEllipse(dot, cr.X + 12, cr.Y + 10, 7, 7);
                        }
                        string show = homeRecentItems[i];
                        if (show.StartsWith("跳转：")) show = show.Substring(3);
                        if (UiKit.Paper)
                        {
                            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            using (SolidBrush tb = new SolidBrush(over ? Color.FromArgb(28, 25, 21) : Color.FromArgb(64, 56, 45)))
                            using (SolidBrush ab = new SolidBrush(over ? Color.FromArgb(192, 152, 62) : Color.FromArgb(150, 126, 88)))
                            using (Font af = new Font("Segoe UI", 9.5F))
                            {
                                g.DrawString(show, f, tb,
                                    new RectangleF(cr.X + 30, cr.Y + 4, Math.Max(40, cr.Width - 56), 20), sf);
                                sf.Alignment = StringAlignment.Far;
                                g.DrawString("›", af, ab,
                                    new RectangleF(cr.Right - 20, cr.Y + 4, 12, 20), sf);
                                sf.Alignment = StringAlignment.Near;
                            }
                        }
                        else
                        {
                            TextRenderer.DrawText(g, show, f,
                                new Rectangle(cr.X + 26, cr.Y + 5, Math.Max(40, cr.Width - 64), 18),
                                over ? Color.White : UiKit.A(198, 208, 224),
                                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                            using (Font fr = new Font(Ui2.FamilyName, 8.5F))
                                TextRenderer.DrawText(g, "›", fr, new Rectangle(cr.Right - 22, cr.Y + 5, 14, 18),
                                    over ? Color.White : UiKit.A(140, 190, 180),
                                    TextFormatFlags.NoPadding | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                        }
                    }
                }
            }
            catch (Exception dg10140_1) { Diag.Swallow("MainForm.HomeValue.cs:523", dg10140_1); }
        }

        void UpdateHomeStats()
        {
            try
            {
                if (homeClock != null)
                    homeClock.Text = DateTime.Now.ToString("yyyy-MM-dd  HH:mm");
                if (homeTaskChip != null) homeTaskChip.Invalidate();   // 剩余时间随采样一起走
                ulong i2, k2, u2;
                if (GetSystemTimes(out i2, out k2, out u2))
                {
                    if (homePrevInit)
                    {
                        ulong dIdle = i2 - homePrevIdle;
                        ulong dTotal = (k2 - homePrevKernel) + (u2 - homePrevUser);
                        if (dTotal > 0)
                        {
                            double busy = 1.0 - (double)dIdle / dTotal;
                            if (busy < 0) busy = 0; if (busy > 1) busy = 1;
                            homePct[0] = busy * 100.0;
                            homeCpuReady = true;
                        }
                    }
                    homePrevIdle = i2; homePrevKernel = k2; homePrevUser = u2; homePrevInit = true;
                }
                MEMORYSTATUSEX ms = new MEMORYSTATUSEX();
                if (GlobalMemoryStatusEx(ms))
                {
                    homeMemTotal = (long)ms.ullTotalPhys;
                    homeMemUsed = (long)(ms.ullTotalPhys - ms.ullAvailPhys);
                    // 用「已用/总量」算百分比，避免系统 dwMemoryLoad 取整后出现 12.7 GB / 31.8 GB 却显示 39% 的口径不一致
                    homePct[1] = homeMemTotal > 0 ? 100.0 * homeMemUsed / homeMemTotal : 0;
                }
                DriveInfo di = new DriveInfo("C");
                homeDiskTotal = di.TotalSize;
                homeDiskFree = di.TotalFreeSpace;
                homePct[2] = homeDiskTotal > 0 ? 100.0 * (homeDiskTotal - homeDiskFree) / homeDiskTotal : 0;

                if (homeVals != null && homeVals[0] != null) homeVals[0].Text = homeCpuReady ? homePct[0].ToString("0.0") + "%" : T("采样中", "Sampling");
                if (homeVals != null && homeVals[1] != null) homeVals[1].Text = (homeMemUsed / 1073741824.0).ToString("0.0") + " GB";
                if (homeVals != null && homeVals[2] != null) homeVals[2].Text = (homeDiskFree / 1073741824.0).ToString("0.0") + " GB";
                if (homeSubs != null && homeSubs[0] != null) homeSubs[0].Text = T("每 2 秒实时采样", "sampled every 2s");
                if (homeSubs != null && homeSubs[1] != null) homeSubs[1].Text = T("共 ", "of ") + (homeMemTotal / 1073741824.0).ToString("0.0") + " GB · " + T("占用 ", "used ") + homePct[1].ToString("0.0") + "%";
                if (homeSubs != null && homeSubs[2] != null) homeSubs[2].Text = T("已用 ", "used ") + homePct[2].ToString("0.0") + "% · " + T("共 ", "of ") + (homeDiskTotal / 1073741824.0).ToString("0.0") + " GB";
                if (homeCards != null) for (int i = 0; i < homeCards.Length; i++) if (homeCards[i] != null) homeCards[i].Invalidate();
                for (int i = 0; i < 3; i++)
                {
                    if (i == 0 && !homeCpuReady) continue;
                    homeHist[i].Add(homePct[i]);
                    while (homeHist[i].Count > 30) homeHist[i].RemoveAt(0);
                }
            }
            catch (Exception dg10191_1) { Diag.Swallow("MainForm.HomeValue.cs:574", dg10191_1); }
        }

        void ShowHomePage(bool show)
        {
            if (pageHome == null) return;
            if (show)
            {
                HideAllPages((Panel)pageHome);
                pageHome.Visible = true;
                pageHome.BringToFront();
                UpdateHomeStats();
                RefreshHomeRecent();
            }
            else
            {
                // v17.6：这里原来直接切 pageTimer，绕过了 HideAllPages，导致从首页点回「关机」
                // 页面内容变了、Header 却还写着「工作台 00 / DASHBOARD」，右上三主操作也不出现
                HideAllPages((Panel)pageTimer);
                pageTimer.Visible = true;
                pageTimer.BringToFront();
            }
        }

        void HideAllPages(Panel except)
        {
            if (pageHome != null && pageHome != except) pageHome.Visible = false;
            if (pageTimer != null && pageTimer != except) pageTimer.Visible = false;
            if (pageReset != null && pageReset != except) pageReset.Visible = false;
            if (pageClean != null && pageClean != except) pageClean.Visible = false;
            if (pageSam != null && pageSam != except) pageSam.Visible = false;
            if (pageVideo != null && pageVideo != except) pageVideo.Visible = false;
            if (pageMusic != null && pageMusic != except) pageMusic.Visible = false;
            if (pageWatermark != null && pageWatermark != except) pageWatermark.Visible = false;
            if (pageValue != null && pageValue != except) pageValue.Visible = false;
            if (pageSys != null && pageSys != except) pageSys.Visible = false;
            if (pageHub != null && pageHub != except) pageHub.Visible = false;
            if (pageAct != null && pageAct != except) pageAct.Visible = false;
            if (except != null)
            {
                try { Ui2.HideNativeScrollbars(except); } catch (Exception dgHideScroll) { Diag.Swallow("MainForm.HomeValue.cs:hide-scroll", dgHideScroll); }
                try { DarkScrollBar.HideVert(except); } catch (Exception dgHidePageBar) { Diag.Swallow("MainForm.HomeValue.cs:hide-pagebar", dgHidePageBar); }
                try
                {
                    Panel target = except;
                    BeginInvoke(new MethodInvoker(delegate { try { DarkScrollBar.HideVert(target); } catch (Exception dgHidePageBar2) { Diag.Swallow("MainForm.HomeValue.cs:hide-pagebar2", dgHidePageBar2); } }));
                }
                catch (Exception dgHidePageBar3) { Diag.Swallow("MainForm.HomeValue.cs:hide-pagebar3", dgHidePageBar3); }
            }
            SyncHeader(except);
        }

        void ShowVideoPage(bool show)
        {
            if (pageVideo == null) return;
            pageTimer.Visible = !show;
            if (pageReset != null) pageReset.Visible = false;
            if (pageClean != null) pageClean.Visible = false;
            if (pageMusic != null) pageMusic.Visible = false;
            pageVideo.Visible = show;
            if (show) { lblPeer.Text = T("视频下载", "Video Download"); lblPeer.ForeColor = ActCol("video"); }
            else RestoreTimerHeader();
        }

        void ShowMusicPage(bool show)
        {
            if (pageMusic == null) return;
            pageTimer.Visible = !show;
            if (pageReset != null) pageReset.Visible = false;
            if (pageClean != null) pageClean.Visible = false;
            if (pageVideo != null) pageVideo.Visible = false;
            pageMusic.Visible = show;
            if (show) { lblPeer.Text = T("音乐下载", "Music Download"); lblPeer.ForeColor = ActCol("music"); }
            else RestoreTimerHeader();
        }

        void ShowValuePage(bool show)
        {
            if (pageValue == null) return;
            pageTimer.Visible = !show;
            if (pageReset != null) pageReset.Visible = false;
            if (pageClean != null) pageClean.Visible = false;
            if (pageSam != null) pageSam.Visible = false;
            if (pageVideo != null) pageVideo.Visible = false;
            if (pageMusic != null) pageMusic.Visible = false;
            if (pageWatermark != null) pageWatermark.Visible = false;
            if (pageSys != null) pageSys.Visible = false;
            pageValue.Visible = show;
            if (show) { lblPeer.Text = T("Steam 库价值", "Steam Library Value"); lblPeer.ForeColor = ActCol("val"); }
            else RestoreTimerHeader();
        }

        void ShowSysPage(bool show)
        {
            if (pageSys == null) return;
            pageTimer.Visible = !show;
            if (pageReset != null) pageReset.Visible = false;
            if (pageClean != null) pageClean.Visible = false;
            if (pageSam != null) pageSam.Visible = false;
            if (pageVideo != null) pageVideo.Visible = false;
            if (pageMusic != null) pageMusic.Visible = false;
            if (pageWatermark != null) pageWatermark.Visible = false;
            if (pageValue != null) pageValue.Visible = false;
            pageSys.Visible = show;
            if (show) { lblPeer.Text = T("电脑配置", "PC Specs"); lblPeer.ForeColor = ActCol("sys"); }
            else RestoreTimerHeader();
        }

        // ================= Steam 账号价值 =================
        class ValRow
        {
            public int AppId;
            public string Name;
            public string PriceText;
            public string SizeText;
            public long TotalBytes;
            public string QuoteState;   // priced / noprice / unknown
            public double Final;
            public double Initial;
            public int Discount;
        }

        class ValQuote
        {
            public int AppId;
            public string Name = "";
            public string Type = "";
            public double Initial;
            public double Final;
            public int Discount;
            public string State = "unknown";   // priced / noprice / unknown
            public long CheckedUnix;
        }

        void ValUi(MethodInvoker a)
        {
            if (this.InvokeRequired) { try { this.BeginInvoke(a); } catch (Exception dg10298_1) { Diag.Swallow("MainForm.HomeValue.cs:681", dg10298_1); } }
            else a();
        }

        void ValSetStatus(string text, Color c)
        {
            ValUi(delegate ()
            {
                if (lblValStatus == null) return;
                lblValStatus.Text = text;
                lblValStatus.ForeColor = c;
            });
        }

        void ValFinish()
        {
            ValUi(delegate ()
            {
                valBusy = false;
                if (btnValScan != null) btnValScan.Enabled = true;
                if (btnValReal != null) btnValReal.Enabled = true;
            });
        }

        string SteamRoot()
        {
            try
            {
                object o = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null);
                if (o != null)
                {
                    string p = o.ToString().Replace('/', '\\');
                    if (Directory.Exists(p)) return p;
                }
            }
            catch (Exception dg10332_1) { Diag.Swallow("MainForm.HomeValue.cs:715", dg10332_1); }
            try
            {
                object o2 = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null);
                if (o2 != null)
                {
                    string p2 = o2.ToString().Replace('/', '\\');
                    if (Directory.Exists(p2)) return p2;
                }
            }
            catch (Exception dg10342_1) { Diag.Swallow("MainForm.HomeValue.cs:725", dg10342_1); }
            string[] cand = { @"C:\Program Files (x86)\Steam", @"C:\Program Files\Steam", @"D:\Steam", @"D:\Program Files (x86)\Steam", @"E:\Steam", @"D:\Games\Steam" };
            foreach (string c in cand) if (Directory.Exists(c)) return c;
            return null;
        }

        List<string> SteamLibraries(string root)
        {
            List<string> libs = new List<string>();
            string lf = Path.Combine(root, "steamapps\\libraryfolders.vdf");
            if (File.Exists(lf))
            {
                try
                {
                    string txt = File.ReadAllText(lf, Encoding.UTF8);
                    System.Text.RegularExpressions.MatchCollection ms =
                        System.Text.RegularExpressions.Regex.Matches(txt, "\"path\"\\s+\"([^\"]+)\"");
                    foreach (System.Text.RegularExpressions.Match m in ms)
                    {
                        string p = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (Directory.Exists(p) && !libs.Contains(p)) libs.Add(p);
                    }
                }
                catch (Exception dg10365_1) { Diag.Swallow("MainForm.HomeValue.cs:748", dg10365_1); }
            }
            if (!libs.Contains(root)) libs.Insert(0, root);
            return libs;
        }

        Dictionary<string, string> ValParseAcf(string path)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            string txt = "";
            try { txt = File.ReadAllText(path, Encoding.UTF8); }
            catch { return d; }
            System.Text.RegularExpressions.MatchCollection ms =
                System.Text.RegularExpressions.Regex.Matches(txt, "\"([^\"]+)\"\\s+\"([^\"]*)\"");
            foreach (System.Text.RegularExpressions.Match m in ms)
            {
                string k = m.Groups[1].Value.ToLower();
                if (!d.ContainsKey(k)) d[k] = m.Groups[2].Value;
            }
            return d;
        }

        string ValFmtSize(long b)
        {
            if (b <= 0) return "--";
            double g = b / 1073741824.0;
            if (g >= 1) return g.ToString("0.0") + " GB";
            return (b / 1048576.0).ToString("0") + " MB";
        }

        string ValPriceCache()
        {
            return Path.Combine(BASE_DIR, "steam_price_cache_v2.txt");
        }

        string ValCacheSafe(string s)
        {
            if (s == null) return "";
            return s.Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        // v2 缓存：appid|name|type|initial|final|discount|state|checkedUnix
        // 只接受完整 8 字段；旧版 4/5 字段缓存直接忽略，避免把采样价继续当作全库价。
        Dictionary<int, ValQuote> ValCacheLoad()
        {
            Dictionary<int, ValQuote> cache = new Dictionary<int, ValQuote>();
            try
            {
                string p = ValPriceCache();
                if (!File.Exists(p)) return cache;
                foreach (string ln in File.ReadAllLines(p, Encoding.UTF8))
                {
                    if (ln == null || ln.Length == 0 || ln[0] == '#') continue;
                    string[] parts = ln.Split('|');
                    if (parts.Length < 8) continue;
                    int id = 0;
                    if (!int.TryParse(parts[0], out id) || id <= 0) continue;
                    ValQuote q = new ValQuote();
                    q.AppId = id;
                    q.Name = parts[1];
                    q.Type = parts[2];
                    double.TryParse(parts[3], out q.Initial);
                    double.TryParse(parts[4], out q.Final);
                    int.TryParse(parts[5], out q.Discount);
                    q.State = parts[6];
                    long.TryParse(parts[7], out q.CheckedUnix);
                    if (q.State != "priced" && q.State != "free" && q.State != "noprice" && q.State != "unknown")
                        q.State = "unknown";
                    cache[id] = q;
                }
            }
            catch (Exception dg10418_1) { Diag.Swallow("MainForm.HomeValue.cs:801", dg10418_1); }
            return cache;
        }

        void ValCacheSave(Dictionary<int, ValQuote> cache)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("#v19.39 appid|name|type|initial|final|discount|state|checkedUnix");
                List<int> keys = new List<int>(cache.Keys);
                keys.Sort();
                foreach (int id in keys)
                {
                    ValQuote q = cache[id];
                    sb.AppendLine(id + "|" + ValCacheSafe(q.Name) + "|" + ValCacheSafe(q.Type) + "|"
                        + q.Initial.ToString("0.00") + "|" + q.Final.ToString("0.00") + "|" + q.Discount + "|"
                        + q.State + "|" + q.CheckedUnix);
                }
                File.WriteAllText(ValPriceCache(), sb.ToString(), Encoding.UTF8);
            }
            catch (Exception dg10430_1) { Diag.Swallow("MainForm.HomeValue.cs:813", dg10430_1); }
        }

        double ValNum(object o)
        {
            if (o == null) return 0;
            try { return Convert.ToDouble(o); }
            catch { return 0; }
        }

        ValQuote ValParseNode(int appid, object nodeObj, ValQuote old)
        {
            ValQuote q = new ValQuote();
            q.AppId = appid;
            if (old != null)
            {
                q.Name = old.Name;
                q.Type = old.Type;
            }
            Dictionary<string, object> node = nodeObj as Dictionary<string, object>;
            if (node == null || node.ContainsKey("success") && !(bool)node["success"])
            {
                q.State = "unknown";
                q.CheckedUnix = DateTimeOffset.Now.ToUnixTimeSeconds();
                return q;
            }

            object dataObj = node.ContainsKey("data") ? node["data"] : null;
            object[] arr = dataObj as object[];
            if (arr != null && arr.Length == 0)
            {
                q.State = "noprice";
                q.CheckedUnix = DateTimeOffset.Now.ToUnixTimeSeconds();
                return q;
            }
            Dictionary<string, object> data = dataObj as Dictionary<string, object>;
            if (data == null)
            {
                q.State = "noprice";
                q.CheckedUnix = DateTimeOffset.Now.ToUnixTimeSeconds();
                return q;
            }

            if (data.ContainsKey("name")) q.Name = ValCacheSafe(Convert.ToString(data["name"]));
            if (data.ContainsKey("type")) q.Type = ValCacheSafe(Convert.ToString(data["type"]));
            bool isFree = data.ContainsKey("is_free") && data["is_free"] is bool && (bool)data["is_free"];
            Dictionary<string, object> po = data.ContainsKey("price_overview")
                ? data["price_overview"] as Dictionary<string, object> : null;
            if (po != null)
            {
                q.Initial = ValNum(po.ContainsKey("initial") ? po["initial"] : null) / 100.0;
                q.Final = ValNum(po.ContainsKey("final") ? po["final"] : null) / 100.0;
                q.Discount = (int)ValNum(po.ContainsKey("discount_percent") ? po["discount_percent"] : null);
                q.State = q.Final > 0 ? "priced" : (isFree ? "free" : "noprice");
            }
            else
            {
                q.State = isFree ? "free" : "noprice";
            }
            q.CheckedUnix = DateTimeOffset.Now.ToUnixTimeSeconds();
            return q;
        }

        Dictionary<int, ValQuote> ValFetchBatch(List<int> ids)
        {
            Dictionary<int, ValQuote> result = new Dictionary<int, ValQuote>();
            if (ids == null || ids.Count == 0) return result;
            string appids = string.Join(",", ids.ToArray());
            string url = "https://store.steampowered.com/api/appdetails?appids=" + appids
                + "&cc=cn&l=schinese&filters=price_overview";
            try
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
                catch (Exception dg10442_1) { Diag.Swallow("MainForm.HomeValue.cs:825", dg10442_1); }
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 18000;
                req.ReadWriteTimeout = 18000;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
                req.Headers.Add("Accept-Encoding", "gzip, deflate");
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> root =
                        new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                    foreach (int id in ids)
                    {
                        object node = root.ContainsKey(id.ToString()) ? root[id.ToString()] : null;
                        result[id] = ValParseNode(id, node, null);
                    }
                }
                return result;
            }
            catch
            {
                foreach (int id in ids)
                {
                    ValQuote q = new ValQuote();
                    q.AppId = id;
                    q.State = "unknown";
                    q.CheckedUnix = DateTimeOffset.Now.ToUnixTimeSeconds();
                    result[id] = q;
                }
                return result;
            }
        }

        // 名称补全：price_overview 过滤不返回 name，只对可见的头部有价条目取完整详情。
        // 全库总价不依赖名称，名称请求失败也不会影响核价结果。
        ValQuote ValQueryMeta(int appid)
        {
            try
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
                catch (Exception dgName_1) { Diag.Swallow("MainForm.HomeValue.cs:nameMeta", dgName_1); }
                string url = "https://store.steampowered.com/api/appdetails?appids=" + appid
                    + "&cc=cn&l=schinese";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
                req.Headers.Add("Accept-Encoding", "gzip, deflate");
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> root =
                        new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                    object node = root.ContainsKey(appid.ToString()) ? root[appid.ToString()] : null;
                    return ValParseNode(appid, node, null);
                }
            }
            catch
            {
                ValQuote q = new ValQuote();
                q.AppId = appid;
                q.State = "unknown";
                return q;
            }
        }

        int ValFillNames(List<ValRow> rows, int limit, Dictionary<int, ValQuote> cache)
        {
            List<ValRow> todo = new List<ValRow>();
            foreach (ValRow r in rows)
            {
                if (todo.Count >= limit) break;
                if (r.QuoteState == "priced" && (r.Name.Length == 0 || r.Name.StartsWith("App "))) todo.Add(r);
            }
            if (todo.Count == 0) return 0;
            int cursor = 0, resolved = 0;
            List<Thread> ts = new List<Thread>();
            for (int w = 0; w < 6; w++)
            {
                Thread th = new Thread(delegate ()
                {
                    while (true)
                    {
                        int idx;
                        lock (todo)
                        {
                            if (cursor >= todo.Count) return;
                            idx = cursor++;
                        }
                        ValRow r = todo[idx];
                        ValQuote q = ValQueryMeta(r.AppId);
                        if (q.Name == null || q.Name.Length == 0)
                        {
                            Thread.Sleep(400);
                            q = ValQueryMeta(r.AppId);
                        }
                        if (q.Name != null && q.Name.Length > 0 && !q.Name.StartsWith("App "))
                        {
                            lock (todo)
                            {
                                r.Name = q.Name;
                                ValQuote cq;
                                if (cache != null && cache.TryGetValue(r.AppId, out cq) && cq != null) cq.Name = q.Name;
                                resolved++;
                            }
                        }
                    }
                });
                th.IsBackground = true;
                ts.Add(th);
            }
            foreach (Thread th in ts) th.Start();
            foreach (Thread th in ts) th.Join();
            return resolved;
        }

        string ValUserConfigPath(string root)
        {
            try
            {
                string ud = Path.Combine(root, "userdata");
                if (!Directory.Exists(ud)) return null;
                string[] dirs = Directory.GetDirectories(ud);
                string best = null;
                DateTime bestTime = DateTime.MinValue;
                foreach (string d in dirs)
                {
                    string lc = Path.Combine(d, "config\\localconfig.vdf");
                    if (!File.Exists(lc)) continue;
                    DateTime t = File.GetLastWriteTime(lc);
                    if (t > bestTime) { bestTime = t; best = lc; }
                }
                return best;
            }
            catch { return null; }
        }

        List<int> ValAppIdsFromLocalConfig(string lcPath)
        {
            List<int> ids = new List<int>();
            if (lcPath == null || !File.Exists(lcPath)) return ids;
            string txt = "";
            try { txt = File.ReadAllText(lcPath, Encoding.UTF8); }
            catch { return ids; }
            // localconfig 里有多处 "apps" 键，取能捞出最多 app 块的那一段
            List<int> bestIds = new List<int>();
            int p = -1;
            while ((p = txt.IndexOf("\"apps\"", p + 1)) >= 0)
            {
                string seg = txt.Substring(p);
                List<int> cur = new List<int>();
                System.Text.RegularExpressions.MatchCollection ms =
                    System.Text.RegularExpressions.Regex.Matches(seg, "\"(\\d{3,7})\"\\s*\\r?\\n\\s*\\{");
                foreach (System.Text.RegularExpressions.Match m in ms)
                {
                    int v = 0;
                    if (int.TryParse(m.Groups[1].Value, out v) && v > 0 && !cur.Contains(v)) cur.Add(v);
                }
                if (cur.Count > bestIds.Count) bestIds = cur;
            }
            return bestIds;
        }

        void ValAddRow(ValRow r)
        {
            ValUi(delegate ()
            {
                if (lvValue == null) return;
                ListViewItem it = new ListViewItem(r.Name);
                it.SubItems.Add(r.PriceText == null ? "--" : r.PriceText);
                it.SubItems.Add(r.SizeText == null ? "--" : r.SizeText);
                it.SubItems.Add(r.AppId.ToString());
                lvValue.Items.Add(it);
                if (lvValue.Items.Count > 0) lvValue.Items[lvValue.Items.Count - 1].EnsureVisible();
            });
        }

        // 预检：store.steampowered.com 是否可达（该域名在部分网络下不可直连）
        static bool SteamStoreReachable()
        {
            try
            {
                System.Net.Sockets.TcpClient c = new System.Net.Sockets.TcpClient();
                IAsyncResult ar = c.BeginConnect("store.steampowered.com", 443, null, null);
                bool ok = ar.AsyncWaitHandle.WaitOne(4000, false);
                if (ok) c.EndConnect(ar);
                c.Close();
                return ok;
            }
            catch { return false; }
        }

        // 重新核价：不再逐款单查，直接走全库批量核价；force=true 忽略缓存。
        void ValRealPrices(bool forceRefresh)
        {
            if (valBusy) return;
            if (!SteamStoreReachable())
            {
                MessageBox.Show(T("连不上 Steam 商店（store.steampowered.com），核价必须能访问该域名。请开启加速器 / 代理后再试。", "Cannot reach store.steampowered.com. A proxy or accelerator is required."), T("网络不通", "Network"));
                return;
            }
            if (lvValue == null || lvValue.Items.Count == 0)
            {
                MessageBox.Show(T("请先点「扫描库」拿到清单。", "Scan the library first."),
                    T("Steam 库价值", "Steam Library Value"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ValStartScan(true);
        }

        /// <summary>把 Steam 价值页当前清单导出为 CSV（Excel 可直接打开）。</summary>
        void ValExportCsv()
        {
            try
            {
                if (lvValue == null || lvValue.Items.Count == 0)
                {
                    MessageBox.Show(T("还没有清单，先点「扫描库」。", "No list yet — click Scan Library first."), T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("\"栖岚匣 · Steam 库价值清单\"");
                sb.AppendLine("\"导出时间\",\"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\"");
                sb.AppendLine("\"库条目\",\"" + (lblValGames == null ? "" : lblValGames.Text) + "\"");
                sb.AppendLine("\"当前总价\",\"" + (lblValWorth == null ? "" : lblValWorth.Text) + "\"");
                sb.AppendLine("\"核价覆盖\",\"" + (lblValAvg == null ? "" : lblValAvg.Text) + "\"");
                sb.AppendLine("\"库占容量\",\"" + (lblValSize == null ? "" : lblValSize.Text) + "\"");
                sb.AppendLine("");
                sb.AppendLine("\"游戏 / 内容\",\"国区现价（含折扣）\",\"占用\",\"AppID\"");
                for (int i = 0; i < lvValue.Items.Count; i++)
                {
                    ListViewItem it = lvValue.Items[i];
                    string l = "";
                    for (int c = 0; c < it.SubItems.Count; c++)
                    {
                        string v = it.SubItems[c].Text == null ? "" : it.SubItems[c].Text;
                        if (v.Length > 200) v = v.Substring(0, 200);
                        l += (c == 0 ? "" : ",") + "\"" + v.Replace("\"", "\"\"") + "\"";
                    }
                    sb.AppendLine(l);
                }
                string path = Path.Combine(BASE_DIR, "Steam价值_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
                Log("[Steam价值] 清单已导出：" + path);
                MessageBox.Show(T("已导出 ", "Saved ") + lvValue.Items.Count + T(" 款：", " games: ") + path, T("完成", "Done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                try { Process.Start("explorer.exe", "/select," + path); } catch (Exception dg10750_1) { Diag.Swallow("MainForm.HomeValue.cs:1133", dg10750_1); }
            }
            catch (Exception ex)
            {
                MessageBox.Show(T("导出失败：", "Export failed: ") + ex.Message, T("提示", "Notice"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        void ValStartScan()
        {
            ValStartScan(false);
        }

        void ValStartScan(bool force)
        {
            if (valBusy) return;
            string root = SteamRoot();
            if (root == null)
            {
                ValSetStatus(T("没有找到 Steam 安装目录，请确认本机已安装 Steam。", "Steam folder not found on this PC."), UiKit.A(255, 120, 120));
                return;
            }
            valBusy = true;
            btnValScan.Enabled = false;
            if (btnValReal != null) btnValReal.Enabled = false;
            lvValue.Items.Clear();
            lblValDetail.Text = "";
            lblValGames.Text = "--";
            lblValWorth.Text = "--";
            lblValAvg.Text = "--";
            lblValSize.Text = "--";
            lblValPath.Text = root;
            ValSetStatus(T("正在定位 Steam 库…", "Locating Steam libraries..."), C_SUB);
            Thread th = new Thread(delegate ()
            {
                try { ValScanWorker(root, force); }
                catch (Exception ex)
                {
                    ValSetStatus(T("扫描失败：", "Scan failed: ") + ex.Message, UiKit.A(255, 120, 120));
                    ValFinish();
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        // 全库批量核价：Steam appdetails 支持一次 100 个 appid；不再逐款单查，也不再抽样推算。
        void ValFetchAll(List<int> todo, Dictionary<int, ValQuote> cache)
        {
            int total = todo.Count;
            int cursor = 0;
            int done = 0;
            object gate = new object();
            List<Thread> ts = new List<Thread>();
            for (int w = 0; w < 3; w++)
            {
                Thread th = new Thread(delegate ()
                {
                    while (true)
                    {
                        int start;
                        lock (gate)
                        {
                            if (cursor >= total) return;
                            start = cursor;
                            cursor += 100;
                        }
                        int end = Math.Min(total, start + 100);
                        List<int> chunk = todo.GetRange(start, end - start);
                        Dictionary<int, ValQuote> fresh = ValFetchBatch(chunk);
                        lock (gate)
                        {
                            foreach (KeyValuePair<int, ValQuote> kv in fresh) cache[kv.Key] = kv.Value;
                            done += chunk.Count;
                        }
                        ValSetStatus(T("批量核价 " + Math.Min(done, total) + " / " + total + "（100 条/请求）…",
                            "Pricing " + Math.Min(done, total) + "/" + total + " (100 per request)..."), UiKit.A(240, 160, 90));
                    }
                });
                th.IsBackground = true;
                ts.Add(th);
            }
            foreach (Thread th in ts) th.Start();
            foreach (Thread th in ts) th.Join();
            ValCacheSave(cache);
        }

        void ValScanWorker(string root, bool force)
        {
            List<string> libs = SteamLibraries(root);
            ValSetStatus(T("正在读取游戏库清单…", "Reading library manifests..."), C_SUB);

            Dictionary<int, ValRow> map = new Dictionary<int, ValRow>();
            foreach (string lib in libs)
            {
                string apps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(apps)) continue;
                string[] acfs = null;
                try { acfs = Directory.GetFiles(apps, "appmanifest_*.acf"); }
                catch { continue; }
                foreach (string acf in acfs)
                {
                    try
                    {
                        Dictionary<string, string> d = ValParseAcf(acf);
                        if (!d.ContainsKey("appid")) continue;
                        int appid = 0;
                        if (!int.TryParse(d["appid"], out appid) || appid <= 0) continue;
                        if (appid == 228980 || appid == 228990 || appid == 250820 || appid == 1070560) continue;
                        ValRow r = new ValRow();
                        r.AppId = appid;
                        r.Name = d.ContainsKey("name") && d["name"].Length > 0 ? d["name"] : ("App " + appid);
                        long sz = 0;
                        if (d.ContainsKey("sizeondisk")) long.TryParse(d["sizeondisk"], out sz);
                        r.TotalBytes = sz;
                        r.SizeText = ValFmtSize(sz);
                        map[appid] = r;
                    }
                    catch (Exception dg10821_1) { Diag.Swallow("MainForm.HomeValue.cs:1204", dg10821_1); }
                }
            }

            // 账号里的 appid（localconfig），补上未安装的内容
            List<int> allIds = new List<int>();
            foreach (KeyValuePair<int, ValRow> kv in map) allIds.Add(kv.Key);
            string lcPath = ValUserConfigPath(root);
            int extraCount = 0;
            if (lcPath != null)
            {
                List<int> ids = ValAppIdsFromLocalConfig(lcPath);
                foreach (int id in ids)
                {
                    if (map.ContainsKey(id)) continue;
                    ValRow r = new ValRow();
                    r.AppId = id;
                    r.Name = "";
                    r.SizeText = T("未安装", "not installed");
                    map[id] = r;
                    allIds.Add(id);
                    extraCount++;
                }
            }

            if (allIds.Count == 0)
            {
                ValSetStatus(T("没有读到任何 Steam 数据。", "No Steam data found."), UiKit.A(240, 160, 90));
                ValFinish();
                return;
            }

            Dictionary<int, ValQuote> cache = ValCacheLoad();
            long now = DateTimeOffset.Now.ToUnixTimeSeconds();
            List<int> todo = new List<int>();
            foreach (int id in allIds)
            {
                ValQuote q = null;
                if (!force && cache.TryGetValue(id, out q))
                {
                    long ttl = q.State == "priced" ? 86400 : (q.State == "unknown" ? 3600 : 604800);
                    if (q.CheckedUnix > now - ttl) continue;
                }
                todo.Add(id);
            }
            if (todo.Count > 0)
            {
                ValSetStatus(T("准备全库核价：", "Pricing library: ") + todo.Count + T(" 条待查…", " items..."), UiKit.A(240, 160, 90));
                ValFetchAll(todo, cache);
            }
            else
            {
                ValSetStatus(T("全部命中本地核价缓存，无需联网。", "All prices cached; no network needed."), C_ON);
            }

            int installedCount = 0;
            long installedBytes = 0;
            double sum = 0;
            double initialSum = 0;
            int known = 0, freeCnt = 0, nopriceCnt = 0, unknownCnt = 0;
            List<ValRow> processed = new List<ValRow>();
            foreach (KeyValuePair<int, ValRow> kv in map)
            {
                ValRow r = kv.Value;
                ValQuote q;
                if (!cache.TryGetValue(r.AppId, out q) || q == null)
                {
                    q = new ValQuote();
                    q.AppId = r.AppId;
                    q.State = "unknown";
                }
                if (r.Name.Length == 0 && q.Name.Length > 0) r.Name = q.Name;
                if (r.Name.Length == 0) r.Name = "App " + r.AppId;
                if (r.TotalBytes > 0) { installedCount++; installedBytes += r.TotalBytes; }
                r.Final = q.Final;
                r.Initial = q.Initial;
                r.Discount = q.Discount;
                r.QuoteState = q.State;
                if (q.State == "priced" && q.Final > 0)
                {
                    sum += q.Final;
                    initialSum += (q.Initial > 0 ? q.Initial : q.Final);
                    known++;
                    r.PriceText = "¥ " + q.Final.ToString("0.00")
                        + (q.Discount > 0 ? " (-" + q.Discount + "%)" : "");
                }
                else if (q.State == "free")
                {
                    freeCnt++;
                    r.PriceText = T("免费", "Free");
                }
                else if (q.State == "noprice")
                {
                    nopriceCnt++;
                    r.PriceText = T("无价", "No price");
                }
                else
                {
                    unknownCnt++;
                    r.PriceText = T("未查到", "Unknown");
                }
                processed.Add(r);
            }

            // 有价条目按现价从高到低；无价 / 未查到沉底。
            List<ValRow> sortedRows = new List<ValRow>(processed);
            sortedRows.Sort(delegate (ValRow a, ValRow b)
            {
                double pa = ValPriceOf(a), pb = ValPriceOf(b);
                if (pb != pa) return pb.CompareTo(pa);
                return a.AppId.CompareTo(b.AppId);
            });
            // 只补全顶部 40 条有价内容的名称，避免为了全库名称再发 900 次请求。
            ValSetStatus(T("补全可见条目名称…", "Resolving top item names..."), UiKit.A(240, 160, 90));
            int namesResolved = ValFillNames(sortedRows, 40, cache);
            if (namesResolved > 0) ValCacheSave(cache);
            ValUi(delegate ()
            {
                lvValue.BeginUpdate();
                lvValue.Items.Clear();
                foreach (ValRow r in sortedRows)
                {
                    ListViewItem it = new ListViewItem(r.Name);
                    it.SubItems.Add(r.PriceText == null ? "--" : r.PriceText);
                    it.SubItems.Add(r.SizeText == null ? "--" : r.SizeText);
                    it.SubItems.Add(r.AppId.ToString());
                    lvValue.Items.Add(it);
                }
                lvValue.EndUpdate();

                lblValGames.Text = map.Count.ToString();
                lblValPath.Text = root + " · " + map.Count + T(" 条记录 · 已安装 ", " entries · installed ") + installedCount + T(" 条", " installed");
                lblValWorth.Text = known > 0 ? ("¥ " + sum.ToString("N0")) : T("无价", "n/a");
                lblValAvg.Text = known + "/" + map.Count;
                lblValSize.Text = ValFmtSize(installedBytes);

                int freeOrNo = freeCnt + nopriceCnt;
                StringBuilder sb = new StringBuilder();
                sb.Append(T("共 ", "Total ") + map.Count + T(" 条记录，已安装 ", " entries, installed ") + installedCount + T(" 条。", "."));
                sb.AppendLine();
                sb.Append(T("库目录：", "Library: ") + root);
                sb.AppendLine();
                sb.Append(T("有价 ", "Priced ") + known + T(" · 免费/无价 ", " free/no price ") + freeOrNo
                    + T(" · 未查到 ", " unknown ") + unknownCnt + T("；当前总价 ", "; current total ")
                    + (known > 0 ? "¥ " + sum.ToString("0.00") : "--") + T("。", "."));
                sb.AppendLine();
                if (known > 0)
                    sb.Append(T("按原价（未折扣）合计约 ", "Full-price subtotal ") + "¥ " + initialSum.ToString("0.00")
                        + T("；当前价已含折扣。", "; current prices include discounts."));
                else
                    sb.Append(T("本次没有拿到任何价格；未核价条目不估算、不按 0 计入，请检查网络后刷新。",
                        "No prices returned; unpriced entries are not estimated or counted as zero."));
                sb.AppendLine();
                sb.Append(T("核价时间：", "Priced at: ") + DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                    + T(" · 数据源：Steam 商店 appdetails。", " · Source: Steam store appdetails."));
                sb.AppendLine();
                sb.Append(T("口径：Steam 中国区当前商店价，逐条批量核价；未核价与免费条目不估算、不计 0；这是补全/重置成本，不是账号售价。",
                    "Method: current CN store prices, priced in batches; unpriced/free entries are not estimated or counted as 0; replacement cost, not account sale value."));
                lblValDetail.Text = sb.ToString();
                ValSetStatus(T("核价完成：", "Done: ") + known + T(" 条有价 / 共 ", " priced / ") + map.Count
                    + T(" 条，总价 ", " entries, total ") + (known > 0 ? "¥ " + sum.ToString("0.00") : "--") + T("。", "."), C_ON);
            });
            ValFinish();

            if (valAutoTest)
            {
                StringBuilder rep = new StringBuilder();
                rep.AppendLine("RECORDS=" + map.Count + " PRICED=" + known + " FREE=" + freeCnt
                    + " NOPRICE=" + nopriceCnt + " UNKNOWN=" + unknownCnt);
                rep.AppendLine("TOTAL=" + sum.ToString("0.00") + " INITIAL=" + initialSum.ToString("0.00")
                    + " INSTALLED_BYTES=" + installedBytes);
                rep.AppendLine("LIB_ENTRIES=" + map.Count + " EXTRA=" + extraCount + " NAMES=" + namesResolved);
                for (int i = 0; i < sortedRows.Count && i < 12; i++)
                {
                    ValRow r = sortedRows[i];
                    rep.AppendLine(r.Name + " | " + (r.PriceText == null ? "--" : r.PriceText)
                        + " | " + (r.SizeText == null ? "--" : r.SizeText) + " | " + r.AppId);
                }
                try { File.WriteAllText(Path.Combine(BASE_DIR, "_val_test.txt"), rep.ToString(), Encoding.UTF8); }
                catch (Exception dg11058_1) { Diag.Swallow("MainForm.HomeValue.cs:1441", dg11058_1); }
            }
        }

        double ValPriceOf(ValRow r)
        {
            return r == null ? 0 : r.Final;
        }

        void ValAutoTestRun()
        {
            valAutoTest = true;
            SelectAction(Array.IndexOf(SLOT, "val"));
            ValStartScan();
        }

    }
}



