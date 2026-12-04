using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 文本/目录对比：只读、原生，不调用 WinMerge。</summary>
    static class DiffCore
    {
        public class Line
        {
            public char Kind;   // ' ' 相同, '-' 仅左, '+' 仅右
            public string Text = "";
            public int LeftNo;
            public int RightNo;
        }

        public class Pair
        {
            public string Status = "";
            public string Rel = "";
            public string Left = "";
            public string Right = "";
            public string Note = "";
        }

        static bool Eq(string a, string b, bool ignoreWs, bool ignoreCase)
        {
            if (ignoreCase) { a = a.ToLowerInvariant(); b = b.ToLowerInvariant(); }
            if (ignoreWs)
            {
                a = Regex.Replace(a, "\\s+", " ").Trim();
                b = Regex.Replace(b, "\\s+", " ").Trim();
            }
            return string.Equals(a, b, StringComparison.Ordinal);
        }

        public static List<Line> CompareLines(string[] a, string[] b, bool ignoreWs, bool ignoreCase)
        {
            List<Line> res = new List<Line>();
            if (a == null) a = new string[0];
            if (b == null) b = new string[0];
            int n = a.Length, m = b.Length;
            if (n == 0 || m == 0 || (long)n * m > 4000000L)
            {
                // 超大文本不建二维表：保留相同前后缀，中间整体标为差异，避免内存失控。
                int p = 0;
                while (p < n && p < m && Eq(a[p], b[p], ignoreWs, ignoreCase)) p++;
                for (int ii = 0; ii < p; ii++) res.Add(new Line { Kind = ' ', Text = a[ii], LeftNo = ii + 1, RightNo = ii + 1 });
                int sa = n, sb = m;
                while (sa > p && sb > p && Eq(a[sa - 1], b[sb - 1], ignoreWs, ignoreCase)) { sa--; sb--; }
                for (int ii = p; ii < sa; ii++) res.Add(new Line { Kind = '-', Text = a[ii], LeftNo = ii + 1, RightNo = 0 });
                for (int jj = p; jj < sb; jj++) res.Add(new Line { Kind = '+', Text = b[jj], LeftNo = 0, RightNo = jj + 1 });
                for (int ii = sa; ii < n; ii++) res.Add(new Line { Kind = ' ', Text = a[ii], LeftNo = ii + 1, RightNo = sb + (ii - sa) + 1 });
                return res;
            }

            int[,] l = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    l[i, j] = Eq(a[i], b[j], ignoreWs, ignoreCase) ? l[i + 1, j + 1] + 1 : Math.Max(l[i + 1, j], l[i, j + 1]);

            int x = 0, y = 0;
            while (x < n && y < m)
            {
                if (Eq(a[x], b[y], ignoreWs, ignoreCase))
                {
                    res.Add(new Line { Kind = ' ', Text = a[x], LeftNo = x + 1, RightNo = y + 1 });
                    x++; y++;
                }
                else if (l[x + 1, y] >= l[x, y + 1])
                {
                    res.Add(new Line { Kind = '-', Text = a[x], LeftNo = x + 1, RightNo = 0 });
                    x++;
                }
                else
                {
                    res.Add(new Line { Kind = '+', Text = b[y], LeftNo = 0, RightNo = y + 1 });
                    y++;
                }
            }
            while (x < n) { res.Add(new Line { Kind = '-', Text = a[x], LeftNo = x + 1, RightNo = 0 }); x++; }
            while (y < m) { res.Add(new Line { Kind = '+', Text = b[y], LeftNo = 0, RightNo = y + 1 }); y++; }
            return res;
        }

        public static bool LooksText(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (fi.Length > 12L * 1024 * 1024) return false;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                string[] ok = new string[] { ".txt", ".md", ".json", ".xml", ".yml", ".yaml", ".ini", ".cfg", ".conf", ".log", ".csv", ".tsv", ".cs", ".js", ".ts", ".jsx", ".tsx", ".py", ".java", ".go", ".rs", ".c", ".h", ".cpp", ".hpp", ".sql", ".html", ".htm", ".css", ".ps1", ".bat", ".cmd", ".sh" };
                for (int k = 0; k < ok.Length; k++) if (ext == ok[k]) return true;
                byte[] buf = new byte[4096];
                int len;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    len = fs.Read(buf, 0, buf.Length);
                for (int k = 0; k < len; k++) if (buf[k] == 0) return false;
                return true;
            }
            catch { return false; }
        }

        public static string ReadText(string path)
        {
            using (StreamReader sr = new StreamReader(path, Encoding.Default, true))
                return sr.ReadToEnd();
        }

        public static string Sha256(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] buf = new byte[81920];
                int len;
                while ((len = fs.Read(buf, 0, buf.Length)) > 0) sha.TransformBlock(buf, 0, len, null, 0);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < sha.Hash.Length; i++) sb.Append(sha.Hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string Rel(string root, string full)
        {
            try
            {
                string r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string f = Path.GetFullPath(full);
                if (f.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return f.Substring(r.Length + 1);
                return f;
            }
            catch { return full; }
        }

        static void Walk(string root, string dir, List<string> files, List<string> errors)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir)) files.Add(f);
                foreach (string d in Directory.GetDirectories(dir))
                {
                    try
                    {
                        FileAttributes at = File.GetAttributes(d);
                        if ((at & FileAttributes.ReparsePoint) != 0) continue;
                        Walk(root, d, files, errors);
                    }
                    catch (Exception ex) { errors.Add(d + "：" + ex.Message); }
                }
            }
            catch (Exception ex) { errors.Add(dir + "：" + ex.Message); }
        }

        public static List<Pair> CompareFolders(string left, string right, out List<string> errors)
        {
            errors = new List<string>();
            List<string> lf = new List<string>(), rf = new List<string>();
            Walk(left, left, lf, errors);
            Walk(right, right, rf, errors);
            Dictionary<string, string> lm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> rm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lf.Count; i++) lm[Rel(left, lf[i])] = lf[i];
            for (int i = 0; i < rf.Count; i++) rm[Rel(right, rf[i])] = rf[i];
            List<string> keys = new List<string>();
            foreach (string k in lm.Keys) keys.Add(k);
            foreach (string k in rm.Keys) if (!lm.ContainsKey(k)) keys.Add(k);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            List<Pair> res = new List<Pair>();
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                Pair p = new Pair(); p.Rel = k;
                string a, b;
                lm.TryGetValue(k, out a); rm.TryGetValue(k, out b);
                p.Left = a ?? ""; p.Right = b ?? "";
                if (a == null) { p.Status = "仅右侧"; p.Note = "右侧多出"; }
                else if (b == null) { p.Status = "仅左侧"; p.Note = "左侧多出"; }
                else
                {
                    try
                    {
                        long la = new FileInfo(a).Length, lb = new FileInfo(b).Length;
                        if (la != lb) { p.Status = "大小不同"; p.Note = la + " / " + lb + " 字节"; }
                        else
                        {
                            string ha = Sha256(a), hb = Sha256(b);
                            if (ha != hb) { p.Status = "内容不同"; p.Note = "哈希不一致"; }
                            else { p.Status = "相同"; p.Note = "内容一致"; }
                        }
                    }
                    catch (Exception ex) { p.Status = "无法读取"; p.Note = ex.Message; }
                }
                res.Add(p);
            }
            return res;
        }

        public static string SelfTest()
        {
            string[] a = new string[] { "alpha", "beta", "gamma" };
            string[] b = new string[] { "alpha", "x", "gamma" };
            List<Line> d = CompareLines(a, b, false, false);
            int del = 0, ins = 0;
            for (int i = 0; i < d.Count; i++) { if (d[i].Kind == '-') del++; if (d[i].Kind == '+') ins++; }
            if (del != 1 || ins != 1) return "diff_fail del=" + del + " ins=" + ins;
            List<Line> w = CompareLines(new string[] { "a b" }, new string[] { "a   b" }, true, false);
            if (w.Count != 1 || w[0].Kind != ' ') return "diff_ws_fail";
            return "diff_ok lines=" + d.Count;
        }
    }

    class DiffForm : Form
    {
        TextBox leftBox, rightBox;
        ListView list;
        RichTextBox detail;
        Label status, mode;
        CheckBox ignoreWs, ignoreCase;
        List<DiffCore.Pair> data = new List<DiffCore.Pair>();

        public DiffForm()
        {
            Text = "文本 / 文件夹对比 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 700);
            MinimumSize = new Size(1000, 700);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "文本 / 文件夹对比", "只读比较两个文件或两个目录；忽略空白/大小写可选；不自动覆盖任何文件");

            Label l1 = EnhanceUi.Note("左侧", 24, 92, 80, 20); Controls.Add(l1);
            leftBox = ToolUi.Field(this, 24, 114, 600, 34, "选择左侧文件或文件夹");
            Button b1 = EnhanceUi.Btn("文件", UiKit.A(71, 85, 105), 634, 114, 76, 34);
            b1.Click += delegate { PickFile(leftBox); };
            Controls.Add(b1);
            Button b1d = EnhanceUi.Btn("目录", UiKit.A(71, 85, 105), 714, 114, 76, 34);
            b1d.Click += delegate { PickFolder(leftBox); };
            Controls.Add(b1d);

            Label l2 = EnhanceUi.Note("右侧", 24, 154, 80, 20); Controls.Add(l2);
            rightBox = ToolUi.Field(this, 24, 176, 600, 34, "选择右侧文件或文件夹");
            Button b2 = EnhanceUi.Btn("文件", UiKit.A(71, 85, 105), 634, 176, 76, 34);
            b2.Click += delegate { PickFile(rightBox); };
            Controls.Add(b2);
            Button b2d = EnhanceUi.Btn("目录", UiKit.A(71, 85, 105), 714, 176, 76, 34);
            b2d.Click += delegate { PickFolder(rightBox); };
            Controls.Add(b2d);

            Button swap = EnhanceUi.Btn("交换", UiKit.A(51, 65, 85), 800, 114, 76, 34);
            swap.Click += delegate { string t = leftBox.Text; leftBox.Text = rightBox.Text; rightBox.Text = t; };
            Controls.Add(swap);

            ignoreWs = new CheckBox();
            ignoreWs.Text = "忽略空白差异";
            ignoreWs.ForeColor = EnhanceUi.SUB;
            ignoreWs.BackColor = EnhanceUi.BG;
            ignoreWs.Location = new Point(24, 222);
            ignoreWs.Size = new Size(130, 22);
            Controls.Add(ignoreWs);

            ignoreCase = new CheckBox();
            ignoreCase.Text = "忽略大小写";
            ignoreCase.ForeColor = EnhanceUi.SUB;
            ignoreCase.BackColor = EnhanceUi.BG;
            ignoreCase.Location = new Point(160, 222);
            ignoreCase.Size = new Size(120, 22);
            Controls.Add(ignoreCase);

            mode = EnhanceUi.Note("自动识别：两个文件 / 两个文件夹", 300, 224, 360, 20);
            mode.ForeColor = EnhanceUi.SUB;
            Controls.Add(mode);

            Button run = EnhanceUi.Btn("开始对比", EnhanceUi.CYAN, 786, 216, 112, 34);
            run.Click += delegate { Run(); };
            Controls.Add(run);

            Button open = EnhanceUi.Btn("打开位置", UiKit.A(51, 65, 85), 906, 216, 76, 34);
            open.Click += delegate { OpenSelected(); };
            Controls.Add(open);

            list = EnhanceUi.List(new string[] { "状态", "相对路径", "说明" }, new int[] { 90, 560, 260 }, 24, 260, 958, 210);
            list.DoubleClick += delegate { OpenSelected(); };
            list.SelectedIndexChanged += delegate { ShowDetail(); };
            Controls.Add(list);

            detail = new RichTextBox();
            detail.BackColor = EnhanceUi.INPUT;
            detail.ForeColor = EnhanceUi.TEXT;
            detail.BorderStyle = BorderStyle.FixedSingle;
            detail.ReadOnly = true;
            detail.WordWrap = false;
            detail.Font = new Font("Consolas", 9F);
            detail.Location = new Point(24, 478);
            detail.Size = new Size(958, 176);
            Controls.Add(detail);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 666);
        }

        void PickFile(TextBox box)
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = "选择文件";
                if (od.ShowDialog(this) == DialogResult.OK) box.Text = od.FileName;
            }
        }

        void PickFolder(TextBox box)
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                fd.Description = "选择文件夹";
                if (fd.ShowDialog(this) == DialogResult.OK) box.Text = fd.SelectedPath;
            }
        }

        void Run()
        {
            string l = leftBox.Text.Trim(), r = rightBox.Text.Trim();
            if (l.Length == 0 || r.Length == 0) { status.Text = "请先选择左右两侧。"; return; }
            bool ld = Directory.Exists(l), rd = Directory.Exists(r);
            bool lf = File.Exists(l), rf = File.Exists(r);
            if (!(ld || lf) || !(rd || rf)) { status.Text = "路径不存在。"; return; }
            if (ld != rd || lf != rf) { status.Text = "两侧类型不同：必须同为文件或同为文件夹。"; return; }
            list.Items.Clear(); detail.Clear(); data.Clear();
            if (ld)
            {
                mode.Text = "文件夹递归对比";
                List<string> errors;
                data = DiffCore.CompareFolders(l, r, out errors);
                int same = 0, diff = 0;
                for (int i = 0; i < data.Count; i++)
                {
                    DiffCore.Pair p = data[i];
                    ListViewItem it = new ListViewItem(new string[] { p.Status, p.Rel, p.Note });
                    if (p.Status == "相同") { it.ForeColor = EnhanceUi.SUB; same++; }
                    else if (p.Status.StartsWith("仅")) it.ForeColor = EnhanceUi.WARN;
                    else { it.ForeColor = EnhanceUi.RED; diff++; }
                    list.Items.Add(it);
                }
                status.Text = "文件 " + data.Count + " 个：相同 " + same + "，差异 " + diff + "，错误 " + errors.Count;
            }
            else
            {
                mode.Text = "单文件对比";
                try
                {
                    if (DiffCore.LooksText(l) && DiffCore.LooksText(r))
                    {
                        string[] a = DiffCore.ReadText(l).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                        string[] b = DiffCore.ReadText(r).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                        List<DiffCore.Line> d = DiffCore.CompareLines(a, b, ignoreWs.Checked, ignoreCase.Checked);
                        int del = 0, ins = 0;
                        for (int i = 0; i < d.Count; i++)
                        {
                            DiffCore.Line ln = d[i];
                            if (ln.Kind == '-') del++;
                            if (ln.Kind == '+') ins++;
                            string prefix = ln.Kind == '+' ? "+" : ln.Kind == '-' ? "-" : " ";
                            string row = prefix + " " + ln.Text;
                            if (ln.Kind == '+') AddLine(row, EnhanceUi.GREEN);
                            else if (ln.Kind == '-') AddLine(row, EnhanceUi.RED);
                            else AddLine(row, EnhanceUi.TEXT);
                        }
                        DiffCore.Pair p = new DiffCore.Pair { Status = del + ins == 0 ? "相同" : "内容不同", Rel = Path.GetFileName(l), Left = l, Right = r, Note = "删 " + del + " / 增 " + ins };
                        data.Add(p);
                        list.Items.Add(new ListViewItem(new string[] { p.Status, p.Rel, p.Note }));
                        status.Text = "文本对比完成：删 " + del + "，增 " + ins;
                    }
                    else
                    {
                        string ha = DiffCore.Sha256(l), hb = DiffCore.Sha256(r);
                        DiffCore.Pair p = new DiffCore.Pair { Status = ha == hb ? "相同" : "内容不同", Rel = Path.GetFileName(l), Left = l, Right = r, Note = ha == hb ? "哈希一致" : "二进制哈希不一致" };
                        data.Add(p);
                        list.Items.Add(new ListViewItem(new string[] { p.Status, p.Rel, p.Note }));
                        detail.Text = "二进制文件，不展开行级差异。\r\n左侧 SHA256：" + ha + "\r\n右侧 SHA256：" + hb;
                        status.Text = p.Status;
                    }
                }
                catch (Exception ex) { status.Text = "对比失败：" + ex.Message; }
            }
        }

        void AddLine(string s, Color c)
        {
            detail.SelectionStart = detail.TextLength;
            detail.SelectionLength = 0;
            detail.SelectionColor = c;
            detail.AppendText(s + "\n");
            detail.SelectionColor = EnhanceUi.TEXT;
        }

        void ShowDetail()
        {
            if (list.SelectedIndices.Count == 0) return;
            int idx = list.SelectedIndices[0];
            if (idx < 0 || idx >= data.Count) return;
            DiffCore.Pair p = data[idx];
            detail.Clear();
            if (p.Left.Length == 0 || p.Right.Length == 0) { detail.Text = p.Rel + "\r\n" + p.Status; return; }
            if (!File.Exists(p.Left) || !File.Exists(p.Right)) { detail.Text = p.Left + "\r\n" + p.Right; return; }
            if (!DiffCore.LooksText(p.Left) || !DiffCore.LooksText(p.Right)) { detail.Text = "二进制文件。\r\n" + p.Left + "\r\n" + p.Right; return; }
            try
            {
                string[] a = DiffCore.ReadText(p.Left).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                string[] b = DiffCore.ReadText(p.Right).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                List<DiffCore.Line> d = DiffCore.CompareLines(a, b, ignoreWs.Checked, ignoreCase.Checked);
                int shown = 0;
                for (int i = 0; i < d.Count && shown < 3000; i++, shown++)
                {
                    DiffCore.Line ln = d[i];
                    string prefix = ln.Kind == '+' ? "+" : ln.Kind == '-' ? "-" : " ";
                    string row = prefix + " " + ln.Text;
                    if (ln.Kind == '+') AddLine(row, EnhanceUi.GREEN);
                    else if (ln.Kind == '-') AddLine(row, EnhanceUi.RED);
                    else AddLine(row, EnhanceUi.TEXT);
                }
                if (d.Count > shown) AddLine("… 仅显示前 " + shown + " 行", EnhanceUi.SUB);
            }
            catch (Exception ex) { detail.Text = ex.Message; }
        }

        void OpenSelected()
        {
            if (list.SelectedIndices.Count == 0) return;
            int idx = list.SelectedIndices[0];
            if (idx < 0 || idx >= data.Count) return;
            DiffCore.Pair p = data[idx];
            string path = p.Left.Length > 0 ? p.Left : p.Right;
            try { if (path.Length > 0) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\""); }
            catch (Exception ex) { status.Text = "打开失败：" + ex.Message; }
        }
    }
}
