using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    class SearchHit
    {
        public string Path = "";
        public int Line;
        public string Text = "";
    }

    static class SearchCore
    {
        public static List<SearchHit> Find(string folder, string pattern, string glob, bool ignoreCase, bool hidden,
            int limit, Func<bool> cancel, out int exitCode, out string err, out string rawTail)
        {
            exitCode = -1;
            err = "";
            rawTail = "";
            List<SearchHit> hits = new List<SearchHit>();
            string rg = EnhanceRuntime.Rg();
            if (rg.Length == 0) { err = "未安装 ripgrep"; return hits; }
            StringBuilder a = new StringBuilder();
            a.Append("--json --line-number --no-heading --max-count 20 --max-filesize 20M --max-columns 300 --max-columns-preview");
            if (ignoreCase) a.Append(" -i");
            if (hidden) a.Append(" --hidden");
            if (glob != null && glob.Trim().Length > 0) a.Append(" -g ").Append(Quote(glob.Trim()));
            a.Append(" ").Append(Quote(pattern)).Append(" ").Append(Quote(folder));
            string output = EnhanceRuntime.Run(rg, a.ToString(), 90000, out exitCode);
            rawTail = EnhanceRuntime.Tail(output, 1200);
            if (output.Length == 0) return hits;
            JavaScriptSerializer js = new JavaScriptSerializer();
            StringReader sr = new StringReader(output);
            string line;
            int bad = 0;
            string lastBad = "";
            while ((line = sr.ReadLine()) != null)
            {
                if (cancel != null && cancel()) break;
                if (line.IndexOf("\"type\":\"match\"", StringComparison.Ordinal) < 0) continue;
                try
                {
                    Dictionary<string, object> root = js.DeserializeObject(line) as Dictionary<string, object>;
                    if (root == null) continue;
                    Dictionary<string, object> data = root["data"] as Dictionary<string, object>;
                    if (data == null) continue;
                    Dictionary<string, object> path = data["path"] as Dictionary<string, object>;
                    Dictionary<string, object> lines = data["lines"] as Dictionary<string, object>;
                    if (path == null || lines == null) continue;
                    SearchHit h = new SearchHit();
                    h.Path = Convert.ToString(path["text"]);
                    h.Line = Convert.ToInt32(data["line_number"]);
                    h.Text = Convert.ToString(lines["text"]).TrimEnd('\r', '\n');
                    hits.Add(h);
                    if (hits.Count >= limit) break;
                }
                catch (Exception ex) { bad++; lastBad = ex.GetType().Name + ": " + ex.Message; }
            }
            if (exitCode == 2 && hits.Count == 0) err = rawTail.Length > 0 ? rawTail : "ripgrep 返回错误";
            else if (bad > 0 && hits.Count == 0) err = "结果解析失败：" + lastBad;
            return hits;
        }

        static string Quote(string s)
        {
            return "\"" + s.Replace("\"", "\\\"") + "\"";
        }
    }

    class SearchForm : Form
    {
        TextBox folder;
        TextBox pattern;
        TextBox glob;
        CheckBox ignore;
        CheckBox hidden;
        ListView list;
        Label status;
        volatile bool busy;
        volatile bool cancel;
        int limit = 2000;

        public SearchForm()
        {
            Text = "全文搜索 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1040, 720);
            MinimumSize = new Size(1040, 720);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "全文搜索", "ripgrep 按内容检索目录，支持正则、glob 过滤、上下文行与最大文件大小；结果双击用默认程序打开");

            folder = EnhanceUi.Box(24, 92, 700, 28);
            folder.Text = "";
            Ui2.Cue(folder, "选择要搜索的文件夹");
            Controls.Add(folder);

            Button pick = EnhanceUi.Btn("选择文件夹", EnhanceUi.BLUE, 732, 90, 108, 32);
            pick.Click += delegate
            {
                string p = EnhanceUi.PickFolder(this, "选择要搜索的文件夹");
                if (p.Length == 0) return;
                folder.Text = p;
                folder.ForeColor = EnhanceUi.TEXT;
            };
            Controls.Add(pick);

            Label lp = EnhanceUi.Note("搜索内容", 24, 136, 60, 20);
            Controls.Add(lp);
            pattern = EnhanceUi.Box(92, 128, 480, 28);
            pattern.Text = "";
            Ui2.Cue(pattern, "输入关键词或正则");
            Controls.Add(pattern);

            ignore = new CheckBox();
            ignore.Text = "忽略大小写";
            ignore.ForeColor = EnhanceUi.SUB;
            ignore.BackColor = EnhanceUi.BG;
            ignore.Checked = true;
            ignore.Location = new Point(572, 132);
            ignore.Size = new Size(100, 24);
            Controls.Add(ignore);

            hidden = new CheckBox();
            hidden.Text = "含隐藏文件";
            hidden.ForeColor = EnhanceUi.SUB;
            hidden.BackColor = EnhanceUi.BG;
            hidden.Location = new Point(676, 132);
            hidden.Size = new Size(100, 24);
            Controls.Add(hidden);

            Button search = EnhanceUi.Btn("搜索", EnhanceUi.CYAN, 780, 126, 96, 34);
            search.Click += delegate { StartSearch(); };
            Controls.Add(search);

            Button stop = EnhanceUi.Btn("停止", UiKit.A(71, 85, 105), 884, 126, 80, 34);
            stop.Click += delegate { cancel = true; status.Text = "正在停止…"; };
            Controls.Add(stop);

            Label lg = EnhanceUi.Note("文件过滤", 24, 176, 60, 20);
            Controls.Add(lg);
            glob = EnhanceUi.Box(92, 168, 480, 28);
            glob.Text = "";
            Ui2.Cue(glob, "可选 glob，如 *.cs 或 !*.min.js");
            Controls.Add(glob);

            Button dl = EnhanceUi.Btn("下载 ripgrep", UiKit.A(71, 85, 105), 580, 166, 120, 32);
            dl.Click += delegate { DownloadRg(); };
            Controls.Add(dl);

            Button open = EnhanceUi.Btn("打开文件", UiKit.A(71, 85, 105), 708, 166, 88, 32);
            open.Click += delegate { OpenSelected(); };
            Controls.Add(open);

            Button copy = EnhanceUi.Btn("复制位置", UiKit.A(71, 85, 105), 802, 166, 88, 32);
            copy.Click += delegate { CopySelected(); };
            Controls.Add(copy);

            list = new ListView();
            list.Location = new Point(24, 212);
            list.Size = new Size(992, 430);
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = false;
            list.BackColor = EnhanceUi.INPUT;
            list.ForeColor = EnhanceUi.TEXT;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Font = new Font("Microsoft YaHei UI", 9F);
            list.Columns.Add("文件", 210);
            list.Columns.Add("行", 55);
            list.Columns.Add("内容", 500);
            list.Columns.Add("目录", 227);
            list.DoubleClick += delegate { OpenSelected(); };
            Controls.Add(list);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 660);
            status.Size = new Size(800, 20);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 920, 654, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "搜索中，先停止"; };
            Controls.Add(close);
        }

        void StartSearch()
        {
            if (busy) return;
            string dir = folder.Text.Trim();
            string pat = pattern.Text.Trim();
            if (!Directory.Exists(dir)) { status.ForeColor = EnhanceUi.WARN; status.Text = "先选择文件夹"; return; }
            if (pat.Length == 0) { status.ForeColor = EnhanceUi.WARN; status.Text = "输入搜索内容"; return; }
            if (EnhanceRuntime.Rg().Length == 0)
            {
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "未安装 ripgrep；先点「下载 ripgrep」";
                return;
            }
            busy = true;
            cancel = false;
            list.Items.Clear();
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "搜索中…";
            string g = glob.Text.Trim();
            bool ic = ignore.Checked;
            bool hd = hidden.Checked;
            Thread t = new Thread(delegate ()
            {
                int code = -1;
                string err = "";
                string tail = "";
                List<SearchHit> hits = SearchCore.Find(dir, pat, g, ic, hd, limit,
                    delegate { return cancel; }, out code, out err, out tail);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        foreach (SearchHit h in hits)
                        {
                            ListViewItem it = new ListViewItem(Path.GetFileName(h.Path));
                            it.SubItems.Add(h.Line.ToString());
                            it.SubItems.Add(h.Text.Length > 300 ? h.Text.Substring(0, 300) + "…" : h.Text);
                            it.SubItems.Add(Path.GetDirectoryName(h.Path));
                            it.Tag = h;
                            list.Items.Add(it);
                        }
                        if (cancel)
                        {
                            status.ForeColor = EnhanceUi.SUB;
                            status.Text = "已停止，保留 " + hits.Count + " 条结果";
                        }
                        else if (hits.Count > 0)
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "找到 " + hits.Count + " 条匹配" + (hits.Count >= limit ? "（达到上限，仅显示前 " + limit + " 条）" : "");
                        }
                        else
                        {
                            status.ForeColor = err.Length > 0 ? EnhanceUi.RED : EnhanceUi.GREEN;
                            status.Text = err.Length > 0 ? err : "没有匹配（ripgrep 退出码 " + code + "）";
                        }
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void DownloadRg()
        {
            if (busy) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 ripgrep…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadRipgrep(delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            status.Text = "下载 ripgrep " + EnhanceRuntime.Human(got) + " / " + EnhanceRuntime.Human(total);
                        });
                    }
                    catch { }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        status.ForeColor = ok ? EnhanceUi.GREEN : EnhanceUi.RED;
                        status.Text = ok ? "ripgrep 已就绪：" + EnhanceRuntime.Rg() : err;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        SearchHit Selected()
        {
            if (list.SelectedItems.Count == 0) return null;
            return list.SelectedItems[0].Tag as SearchHit;
        }

        void OpenSelected()
        {
            SearchHit h = Selected();
            if (h == null) { status.Text = "先选一条结果"; return; }
            EnhanceRuntime.OpenPath(h.Path);
        }

        void CopySelected()
        {
            SearchHit h = Selected();
            if (h == null) { status.Text = "先选一条结果"; return; }
            try
            {
                Clipboard.SetText(h.Path + ":" + h.Line + "  " + h.Text);
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "已复制 路径:行";
            }
            catch { status.Text = "复制失败"; }
        }
    }
}
