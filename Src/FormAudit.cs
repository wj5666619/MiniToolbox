using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.16：独立窗体/弹窗的通用几何审计入口。
    // 只实例化“无参构造”的 Form，避免为了审计强行喂业务参数；
    // 结果写到 _formaudit.txt，并在控制台/日志里报告覆盖率。
    static class FormAudit
    {
        public static string RunAll(MainForm host)
        {
            StringBuilder r = new StringBuilder();
            Assembly asm = Assembly.GetExecutingAssembly();
            Type[] ts;
            try { ts = asm.GetTypes(); }
            catch (Exception ex) { return "EX GetTypes " + ex.Message; }

            int forms = 0, audited = 0, skipped = 0, controls = 0, overflow = 0, clipped = 0, lowContrast = 0;
            r.AppendLine("== 当前构建独立窗体审计 ==");
            foreach (Type t in ts)
            {
                if (t == null || !typeof(Form).IsAssignableFrom(t) || t.IsAbstract) continue;
                if (t == typeof(MainForm) || t == typeof(SplashForm)) continue;
                forms++;
                Form f = null;
                try
                {
                    f = Create(t, host);
                    if (f == null) { skipped++; r.AppendLine("SKIP " + t.Name + " (unsupported ctor)"); continue; }
                    f.ShowInTaskbar = false;
                    f.StartPosition = FormStartPosition.Manual;
                    f.Location = new Point(-4000, -4000);
                    f.Opacity = 0.01;
                    f.Show();
                    Application.DoEvents();
                    f.PerformLayout();
                    Application.DoEvents();

                    int c0 = 0, o0 = 0, cl0 = 0, lc0 = 0;
                    Audit(f, ref c0, ref o0, ref cl0, ref lc0, r, t.Name);
                    controls += c0; overflow += o0; clipped += cl0; lowContrast += lc0;
                    audited++;
                    r.AppendLine("FORM " + t.Name + " ctrl=" + c0 + " ovf=" + o0 + " clip=" + cl0 + " lowcontrast=" + lc0
                        + " size=" + f.ClientSize.Width + "x" + f.ClientSize.Height);
                }
                catch (Exception ex)
                {
                    skipped++;
                    r.AppendLine("SKIP " + t.Name + " " + ex.Message);
                }
                finally
                {
                    try { if (f != null) { f.Close(); f.Dispose(); } } catch (Exception dg) { Diag.Swallow("FormAudit.cs:close", dg); }
                }
            }
            r.AppendLine("TOTAL forms=" + forms + " audited=" + audited + " skipped=" + skipped
                + " ctrl=" + controls + " ovf=" + overflow + " clip=" + clipped + " lowcontrast=" + lowContrast);
            return r.ToString();
        }

        // 为“有参构造”的窗体提供最小可用参数：只做几何/字体审计，不启动真实业务。
        static Form Create(Type t, MainForm host)
        {
            ConstructorInfo[] cs = t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Array.Sort(cs, delegate (ConstructorInfo a, ConstructorInfo b) { return a.GetParameters().Length.CompareTo(b.GetParameters().Length); });
            foreach (ConstructorInfo c in cs)
            {
                ParameterInfo[] ps = c.GetParameters();
                object[] args = new object[ps.Length];
                bool ok = true;
                for (int i = 0; i < ps.Length; i++)
                {
                    object v;
                    if (!TryArg(ps[i].ParameterType, host, out v)) { ok = false; break; }
                    args[i] = v;
                }
                if (!ok) continue;
                try { return (Form)c.Invoke(args); }
                catch (Exception dg) { Diag.Swallow("FormAudit.cs:ctor", dg); }
            }
            return null;
        }

        static bool TryArg(Type t, MainForm host, out object v)
        {
            v = null;
            if (t == typeof(MainForm)) { v = host; return host != null; }
            if (t == typeof(bool)) { v = false; return true; }
            if (t == typeof(string)) { v = AppDomain.CurrentDomain.BaseDirectory; return true; }
            if (t == typeof(int)) { v = 0; return true; }
            if (t == typeof(Action)) { v = new Action(delegate { }); return true; }
            if (t == typeof(Func<string, bool>)) { v = new Func<string, bool>(delegate (string s) { return false; }); return true; }
            if (t == typeof(Func<DateTime, DateTime>)) { v = new Func<DateTime, DateTime>(delegate (DateTime d) { return d; }); return true; }
            if (t == typeof(Func<string[]>)) { v = new Func<string[]>(delegate { return new string[0]; }); return true; }
            if (t == typeof(List<PaletteItem>)) { v = new List<PaletteItem>(); return true; }
            if (t == typeof(PwdEntry)) { v = new PwdEntry(); return true; }
            if (t == typeof(ReminderItem)) { v = new ReminderItem(); return true; }
            if (t == typeof(StickyCore.Note)) { v = new StickyCore.Note(); return true; }
            if (t == typeof(Exception)) { v = new Exception("form-audit"); return true; }
            if (t == typeof(Bitmap)) { v = new Bitmap(1, 1); return true; }
            return false;
        }


        static void Audit(Control parent, ref int ctrl, ref int ovf, ref int clip, ref int lowContrast, StringBuilder r, string formName)
        {
            if (parent == null) return;
            foreach (Control c in parent.Controls)
            {
                if (c == null || !c.Visible) continue;
                ctrl++;
                int pw = parent.ClientSize.Width, ph = parent.ClientSize.Height;
                bool tinyForm = parent is Form && (pw < 260 || ph < 180);
                // v20：AutoScroll 容器里的越界控件是“可滚动内容”，不是布局溢出。
                // 以前 EnhanceHubForm 的 21 张卡片全被记成 OVF，把真 Bug 淹没在误报里。
                ScrollableControl sc = parent as ScrollableControl;
                bool scrollable = sc != null && sc.AutoScroll;
                if (!tinyForm && !scrollable && pw > 0 && ph > 0 && c.Dock == DockStyle.None && (c.Right > pw + 2 || c.Bottom > ph + 2))
                {
                    ovf++;
                    r.AppendLine("  OVF " + formName + " /" + c.GetType().Name + " " + c.Name + " " + c.Bounds + " parent=" + pw + "x" + ph);
                }
                bool textCtl = c is Label || c is Button || c is TextBox || c is ComboBox || c is CheckBox || c is RadioButton;
                if (textCtl && !string.IsNullOrEmpty(c.Text) && c.Text.Trim().Length > 1 && c.Width > 0 && c.Height > 0 && (c.Width < 20 || c.Height < 12))
                {
                    clip++;
                    r.AppendLine("  CLP " + formName + " /" + c.GetType().Name + " " + c.Name + " " + c.Bounds);
                }
                Label la = c as Label;
                if (la != null && !string.IsNullOrEmpty(la.Text) && la.ForeColor.A > 0)
                {
                    Color bg = UiKit.BackBehind(la);
                    double ratio = Contrast(la.ForeColor, bg);
                    if (ratio < 3.0 && la.Text.Trim().Length > 0)
                    {
                        lowContrast++;
                        r.AppendLine("  LCT " + formName + " /" + la.Name + " “" + la.Text.Replace("\n", " ") + "” " + ratio.ToString("0.0"));
                    }
                }
                if (c.Controls.Count > 0) Audit(c, ref ctrl, ref ovf, ref clip, ref lowContrast, r, formName);
            }
        }

        static double Contrast(Color a, Color b)
        {
            double l1 = Lum(a), l2 = Lum(b);
            double hi = Math.Max(l1, l2), lo = Math.Min(l1, l2);
            return (hi + 0.05) / (lo + 0.05);
        }

        static double Lum(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            r = r <= 0.03928 ? r / 12.92 : Math.Pow((r + 0.055) / 1.055, 2.4);
            g = g <= 0.03928 ? g / 12.92 : Math.Pow((g + 0.055) / 1.055, 2.4);
            b = b <= 0.03928 ? b / 12.92 : Math.Pow((b + 0.055) / 1.055, 2.4);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }
    }
}


