using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v20.2：侧栏从「10 项平铺」改成「分类手风琴」。
    //  - 每个分类一个可点击的组头，展开/收起带缓动；
    //  - 页面项保持原来的彩色图标胶囊，增强工具项收进「增强工具」组，
    //    组内再按 效率 / 网络 / 系统 / 媒体 分出四级小标题（缩进树枝）；
    //  - 内容高于可视区时用滚轮 + 右侧细滚动条滚动，不使用系统滚动条，
    //    避免在 168px 的墨色立柱上出现一条刺眼的灰色滚动槽。
    partial class MainForm
    {
        sealed class NavRow
        {
            public int Group;
            public int Page = -1;
            public int Tool = -1;
            public bool Caption;
            public int H = 42;
            public int Shift;          // 为了在可视区边缘做裁剪，绘制时整体上移的像素
            public Panel Host;         // 行容器（自身高度被裁成可视片段）
            public float Hover;
            public bool HoverOn;
            public string Text;
        }

        sealed class NavGroup
        {
            public string Title;
            public List<NavRow> Rows = new List<NavRow>();
            public Panel Head;
            public int Shift;
            public bool Open;
            public float Anim;         // 0 = 收起，1 = 展开
            public float AnimFrom;     // v20.5：缓动的起点/终点 + 起始时刻，固定时长三次缓出
            public float AnimTo;
            public DateTime AnimStart = DateTime.MinValue;
            public bool Animating;
            public bool PaintedOpen;   // 上一帧画出来的开合状态，用来判断要不要重画组头
            public float Hover;
            public bool HoverOn;
        }

        // v20.5：侧栏行容器统一换成双缓冲面板。
        // 之前用的裸 Panel 每帧都会闪一下（父背景擦一遍再画自己），手风琴一动就是一片水波纹。
        sealed class NavPanel : Panel
        {
            public NavPanel()
            {
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
                SetStyle(ControlStyles.ResizeRedraw, false);
                UpdateStyles();
            }
        }

        sealed class NavWheelFilter : IMessageFilter
        {
            MainForm f;
            public NavWheelFilter(MainForm form) { f = form; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != 0x020A) return false;   // WM_MOUSEWHEEL
                try
                {
                    if (f == null || f.IsDisposed || f.sidebar == null || f.navGroups == null) return false;
                    Point sp = f.sidebar.PointToClient(Cursor.Position);
                    if (!f.sidebar.ClientRectangle.Contains(sp)) return false;
                    int delta = (int)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                    if (delta > 32767) delta -= 65536;
                    f.NavScrollBy(-delta / 2);
                    return true;
                }
                catch (Exception dgNavWheel) { Diag.Swallow("Nav:wheel", dgNavWheel); return false; }
            }
        }

        List<NavGroup> navGroups;
        System.Windows.Forms.Timer navAnimTimer;
        NavWheelFilter navWheel;
        int navScroll;
        int navContentH;
        int navScrollTarget;                       // v20.5：滚轮平滑滚动的目标位置
        Point navLastCursor = new Point(int.MinValue, int.MinValue);

        const int NAV_ANIM_MS = 200;               // 展开/收起固定时长（三次缓出），比原来的指数逼近更稳
        const int NAV_SCROLL_MS = 160;

        // v20.5：侧栏字体缓存。原来每帧、每行都 new Font(...)，一次展开动画就是几百次字体对象分配 + GDI 句柄抖动，
        // 这是手风琴"不跟手"的根因之一。改成进程内复用 5 个 Font。
        static Font navFHead, navFName, navFSub, navFCap, navFTool, navFArrow, navFCtrl;
        static Font NavFont(ref Font slot, float size, FontStyle style)
        {
            if (slot == null) slot = new Font(Ui2.FamilyName, size, style);
            return slot;
        }
        static Font NavFontFamily(ref Font slot, string family, float size, FontStyle style)
        {
            if (slot == null) slot = new Font(family, size, style);
            return slot;
        }

        const int NAV_TOP = 64;        // 搜索框下方
        const int NAV_HEAD_H = 28;
        const int NAV_PAGE_H = 42;
        const int NAV_TOOL_H = 28;
        const int NAV_CAP_H = 14;
        const int NAV_BOTTOM_GAP = 56; // 给底部「开机自启 / 关闭进托盘」留位

        // ---------- 文案 ----------
        string[] NavGroupTitles()
        {
            switch (Lang.Id)
            {
                case Lang.EN: return new string[] { "CORE", "TOOLS", "SYSTEM & MORE", "POWER TOOLS" };
                case Lang.FR: return new string[] { "ESSENTIEL", "OUTILS", "SYSTÈME", "OUTILS +" };
                case Lang.RU: return new string[] { "ОСНОВНОЕ", "ИНСТРУМЕНТЫ", "СИСТЕМА", "ИНСТРУМЕНТЫ +" };
                case Lang.ES: return new string[] { "ESENCIAL", "HERRAMIENTAS", "SISTEMA", "HERRAM. +" };
                default: return new string[] { "核心", "工具", "系统与资源", "增强工具" };
            }
        }

        string NavCap(string zh, string en) { return T(zh, en); }

        // v20.8：导航文案缓存。这两组文案原来每次引用都新建一个 14 项数组，
        // 鼠标每划过一行就分配两次；这里缓存住，语言切换时（BuildSidebarNav 重跑）自然刷新。
        string[] navToolShort, navToolLong;

        string NavToolName(int tool)
        {
            return (navToolShort != null && tool >= 0 && tool < navToolShort.Length) ? navToolShort[tool] : "";
        }

        string NavToolTipText(int tool)
        {
            return (navToolLong != null && tool >= 0 && tool < navToolLong.Length) ? navToolLong[tool] : "";
        }

        string[] NavToolShort()
        {
            return new string[]
            {
                T("全局热键", "Hotkeys"),
                T("局域网剪贴板", "LAN clipboard"),
                T("重复文件清理", "Duplicate finder"),
                T("剪贴板历史", "Clipboard history"),
                T("录屏 / GIF", "Recorder / GIF"),
                T("单文件加密", "File encrypt"),
                T("检查更新", "Update check"),
                T("快捷指令", "Quick commands"),
                T("批量改名转换", "Batch rename"),
                T("端口映射", "Port mapping"),
                T("延迟优选", "Latency picker"),
                T("Wi-Fi 信号分析", "Wi-Fi analyzer"),
                T("插件仓库", "Plugin store"),
                T("2027 新工具包", "2027 toolkit"),
            };
        }

        string[] NavToolLong()
        {
            return new string[]
            {
                T("给截图、互传、录屏、加密绑组合键", "Bind shortcuts to actions"),
                T("手机浏览器读写电脑剪贴板", "Phone reads/writes the clipboard"),
                T("大小 + 指纹 + MD5 三重比对", "Size + fingerprint + MD5"),
                T("自动记录复制过的文字", "Auto-recorded clipboard text"),
                T("抓屏录 MP4，一键压 GIF", "Record MP4, one-click GIF"),
                T("文件拖进来加密成 .mtbx", "Encrypt any file to .mtbx"),
                T("连 GitHub 清单对比版本", "Compare with GitHub manifest"),
                T("Ctrl+Alt+Space 跳到任意功能", "Ctrl+Alt+Space to jump anywhere"),
                T("文件夹改名 + 媒体格式一键转", "Rename a folder, convert media"),
                T("路由器 UPnP 映射本机端口", "Map a local port via router UPnP"),
                T("各节点 TCP 测速挑最快下载区", "TCP timing across platforms"),
                T("周围 AP 信号与信道占用", "Nearby AP signal and channel load"),
                T("示例插件 + 远程源 + 本地缓存", "Built-ins, sources, offline cache"),
                T("OCR、PDF、媒体、窗口、取色、语音…", "OCR, PDF, media, windows, color…"),
            };
        }

        // ---------- 构建 ----------
        void BuildSidebarNav()
        {
            if (sidebar == null) return;
            navGroups = new List<NavGroup>();
            navScroll = 0;
            navContentH = 0;

            navHovT = new float[ACTIONS.Length];
            navHovTarget = new bool[ACTIONS.Length];
            navTip = new ToolTip();
            navTip.AutoPopDelay = 4000;
            navTip.InitialDelay = 450;

            // v20.8：文案数组只取一次。原来 12 行导航 + 每次悬停都各自重建两个 14 项数组，
            // 鼠标一进一出就是几十次分配。索引 6/7（检查更新 / 快捷指令）自 v20.7.1 起没有行引用，
            // 但保留占位：ACTIONS 的下标与工具号一一对应，删掉会让后面的工具全部错位。
            string[] ts = NavToolShort();
            string[] tl = NavToolLong();
            navToolShort = ts;
            navToolLong = tl;

            string[] titles = NavGroupTitles();
            for (int i = 0; i < titles.Length; i++)
            {
                NavGroup g = new NavGroup();
                g.Title = titles[i];
                int gi = i;
                Panel head = new NavPanel();
                head.Tag = "sidenav";
                head.BackColor = Color.Transparent;
                head.Cursor = Cursors.Hand;
                head.Size = new Size(168, NAV_HEAD_H);
                head.Paint += delegate (object s1, PaintEventArgs e1) { NavPaintHead(gi, e1.Graphics); };
                head.MouseEnter += delegate { if (navGroups != null && gi < navGroups.Count) navGroups[gi].HoverOn = true; NavKick(); };
                head.MouseLeave += delegate { if (navGroups != null && gi < navGroups.Count) navGroups[gi].HoverOn = false; NavKick(); };
                head.Click += delegate { NavToggleGroup(gi); };
                g.Head = head;
                sidebar.Controls.Add(head);
                navGroups.Add(g);
            }

            // 页面项：核心 0-2 / 工具 3-7 / 系统与资源 8-9
            for (int p = 0; p < ACTIONS.Length; p++)
                NavAddRow(NavPageGroup(p), p, -1, NavShort()[p], NAV_PAGE_H, false);

            // 增强工具项：按用途再分四类，四级小标题做缩进
            NavAddRow(3, -1, -1, NavCap("效率", "Productivity"), NAV_CAP_H, true);
            NavAddRow(3, -1, 0, ts[0], NAV_TOOL_H, false);
            NavAddRow(3, -1, 3, ts[3], NAV_TOOL_H, false);
            NavAddRow(3, -1, 8, ts[8], NAV_TOOL_H, false);

            NavAddRow(3, -1, -1, NavCap("网络与互传", "Network & transfer"), NAV_CAP_H, true);
            NavAddRow(3, -1, 1, ts[1], NAV_TOOL_H, false);
            NavAddRow(3, -1, 9, ts[9], NAV_TOOL_H, false);
            NavAddRow(3, -1, 10, ts[10], NAV_TOOL_H, false);
            NavAddRow(3, -1, 11, ts[11], NAV_TOOL_H, false);
            NavAddRow(3, -1, 12, ts[12], NAV_TOOL_H, false);

            NavAddRow(3, -1, -1, NavCap("系统与文件", "System & files"), NAV_CAP_H, true);
            NavAddRow(3, -1, 2, ts[2], NAV_TOOL_H, false);
            NavAddRow(3, -1, 5, ts[5], NAV_TOOL_H, false);

            NavAddRow(3, -1, -1, NavCap("媒体与更多", "Media & more"), NAV_CAP_H, true);
            NavAddRow(3, -1, 4, ts[4], NAV_TOOL_H, false);
            NavAddRow(3, -1, 13, ts[13], NAV_TOOL_H, false);

            int selG = NavPageGroup(sidebarSel);
            for (int i = 0; i < navGroups.Count; i++)
            {
                navGroups[i].Open = (i == selG);
                navGroups[i].Anim = navGroups[i].Open ? 1f : 0f;
                navGroups[i].AnimFrom = navGroups[i].Anim;
                navGroups[i].AnimTo = navGroups[i].Anim;
                navGroups[i].PaintedOpen = navGroups[i].Open;
            }

            // 底部两个开关：跟随侧栏底边，不参与滚动
            chkAutorun = new RoundCheck();
            chkAutorun.Text = T("开机自启", "Auto-start");
            chkAutorun.ForeColor = Color.FromArgb(168, 184, 202);
            chkAutorun.BackColor = Color.Transparent;
            chkAutorun.Tag = "sidenav";
            chkAutorun.Font = new Font("Microsoft YaHei UI", 7.5F);
            chkAutorun.AutoSize = true;
            chkAutorun.CheckedChanged += delegate { ToggleAutorun(); };
            sidebar.Controls.Add(chkAutorun);

            chkTray = new RoundCheck();
            chkTray.Text = T("关闭进托盘", "Tray on close");
            chkTray.ForeColor = Color.FromArgb(168, 184, 202);
            chkTray.BackColor = Color.Transparent;
            chkTray.Tag = "sidenav";
            chkTray.Font = new Font("Microsoft YaHei UI", 7.5F);
            chkTray.AutoSize = true;
            chkTray.CheckedChanged += delegate { cfg.Tray = chkTray.Checked; };
            sidebar.Controls.Add(chkTray);

            sidebar.Resize += delegate
            {
                NavPlaceBottom();
                NavRelayout();
            };

            try
            {
                if (navWheel == null)
                {
                    navWheel = new NavWheelFilter(this);
                    Application.AddMessageFilter(navWheel);
                    FormClosed += delegate { try { Application.RemoveMessageFilter(navWheel); } catch (Exception dgNavRm) { Diag.Swallow("Nav:unwheel", dgNavRm); } };
                }
            }
            catch (Exception dgNavHook) { Diag.Swallow("Nav:hook", dgNavHook); }

            NavPlaceBottom();
            NavRelayout();
        }

        int NavPageGroup(int page)
        {
            if (page < 0) return 0;
            if (page <= 2) return 0;
            if (page <= 7) return 1;
            return 2;
        }

        void NavAddRow(int gi, int page, int tool, string text, int h, bool caption)
        {
            if (navGroups == null || gi < 0 || gi >= navGroups.Count) return;
            NavGroup g = navGroups[gi];
            NavRow r = new NavRow();
            r.Group = gi;
            r.Page = page;
            r.Tool = tool;
            r.Caption = caption;
            r.Text = text;
            r.H = h;

            Panel host = new NavPanel();
            host.Tag = "sidenav";
            host.BackColor = Color.Transparent;
            host.Size = new Size(168, h);
            host.Cursor = caption ? Cursors.Default : Cursors.Hand;
            NavRow rr = r;
            host.Paint += delegate (object s1, PaintEventArgs e1) { NavPaintRow(rr, e1.Graphics); };
            if (!caption)
            {
                host.MouseEnter += delegate { rr.HoverOn = true; NavKick(); };
                host.MouseLeave += delegate { rr.HoverOn = false; NavKick(); };
                host.Click += delegate { NavRowClick(rr); };
            }
            r.Host = host;
            g.Rows.Add(r);
            sidebar.Controls.Add(host);

            if (page >= 0 && page < convItem.Length) convItem[page] = host;
            if (navTip != null)
            {
                if (page >= 0)
                    navTip.SetToolTip(host, NavShort()[page] + (page < 9 ? "　Alt+" + (page + 1) + T(" 直达", " to jump") : ""));
                else if (tool >= 0)
                    navTip.SetToolTip(host, NavToolName(tool) + "\n" + NavToolTipText(tool));
            }
        }

        void NavPlaceBottom()
        {
            if (sidebar == null) return;
            int h = sidebar.ClientSize.Height;
            if (chkAutorun != null) chkAutorun.Location = new Point(10, Math.Max(NAV_TOP + 60, h - 54));
            if (chkTray != null) chkTray.Location = new Point(10, Math.Max(NAV_TOP + 78, h - 32));
        }

        // ---------- 交互 ----------
        void NavRowClick(NavRow r)
        {
            if (r == null || r.Caption) return;
            if (r.Page >= 0) { SelectAction(r.Page); return; }
            if (r.Tool >= 0) { NavOpenTool(r.Tool); return; }
        }

        void NavOpenTool(int ti)
        {
            try
            {
                Sfx.Click();
                switch (ti)
                {
                    case 0: ShowHotkeys(); break;
                    case 1: ShowTransfer(); break;
                    case 2: ShowDupClean(); break;
                    case 3: ShowClipHist(); break;
                    case 4: ShowRecorder(); break;
                    case 5: ShowFileCrypto(); break;
                    case 6: ShowUpdateCenter(); break;
                    case 7: ShowPalette(); break;
                    case 8: ShowBatchTool(); break;
                    case 9: ShowUpnpTool(); break;
                    case 10: ShowLatencyTool(); break;
                    case 11: ShowWifiTool(); break;
                    case 12: ShowPluginStore(); break;
                    case 13: ShowEnhanceHub(); break;
                }
            }
            catch (Exception ex)
            {
                Diag.Warn("侧栏打开增强工具失败 #" + ti + "：" + ex.Message);
                try { Ui2.Toast(this, T("这个工具没能打开，稍后再试", "Could not open this tool")); }
                catch (Exception dgNavToast) { Diag.Swallow("Nav:toast", dgNavToast); }
            }
        }

        // 侧栏「增强工具」分类的总入口（原来那个增强工具中心窗口已下线）：
        // 收起其它分类、只展开增强工具、滚到它的组头，让 14 项一屏能看全。
        void ShowPowerTools()
        {
            try
            {
                ShowMain();
                if (navGroups == null || navGroups.Count == 0) return;
                int gi = navGroups.Count - 1;
                for (int i = 0; i < navGroups.Count; i++)
                {
                    navGroups[i].Open = (i == gi);
                    navGroups[i].Anim = navGroups[i].Open ? 1f : 0f;
                    navGroups[i].AnimFrom = navGroups[i].Anim;
                    navGroups[i].AnimTo = navGroups[i].Anim;
                    navGroups[i].Animating = false;
                    navGroups[i].PaintedOpen = navGroups[i].Open;
                    if (navGroups[i].Head != null) navGroups[i].Head.Invalidate();
                }
                navScroll = 0;
                navScrollTarget = 0;
                NavRelayout();
                if (navGroups[gi].Rows.Count > 0)
                {
                    int ly = NavLogicalY(navGroups[gi].Rows[0]);
                    navScroll = Math.Max(0, ly - NAV_HEAD_H - 2);
                    navScrollTarget = navScroll;
                }
                NavRelayout();
                if (sidebar != null) sidebar.Invalidate();
            }
            catch (Exception ex) { Diag.Warn("展开增强工具分类失败：" + ex.Message); }
        }

        void NavToggleGroup(int gi)
        {
            if (navGroups == null || gi < 0 || gi >= navGroups.Count) return;
            NavGroup g = navGroups[gi];
            g.Open = !g.Open;
            NavAnimateGroup(g, g.Open);
            Sfx.Click();
            NavKick();
        }

        void NavScrollBy(int dy)
        {
            if (navGroups == null) return;
            int max = Math.Max(0, navContentH - NavViewH());
            int nt = navScrollTarget + dy;
            if (nt < 0) nt = 0;
            if (nt > max) nt = max;
            if (nt == navScrollTarget) return;
            navScrollTarget = nt;
            NavKick();
        }

        // 选中页变化时：展开它所在分类，并保证这一项在可视区内
        void NavSyncSelection()
        {
            if (navGroups == null || navGroups.Count == 0) return;
            int gi = NavPageGroup(sidebarSel);
            if (gi >= 0 && gi < navGroups.Count && !navGroups[gi].Open)
            {
                navGroups[gi].Open = true;
                NavAnimateGroup(navGroups[gi], true);
                NavKick();
            }
            NavRelayout();
            NavRow target = null;
            foreach (NavGroup g in navGroups)
                foreach (NavRow r in g.Rows)
                    if (r.Page == sidebarSel) target = r;
            if (target == null) return;
            int ly = NavLogicalY(target);
            int viewH = NavViewH();
            if (ly < navScroll + 4) navScroll = Math.Max(0, ly - 4);
            else if (ly + target.H > navScroll + viewH - 4) navScroll = ly + target.H - viewH + 4;
            navScrollTarget = navScroll;   // 换页时的滚动是"直接到位"，不做缓动，避免选中项迟到
            NavRelayout();
            if (sidebar != null) sidebar.Invalidate();
        }

        // ---------- 动画 ----------
        bool navAnimTimerRunning() { return navAnimTimer != null && navAnimTimer.Enabled; }

        void NavKick()
        {
            if (navAnimTimer == null)
            {
                navAnimTimer = new System.Windows.Forms.Timer();
                navAnimTimer.Interval = 15;
                navAnimTimer.Tick += delegate { NavAnimTick(); };
            }
            if (!navAnimTimer.Enabled) navAnimTimer.Start();
        }

        // 把某个分类从当前值缓动到 1/0：固定 200ms + 三次缓出，起步快、收尾软，不会像指数逼近那样"最后一截拖泥带水"
        void NavAnimateGroup(NavGroup g, bool open)
        {
            if (g == null) return;
            float to = open ? 1f : 0f;
            if (Math.Abs(g.Anim - to) < 0.0015f && !g.Animating) { g.Anim = to; return; }
            g.AnimFrom = g.Anim;
            g.AnimTo = to;
            g.AnimStart = DateTime.UtcNow;
            g.Animating = true;
        }

        static void NavSetBounds(Control c, Rectangle rc)
        {
            if (c == null) return;
            if (c.Bounds != rc) c.Bounds = rc;
        }

        static void NavSetVisible(Control c, bool on)
        {
            if (c == null) return;
            if (c.Visible != on) c.Visible = on;
        }

        void NavAnimTick()
        {
            if (navGroups == null) { if (navAnimTimer != null) navAnimTimer.Stop(); return; }
            DateTime now = DateTime.UtcNow;
            bool busy = false;
            bool needLayout = false;

            foreach (NavGroup g in navGroups)
            {
                if (g.Animating)
                {
                    double p = (now - g.AnimStart).TotalMilliseconds / NAV_ANIM_MS;
                    if (p < 0) p = 0;
                    if (p > 1) p = 1;
                    double e = 1 - Math.Pow(1 - p, 3);          // ease-out cubic
                    g.Anim = (float)(g.AnimFrom + (g.AnimTo - g.AnimFrom) * e);
                    if (p >= 1) { g.Anim = g.AnimTo; g.Animating = false; }
                    busy = true;
                    needLayout = true;
                    bool openNow = g.AnimTo > 0.5f;
                    if (g.Head != null && g.PaintedOpen != openNow) { g.PaintedOpen = openNow; g.Head.Invalidate(); }
                    else if (g.Head != null) g.Head.Invalidate();
                }

                float ht = g.HoverOn ? 1f : 0f;
                if (Math.Abs(g.Hover - ht) > 0.02f)
                {
                    g.Hover += (ht - g.Hover) * 0.25f;
                    if (Math.Abs(g.Hover - ht) < 0.02f) g.Hover = ht;
                    busy = true;
                    if (g.Head != null) g.Head.Invalidate();
                }

                foreach (NavRow r in g.Rows)
                {
                    float rh = r.HoverOn ? 1f : 0f;
                    if (Math.Abs(r.Hover - rh) > 0.02f)
                    {
                        r.Hover += (rh - r.Hover) * 0.25f;
                        if (Math.Abs(r.Hover - rh) < 0.02f) r.Hover = rh;
                        busy = true;
                        if (r.Host != null) r.Host.Invalidate();
                    }
                }
            }

            // 滚轮平滑滚动：逐步逼近目标，到达后停手
            if (navScroll != navScrollTarget)
            {
                int d = navScrollTarget - navScroll;
                int step = (int)Math.Round(d * 0.34);
                if (Math.Abs(d) <= 1 || step == 0) navScroll = navScrollTarget;
                else navScroll += step;
                needLayout = true;
                busy = true;
            }

            if (needLayout) NavRelayout();
            if (!busy && navAnimTimer != null) navAnimTimer.Stop();
        }

        // ---------- 布局 ----------
        int NavViewTop() { return NAV_TOP; }

        int NavViewH()
        {
            int h = sidebar == null ? 0 : sidebar.ClientSize.Height;
            int vh = h - NAV_BOTTOM_GAP - NAV_TOP;
            return vh < 180 ? 180 : vh;
        }

        int NavGroupRowsH(NavGroup g)
        {
            int s = 0;
            foreach (NavRow r in g.Rows) s += r.H;
            return s;
        }

        void NavRelayout()
        {
            if (sidebar == null || navGroups == null || navGroups.Count == 0) return;

            int content = 0;
            foreach (NavGroup g in navGroups)
                content += NAV_HEAD_H + (int)Math.Round(NavGroupRowsH(g) * g.Anim);
            navContentH = content;

            int viewH = NavViewH();
            int max = Math.Max(0, content - viewH);
            if (navScroll > max) navScroll = max;
            if (navScroll < 0) navScroll = 0;
            if (navScrollTarget > max) navScrollTarget = max;
            if (navScrollTarget < 0) navScrollTarget = 0;
            if (!navAnimTimerRunning()) navScroll = navScrollTarget;

            int top = NAV_TOP;
            int bottom = top + viewH;
            int y = top - navScroll;

            foreach (NavGroup g in navGroups)
            {
                int ha = Math.Max(top, y);
                int hb = Math.Min(bottom, y + NAV_HEAD_H);
                if (hb - ha > 2)
                {
                    NavSetBounds(g.Head, new Rectangle(0, ha, 164, hb - ha));
                    g.Shift = ha - y;
                    NavSetVisible(g.Head, true);
                }
                else NavSetVisible(g.Head, false);

                int rowsTop = y + NAV_HEAD_H;
                int openH = (int)Math.Round(NavGroupRowsH(g) * g.Anim);
                int rowsBot = rowsTop + openH;
                int eyeTop = Math.Max(top, rowsTop);
                int eyeBot = Math.Min(bottom, rowsBot);

                int ry = rowsTop;
                foreach (NavRow r in g.Rows)
                {
                    int rt = ry;
                    int a = Math.Max(rt, eyeTop);
                    int b = Math.Min(rt + r.H, eyeBot);
                    if (b - a > 1)
                    {
                        NavSetBounds(r.Host, new Rectangle(0, a, 164, b - a));
                        r.Shift = a - rt;
                        NavSetVisible(r.Host, true);
                    }
                    else NavSetVisible(r.Host, false);
                    ry += r.H;
                }
                y += NAV_HEAD_H + openH;
            }
            NavRefreshHover();
        }

        // 行是被代码挪来挪去的：控件从静止的鼠标底下滑过时 WinForms 会补发 MouseEnter，
        // 但不会再补 MouseLeave，结果是"鼠标没动，一堆条目自己亮着"。
        // 每次布局后按真实光标位置重算一遍悬停，顺手把假亮清零。
        void NavRefreshHover()
        {
            if (sidebar == null || navGroups == null) return;
            bool over = sidebar.ClientRectangle.Contains(sidebar.PointToClient(Cursor.Position));
            foreach (NavGroup g in navGroups)
            {
                if (g.Head != null)
                {
                    bool on = over && g.Head.Visible && g.Head.ClientRectangle.Contains(g.Head.PointToClient(Cursor.Position));
                    g.HoverOn = on;
                    if (!on) g.Hover = 0f;
                }
                foreach (NavRow r in g.Rows)
                {
                    if (r.Host == null) continue;
                    bool on = over && r.Host.Visible && r.Host.ClientRectangle.Contains(r.Host.PointToClient(Cursor.Position));
                    r.HoverOn = on;
                    if (!on) r.Hover = 0f;
                }
            }
        }

        int NavLogicalY(NavRow target)
        {
            int y = 0;
            foreach (NavGroup g in navGroups)
            {
                y += NAV_HEAD_H;
                int acc = 0;
                int openH = (int)Math.Round(NavGroupRowsH(g) * g.Anim);
                foreach (NavRow r in g.Rows)
                {
                    if (r == target) return y + Math.Min(acc, openH);
                    acc += r.H;
                }
                y += openH;
            }
            return 0;
        }

        // ---------- 绘制 ----------
        Color NavGroupAccent(int gi)
        {
            switch (gi)
            {
                case 0: return UiKit.A(96, 165, 250);
                case 1: return UiKit.A(45, 212, 191);
                case 2: return UiKit.A(167, 139, 250);
                default: return UiKit.A(251, 146, 60);
            }
        }

        Color NavToolAccent(int ti)
        {
            switch (ti)
            {
                case 0: case 3: case 7: case 8: return UiKit.A(96, 165, 250);
                case 1: case 9: case 10: case 11: case 12: return UiKit.A(14, 165, 233);
                case 2: case 5: case 6: return UiKit.A(72, 208, 130);
                case 4: return UiKit.A(167, 139, 250);
                default: return UiKit.A(249, 115, 22);
            }
        }

        void NavPaintHead(int gi, Graphics g)
        {
            if (navGroups == null || gi < 0 || gi >= navGroups.Count) return;
            NavGroup grp = navGroups[gi];
            ThemeProfile tp = UiKit.Current;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(0, -grp.Shift);

            float hov = grp.Hover;
            Rectangle r = new Rectangle(8, 4, 152, 22);
            if (hov > 0.01f)
            {
                using (GraphicsPath p = UiKit.RoundedPath(r, 7))
                {
                    Color fill = UiKit.Composite(Color.FromArgb((int)(12 + 18 * hov), tp.Accent), tp.SideTop);
                    using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                }
            }

            Color ac = NavGroupAccent(gi);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(grp.Open ? 240 : 160, ac)))
                g.FillEllipse(dot, 14f, 11f, 5.5f, 5.5f);

            Color cText = UiKit.Paper ? Color.FromArgb(232, 224, 208) : Color.FromArgb(198, 214, 232);
            Font f = NavFont(ref navFHead, 8.2F, FontStyle.Bold);
            using (SolidBrush b = new SolidBrush(cText))
                g.DrawString(grp.Title, f, b, new PointF(27f, 5.5f));

            // 纸感皮肤的侧栏仍是暖墨立柱：箭头用浅暖色，深墨色在墨底上等于没有
            Color chev = UiKit.Paper
                ? Color.FromArgb(grp.Open ? 190 : 140, 210, 198, 176)
                : Color.FromArgb(grp.Open ? 190 : 140, 255, 255, 255);
            // v20.5：箭头跟着 Anim 转，收/展时是一个连续的翻转，而不是在 0.5 处突然换向
            GraphicsState gs = g.Save();
            try
            {
                g.TranslateTransform(144.5f, 14f);
                g.RotateTransform(-90f * (1f - Math.Max(0f, Math.Min(1f, grp.Anim))));
                using (Pen cp = new Pen(chev, 1.5f))
                {
                    cp.StartCap = LineCap.Round;
                    cp.EndCap = LineCap.Round;
                    g.DrawLine(cp, -4f, -2.5f, 0f, 1.5f);
                    g.DrawLine(cp, 0f, 1.5f, 4f, -2.5f);
                }
            }
            finally { g.Restore(gs); }
        }

        void NavPaintRow(NavRow r, Graphics g)
        {
            if (r == null) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(0, -r.Shift);
            if (r.Caption) NavPaintCaption(r, g);
            else if (r.Page >= 0) NavPaintPageRow(r, g);
            else if (r.Tool >= 0) NavPaintToolRow(r, g);
        }

        void NavPaintCaption(NavRow r, Graphics g)
        {
            Color c = UiKit.Paper ? Color.FromArgb(172, 154, 128) : Color.FromArgb(118, 136, 158);
            Font f = NavFont(ref navFCap, 7F, FontStyle.Regular);
            using (SolidBrush b = new SolidBrush(c))
                g.DrawString(r.Text, f, b, new PointF(32f, 1.5f));
        }

        void NavPaintPageRow(NavRow r, Graphics g)
        {
            ThemeProfile tp = UiKit.Current;
            bool sel = (r.Page == sidebarSel);
            float hov = r.Hover;
            Rectangle pr = new Rectangle(8, 2, 152, 38);

            if (sel)
            {
                using (GraphicsPath path = UiKit.RoundedPath(pr, 10))
                {
                    Color st1 = UiKit.Blend(tp.SideTop, tp.Accent, 0.26f);
                    Color st2 = UiKit.Blend(tp.SideBottom, tp.Accent, 0.08f);
                    if (UiKit.Paper)
                    {
                        using (LinearGradientBrush nb = new LinearGradientBrush(pr, tp.SideTop, tp.SideBottom, 0f))
                            g.FillPath(nb, path);
                        using (Pen topGlow = new Pen(Color.FromArgb(52, 255, 255, 255), 1f))
                            g.DrawLine(topGlow, pr.Left + 12, pr.Top + 1, pr.Right - 12, pr.Top + 1);
                    }
                    else UiKit.PaintLiquidGlass(g, pr, 10, st1, st2, 78);
                    using (Pen pp = new Pen(Color.FromArgb(132, tp.Accent), 1F))
                        g.DrawPath(pp, path);
                }
                Rectangle brc = new Rectangle(2, 7, 3, 28);
                using (GraphicsPath bp = UiKit.RoundedPath(brc, 2))
                using (LinearGradientBrush gb = new LinearGradientBrush(brc,
                    Color.FromArgb(238, tp.Accent), Color.FromArgb(150, tp.AccentInk), 90f))
                    g.FillPath(gb, bp);
            }
            else if (hov > 0.02f)
            {
                Color hp1 = UiKit.Blend(tp.SideTop, tp.Accent, 0.06f + 0.10f * hov);
                Color hp2 = UiKit.Blend(tp.SideBottom, tp.Accent, 0.02f + 0.04f * hov);
                using (GraphicsPath path = UiKit.RoundedPath(pr, 10))
                using (LinearGradientBrush br = new LinearGradientBrush(pr, hp1, hp2, 0f))
                    g.FillPath(br, path);
            }

            Rectangle avr = new Rectangle(12, 9, 24, 24);
            Color ac = ACTION_COLOR[r.Page];
            if (UiKit.Paper) ac = UiKit.Darken(ac, sel ? 42 : 54);
            else if (!sel) ac = UiKit.Darken(ac, 26);
            using (GraphicsPath ap = UiKit.RoundedPath(avr, 7))
            {
                g.SetClip(ap);
                using (LinearGradientBrush br = new LinearGradientBrush(avr,
                    UiKit.Lighten(ac, 20), UiKit.Darken(ac, 48), 90F))
                    g.FillRectangle(br, avr);
                using (LinearGradientBrush hl = new LinearGradientBrush(
                    new Rectangle(avr.X, avr.Y, 24, 12), UiKit.AA(70, 255, 255, 255), UiKit.AA(0, 255, 255, 255), 90F))
                    g.FillRectangle(hl, avr.X, avr.Y, 24, 12);
                g.ResetClip();
                using (Pen pp = new Pen(UiKit.AA(60, 255, 255, 255), 1F))
                    g.DrawPath(pp, ap);
            }
            UiKit.Glyph(g, avr, r.Page);

            Color nc = sel ? Color.White : (UiKit.Paper ? Color.FromArgb(230, 222, 206) : Color.FromArgb(214, 227, 241));
            Color sc = sel ? Color.FromArgb(198, 255, 255, 255) : (UiKit.Paper ? Color.FromArgb(174, 158, 134) : Color.FromArgb(144, 162, 184));
            Font fn = NavFont(ref navFName, 8.8F, FontStyle.Bold);
            Font fs = NavFont(ref navFSub, 7F, FontStyle.Regular);
            using (SolidBrush nb = new SolidBrush(nc))
                g.DrawString(NavShort()[r.Page], fn, nb, new PointF(44f, 3f));
            using (SolidBrush sb = new SolidBrush(sc))
                g.DrawString(NavSubShort()[r.Page], fs, sb, new PointF(44f, 21f));
        }

        void NavPaintToolRow(NavRow r, Graphics g)
        {
            ThemeProfile tp = UiKit.Current;
            float hov = r.Hover;
            Rectangle tr = new Rectangle(8, 2, 152, 30);

            if (hov > 0.02f)
            {
                Color hp = UiKit.Blend(tp.SideTop, tp.Accent, 0.05f + 0.11f * hov);
                using (GraphicsPath path = UiKit.RoundedPath(tr, 8))
                using (SolidBrush b = new SolidBrush(hp))
                    g.FillPath(b, path);
            }

            // 缩进的树枝：竖干 + 横向小枝，表达「这一项挂在上面那个分类里」
            Color line = UiKit.Paper ? Color.FromArgb(34, 240, 230, 212) : Color.FromArgb(30, 255, 255, 255);
            using (Pen lp = new Pen(line, 1f))
            {
                g.DrawLine(lp, 20.5f, 0f, 20.5f, r.H);
                g.DrawLine(lp, 20.5f, r.H / 2f, 26f, r.H / 2f);
            }

            Color ac = NavToolAccent(r.Tool);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(hov > 0.3f ? 245 : 190, ac)))
                g.FillEllipse(b, 27.5f, r.H / 2f - 2.5f, 5f, 5f);

            Color tc = UiKit.Paper ? Color.FromArgb(224, 216, 200) : Color.FromArgb(196, 212, 230);
            if (hov > 0.35f) tc = Color.White;
            Font f = NavFont(ref navFTool, 8.3F, FontStyle.Regular);
            using (SolidBrush b = new SolidBrush(tc))
                g.DrawString(r.Text, f, b, new PointF(40f, r.H / 2f - 6.5f));

            if (hov > 0.25f)
            {
                Font fa = NavFontFamily(ref navFArrow, "Segoe UI", 9F, FontStyle.Regular);
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(180 * hov), ac)))
                    g.DrawString("›", fa, b, new PointF(141f, r.H / 2f - 7f));
            }
        }

        // 侧栏 Paint 里调用：右侧 3px 细滚动条
        void NavPaintScroll(Graphics g)
        {
            if (sidebar == null || navGroups == null) return;
            int viewH = NavViewH();
            if (viewH <= 0 || navContentH <= viewH + 4) return;
            int max = navContentH - viewH;
            int barH = Math.Max(26, (int)((double)viewH * viewH / navContentH));
            int barY = NAV_TOP + (int)((double)(viewH - barH) * navScroll / Math.Max(1, max));
            if (barY + barH > NAV_TOP + viewH) barY = NAV_TOP + viewH - barH;
            // 轨道先铺一层极淡的底，滑块才看得出是「可以拖的」
            Rectangle rt = new Rectangle(164, NAV_TOP, 3, viewH);
            using (GraphicsPath pt = UiKit.RoundedPath(rt, 2))
            using (SolidBrush bt = new SolidBrush(Color.FromArgb(UiKit.Paper ? 34 : 26, 255, 255, 255)))
                g.FillPath(bt, pt);
            Rectangle rb = new Rectangle(164, barY, 3, barH);
            using (GraphicsPath p = UiKit.RoundedPath(rb, 2))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(UiKit.Paper ? 130 : 120, 255, 255, 255)))
                g.FillPath(b, p);
        }
    }
}
