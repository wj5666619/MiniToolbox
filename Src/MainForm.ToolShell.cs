using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v20.8.1：页面型工具。实现这个接口的窗体进坞后按「页面」呈现——
    // 去掉坞自己的返回条和托底玻璃卡，窗体铺满内容区，像是主窗口自带的一页，
    // 而不是在一页里再嵌一个对话框。
    public interface IToolPage
    {
        void OnToolPageHosted(int bodyW, int bodyH);
    }

    // v20.7：工具坞（Tool Shell）——把小工具的独立窗口收进主窗口里显示，不再多开窗。
    // 做法是最稳的那条：不重写各工具的界面类，只把已经实例化的 Form 设成 TopLevel=false，
    // 塞进主窗体的内容区当一个子控件；返回时关闭它并还原原来的页面。
    // 这样几十个工具窗口一次收编，工具内部代码一行都不用改。
    partial class MainForm
    {
        Panel toolShell;
        Panel toolBody;
        Panel toolBar;
        Panel toolCrumb;
        int toolCrumbBuiltAt;
        Label toolTitle;
        Button toolBack;
        Button toolClose;
        readonly List<Form> toolStack = new List<Form>();
        Panel toolPrevPage;
        Form toolCurrent;
        bool toolPageMode;
        Label toolEscHint;
        static MainForm toolShellOwner;

        static void ToolShellDblBuf(Control c)
        {
            try
            {
                System.Reflection.PropertyInfo pi = typeof(Control).GetProperty("DoubleBuffered",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (pi != null) pi.SetValue(c, true, null);
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:dblbuf", ex); }
        }

        // 供各个工具窗口内部再打开别的工具时使用（自己不适合当宿主就用主窗体的坞）
        public static bool OpenToolAny(Form f)
        {
            if (f == null) return false;
            MainForm m = toolShellOwner;
            if (m == null || m.IsDisposed)
            {
                // 还没有人开过工具坞时，从已打开窗体里找主窗体，保证任何入口都能进坞
                try
                {
                    for (int i = 0; i < Application.OpenForms.Count; i++)
                    {
                        MainForm c = Application.OpenForms[i] as MainForm;
                        if (c != null && !c.IsDisposed) { m = c; toolShellOwner = c; break; }
                    }
                }
                catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:find", ex); }
            }
            if (m == null || m.IsDisposed) { try { f.Show(); } catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:fallback", ex); } return false; }
            m.OpenTool(f);
            return true;
        }

        void EnsureToolShell()
        {
            if (toolShell != null) return;
            // 挂在内容容器里（页面就是它的兄弟控件），这样坞天然压在页面之上，
            // 工具栏正好占用页面标题那条横向空间，出来就是"换了一页"而不是"又开一窗"。
            Control host = (Control)(content != null ? (Control)content : (Control)mainArea);
            toolShell = new Panel();
            toolShell.Dock = DockStyle.Fill;
            toolShell.Visible = false;
            toolShell.BackColor = UiKit.Paper ? UiKit.PaperBg : Color.FromArgb(12, 17, 24);
            toolShell.Paint += delegate (object s, PaintEventArgs e)
            {
                try
                {
                    Rectangle rc = toolShell.ClientRectangle;
                    if (rc.Width < 40 || rc.Height < 40) return;
                    ThemeProfile tp = UiKit.Current;
                    using (LinearGradientBrush bg = new LinearGradientBrush(rc, tp.BgTop, tp.BgBottom, 90f))
                        e.Graphics.FillRectangle(bg, rc);
                    PagePanel.PaintPattern(e.Graphics, rc, tp);
                }
                catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:bg", ex); }
            };

            toolBar = new Panel();
            toolBar.Height = 36;
            toolBar.Dock = DockStyle.Top;
            toolBar.Paint += delegate (object s, PaintEventArgs e)
            {
                try
                {
                    Rectangle rc = toolBar.ClientRectangle;
                    ThemeProfile tp = UiKit.Current;
                    using (LinearGradientBrush bg = new LinearGradientBrush(rc,
                        UiKit.Blend(tp.Surface, tp.AuraA, 0.10f), UiKit.Blend(tp.SurfaceAlt, tp.AuraB, 0.08f), 0f))
                        e.Graphics.FillRectangle(bg, rc);
                    using (Pen p = new Pen(Color.FromArgb(46, tp.AuraA), 1f))
                        e.Graphics.DrawLine(p, 0, rc.Height - 1, rc.Width, rc.Height - 1);
                }
                catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:bar", ex); }
            };

            toolBack = MakeBtn(Lang.T("← 返回", "← Back"), UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.20f), Color.White, 14, 4, 92, 27);
            toolBack.Click += delegate { Sfx.Click(); ToolBack(); };
            toolBar.Controls.Add(toolBack);

            // v20.7.3：面包屑——工具里再开工具时，工具栏直接显示走过的层级，点哪一级就退回哪一级
            toolCrumb = new Panel();
            toolCrumb.Left = 100;
            toolCrumb.Top = 4;
            toolCrumb.Height = 27;
            toolCrumb.Width = 300;
            toolCrumb.BackColor = Color.Transparent;
            toolCrumb.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            toolCrumb.Visible = false;
            toolBar.Controls.Add(toolCrumb);

            toolTitle = new Label();
            toolTitle.AutoSize = false;
            toolTitle.Text = Lang.T("工具", "Tool");
            toolTitle.ForeColor = UiKit.A(214, 224, 238);
            toolTitle.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            toolTitle.TextAlign = ContentAlignment.MiddleLeft;
            toolTitle.Location = new Point(118, 7);
            toolTitle.Size = new Size(420, 22);
            toolTitle.Visible = false;   // 页头里已经有工具名，工具栏不再重复一遍
            toolBar.Controls.Add(toolTitle);

            Label esc = new Label();
            esc.AutoSize = false;
            esc.Text = Lang.T("Esc 返回页面", "Esc to page");
            esc.ForeColor = UiKit.A(120, 132, 148);
            esc.Font = new Font("Microsoft YaHei UI", 8F);
            esc.TextAlign = ContentAlignment.MiddleRight;
            esc.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            esc.Size = new Size(96, 22);
            esc.Tag = "esc";
            toolBar.Controls.Add(esc);
            toolEscHint = esc;

            toolClose = MakeBtn("✕", UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraA, 0.14f), UiKit.A(196, 208, 222), 0, 4, 30, 27);
            toolClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            toolClose.Click += delegate { Sfx.Click(); ToolBack(); };
            toolBar.Controls.Add(toolClose);

            toolBody = new Panel();
            toolBody.Dock = DockStyle.Fill;
            toolBody.AutoScroll = true;
            toolBody.BackColor = Color.Transparent;
            toolBody.Paint += delegate (object s, PaintEventArgs e)
            {
                try
                {
                    // 工具底色：多数工具窗体自带深色底，透明处补一层不透明底避免透出壁纸
                    using (SolidBrush b = new SolidBrush(UiKit.Paper ? UiKit.Current.Surface : UiKit.A(17, 22, 30)))
                        e.Graphics.FillRectangle(b, toolBody.ClientRectangle);
                    // 比坞窄的工具给一张托底的玻璃卡，免得小工具像浮在空地上
                    Form cur = toolCurrent;
                    if (!toolPageMode && cur != null && !cur.IsDisposed && cur.Width + 48 < toolBody.ClientSize.Width)
                    {
                        Rectangle card = new Rectangle(cur.Left - 12, Math.Max(4, cur.Top - 12), cur.Width + 24,
                            Math.Min(toolBody.ClientSize.Height - 8, cur.Height + 24));
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        ThemeProfile tp = UiKit.Current;
                        using (GraphicsPath gp = UiKit.RoundedPath(card, 12))
                        {
                            using (SolidBrush bg = new SolidBrush(UiKit.Blend(tp.Surface, tp.BgBottom, 0.35f)))
                                e.Graphics.FillPath(bg, gp);
                            using (Pen p = new Pen(Color.FromArgb(58, tp.AuraA), 1f))
                                e.Graphics.DrawPath(p, gp);
                        }
                    }
                }
                catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:body", ex); }
            };
            try { ToolShellDblBuf(toolBody); ToolShellDblBuf(toolBar); } catch (Exception dgDb) { Diag.Swallow("MainForm.ToolShell.cs:dblbuf", dgDb); }

            toolShell.Controls.Add(toolBody);
            toolShell.Controls.Add(toolBar);
            host.Controls.Add(toolShell);
            toolShell.BringToFront();

            toolShell.Resize += delegate
            {
                LayoutToolBar();
                if (toolPageMode) PlaceToolAsPage(toolCurrent);
                else LayoutToolInBody(toolCurrent);
                // 面包屑宽度跟着变时重建，但拖动窗口的连续小变化不重建，避免闪烁
                if (toolCrumb != null && toolCrumb.Visible && Math.Abs(toolCrumb.Width - toolCrumbBuiltAt) > 24) RebuildToolCrumb();
            };
            LayoutToolBar();
            toolShellOwner = this;
        }

        void ShowToolChrome(bool on)
        {
            toolPageMode = !on;
            if (toolBar != null) toolBar.Visible = on;
            if (!on)
            {
                if (toolCrumb != null) toolCrumb.Visible = false;
            }
        }

        // 页面型工具：铺满内容区，没有坞的返回条，也不画托底卡
        void PlaceToolAsPage(Form f)
        {
            if (f == null || f.IsDisposed || toolBody == null) return;
            try
            {
                ShowToolChrome(false);
                int bw = Math.Max(320, toolBody.ClientSize.Width);
                int bh = Math.Max(320, toolBody.ClientSize.Height);
                f.Dock = DockStyle.None;
                f.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                f.Size = new Size(bw, Math.Max(bh, f.Height));
                f.Left = 0;
                f.Top = 0;
                toolBody.AutoScroll = f.Height > bh + 2;
                try { ((IToolPage)f).OnToolPageHosted(f.Width, f.Height); }
                catch (Exception dgPh) { Diag.Swallow("MainForm.ToolShell.cs:pagehost", dgPh); }
                f.Invalidate(true);
                toolBody.Invalidate();
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:pagetool", ex); }
        }

        // 工具在坞里的摆放：够窄够矮就居中，超出视口才开外层滚动（避免内外两层滚动条叠着）
        void LayoutToolInBody(Form f)        {
            if (f == null || f.IsDisposed || toolBody == null) return;
            try
            {
                int room = toolBody.ClientSize.Width;
                int tall = toolBody.ClientSize.Height;
                bool needScroll = f.Width > room + 2 || f.Height + 10 > tall;
                if (toolBody.AutoScroll != needScroll) toolBody.AutoScroll = needScroll;
                room = toolBody.ClientSize.Width;
                tall = toolBody.ClientSize.Height;
                f.Left = f.Width + 4 < room ? Math.Max(0, (room - f.Width) / 2) : 0;
                f.Top = f.Height + 40 < tall ? Math.Max(0, (tall - f.Height) / 2) : 8;
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:laytool", ex); }
        }

        void LayoutToolBar()
        {
            if (toolShell == null || toolClose == null) return;
            try
            {
                toolClose.Left = Math.Max(140, toolShell.ClientSize.Width - 44);
                toolTitle.Width = Math.Max(60, toolClose.Left - toolTitle.Left - 12);
                int escLeft = toolClose.Left - 104;
                if (toolEscHint != null)
                {
                    toolEscHint.Left = Math.Max(120, escLeft);
                    toolEscHint.Top = 7;
                }
                if (toolCrumb != null)
                {
                    toolCrumb.Left = 100;
                    toolCrumb.Top = 4;
                    toolCrumb.Width = Math.Max(80, escLeft - 8 - 100);
                }
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:layout", ex); }
        }

        // 工具窗标题常带「· 栖岚匣」后缀，进坞后没必要占位置
        static string ToolCleanName(string t)
        {
            string s = (t ?? "").Trim();
            string[] seps = { " · ", " - ", " | ", "｜", "—" };
            for (int i = 0; i < seps.Length; i++)
            {
                string tail = seps[i] + "栖岚匣";
                if (s.EndsWith(tail, StringComparison.Ordinal))
                {
                    s = s.Substring(0, s.Length - tail.Length).Trim();
                    break;
                }
            }
            if (s.Length == 0) return Lang.T("工具", "Tool");
            return s;
        }

        static string ToolShortName(string t)
        {
            string s = ToolCleanName(t);
            if (s.Length > 12) s = s.Substring(0, 11) + "…";
            return s;
        }

        // 坞里走过的层级路径，用来填面包屑和页头副标题
        string ToolCrumbPath(int budget)
        {
            StringBuilder sb = new StringBuilder();
            int from = Math.Max(0, toolStack.Count - Math.Max(1, budget));
            for (int i = from; i < toolStack.Count; i++)
            {
                if (i > from) sb.Append(" › ");
                sb.Append(ToolShortName(toolStack[i].Text));
            }
            return sb.ToString();
        }

        // 重建面包屑：只显示当前工具之上的祖先项，放不下就从左边砍掉、末尾补「…」
        void RebuildToolCrumb()
        {
            if (toolCrumb == null) return;
            try
            {
                while (toolCrumb.Controls.Count > 0)
                {
                    Control c = toolCrumb.Controls[0];
                    toolCrumb.Controls.RemoveAt(0);
                    try { c.Dispose(); } catch (Exception dgDsp) { Diag.Swallow("MainForm.ToolShell.cs:crumbdsp", dgDsp); }
                }
                int n = toolStack.Count;
                if (n <= 1) { toolCrumb.Visible = false; return; }
                toolCrumb.Visible = true;

                int avail = toolCrumb.Width;
                Font fnt = new Font("Microsoft YaHei UI", 8.5F);
                int x = 0;
                bool skipped = false;
                // 从离当前最近的一级往左加，直到宽度不够
                for (int i = n - 2; i >= 0; i--)
                {
                    string label = ToolShortName(toolStack[i].Text) + "  ›";
                    int w = TextRenderer.MeasureText(label, fnt).Width + 14;
                    if (x + w + 26 > avail) { skipped = true; break; }
                    int idx = i;
                    Button b = new Button();
                    b.Text = label;
                    b.Font = fnt;
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderSize = 0;
                    b.FlatAppearance.MouseOverBackColor = Color.FromArgb(34, UiKit.Current.AuraA);
                    b.BackColor = Color.Transparent;
                    b.ForeColor = UiKit.A(150, 164, 182);
                    b.Cursor = Cursors.Hand;
                    b.Size = new Size(w, 23);
                    b.Click += delegate { Sfx.Click(); ToolJumpTo(idx); };
                    b.Visible = false;   // 先算好位置再显示，避免闪一下
                    b.Tag = x;
                    toolCrumb.Controls.Add(b);
                    b.Left = x;
                    b.Top = 2;
                    x += w;
                }
                if (skipped)
                {
                    Label dots = new Label();
                    dots.AutoSize = false;
                    dots.Text = "…";
                    dots.Font = fnt;
                    dots.ForeColor = UiKit.A(120, 132, 148);
                    dots.TextAlign = ContentAlignment.MiddleCenter;
                    dots.BackColor = Color.Transparent;
                    dots.Size = new Size(20, 23);
                    dots.Left = x;
                    dots.Top = 2;
                    toolCrumb.Controls.Add(dots);
                }
                foreach (Control c in toolCrumb.Controls) c.Visible = true;
                toolCrumbBuiltAt = toolCrumb.Width;
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:crumb", ex); }
        }

        // 点面包屑的第 idx 级：把它上面打开的工具都关掉，停在那一级
        void ToolJumpTo(int idx)
        {
            if (idx < 0 || idx >= toolStack.Count) return;
            int guard = 0;
            while (toolStack.Count - 1 > idx && guard++ < 16)
            {
                Form top = toolStack[toolStack.Count - 1];
                int before = toolStack.Count;
                try { top.Close(); } catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:jump", ex); ToolPop(top); }
                if (toolStack.Count == before) break;
            }
        }

        // 打开一个工具到坞里。成功返回 true；拿不到宿主时退回原来的模态窗。
        bool OpenTool(Form f)
        {
            if (f == null) return false;
            try
            {
                if (IsDisposed || !IsHandleCreated) { f.Show(); return true; }
                EnsureToolShell();
                if (toolStack.Count == 0) toolPrevPage = VisiblePage();
                else
                {
                    try { toolStack[toolStack.Count - 1].Hide(); } catch (Exception dgHide) { Diag.Swallow("MainForm.ToolShell.cs:hide", dgHide); }
                }

                Size want = f.Size;
                f.TopLevel = false;
                f.FormBorderStyle = FormBorderStyle.None;
                f.StartPosition = FormStartPosition.Manual;
                f.Location = Point.Empty;
                f.Dock = DockStyle.None;
                f.Size = want;
                f.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                f.KeyPreview = true;
                f.FormClosed += delegate { ToolPop(f); };
                f.KeyDown += delegate (object s, KeyEventArgs e)
                {
                    if (e.KeyCode != Keys.Escape) return;
                    e.SuppressKeyPress = true;
                    ToolBack();
                };
                toolCurrent = f;
                try { ToolShellDblBuf(f); } catch (Exception dgDbl) { Diag.Swallow("MainForm.ToolShell.cs:dbftool", dgDbl); }
                toolBody.Controls.Add(f);
                toolStack.Add(f);

                // 页面型工具（关于 · 软件更新）铺满内容区、去掉返回条；普通工具照旧居中 + 托底卡
                if (f is IToolPage) PlaceToolAsPage(f);
                else
                {
                    ShowToolChrome(true);
                    // 比坞窄/矮的工具居中摆放，看得像"这一页的内容"；宽的才开外层滚动
                    LayoutToolInBody(f);
                }

                f.Show();
                if (toolPrevPage != null) toolPrevPage.Visible = false;
                toolShell.Visible = true;
                toolShell.BringToFront();
                LayoutToolBar();
                RebuildToolCrumb();
                SetToolTitle(f.Text);
                Sfx.Switch();
                return true;
            }
            catch (Exception ex)
            {
                Diag.Warn("工具坞打开失败：" + ex.Message);
                try { if (!f.Visible) f.Show(); } catch (Exception dgShow) { Diag.Swallow("MainForm.ToolShell.cs:show", dgShow); }
                return false;
            }
        }

        void SetToolTitle(string t)
        {
            if (toolTitle == null) return;
            string s = ToolCleanName(t);
            toolTitle.Text = s;
            SyncHeaderTool(s);
        }

        // 坞是"换了一页"的观感：顶部页头也换成工具名，主页面的操作按钮收起来
        void SyncHeaderTool(string name)
        {
            try
            {
                if (hName == null) return;
                hName.Text = name;
                if (hCode != null) hCode.Text = toolPageMode ? "PAGE" : "TOOL";
                // v20.7.3：副标题给实际路径，比固定那句长提示有用，也短
                if (hDesc != null)
                {
                    string path = ToolCrumbPath(3);
                    if (toolPageMode && toolStack.Count <= 1)
                        hDesc.Text = Lang.T("系统页 · Esc 返回页面", "System page · Esc to return");
                    else
                        hDesc.Text = toolStack.Count > 1
                            ? Lang.T("工具坞 › ", "Dock › ") + path
                            : Lang.T("工具坞 · Esc 返回页面", "Tool dock · Esc to return");
                }
                if (hbBg != null) hbBg.Visible = false;
                if (hbCmd != null) hbCmd.Visible = false;
                if (hbCenter != null) hbCenter.Visible = false;
                if (hbStart1 != null) hbStart1.Visible = false;
                if (hbCancel1 != null) hbCancel1.Visible = false;
                if (hbImm1 != null) hbImm1.Visible = false;
                if (btnCond != null && btnCond.Parent == header) btnCond.Visible = false;
                if (hName != null) hName.ForeColor = UiKit.Current.Ink;
                if (hCode != null) hCode.ForeColor = UiKit.Current.Accent;
                if (hDesc != null) hDesc.ForeColor = UiKit.Current.Ink2;
                if (header != null) { header.AccessibleName = Lang.T("工具：", "Tool: ") + name; header.Invalidate(); }
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:hdrtool", ex); }
        }

        void ToolBack()
        {
            if (toolStack.Count == 0) { ToolRestore(); return; }
            Form top = toolStack[toolStack.Count - 1];
            try { top.Close(); } catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:close", ex); ToolPop(top); }
        }

        void ToolPop(Form f)
        {
            try
            {
                if (!toolStack.Contains(f)) return;
                toolStack.Remove(f);
                try { if (f.Parent != null) f.Parent.Controls.Remove(f); } catch (Exception dgRm) { Diag.Swallow("MainForm.ToolShell.cs:rm", dgRm); }
                if (toolStack.Count > 0)
                {
                    Form prev = toolStack[toolStack.Count - 1];
                    toolCurrent = prev;
                    if (prev is IToolPage) PlaceToolAsPage(prev);
                    else
                    {
                        ShowToolChrome(true);
                        LayoutToolInBody(prev);
                    }
                    prev.Visible = true;
                    prev.BringToFront();
                    try { toolBody.Invalidate(); } catch (Exception dgInv) { Diag.Swallow("MainForm.ToolShell.cs:inv", dgInv); }
                    LayoutToolBar();
                    RebuildToolCrumb();
                    SetToolTitle(prev.Text);
                    return;
                }
                ToolRestore();
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:pop", ex); }
        }

        void ToolRestore()
        {
            try
            {
                if (toolShell != null) toolShell.Visible = false;
                ShowToolChrome(true);
                if (toolCrumb != null) { toolCrumb.Visible = false; toolCrumb.Controls.Clear(); }
                if (toolPrevPage != null)
                {
                    toolPrevPage.Visible = true;
                    toolPrevPage.BringToFront();
                    try { SyncHeader(toolPrevPage); } catch (Exception dgHd) { Diag.Swallow("MainForm.ToolShell.cs:hd", dgHd); }
                }
                toolPrevPage = null;
                toolCurrent = null;
                Sfx.Switch();
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:restore", ex); }
        }

        // 侧栏换页/切工具时，把坞收掉，避免残留在最上层
        void ToolShellDismissForPage()
        {
            try
            {
                if (toolStack.Count == 0 && (toolShell == null || !toolShell.Visible)) return;
                for (int i = toolStack.Count - 1; i >= 0; i--)
                    try { toolStack[i].Close(); } catch (Exception dgC) { Diag.Swallow("MainForm.ToolShell.cs:cli", dgC); }
                toolStack.Clear();
                toolPrevPage = null;
                if (toolShell != null) toolShell.Visible = false;
                if (toolCrumb != null) { toolCrumb.Visible = false; toolCrumb.Controls.Clear(); }
            }
            catch (Exception ex) { Diag.Swallow("MainForm.ToolShell.cs:dismiss", ex); }
        }
    }
}
