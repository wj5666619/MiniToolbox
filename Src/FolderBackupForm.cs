using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.35.3 文件夹单向备份：先试运行，覆盖前保留旧版本，不做双向同步。</summary>
    static class FolderBackupCore
    {
        public class PlanItem
        {
            public string Kind;
            public string Rel;
            public string Source;
            public string Target;
            public long Size;
        }

        public class Summary
        {
            public int NewCount;
            public int ChangedCount;
            public int SameCount;
            public int ExtraCount;
            public long NewBytes;
            public long ChangedBytes;
        }

        public static List<PlanItem> Plan(string src, string dst, bool moveExtras, out Summary summary)
        {
            summary = new Summary();
            List<PlanItem> list = new List<PlanItem>();
            src = Path.GetFullPath(src).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            dst = Path.GetFullPath(dst).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!Directory.Exists(src)) throw new Exception("源文件夹不存在。");
            if (src.Equals(dst, StringComparison.OrdinalIgnoreCase)) throw new Exception("源和目标不能是同一个文件夹。");
            if (dst.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new Exception("目标不能放在源文件夹里面，否则会递归。");

            List<string> files = EnumerateFiles(src);
            for (int i = 0; i < files.Count; i++)
            {
                string full = files[i];
                string rel = full.Substring(src.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string target = Path.Combine(dst, rel);
                long size = 0;
                try { size = new FileInfo(full).Length; } catch { }
                if (!File.Exists(target))
                {
                    PlanItem p = new PlanItem();
                    p.Kind = "新增";
                    p.Rel = rel;
                    p.Source = full;
                    p.Target = target;
                    p.Size = size;
                    list.Add(p);
                    summary.NewCount++;
                    summary.NewBytes += size;
                }
                else
                {
                    bool changed = false;
                    try
                    {
                        FileInfo a = new FileInfo(full);
                        FileInfo b = new FileInfo(target);
                        changed = !SameFile(a, b);
                    }
                    catch { changed = true; }
                    if (changed)
                    {
                        PlanItem p = new PlanItem();
                        p.Kind = "覆盖";
                        p.Rel = rel;
                        p.Source = full;
                        p.Target = target;
                        p.Size = size;
                        list.Add(p);
                        summary.ChangedCount++;
                        summary.ChangedBytes += size;
                    }
                    else summary.SameCount++;
                }
            }

            if (moveExtras && Directory.Exists(dst))
            {
                List<string> old = EnumerateFiles(dst);
                HashSet<string> sourceRels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Count; i++)
                    sourceRels.Add(files[i].Substring(src.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                for (int i = 0; i < old.Count; i++)
                {
                    string rel = old[i].Substring(dst.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (sourceRels.Contains(rel)) continue;
                    PlanItem p = new PlanItem();
                    p.Kind = "移入旧版本";
                    p.Rel = rel;
                    p.Source = old[i];
                    p.Target = Path.Combine(dst, "_旧版本", DateTime.Now.ToString("yyyyMMdd_HHmmss"), rel);
                    try { p.Size = new FileInfo(old[i]).Length; } catch { }
                    list.Add(p);
                    summary.ExtraCount++;
                }
            }
            return list;
        }

        static bool SameFile(FileInfo a, FileInfo b)
        {
            if (a.Length != b.Length) return false;
            double diff = Math.Abs((a.LastWriteTimeUtc - b.LastWriteTimeUtc).TotalSeconds);
            if (diff > 2) return false;
            if (diff == 0) return true;
            // 大小和时间都接近时再算一次哈希，避免 2 秒内同大小修改被漏掉。
            try
            {
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] ha;
                    byte[] hb;
                    using (FileStream fa = new FileStream(a.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        ha = sha.ComputeHash(fa);
                    using (SHA256 shb = SHA256.Create())
                    using (FileStream fb = new FileStream(b.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        hb = shb.ComputeHash(fb);
                    return Convert.ToBase64String(ha) == Convert.ToBase64String(hb);
                }
            }
            catch { return false; }
        }

        static List<string> EnumerateFiles(string root)
        {
            List<string> list = new List<string>();
            Stack<string> dirs = new Stack<string>();
            dirs.Push(root);
            while (dirs.Count > 0)
            {
                string dir = dirs.Pop();
                try
                {
                    string[] subs = Directory.GetDirectories(dir);
                    for (int i = 0; i < subs.Length; i++)
                    {
                        try
                        {
                            FileAttributes at = File.GetAttributes(subs[i]);
                            if ((at & FileAttributes.ReparsePoint) != 0) continue;
                            dirs.Push(subs[i]);
                        }
                        catch { }
                    }
                    string[] fs = Directory.GetFiles(dir);
                    for (int i = 0; i < fs.Length; i++) list.Add(fs[i]);
                }
                catch { }
            }
            return list;
        }

        public static void Execute(string src, string dst, List<PlanItem> plan, bool keepOld,
            Action<int, int, string> progress, Func<bool> cancelled)
        {
            src = Path.GetFullPath(src).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            dst = Path.GetFullPath(dst).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            byte[] buf = new byte[81920];
            for (int i = 0; i < plan.Count; i++)
            {
                if (cancelled != null && cancelled()) throw new OperationCanceledException();
                PlanItem p = plan[i];
                string target = p.Kind == "移入旧版本" ? p.Target : Path.Combine(dst, p.Rel);
                if (p.Kind == "移入旧版本")
                {
                    string old = Path.Combine(dst, "_旧版本", stamp, p.Rel);
                    string parent = Path.GetDirectoryName(old);
                    if (parent != null) Directory.CreateDirectory(parent);
                    if (File.Exists(old)) old = old + "." + i;
                    File.Move(p.Source, old);
                    if (progress != null) progress(i + 1, plan.Count, p.Rel);
                    continue;
                }
                string tp = Path.GetDirectoryName(target);
                if (tp != null && !Directory.Exists(tp)) Directory.CreateDirectory(tp);
                if (keepOld && File.Exists(target))
                {
                    string old = Path.Combine(dst, "_旧版本", stamp, p.Rel);
                    string op = Path.GetDirectoryName(old);
                    if (op != null) Directory.CreateDirectory(op);
                    if (File.Exists(old)) old = old + "." + i;
                    File.Move(target, old);
                }
                using (FileStream fs = new FileStream(p.Source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (FileStream ft = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int n;
                    while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (cancelled != null && cancelled()) throw new OperationCanceledException();
                        ft.Write(buf, 0, n);
                    }
                }
                try { File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(p.Source)); } catch { }
                if (progress != null) progress(i + 1, plan.Count, p.Rel);
            }
        }
    }

    class FolderBackupForm : Form
    {
        TextBox src;
        TextBox dst;
        CheckBox keepOld;
        CheckBox moveExtras;
        ListView plan;
        Label status;
        TextBox log;
        Button run;
        Button execute;
        List<FolderBackupCore.PlanItem> current;
        volatile bool busy;
        volatile bool cancel;

        public FolderBackupForm()
        {
            Text = "文件夹备份 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 640);
            MinimumSize = new Size(820, 640);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "文件夹备份", "单向备份：先试运行，覆盖前保留旧版本；不搞双向同步，不静默删除");

            Label ls = Lbl("源文件夹", 24, 100, 300);
            Controls.Add(ls);
            src = EnhanceUi.Box(24, 122, 660, 28);
            Controls.Add(src);
            Button bs = EnhanceUi.Btn("浏览", UiKit.A(51, 65, 85), 692, 121, 104, 30);
            bs.Click += delegate { string p = EnhanceUi.PickFolder(this, "选择源文件夹"); if (p.Length > 0) src.Text = p; };
            Controls.Add(bs);

            Label ld = Lbl("目标文件夹", 24, 160, 300);
            Controls.Add(ld);
            dst = EnhanceUi.Box(24, 182, 660, 28);
            Controls.Add(dst);
            Button bd = EnhanceUi.Btn("浏览", UiKit.A(51, 65, 85), 692, 181, 104, 30);
            bd.Click += delegate { string p = EnhanceUi.PickFolder(this, "选择目标文件夹"); if (p.Length > 0) dst.Text = p; };
            Controls.Add(bd);

            keepOld = new RoundCheck();
            keepOld.Text = "覆盖前保留旧版本到「_旧版本」";
            keepOld.Checked = true;
            keepOld.ForeColor = EnhanceUi.TEXT;
            keepOld.Location = new Point(24, 222);
            keepOld.Size = new Size(360, 24);
            Controls.Add(keepOld);

            moveExtras = new RoundCheck();
            moveExtras.Text = "目标多余文件移入旧版本";
            moveExtras.Checked = false;
            moveExtras.ForeColor = EnhanceUi.TEXT;
            moveExtras.Location = new Point(400, 222);
            moveExtras.Size = new Size(360, 24);
            Controls.Add(moveExtras);

            run = EnhanceUi.Btn("试运行", EnhanceUi.CYAN, 24, 256, 110, 34);
            run.Click += delegate { RunPlan(); };
            Controls.Add(run);
            execute = EnhanceUi.Btn("开始备份", UiKit.A(51, 65, 85), 142, 256, 120, 34);
            execute.Enabled = false;
            execute.Click += delegate { ExecutePlan(); };
            Controls.Add(execute);
            status = Lbl("先选择源和目标，再点「试运行」。", 274, 264, 520);
            Controls.Add(status);

            plan = EnhanceUi.List(new string[] { "动作", "相对路径", "大小" }, new int[] { 100, 540, 100 }, 24, 304, 772, 210);
            Controls.Add(plan);

            log = EnhanceUi.Multi(24, 526, 772, 54);
            Controls.Add(log);

            Label foot = Lbl("覆盖同名文件前会保留旧版本；取消可中止，不删除源文件。", 24, 590, 772);
            foot.ForeColor = UiKit.A(120, 132, 150);
            Controls.Add(foot);

            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (busy)
                {
                    if (MessageBox.Show(this, "备份还在进行，确定中止并退出？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    {
                        e.Cancel = true;
                        return;
                    }
                    cancel = true;
                }
            };
        }

        static Label Lbl(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = EnhanceUi.SUB;
            l.Font = new Font("Microsoft YaHei UI", 8.5F);
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            return l;
        }

        static string SizeText(long n)
        {
            if (n < 1024) return n + " B";
            if (n < 1024 * 1024) return (n / 1024) + " KB";
            if (n < 1024L * 1024 * 1024) return (n / (1024 * 1024)) + " MB";
            return (n / (1024L * 1024 * 1024)) + " GB";
        }

        void RunPlan()
        {
            if (busy) return;
            string s = src.Text.Trim();
            string d = dst.Text.Trim();
            if (s.Length == 0 || d.Length == 0) { MessageBox.Show(this, "先选择源文件夹和目标文件夹。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            busy = true;
            run.Enabled = false;
            execute.Enabled = false;
            status.Text = "试运行中…";
            bool extras = moveExtras.Checked;
            Thread th = new Thread(delegate ()
            {
                try
                {
                    FolderBackupCore.Summary sum;
                    List<FolderBackupCore.PlanItem> ps = FolderBackupCore.Plan(s, d, extras, out sum);
                    Ui(delegate
                    {
                        current = ps;
                        plan.Items.Clear();
                        int max = Math.Min(ps.Count, 500);
                        for (int i = 0; i < max; i++)
                        {
                            ListViewItem it = new ListViewItem(ps[i].Kind);
                            it.SubItems.Add(ps[i].Rel);
                            it.SubItems.Add(SizeText(ps[i].Size));
                            it.Tag = ps[i];
                            plan.Items.Add(it);
                        }
                        status.Text = "新增 " + sum.NewCount + "，覆盖 " + sum.ChangedCount + "，相同 " + sum.SameCount + "，旧版本 " + sum.ExtraCount;
                        execute.Enabled = ps.Count > 0;
                        AppendLog("试运行：" + status.Text);
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "试运行失败"; AppendLog("试运行失败：" + ex.Message); });
                }
                finally { Ui(delegate { busy = false; run.Enabled = true; }); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ExecutePlan()
        {
            if (busy || current == null || current.Count == 0) return;
            string s = src.Text.Trim();
            string d = dst.Text.Trim();
            if (MessageBox.Show(this, "开始执行备份？\n\n将处理 " + current.Count + " 个文件。", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            busy = true;
            cancel = false;
            run.Enabled = false;
            execute.Enabled = false;
            status.Text = "备份中…";
            AppendLog("开始备份：" + s + " → " + d);
            Thread th = new Thread(delegate ()
            {
                try
                {
                    FolderBackupCore.Execute(s, d, current, keepOld.Checked,
                        delegate (int done, int total, string rel)
                        {
                            Ui(delegate { status.Text = done + " / " + total; });
                        },
                        delegate { return cancel; });
                    Ui(delegate
                    {
                        status.Text = "备份完成：" + current.Count + " 个动作";
                        AppendLog("备份完成：" + d);
                    });
                }
                catch (OperationCanceledException)
                {
                    Ui(delegate { status.Text = "已中止"; AppendLog("备份已中止。"); });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "备份失败"; AppendLog("备份失败：" + ex.Message); });
                }
                finally { Ui(delegate { busy = false; run.Enabled = true; }); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void AppendLog(string s)
        {
            try { log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s + "\r\n"); }
            catch { }
        }

        void Ui(Action a)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch { }
        }
    }
}
