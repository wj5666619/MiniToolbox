using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    partial class MainForm
    {
        // ================= 09 资源中枢 =================
        // 三个页签分别对应三类能力：GitHub Release 批量下载、公开福利/好价雷达、网卡链路体检。
        // 全部为本地原生实现；HypoMux 只做检测与外链，不复制其内核，也不改系统网络设置。
        Panel hubRelease, hubRadar, hubLink, hubParse, hubSync;
        Button[] hubTabs = new Button[5];
        int hubTabIdx = 0;

        TextBoxBase hubRepos, hubToken;
        CheckBox hubLatestOnly, hubMirror;
        ListView hubAssetList;
        Label hubReleaseStatus, hubReleasePct;
        Panel hubProgressReadout;
        Panel hubProgressBg, hubProgressFill;
        Button hubScan, hubDownload, hubStop, hubChooseDir, hubOpenDir, hubSelectAll, hubInvert;
        string hubSaveDir;
        int hubSegments = 6;
        int hubLimitKb = 0;
        int hubParallel = 2;
        Label hubSegHint;
        bool hubBusy = false;
        volatile bool hubStopFlag = false;
        List<HubAsset> hubAssets = new List<HubAsset>();

        ListView hubRadarList;
        Label hubRadarStatus;
        TextBox hubRadarDetail;
        Button[] hubRadarFilters = new Button[4];
        int hubRadarFilter = -1;
        List<RadarItem> hubRadarItems = new List<RadarItem>();

        ListView hubLinkList;
        Label hubLinkStatus, hubHypoState;
        Button hubHypoRun;
        string hubHypoPath = "";

        void BuildHubPage()
        {
            pageHub = new PagePanel();
            pageHub.Dock = DockStyle.Fill;
            pageHub.BackColor = Color.Transparent;
            pageHub.Visible = false;
            content.Controls.Add(pageHub);

            Label cap = new Label();
            cap.Text = T("下载与组件", "Downloads and components");
            cap.ForeColor = C_TEXT;
            cap.BackColor = Color.Transparent;
            cap.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            cap.Location = new Point(30, 16);
            cap.AutoSize = true;
            pageHub.Controls.Add(cap);

            Label capSub = new Label();
            capSub.Text = T("按来源取回资源 · 只读体检 · 组件状态一目了然", "Fetch by source · read-only checks · component status at a glance");
            capSub.ForeColor = C_SUB;
            capSub.BackColor = Color.Transparent;
            capSub.Font = new Font("Microsoft YaHei UI", 8.5F);
            capSub.Location = new Point(30, 46);
            capSub.AutoSize = true;
            pageHub.Controls.Add(capSub);

            string[] tabText = new string[] {
                T("RELEASE 下载", "RELEASE"),
                T("RADAR 雷达", "RADAR"),
                T("LINK 网卡", "LINK"),
                T("PARSE 解析", "PARSE"),
                T("组件中心", "SYNC")
            };
            for (int i = 0; i < 5; i++)
            {
                Button b = MakeBtn(tabText[i], UiKit.A(38, 46, 60), Color.White, 30 + i * 116, 66, 108, 32);
                b.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                int ti = i;
                b.Click += delegate { Sfx.Switch(); HubShowTab(ti); };
                pageHub.Controls.Add(b);
                hubTabs[i] = b;
            }
            HubStyleTabs();

            Label hint = new Label();
            hint.Text = T("官方源 · 按需下载", "Official source");
            hint.ForeColor = C_SUB;
            hint.BackColor = Color.Transparent;
            hint.Font = new Font("Microsoft YaHei UI", 8F);
            hint.Location = new Point(610, 72);
            hint.Size = new Size(144, 18);
            hint.TextAlign = ContentAlignment.MiddleRight;
            pageHub.Controls.Add(hint);

            hubRelease = HubTabPanel();
            hubRadar = HubTabPanel();
            hubLink = HubTabPanel();
            hubParse = HubTabPanel();
            hubSync = HubTabPanel();
            pageHub.Controls.Add(hubRelease);
            pageHub.Controls.Add(hubRadar);
            pageHub.Controls.Add(hubLink);
            pageHub.Controls.Add(hubParse);
            pageHub.Controls.Add(hubSync);

            // v20.8：五个标签的内容改为首次进入本页才构建（见 HubEnsureBuilt）。
            // 资源中枢是最重的一页（五个标签、若干列表和卡片），开局就建会让启动多花时间、多占几十 MB。
            hubTabIdx = 0;
            hubRelease.Visible = true;
            hubRadar.Visible = false;
            hubLink.Visible = false;
            hubParse.Visible = false;
            hubSync.Visible = false;
            HubStyleTabs();
        }

        // 真正的重活：五个标签页内容 + 雷达缓存，第一次进页面时才建
        bool hubBuilt = false;
        void HubEnsureBuilt()
        {
            if (hubBuilt || pageHub == null) return;
            hubBuilt = true;
            try
            {
                BuildHubRelease();
                BuildHubRadar();
                BuildHubLink();
                BuildHubParse();
                BuildHubSync();
                HubLoadRadarCache();
                HubShowTab(hubTabIdx);
            }
            catch (Exception ex)
            {
                hubBuilt = false;
                Diag.Warn("资源中枢延迟构建失败：" + ex.Message);
            }
        }

        Panel HubTabPanel()
        {
            Panel p = new Panel();
            p.BackColor = Color.Transparent;
            p.Location = new Point(30, 104);
            p.Size = new Size(786, 584);
            p.Visible = false;
            return p;
        }

        Panel HubCard(int x, int y, int w, int h, Color accent)
        {
            UiKit.LiquidPanel c = new UiKit.LiquidPanel();
            c.GlassRadius = 12;
            c.Location = new Point(x, y);
            c.Size = new Size(w, h);
            UiKit.CardBorder(c, 12, Color.Empty);
            return c;
        }

        Label HubText(string text, int x, int y, int w, int h, float size, bool bold, Color col)
        {
            Label l = new Label();
            l.Text = text;
            Color use = col;
            if (UiKit.Paper && col.A > 100)
            {
                int mx = Math.Max(col.R, Math.Max(col.G, col.B));
                int mn = Math.Min(col.R, Math.Min(col.G, col.B));
                // 只收敛白/浅灰这类中性色，橙色、绿色等语义色保留
                if (mx - mn < 46 && UiKit.Lum(col) > 0.45) use = Color.FromArgb(58, 52, 43);
            }
            l.ForeColor = use;
            l.Font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            // v19.29：无论黑/白琉璃，文字都透底落在自绘玻璃面上；给实底会在玻璃卡上压出一块块白砖。
            l.BackColor = Color.Transparent;
            l.Tag = "hub-static";
            l.ParentChanged += delegate
            {
                try
                {
                    l.BackColor = Color.Transparent;
                    if (UiKit.Paper)
                    {
                        if (l.ForeColor.A < 200 || UiKit.ContrastRatio(l.ForeColor, UiKit.Current.Surface) < 4.2)
                            l.ForeColor = DesignTokens.PaperInk;
                    }
                    else
                    {
                        if (l.ForeColor.A < 200) l.ForeColor = DesignTokens.DarkInk;
                    }
                }
                catch (Exception dgHubPc) { Diag.Swallow("MainForm.Hub.cs:hubpc", dgHubPc); }
            };
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            return l;
        }

        TextBoxBase HubInput(int x, int y, int w, int h, bool multi, string hint)
        {
            TextBoxBase t;
            if (multi)
            {
                // 多行输入用 RichTextBox：原生 EDIT 在纸感下会被系统白底覆盖，RichTextBox 的底色可控。
                RichTextBox rt = new RichTextBox();
                rt.BorderStyle = BorderStyle.None;
                rt.WordWrap = true;
                rt.ScrollBars = RichTextBoxScrollBars.None;
                rt.DetectUrls = false;
                t = rt;
            }
            else
            {
                TextBox st = new TextBox();
                st.BorderStyle = BorderStyle.None;
                st.Multiline = false;
                st.WordWrap = true;
                st.ScrollBars = ScrollBars.None;
                t = st;
            }
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            t.BackColor = UiKit.Paper
                ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.Accent, 0.22f)
                : UiKit.Blend(UiKit.Current.Surface, UiKit.Current.BgBottom, 0.42f);
            t.ForeColor = UiKit.Paper ? UiKit.Current.Ink : Color.White;
            t.Font = new Font("Microsoft YaHei UI", 9F);
            if (multi) t.Tag = "paperveil-ok";
            Ui2.PadTextBox(t, multi ? 5 : 7);
            if (hint != null && hint.Length > 0) t.AccessibleDescription = hint;
            return t;
        }

        // 占位提示：真实的输入框保持空白，避免把提示文案当成数据提交
        void HubPlaceholder(TextBoxBase tb, string hint, Control parent)
        {
            if (tb == null || parent == null || hint == null || hint.Length == 0) return;
            if (!tb.Multiline)
            {
                // 单行输入统一用原生 cue，提示画在输入框内部，不另盖 Label。
                Ui2.Cue(tb, hint);
                return;
            }
            Label ph = new Label();
            ph.Text = hint;
            ph.ForeColor = UiKit.Paper ? Color.FromArgb(126, 112, 92) : Color.FromArgb(156, 170, 190);
            ph.BackColor = tb.BackColor;
            ph.Font = new Font("Microsoft YaHei UI", 8.5F);
            ph.AutoSize = false;
            int phTop = tb.Multiline ? tb.Top + 6 : tb.Top + Math.Max(3, (tb.Height - 16) / 2);
            ph.Location = new Point(tb.Left + 4, phTop);
            ph.Size = new Size(Math.Max(20, tb.Width - 24), 16);
            ph.TextAlign = ContentAlignment.MiddleLeft;
            ph.Cursor = Cursors.IBeam;
            ph.Tag = "placeholder";
            ph.Click += delegate { try { tb.Focus(); } catch (Exception dgHubPh1) { Diag.Swallow("MainForm.Hub.cs:ph1", dgHubPh1); } };
            tb.TextChanged += delegate { ph.Visible = (tb.TextLength == 0); };
            tb.Leave += delegate { ph.Visible = (tb.TextLength == 0); };
            parent.Controls.Add(ph);
            Ui2.HardenPlaceholder(ph, tb);
            ph.BringToFront();
        }

        // 列表表头右上角会被系统滚动条占出一块白斑；同时用深色轨道盖住系统白条，并画出可读的滚动位置
        void HubScrollCorner(ListView lv, Control parent)
        {
            if (lv == null || parent == null) return;
            try { DarkScrollBar.HideVert(lv); } catch (Exception dgHideV) { Diag.Swallow("MainForm.Hub.cs:hidevert", dgHideV); }
            try { DarkScrollBar.HideHorz(lv); } catch (Exception dgHideH) { Diag.Swallow("MainForm.Hub.cs:hidehorz", dgHideH); }
            Panel rail = new Panel();
            rail.BackColor = UiKit.Paper ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraA, 0.22f) : UiKit.A(18, 22, 30);
            rail.Location = new Point(lv.Left + lv.Width - 24, lv.Top + 28);
            rail.Size = new Size(24, lv.Height - 30);
            parent.Controls.Add(rail);
            rail.BringToFront();

            Panel thumb = new Panel();
            thumb.BackColor = UiKit.Paper ? UiKit.Blend(UiKit.Current.Accent, UiKit.Current.Surface, 0.25f) : Color.FromArgb(92, 104, 122);
            thumb.Size = new Size(6, 36);
            thumb.Location = new Point(15, 0);
            rail.Controls.Add(thumb);

            EventHandler sync = delegate { try { HubSyncScroll(lv, rail, thumb); } catch (Exception dgSync) { Diag.Swallow("MainForm.Hub.cs:sync", dgSync); } };
            lv.MouseWheel += delegate { try { BeginInvoke(new MethodInvoker(delegate { HubSyncScroll(lv, rail, thumb); })); } catch (Exception dgWheel) { Diag.Swallow("MainForm.Hub.cs:wheel", dgWheel); } };
            lv.Resize += sync;
            lv.KeyDown += delegate { try { HubSyncScroll(lv, rail, thumb); } catch (Exception dgKey) { Diag.Swallow("MainForm.Hub.cs:key", dgKey); } };
            rail.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                int step = e.Delta > 0 ? -3 : 3;
                HubSetTopIndex(lv, HubTopIndex(lv) + step);
                HubSyncScroll(lv, rail, thumb);
            };

            int dragTop = 0;
            int dragY = 0;
            bool drag = false;
            thumb.MouseDown += delegate(object s, MouseEventArgs e) { drag = true; dragY = e.Y; dragTop = thumb.Top; thumb.Capture = true; };
            thumb.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!drag) return;
                int railH = Math.Max(1, rail.ClientSize.Height);
                int thumbH = Math.Max(24, thumb.Height);
                int span = Math.Max(0, railH - thumbH);
                int top = Math.Max(0, Math.Min(span, dragTop + e.Y - dragY));
                int maxTop = Math.Max(0, lv.Items.Count - HubVisibleRows(lv));
                if (span > 0) HubSetTopIndex(lv, (int)Math.Round((double)top / span * maxTop));
                HubSyncScroll(lv, rail, thumb);
            };
            thumb.MouseUp += delegate { drag = false; thumb.Capture = false; };

            HubSyncScroll(lv, rail, thumb);
        }

        int HubTopIndex(ListView lv)
        {
            if (lv == null || lv.Items.Count == 0) return 0;
            try { return lv.TopItem == null ? 0 : lv.TopItem.Index; } catch (Exception dgTop) { Diag.Swallow("MainForm.Hub.cs:top", dgTop); return 0; }
        }

        void HubSetTopIndex(ListView lv, int index)
        {
            if (lv == null || lv.Items.Count == 0) return;
            index = Math.Max(0, Math.Min(lv.Items.Count - 1, index));
            try { lv.TopItem = lv.Items[index]; } catch (Exception dgSetTop) { Diag.Swallow("MainForm.Hub.cs:settop", dgSetTop); }
        }

        int HubVisibleRows(ListView lv)
        {
            int rowH = 24;
            try { if (lv.Items.Count > 0) rowH = Math.Max(18, lv.GetItemRect(0).Height); } catch (Exception dgRow) { Diag.Swallow("MainForm.Hub.cs:row", dgRow); }
            return Math.Max(1, (lv.ClientSize.Height - 26) / rowH);
        }

        void HubSyncScroll(ListView lv, Panel rail, Panel thumb)
        {
            if (lv == null || rail == null || thumb == null) return;
            int railH = Math.Max(1, rail.ClientSize.Height);
            int visible = HubVisibleRows(lv);
            int total = Math.Max(0, lv.Items.Count);
            int thumbH = total <= visible ? railH : Math.Max(24, (int)Math.Round((double)railH * visible / Math.Max(1, total)));
            thumb.Height = Math.Min(railH, thumbH);
            int maxTop = Math.Max(0, total - visible);
            int span = Math.Max(0, railH - thumb.Height);
            int top = maxTop <= 0 || span <= 0 ? 0 : (int)Math.Round((double)Math.Max(0, Math.Min(maxTop, HubTopIndex(lv))) / maxTop * span);
            thumb.Top = Math.Max(0, Math.Min(span, top));
            rail.Visible = total > visible;
            thumb.Visible = total > visible;
        }

        CheckBox HubCheck(string text, int x, int y, int w)
        {
            // 用自绘 RoundCheck：纸感下由控件自己按纸面画暖墨文字，不再受系统主题白字影响。
            RoundCheck c = new RoundCheck();
            c.Text = text;
            c.ForeColor = UiKit.Paper ? UiKit.Ink : C_TEXT;
            c.BackColor = UiKit.Paper ? Color.FromArgb(248, 242, 229) : Color.Transparent;
            c.Font = new Font("Microsoft YaHei UI", 8.5F);
            c.Location = new Point(x, y);
            c.Size = new Size(w, 22);
            c.Cursor = Cursors.Hand;
            return c;
        }

        void HubStyleTabs()
        {
            for (int i = 0; i < hubTabs.Length; i++)
            {
                if (hubTabs[i] == null) continue;
                bool on = (i == hubTabIdx);
                RoundBtn b = hubTabs[i] as RoundBtn;
                if (b != null)
                {
                    Color accent = UiKit.ThemeColor;
                    // v19.26.9：页签改成浅色分段控件。未选中是页面同色描边胶囊，选中是实心强调色；
                    // 之前的 Ghost 会把底铺成页头深色、文字却仍是页面墨色，浅色主题下整颗字消失。
                    b.Bg = on ? accent : (UiKit.Current.Light ? UiKit.Current.Surface : UiKit.A(34, 42, 56));
                    b.Fg = on
                        ? (UiKit.ContrastRatio(Color.White, accent) >= 4.5 ? Color.White : Color.FromArgb(28, 24, 18))
                        : C_TEXT;
                    b.Ghost = false;
                    b.Mark = false;
                    b.NoGloss = true;
                }
                hubTabs[i].ForeColor = on ? Color.White : C_TEXT;
                hubTabs[i].Invalidate();
            }
        }

        void HubShowTab(int i)
        {
            HubEnsureBuilt();
            if (i < 0 || i > 4) i = 0;
            hubTabIdx = i;
            if (hubRelease != null) hubRelease.Visible = (i == 0);
            if (hubRadar != null) hubRadar.Visible = (i == 1);
            if (hubLink != null) hubLink.Visible = (i == 2);
            if (hubParse != null) hubParse.Visible = (i == 3);
            if (hubSync != null) hubSync.Visible = (i == 4);
            HubStyleTabs();
            // 标签页里的输入框只有在对应 Tab 真正可见时才能装纸感遮罩，这里补一次。
            if (i == 0 && hubRelease != null) Ui2.RefreshPaperInputs(hubRelease);
            else if (i == 1 && hubRadar != null) Ui2.RefreshPaperInputs(hubRadar);
            else if (i == 2 && hubLink != null) Ui2.RefreshPaperInputs(hubLink);
            else if (i == 3 && hubParse != null)
            {
                Ui2.RefreshPaperInputs(hubParse);
                if (UiKit.Paper && parseUrl != null)
                {
                    // 单行原生 EDIT 在纸感下可能残留系统白底，页签显示时再压一次输入底色。
                    parseUrl.BackColor = UiKit.Current.Input;
                    parseUrl.ForeColor = UiKit.Current.Ink;
                    parseUrl.Invalidate();
                }
            }
            else if (i == 4 && hubSync != null)
            {
                Ui2.RefreshPaperInputs(hubSync);
                SyncRefreshAll();
            }
        }

        void RepaintHubPaper(Control root)
        {
            if (!UiKit.Paper || root == null) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                Label l = c as Label;
                if (l != null && l.Tag is string && (string)l.Tag == "hub-static")
                {
                    l.BackColor = Color.Transparent;
                    l.Invalidate();
                }
                if (c.HasChildren) RepaintHubPaper(c);
            }
        }

        void ShowHubPage(bool show)
        {
            if (pageHub == null) return;
            if (!show)
            {
                pageHub.Visible = false;
                return;
            }
            pageHub.Visible = true;
            pageHub.BringToFront();
            HubEnsureBuilt();
            try { ApplyDarkScrollTheme(pageHub); } catch (Exception dgHubTheme) { Diag.Swallow("MainForm.Hub.cs:theme", dgHubTheme); }
            try { BeginInvoke(new MethodInvoker(delegate { try { ApplyDarkScrollTheme(pageHub); } catch (Exception dgHubTheme2) { Diag.Swallow("MainForm.Hub.cs:theme2", dgHubTheme2); } })); } catch (Exception dgHubTheme3) { Diag.Swallow("MainForm.Hub.cs:theme3", dgHubTheme3); }
            HubShowTab(hubTabIdx);   // 页面真正可见后再刷一次当前标签（纸感输入框遮罩依赖可见句柄）
            Ui2.PolishPage(pageHub);
            Ui2.RefreshPaperInputs(pageHub);
            if (UiKit.Paper)
            {
                // 纸感：静态标签必须在所有主题后处理之后再压一次纸面底色，
                // 否则页面初次上屏时会残留系统白条。
                RepaintHubPaper(pageHub);
                System.Windows.Forms.Timer fixT = new System.Windows.Forms.Timer();
                fixT.Interval = 220;
                fixT.Tick += delegate
                {
                    try
                    {
                        fixT.Stop(); fixT.Dispose();
                        RepaintHubPaper(pageHub);
                        if (parseUrl != null) parseUrl.BackColor = UiKit.Current.Input;
                    }
                    catch (Exception dgHubFix) { Diag.Swallow("MainForm.Hub.cs:paperfix", dgHubFix); }
                };
                fixT.Start();
            }
            if (UiKit.Paper)
            {
                if (hubRepos != null)
                {
                    hubRepos.BackColor = UiKit.Current.Input;
                    hubRepos.ForeColor = UiKit.Current.Ink;
                    var forceHandle = hubRepos.Handle;   // 确保原生 RichEdit 句柄已建立后再改底色
                    Ui2.ForceEditBack(hubRepos, UiKit.Current.Input);
                    hubRepos.Invalidate();
                }
                if (hubToken != null)
                {
                    hubToken.BackColor = UiKit.Current.Input;
                    hubToken.ForeColor = UiKit.Current.Ink;
                }
            }
            else
            {
                // 深色页 RichEdit 原生白底，给多行仓库框套一层深色输入遮罩；单行 Token 仍用原生深底。
                if (hubRepos != null) Ui2.InstallPaperInputVeil(hubRepos, true);
            }
            // 深色页的 pageHub.BackColor 是 Transparent，Lum() 会把透明算成高亮，
            // 之前因此把所有标签重铺成纸面奶油色，深色页上出现一条条白底。只按真实皮肤判断。
            PaperizeHubLabels(pageHub, UiKit.Paper);
            curAction = ACTIONS[9];
            curActionColor = ACTION_COLOR[9];
            lblPeer.Text = ACTIONS[9];
            lblPeer.ForeColor = curActionColor;
            if (!taskActive) { lblStatus.Text = T("状态：空闲", "Status: Idle"); lblStatus.ForeColor = C_SUB; }
            if (hubLinkList != null && hubLinkList.Items.Count == 0) HubRefreshLinks();
        }

        // 取标签真正压着的实底：纸感取亮底，深色取暗底，避免宽标签铺成一条色带
        Color HubBgFor(Control l)
        {
            Control p = l == null ? null : l.Parent;
            int guard = 0;
            while (p != null && guard++ < 12)
            {
                if (p is PagePanel) return UiKit.Paper ? DesignTokens.PaperCanvas : DesignTokens.DarkCanvas;
                Color bc = p.BackColor;
                if (bc.A >= 250)
                {
                    double lum = UiKit.Lum(bc);
                    if (UiKit.Paper && lum > 0.55) return bc;
                    if (!UiKit.Paper && lum < 0.35) return bc;
                }
                p = p.Parent;
            }
            return UiKit.Paper ? DesignTokens.PaperCanvas : DesignTokens.DarkCanvas;
        }

        void PaperizeHubLabels(Control root, bool light)
        {
            if (root == null || !light) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c.Tag is string && (string)c.Tag == "dark-surface") continue;
                Label l = c as Label;
                if (l != null)
                {
                    if (l.Tag is string && (string)l.Tag == "placeholder")
                    {
                        l.BackColor = DesignTokens.PaperInput;
                        l.ForeColor = DesignTokens.PaperInk3;
                    }
                    else
                    {
                        // 按标签所在实底铺色；透明/近白文字统一压成暖墨，避免标题变白条
                        Color bg = UiKit.Paper ? DesignTokens.PaperSurface : HubBgFor(l);
                        l.BackColor = bg;
                        if (l.ForeColor.A < 200 || UiKit.ContrastRatio(l.ForeColor, bg) < 4.2)
                            l.ForeColor = DesignTokens.PaperInk;
                    }
                    l.Invalidate();
                    if (l.Parent != null) l.Parent.Invalidate();
                }
                if (c.HasChildren) PaperizeHubLabels(c, light);
            }
            root.Invalidate(true);
            root.Update();
        }

        // ---------- RELEASE ----------
        void BuildHubRelease()
        {
            Panel card = HubCard(0, 0, 786, 140, UiKit.ThemeColor);
            hubRelease.Controls.Add(card);

            card.Controls.Add(HubText(T("GitHub Release 批量下载", "Batch GitHub releases"), 18, 6, 420, 22, 11F, true, C_TEXT));
            card.Controls.Add(HubText(T("一行一个 owner/repo；扫描后勾选资产，按仓库 / 平台自动归档。分片默认 6 路，支持断点续传与镜像回退。",
                "One owner/repo per line. Pick assets after scanning; archive by repo/platform. Six segments by default; resume and mirror fallback supported."),
                18, 29, 660, 18, 8F, false, C_SUB));

            hubRepos = HubInput(18, 50, 560, 48, true, T("owner/repo，每行一个，例如 microsoft/vscode", "owner/repo, one per line, e.g. microsoft/vscode"));
            card.Controls.Add(hubRepos);

            hubScan = MakeBtn(T("扫描 Release", "Scan releases"), UiKit.ThemeColor, Color.White, 596, 50, 172, 48);
            hubScan.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
            hubScan.Click += delegate { HubScanReleases(); };
            card.Controls.Add(hubScan);

            hubToken = HubInput(82, 106, 496, 24, false, T("GitHub Token（可选）", "GitHub token (optional)"));
            card.Controls.Add(hubToken);
            Panel tokenLine = new Panel();
            tokenLine.BackColor = UiKit.Paper ? UiKit.Blend(UiKit.Current.AuraA, UiKit.Current.Surface, 0.42f)
                                              : UiKit.Blend(UiKit.Current.AuraA, UiKit.Current.Surface, 0.18f);
            tokenLine.Location = new Point(82, 133);
            tokenLine.Size = new Size(496, 1);
            card.Controls.Add(tokenLine);
            HubPlaceholder(hubToken, T("可选，提高 API 限额", "Optional, raises API limit"), card);
            card.Controls.Add(HubText("Token", 18, 110, 40, 16, 8F, false, C_SUB));

            hubLatestOnly = HubCheck(T("仅最新版", "Latest only"), 596, 106, 80);
            hubLatestOnly.Checked = true;
            card.Controls.Add(hubLatestOnly);

            hubMirror = HubCheck(T("镜像回退", "Mirror fallback"), 682, 106, 96);
            hubMirror.Checked = true;
            card.Controls.Add(hubMirror);

            hubAssetList = MakeDarkList(
                new string[] { T("仓库", "Repo"), T("版本", "Tag"), T("文件", "Asset"), T("平台", "Platform"), T("大小", "Size"), T("状态", "Status") },
                new int[] { 120, 84, 330, 58, 68, 120 }, 0, 150, 786, 256);
            hubAssetList.CheckBoxes = true;
            DarkListView dlvAsset = hubAssetList as DarkListView;
            if (dlvAsset != null)
            {
                dlvAsset.MinHeight = 250;
                dlvAsset.FitHeight();
            }
            hubAssetList.DoubleClick += delegate { HubOpenSelectedAsset(); };
            hubRelease.Controls.Add(hubAssetList);
            HubScrollCorner(hubAssetList, hubRelease);

            hubReleaseStatus = HubText(T("等待扫描。输入仓库后点「扫描 Release」。", "Ready. Enter repos and press Scan releases."),
                0, 406, 786, 26, 8.5F, false, C_SUB);
            hubRelease.Controls.Add(hubReleaseStatus);

            hubProgressBg = new Panel();
            hubProgressBg.BackColor = UiKit.Paper
                ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraA, 0.20f)
                : UiKit.A(31, 40, 52);
            hubProgressBg.Location = new Point(0, 438);
            hubProgressBg.Size = new Size(540, 9);
            using (System.Drawing.Drawing2D.GraphicsPath trackPath = UiKit.RoundedPath(new Rectangle(0, 0, 540, 9), 5))
                hubProgressBg.Region = new Region(trackPath);
            hubRelease.Controls.Add(hubProgressBg);

            hubProgressFill = new Panel();
            hubProgressFill.BackColor = UiKit.ThemeColor;
            hubProgressFill.Location = new Point(0, 0);
            hubProgressFill.Size = new Size(0, 9);
            hubProgressBg.Controls.Add(hubProgressFill);

            hubReleasePct = HubText("0%", 552, 428, 54, 20, 8.5F, true, C_SUB);
            hubReleasePct.Visible = false;
            hubRelease.Controls.Add(hubReleasePct);
            hubProgressReadout = new Panel();
            hubProgressReadout.BackColor = Color.Transparent;
            hubProgressReadout.Location = new Point(550, 430);
            hubProgressReadout.Size = new Size(64, 24);
            hubProgressReadout.Tag = "dark-surface";
            hubProgressReadout.Paint += delegate (object s5, PaintEventArgs e5)
            {
                try
                {
                    e5.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    TextRenderer.DrawText(e5.Graphics, hubReleasePct.Text, new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold),
                        hubProgressReadout.ClientRectangle, C_TEXT, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                catch (Exception dgPct) { Diag.Swallow("MainForm.Hub.cs:pct", dgPct); }
            };
            hubRelease.Controls.Add(hubProgressReadout);

            hubChooseDir = MakeBtn(T("保存目录", "Folder"), UiKit.A(38, 46, 60), Color.White, 0, 470, 112, 34);
            hubChooseDir.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            hubChooseDir.Click += delegate { HubChooseFolder(); };
            hubRelease.Controls.Add(hubChooseDir);

            hubOpenDir = MakeBtn(T("打开目录", "Open"), UiKit.A(38, 46, 60), Color.White, 120, 470, 104, 34);
            hubOpenDir.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            hubOpenDir.Click += delegate { HubOpenFolder(); };
            hubRelease.Controls.Add(hubOpenDir);

            hubSelectAll = MakeBtn(T("全选", "All"), UiKit.A(38, 46, 60), Color.White, 232, 470, 78, 34);
            hubSelectAll.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            hubSelectAll.Click += delegate { HubCheckAll(true); };
            hubRelease.Controls.Add(hubSelectAll);

            hubInvert = MakeBtn(T("清空", "Clear"), UiKit.A(38, 46, 60), Color.White, 318, 470, 78, 34);
            hubInvert.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            hubInvert.Click += delegate { HubCheckAll(false); };
            hubRelease.Controls.Add(hubInvert);

            hubDownload = MakeBtn(T("开始下载", "Download"), UiKit.ThemeColor, Color.White, 560, 470, 118, 34);
            hubDownload.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            hubDownload.Click += delegate { HubStartDownload(); };
            hubRelease.Controls.Add(hubDownload);

            hubStop = MakeBtn(T("停止", "Stop"), UiKit.A(92, 47, 54), Color.White, 686, 470, 100, 34);
            hubStop.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            hubStop.Enabled = false;
            hubStop.Click += delegate { hubStopFlag = true; HubReleaseStatus(T("正在停止，已下分片会保留…", "Stopping; downloaded parts are kept…"), C_SUB); };
            hubRelease.Controls.Add(hubStop);

            Panel note = new Panel();
            note.BackColor = Color.Transparent;
            note.Location = new Point(0, 510);
            note.Size = new Size(786, 52);
            hubRelease.Controls.Add(note);
            note.Controls.Add(HubText(T("下载源：GitHub 官方地址；镜像仅在直连失败时回退。Token 只保存在当前进程内，不落盘。",
                "Source: GitHub. Mirrors are tried only after direct failure. Token stays in memory and is never written to disk."),
                0, 0, 786, 18, 8F, false, C_SUB));
            note.Controls.Add(HubText(T("断点文件保存在目标目录旁的 .partN / .part.meta；取消或失败不会删除已下分片。",
                "Resume parts live beside the target as .partN / .part.meta; cancel or failure keeps downloaded parts."),
                0, 20, 786, 18, 8F, false, C_SUB));

            hubSaveDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "MiniToolbox", "Releases");
            // 上次选过的目录 / 分片数 / 限速档都记在 配置.json 里，重启不用重设
            try
            {
                string saved = Cfg.Get("hubSaveDir", "");
                if (saved != null && saved.Length > 2) hubSaveDir = saved;
            }
            catch (Exception dgHubCfg) { Diag.Swallow("MainForm.Hub.cs:cfgDir", dgHubCfg); }
            try { if (!Directory.Exists(hubSaveDir)) Directory.CreateDirectory(hubSaveDir); } catch (Exception dgHubDir) { Diag.Swallow("MainForm.Hub.cs:saveDir", dgHubDir); }
            HubUpdateDirLabel();
        }

        void HubUpdateDirLabel()
        {
            if (hubRelease == null) return;
            string p = hubSaveDir;
            if (p != null && p.Length > 70) p = p.Substring(0, 28) + "…" + p.Substring(p.Length - 36);
            // 目录提示复用状态行上方的一行小字，避免再加控件打乱版面
            if (hubReleaseStatus != null && hubAssets.Count == 0 && !hubBusy)
                hubReleaseStatus.Text = T("保存到：", "Save to: ") + p + T("　·　等待扫描", "  ·  Ready");
        }

        // ---------- RADAR ----------
        void BuildHubRadar()
        {
            Panel card = HubCard(0, 0, 786, 80, UiKit.ThemeColor);
            hubRadar.Controls.Add(card);
            card.Controls.Add(HubText(T("福利 / 好价 / 开源雷达", "Freebies · deals · open source"), 18, 10, 430, 24, 11F, true, C_TEXT));
            card.Controls.Add(HubText(T("规则分类，不依赖 AI；公开源失败会降级为本地缓存，不影响其它源。",
                "Rule-based, no AI dependency. Failed sources fall back to local cache without blocking the rest."),
                18, 30, 580, 16, 8F, false, C_SUB));

            string[] fs = new string[] { T("全部", "All"), T("免费", "Free"), T("好价", "Deals"), T("开源", "OSS") };
            for (int i = 0; i < 4; i++)
            {
                Button b = MakeBtn(fs[i], UiKit.A(38, 46, 60), Color.White, 18 + i * 78, 48, 70, 26);
                b.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
                int fi = i;
                b.Click += delegate { hubRadarFilter = (fi == 0 ? -1 : fi - 1); HubRadarFill(); };
                card.Controls.Add(b);
                hubRadarFilters[i] = b;
            }
            Button refresh = MakeBtn(T("刷新雷达", "Refresh"), UiKit.ThemeColor, Color.White, 656, 46, 112, 28);
            refresh.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            refresh.Click += delegate { HubRadarRefresh(); };
            card.Controls.Add(refresh);

            hubRadarList = MakeDarkList(
                new string[] { T("类型", "Type"), T("标题", "Title"), T("来源", "Source"), T("截止 / 价值", "Ends / Worth") },
                new int[] { 62, 460, 110, 154 }, 0, 88, 786, 300,
                T("雷达还没拉过数据", "Radar has not scanned yet"),
                T("点上方「刷新雷达」，限免与活动会按时间排在这里", "Press Refresh Radar; freebies and events show up here"));
            hubRadarList.SelectedIndexChanged += delegate { HubRadarDetailShow(); };
            hubRadarList.DoubleClick += delegate { HubRadarOpen(); };
            hubRadar.Controls.Add(hubRadarList);
            HubScrollCorner(hubRadarList, hubRadar);

            Panel detail = HubCard(0, 396, 786, 104, UiKit.Paper ? Color.FromArgb(205, 196, 176) : UiKit.A(74, 86, 106));
            hubRadar.Controls.Add(detail);
            detail.Controls.Add(HubText(T("条目详情", "Details"), 18, 8, 120, 18, 8.5F, true, C_TEXT));
            hubRadarDetail = new TextBox();
            hubRadarDetail.Multiline = true;
            hubRadarDetail.ReadOnly = true;
            hubRadarDetail.BorderStyle = BorderStyle.None;
            hubRadarDetail.WordWrap = true;
            hubRadarDetail.ScrollBars = ScrollBars.None;
            hubRadarDetail.BackColor = UiKit.Paper ? Color.FromArgb(248, 242, 229) : C_BUBBLE;
            hubRadarDetail.ForeColor = C_SUB;
            hubRadarDetail.Font = new Font("Microsoft YaHei UI", 8.5F);
            hubRadarDetail.Location = new Point(18, 28);
            hubRadarDetail.Size = new Size(626, 64);
            hubRadarDetail.Text = T("选中一条查看来源、截止时间和获取方式。", "Select an item to see source, deadline and how to claim.");
            detail.Controls.Add(hubRadarDetail);

            Button open = MakeBtn(T("打开链接", "Open link"), UiKit.ThemeColor, Color.White, 652, 50, 116, 32);
            open.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            open.Click += delegate { HubRadarOpen(); };
            detail.Controls.Add(open);

            hubRadarStatus = HubText(T("尚未刷新。点「刷新雷达」拉取公开源。", "Not refreshed. Press Refresh to fetch public sources."),
                0, 510, 786, 20, 8F, false, C_SUB);
            hubRadar.Controls.Add(hubRadarStatus);
        }

        // ---------- LINK ----------
        void BuildHubLink()
        {
            // 分片数与限速档读上次的选择，没设过就用默认 6 路 / 不限速
            try
            {
                hubSegments = Math.Max(1, Cfg.GetInt("hubSeg", 6));
                hubLimitKb = Math.Max(0, Cfg.GetInt("hubLimitKb", 0));
                hubParallel = Math.Max(1, Math.Min(3, Cfg.GetInt("hubPar", 2)));
                HubApplyLimit(hubLimitKb);
            }
            catch (Exception dgHubLoad) { Diag.Swallow("MainForm.Hub.cs:loadCfg", dgHubLoad); }
            Panel card = HubCard(0, 0, 786, 104, UiKit.ThemeColor);
            hubLink.Controls.Add(card);
            card.Controls.Add(HubText(T("网卡链路体检", "Network link check"), 18, 10, 420, 24, 11F, true, C_TEXT));
            card.Controls.Add(HubText(T("列出活动网卡、IPv4、网关与速率；体检只发 ICMP，不修改路由、代理或防火墙。",
                "Lists active adapters, IPv4, gateway and speed. The probe only sends ICMP and changes no routes, proxy or firewall."),
                18, 30, 660, 18, 8F, false, C_SUB));

            Button refresh = MakeBtn(T("刷新网卡", "Refresh"), UiKit.A(38, 46, 60), Color.White, 530, 54, 112, 32);
            refresh.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            refresh.Click += delegate { HubRefreshLinks(); };
            card.Controls.Add(refresh);
            Button probe = MakeBtn(T("链路体检", "Probe links"), UiKit.ThemeColor, Color.White, 652, 54, 116, 32);
            probe.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            probe.Click += delegate { HubProbeLinks(); };
            card.Controls.Add(probe);

            hubLinkList = MakeDarkList(
                new string[] { T("网卡", "Adapter"), T("类型", "Type"), T("速率", "Speed"), T("IPv4", "IPv4"), T("网关", "Gateway"), T("延迟", "Latency") },
                new int[] { 200, 64, 84, 136, 136, 188 }, 0, 112, 786, 156);
            hubLinkList.DoubleClick += delegate { try { Process.Start("ms-settings:network-status"); } catch (Exception dgHubNet) { Diag.Swallow("MainForm.Hub.cs:net", dgHubNet); } };
            hubLink.Controls.Add(hubLinkList);
            HubScrollCorner(hubLinkList, hubLink);

            Panel seg = HubCard(0, 280, 380, 236, UiKit.ThemeColor);
            hubLink.Controls.Add(seg);
            seg.Controls.Add(HubText(T("分片 · 限速 · 并行", "Segments, cap, parallel"), 18, 8, 320, 22, 10F, true, C_TEXT));
            seg.Controls.Add(HubText(T("分片越多越吃带宽，不稳线路选 4 路；限速对所有分片生效。",
                "More segments cost bandwidth; use 4 on unstable links. The cap covers all segments."),
                18, 30, 350, 32, 8F, false, C_SUB));
            string[] segs = new string[] { "4", "6", "8" };
            for (int i = 0; i < 3; i++)
            {
                int n = 4 + i * 2;
                Button b = MakeBtn(segs[i], UiKit.A(38, 46, 60), Color.White, 18 + i * 84, 64, 72, 30);
                b.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
                b.Click += delegate { hubSegments = n; try { Cfg.Set("hubSeg", n); } catch (Exception dgHubSegCfg) { Diag.Swallow("MainForm.Hub.cs:segCfg", dgHubSegCfg); } HubStyleSegs(); HubReleaseStatus(T("下载并发已设为 ", "Segments set to ") + n + T(" 路", ""), C_SUB); };
                b.Tag = n;
                seg.Controls.Add(b);
            }
            seg.Controls.Add(HubText(T("限速", "Cap"), 18, 105, 40, 18, 8F, false, C_SUB));
            string[] caps = new string[] { T("不限", "Off"), "2 MB", "1 MB", "512 KB" };
            int[] capKb = new int[] { 0, 2048, 1024, 512 };
            for (int i = 0; i < caps.Length; i++)
            {
                int kb = capKb[i];
                Button b = MakeBtn(caps[i], UiKit.A(38, 46, 60), Color.White, 62 + i * 70, 100, 64, 28);
                b.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
                b.Tag = "cap" + kb;
                b.Click += delegate
                {
                    hubLimitKb = kb;
                    HubApplyLimit(kb);
                    try { Cfg.Set("hubLimitKb", kb); } catch (Exception dgHubCapCfg) { Diag.Swallow("MainForm.Hub.cs:capCfg", dgHubCapCfg); }
                    HubStyleSegs();
                    HubReleaseStatus(kb <= 0 ? T("已取消限速", "Cap removed") : T("限速已设为 ", "Cap set to ") + (kb >= 1024 ? (kb / 1024) + " MB/s" : kb + " KB/s"), C_SUB);
                };
                seg.Controls.Add(b);
            }
            seg.Controls.Add(HubText(T("同时下载", "Files"), 12, 173, 52, 18, 8F, false, C_SUB));
            string[] pars = new string[] { T("1 个", "1 file"), T("2 个", "2 files"), T("3 个", "3 files") };
            for (int i = 0; i < pars.Length; i++)
            {
                int pn = i + 1;
                Button b = MakeBtn(pars[i], UiKit.A(38, 46, 60), Color.White, 62 + i * 70, 168, 64, 28);
                b.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
                b.Tag = "par" + pn;
                b.Click += delegate
                {
                    hubParallel = pn;
                    try { Cfg.Set("hubPar", pn); } catch (Exception dgHubParCfg) { Diag.Swallow("MainForm.Hub.cs:parCfg", dgHubParCfg); }
                    HubStyleSegs();
                    HubReleaseStatus(T("同时下载已设为 ", "Parallel files set to ") + pn, C_SUB);
                };
                seg.Controls.Add(b);
            }
            hubSegHint = HubText(T("当前：6 路 · 不限速 · 2 个并行", "Current: 6 segs · no cap · 2 files"), 18, 200, 344, 32, 8F, false, C_SUB);
            seg.Controls.Add(hubSegHint);

            HubStyleSegs();

            Panel hypo = HubCard(406, 280, 380, 190, UiKit.Paper ? UiKit.Current.Accent : UiKit.A(63, 183, 154));
            hubLink.Controls.Add(hypo);
            hypo.Controls.Add(HubText(T("HypoMux 多网卡聚合", "HypoMux multi-NIC"), 18, 10, 300, 22, 10F, true, C_TEXT));
            hypo.Controls.Add(HubText(T("外部开源工具（AGPL-3.0）。本工具只负责检测与启动，不内置 Wintun / sing-box 内核。",
                "External open-source tool (AGPL-3.0). This app only detects and launches it; no Wintun / sing-box kernel is bundled."),
                18, 34, 344, 40, 8F, false, C_SUB));
            hubHypoState = HubText(T("尚未检测", "Not checked"), 18, 80, 344, 18, 8.5F, true, C_SUB);
            hypo.Controls.Add(hubHypoState);

            Button check = MakeBtn(T("检测安装", "Detect"), UiKit.A(38, 46, 60), Color.White, 18, 108, 96, 32);
            check.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
            check.Click += delegate { HubDetectHypoMux(true); };
            hypo.Controls.Add(check);

            Button site = MakeBtn(T("打开官网", "Website"), UiKit.A(38, 46, 60), Color.White, 122, 108, 96, 32);
            site.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
            site.Click += delegate { try { Process.Start("https://hypomux.com"); } catch (Exception dgHubSite) { Diag.Swallow("MainForm.Hub.cs:site", dgHubSite); } };
            hypo.Controls.Add(site);

            hubHypoRun = MakeBtn(T("启动", "Launch"), UiKit.ThemeColor, Color.White, 226, 108, 106, 32);
            hubHypoRun.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold);
            hubHypoRun.Enabled = false;
            hubHypoRun.Click += delegate { HubLaunchHypoMux(); };
            hypo.Controls.Add(hubHypoRun);

            hubLinkStatus = HubText(T("未刷新。点「刷新网卡」查看活动链路。", "Not refreshed. Press Refresh to list active links."),
                0, 528, 786, 20, 8F, false, C_SUB);
            hubLink.Controls.Add(hubLinkStatus);
            HubDetectHypoMux(false);
        }

        void HubStyleSegs()
        {
            if (hubLink == null) return;
            foreach (Control c in hubLink.Controls)
            {
                if (!(c is Panel)) continue;
                foreach (Control b in c.Controls)
                {
                    if (!(b is Button) || b.Tag == null) continue;
                    RoundBtn rb = b as RoundBtn;
                    bool on = false;
                    string tag = Convert.ToString(b.Tag);
                    if (tag != null && tag.StartsWith("cap", StringComparison.Ordinal))
                    {
                        int kb = 0;
                        try { kb = Convert.ToInt32(tag.Substring(3)); } catch (Exception dgHubCap) { Diag.Swallow("MainForm.Hub.cs:cap", dgHubCap); }
                        on = (kb == hubLimitKb);
                    }
                    else if (tag != null && tag.StartsWith("par", StringComparison.Ordinal))
                    {
                        int pn = 0;
                        try { pn = Convert.ToInt32(tag.Substring(3)); } catch (Exception dgHubPar) { Diag.Swallow("MainForm.Hub.cs:par", dgHubPar); }
                        on = (pn == hubParallel);
                    }
                    else
                    {
                        int n = 0;
                        try { n = Convert.ToInt32(b.Tag); } catch (Exception dgHubSeg) { Diag.Swallow("MainForm.Hub.cs:seg", dgHubSeg); }
                        if (n != 4 && n != 6 && n != 8) continue;
                        on = (n == hubSegments);
                    }
                    if (rb != null)
                    {
                        rb.Bg = on ? UiKit.ThemeColor : (UiKit.Paper ? Color.FromArgb(232, 223, 207) : UiKit.A(38, 46, 60));
                        rb.Fg = on ? Color.White : C_TEXT;
                        rb.Mark = on;
                        rb.Ghost = !on;
                    }
                    b.Invalidate();
                }
            }
            if (hubSegHint != null)
                hubSegHint.Text = T("当前：", "Current: ") + hubSegments + T(" 路 · ", " segs · ")
                    + (hubLimitKb <= 0 ? T("不限速", "no cap") : (hubLimitKb >= 1024 ? (hubLimitKb / 1024) + " MB/s" : hubLimitKb + " KB/s"))
                    + T(" · " + hubParallel + " 个并行", " · " + hubParallel + " files");
        }

        // ---------- 通用 UI 状态 ----------
        void HubReleaseStatus(string text, Color col)
        {
            if (hubReleaseStatus == null) return;
            hubReleaseStatus.Text = text;
            hubReleaseStatus.ForeColor = col;
        }

        void HubSetBusy(bool busy)
        {
            hubBusy = busy;
            if (hubScan != null) hubScan.Enabled = !busy;
            if (hubDownload != null) hubDownload.Enabled = !busy;
            if (hubStop != null) hubStop.Enabled = busy;
            if (hubChooseDir != null) hubChooseDir.Enabled = !busy;
        }

        void HubProgress(long done, long total)
        {
            if (hubProgressFill == null) return;
            int w = 0;
            if (total > 0) w = (int)Math.Min(540, Math.Max(0, done * 540 / total));
            hubProgressFill.Width = w;
            try
            {
                hubProgressFill.Region = w > 1
                    ? new Region(UiKit.RoundedPath(new Rectangle(0, 0, w, 9), Math.Min(5, w / 2)))
                    : null;
            }
            catch (Exception dgProg) { Diag.Swallow("MainForm.Hub.cs:progress", dgProg); }
            if (hubReleasePct != null)
                hubReleasePct.Text = (total > 0 ? Math.Min(100, Math.Max(0, done * 100 / total)) : 0) + "%";
            if (hubProgressReadout != null) hubProgressReadout.Invalidate();
        }

        void HubChooseFolder()
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                fd.Description = T("选择 Release 保存目录", "Choose release folder");
                fd.SelectedPath = hubSaveDir;
                if (fd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(fd.SelectedPath))
                {
                    hubSaveDir = fd.SelectedPath;
                try { Cfg.Set("hubSaveDir", hubSaveDir); } catch (Exception dgHubDirCfg) { Diag.Swallow("MainForm.Hub.cs:dirCfg", dgHubDirCfg); }
                    HubUpdateDirLabel();
                }
            }
        }

        void HubOpenFolder()
        {
            try
            {
                if (!Directory.Exists(hubSaveDir)) Directory.CreateDirectory(hubSaveDir);
                Process.Start("explorer.exe", "\"" + hubSaveDir + "\"");
            }
            catch (Exception ex) { HubReleaseStatus(T("打开目录失败：", "Open folder failed: ") + ex.Message, HubErr()); }
        }

        void HubCheckAll(bool on)
        {
            for (int i = 0; i < hubAssetList.Items.Count; i++) hubAssetList.Items[i].Checked = on;
        }

        void HubOpenSelectedAsset()
        {
            if (hubAssetList.SelectedItems.Count == 0) return;
            HubAsset a = hubAssetList.SelectedItems[0].Tag as HubAsset;
            if (a == null) return;
            try { Process.Start(a.Url); } catch (Exception ex) { HubReleaseStatus(T("打开链接失败：", "Open failed: ") + ex.Message, HubErr()); }
        }

        // ---------- RELEASE 扫描 ----------
        void HubScanReleases()
        {
            if (hubBusy) return;
            string raw = hubRepos.Text == null ? "" : hubRepos.Text;
            List<string> repos = new List<string>();
            string[] lines = raw.Replace("\r", "\n").Split(new char[] { '\n' });
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i].Trim();
                if (s.Length == 0) continue;
                s = s.Replace("https://github.com/", "").Replace("http://github.com/", "").Trim('/');
                if (s.EndsWith(".git")) s = s.Substring(0, s.Length - 4);
                string[] parts = s.Split('/');
                if (parts.Length >= 2 && parts[0].Length > 0 && parts[1].Length > 0)
                {
                    string repo = parts[0] + "/" + parts[1];
                    if (!repos.Contains(repo)) repos.Add(repo);
                }
            }
            if (repos.Count == 0)
            {
                HubReleaseStatus(T("请先输入至少一个 owner/repo，一行一个。", "Enter at least one owner/repo, one per line."), HubErr());
                return;
            }
            string token = hubToken.Text == null ? "" : hubToken.Text.Trim();
            bool latest = hubLatestOnly.Checked;
            HubSetBusy(true);
            hubAssetList.Items.Clear();
            hubAssets.Clear();
            HubReleaseStatus(T("正在扫描 ", "Scanning ") + repos.Count + T(" 个仓库…", " repos…"), C_SUB);
            HubProgress(0, 100);
            ThreadPool.QueueUserWorkItem(delegate
            {
                List<HubAsset> got = new List<HubAsset>();
                List<string> errors = new List<string>();
                for (int i = 0; i < repos.Count; i++)
                {
                    try
                    {
                        List<HubReleaseInfo> rels = HubFetchReleases(repos[i], token, latest);
                        if (rels.Count == 0) { errors.Add(repos[i] + "：无 Release"); continue; }
                        for (int r = 0; r < rels.Count; r++)
                        {
                            HubReleaseInfo rel = rels[r];
                            for (int a = 0; a < rel.Assets.Count; a++)
                            {
                                HubAsset asset = rel.Assets[a];
                                asset.Repo = repos[i];
                                asset.Tag = rel.Tag;
                                got.Add(asset);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add(repos[i] + "：" + HubShortError(ex));
                    }
                }
                HubUi(delegate
                {
                    hubAssets = got;
                    hubAssetList.BeginUpdate();
                    for (int i = 0; i < got.Count; i++)
                    {
                        HubAsset a = got[i];
                        ListViewItem li = new ListViewItem(new string[] {
                            a.Repo, a.Tag, a.Name, a.Platform, HubFmtSize(a.Size), T("待下载", "Ready")
                        });
                        li.Tag = a;
                        li.Checked = true;
                        hubAssetList.Items.Add(li);
                    }
                    hubAssetList.EndUpdate();
                    HubSetBusy(false);
                    HubProgress(0, 100);
                    string sum = T("扫描完成：", "Scan done: ") + got.Count + T(" 个资产", " assets");
                    if (errors.Count > 0) sum += T("；", "; ") + errors.Count + T(" 个仓库失败", " repos failed");
                    HubReleaseStatus(sum, errors.Count > 0 ? HubWarn() : C_SUB);
                });
            });
        }

        string HubShortError(Exception ex)
        {
            if (ex == null) return T("未知错误", "unknown");
            string s = ex.Message;
            if (s.Length > 120) s = s.Substring(0, 120) + "…";
            return s;
        }

        void HubUi(MethodInvoker act)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(act);
            }
            catch (Exception dgHubUi) { Diag.Swallow("MainForm.Hub.cs:ui", dgHubUi); }
        }
    }
}






