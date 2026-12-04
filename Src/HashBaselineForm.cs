using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 文件哈希基线：建立后只读巡检，发现内容变化 / 缺失 / 新增。</summary>
    static class HashBaselineCore
    {
        public class Entry
        {
            public string Path = "";
            public long Size;
            public long Mtime;
            public string Hash = "";
        }

        public class Diff
        {
            public string Status = "";
            public string Path = "";
            public string Note = "";
        }

        static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2"));
            return sb.ToString();
        }

        public static string Hash(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] buf = new byte[81920];
                int got;
                while ((got = fs.Read(buf, 0, buf.Length)) > 0) sha.TransformBlock(buf, 0, got, null, 0);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Hex(sha.Hash);
            }
        }

        static void Walk(string root, string dir, string skip, List<Entry> list, List<string> errors, Action<string> progress)
        {
            try
            {
                foreach (string f in Directory.GetFiles(dir))
                {
                    try
                    {
                        if (string.Equals(Path.GetFullPath(f), skip, StringComparison.OrdinalIgnoreCase)) continue;
                        FileInfo fi = new FileInfo(f);
                        Entry e = new Entry();
                        e.Path = Rel(root, f);
                        e.Size = fi.Length;
                        e.Mtime = fi.LastWriteTimeUtc.Ticks;
                        e.Hash = Hash(f);
                        list.Add(e);
                        if (progress != null && list.Count % 20 == 0) progress("已计算 " + list.Count + " 个文件…");
                    }
                    catch (Exception ex) { errors.Add(f + "：" + ex.Message); }
                }
                foreach (string d in Directory.GetDirectories(dir))
                {
                    try
                    {
                        FileAttributes at = File.GetAttributes(d);
                        if ((at & FileAttributes.ReparsePoint) != 0) continue;
                        Walk(root, d, skip, list, errors, progress);
                    }
                    catch (Exception ex) { errors.Add(d + "：" + ex.Message); }
                }
            }
            catch (Exception ex) { errors.Add(dir + "：" + ex.Message); }
        }

        static string Rel(string root, string full)
        {
            string r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string f = Path.GetFullPath(full);
            if (f.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return f.Substring(r.Length + 1).Replace('\\', '/');
            return f.Replace('\\', '/');
        }

        public static List<Entry> Scan(string root, string baselinePath, out List<string> errors, Action<string> progress)
        {
            errors = new List<string>();
            List<Entry> list = new List<Entry>();
            string skip = baselinePath != null && baselinePath.Length > 0 ? Path.GetFullPath(baselinePath) : "";
            Walk(root, root, skip, list, errors, progress);
            list.Sort(delegate (Entry a, Entry b) { return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase); });
            return list;
        }

        public static void Save(string path, string root, List<Entry> list)
        {
            Dictionary<string, object> o = new Dictionary<string, object>();
            o["root"] = root;
            o["createdUtcTicks"] = DateTime.UtcNow.Ticks;
            o["count"] = list.Count;
            List<object> arr = new List<object>();
            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> e = new Dictionary<string, object>();
                e["path"] = list[i].Path;
                e["size"] = list[i].Size;
                e["mtime"] = list[i].Mtime;
                e["sha256"] = list[i].Hash;
                arr.Add(e);
            }
            o["entries"] = arr;
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(o), new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static List<Entry> Load(string path, out string root)
        {
            root = "";
            Dictionary<string, object> o = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            root = Convert.ToString(o["root"]);
            ArrayList arr = o["entries"] as ArrayList;
            List<Entry> list = new List<Entry>();
            if (arr == null) return list;
            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> e = arr[i] as Dictionary<string, object>;
                if (e == null) continue;
                Entry en = new Entry();
                en.Path = Convert.ToString(e["path"]);
                en.Size = Convert.ToInt64(e["size"]);
                en.Mtime = Convert.ToInt64(e["mtime"]);
                en.Hash = Convert.ToString(e["sha256"]);
                list.Add(en);
            }
            return list;
        }

        public static List<Diff> Compare(List<Entry> baseline, List<Entry> current)
        {
            Dictionary<string, Entry> b = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Entry> c = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < baseline.Count; i++) b[baseline[i].Path] = baseline[i];
            for (int i = 0; i < current.Count; i++) c[current[i].Path] = current[i];
            List<string> keys = new List<string>();
            foreach (string k in b.Keys) keys.Add(k);
            foreach (string k in c.Keys) if (!b.ContainsKey(k)) keys.Add(k);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            List<Diff> res = new List<Diff>();
            for (int i = 0; i < keys.Count; i++)
            {
                string k = keys[i];
                Entry be, ce;
                b.TryGetValue(k, out be); c.TryGetValue(k, out ce);
                Diff d = new Diff(); d.Path = k;
                if (be == null) { d.Status = "新增"; d.Note = "基线里没有"; }
                else if (ce == null) { d.Status = "缺失"; d.Note = "当前不存在"; }
                else if (!string.Equals(be.Hash, ce.Hash, StringComparison.OrdinalIgnoreCase))
                {
                    d.Status = "内容变化"; d.Note = be.Size + " → " + ce.Size + " 字节";
                }
                else if (be.Mtime != ce.Mtime) { d.Status = "仅时间变化"; d.Note = "内容哈希一致"; }
                else continue;
                res.Add(d);
            }
            return res;
        }

        public static string DefaultPath(string root)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string name = new DirectoryInfo(root).Name;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return Path.Combine(docs, "栖岚匣哈希基线", name + ".hash.json");
        }

        public static string SelfTest(string tempDir)
        {
            string root = Path.Combine(tempDir, "hashroot");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            Directory.CreateDirectory(root);
            string a = Path.Combine(root, "a.txt");
            string b = Path.Combine(root, "b.txt");
            File.WriteAllText(a, "alpha");
            File.WriteAllText(b, "beta");
            string baseline = Path.Combine(tempDir, "base.hash.json");
            List<string> err;
            List<Entry> snap = Scan(root, baseline, out err, null);
            Save(baseline, root, snap);
            File.WriteAllText(a, "alpha-changed");
            File.SetLastWriteTimeUtc(b, DateTime.UtcNow.AddHours(1));
            File.WriteAllText(Path.Combine(root, "c.txt"), "new");
            File.Delete(b);
            List<HashBaselineCore.Entry> cur = Scan(root, baseline, out err, null);
            string baselineRoot;
            List<Diff> d = Compare(Load(baseline, out baselineRoot), cur);
            int changed = 0, added = 0, missing = 0;
            for (int i = 0; i < d.Count; i++)
            {
                if (d[i].Status == "内容变化") changed++;
                if (d[i].Status == "新增") added++;
                if (d[i].Status == "缺失") missing++;
            }
            try { Directory.Delete(root, true); } catch { }
            try { File.Delete(baseline); } catch { }
            if (changed != 1 || added != 1 || missing != 1) return "hash_fail c=" + changed + " a=" + added + " m=" + missing;
            return "hash_ok";
        }
    }

    class HashBaselineForm : Form
    {
        TextBox folderBox, baseBox;
        ListView list;
        Label status;
        List<HashBaselineCore.Diff> data = new List<HashBaselineCore.Diff>();

        public HashBaselineForm()
        {
            Text = "文件哈希基线 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 640);
            MinimumSize = new Size(980, 640);
            ShowIcon = false; MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "文件哈希基线", "建立一次 SHA256 基线；之后只读巡检，发现新增、缺失、内容变化与仅时间变化");

            Label l1 = EnhanceUi.Note("要巡检的文件夹", 24, 92, 150, 20); Controls.Add(l1);
            folderBox = ToolUi.Field(this, 24, 114, 700, 34, "选择文件夹");
            Button b1 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 734, 114, 76, 34); b1.Click += delegate { PickFolder(); }; Controls.Add(b1);
            Button b2 = EnhanceUi.Btn("用当前目录", UiKit.A(51, 65, 85), 820, 114, 126, 34);
            b2.Click += delegate { if (folderBox.Text.Length > 0) baseBox.Text = HashBaselineCore.DefaultPath(folderBox.Text); };
            Controls.Add(b2);

            Label l2 = EnhanceUi.Note("基线文件（JSON）", 24, 158, 150, 20); Controls.Add(l2);
            baseBox = ToolUi.Field(this, 24, 180, 700, 34, "默认：文档\\栖岚匣哈希基线\\目录名.hash.json");
            Button b3 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 734, 180, 76, 34); b3.Click += delegate { PickBaseline(); }; Controls.Add(b3);

            Button mk = EnhanceUi.Btn("建立基线", EnhanceUi.CYAN, 24, 232, 128, 36);
            mk.Click += delegate { Build(); };
            Controls.Add(mk);
            Button check = EnhanceUi.Btn("开始巡检", UiKit.A(96, 165, 250), 164, 232, 128, 36);
            check.Click += delegate { Verify(); };
            Controls.Add(check);
            Button export = EnhanceUi.Btn("导出 CSV", UiKit.A(51, 65, 85), 304, 232, 108, 36);
            export.Click += delegate { Export(); };
            Controls.Add(export);

            list = EnhanceUi.List(new string[] { "状态", "相对路径", "说明" }, new int[] { 100, 620, 220 }, 24, 286, 932, 300);
            list.DoubleClick += delegate { OpenSelected(); };
            Controls.Add(list);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 606);
        }

        void PickFolder()
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                if (fd.ShowDialog(this) == DialogResult.OK)
                {
                    folderBox.Text = fd.SelectedPath;
                    baseBox.Text = HashBaselineCore.DefaultPath(fd.SelectedPath);
                }
            }
        }

        void PickBaseline()
        {
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = "选择基线文件";
                sd.Filter = "哈希基线|*.hash.json|JSON|*.json|所有文件|*.*";
                if (sd.ShowDialog(this) == DialogResult.OK) baseBox.Text = sd.FileName;
            }
        }

        void Build()
        {
            string root = folderBox.Text.Trim(), bp = baseBox.Text.Trim();
            if (!Directory.Exists(root)) { status.Text = "请选择存在的文件夹。"; return; }
            if (bp.Length == 0) { bp = HashBaselineCore.DefaultPath(root); baseBox.Text = bp; }
            if (File.Exists(bp) && MessageBox.Show(this, "基线已存在，是否覆盖？\r\n" + bp, "确认覆盖", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            try
            {
                Cursor = Cursors.WaitCursor;
                List<string> err;
                List<HashBaselineCore.Entry> snap = HashBaselineCore.Scan(root, bp, out err, delegate (string s) { status.Text = s; Application.DoEvents(); });
                HashBaselineCore.Save(bp, root, snap);
                status.Text = "基线已建立：" + snap.Count + " 个文件，错误 " + err.Count;
                data.Clear(); list.Items.Clear();
            }
            catch (Exception ex) { status.Text = "建立失败：" + ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        void Verify()
        {
            string root = folderBox.Text.Trim(), bp = baseBox.Text.Trim();
            if (!Directory.Exists(root)) { status.Text = "请选择存在的文件夹。"; return; }
            if (!File.Exists(bp)) { status.Text = "基线文件不存在，请先建立或选择。"; return; }
            try
            {
                Cursor = Cursors.WaitCursor;
                string baseRoot;
                List<HashBaselineCore.Entry> old = HashBaselineCore.Load(bp, out baseRoot);
                List<string> err;
                List<HashBaselineCore.Entry> cur = HashBaselineCore.Scan(root, bp, out err, delegate (string s) { status.Text = s; Application.DoEvents(); });
                data = HashBaselineCore.Compare(old, cur);
                list.Items.Clear();
                int changed = 0;
                for (int i = 0; i < data.Count; i++)
                {
                    HashBaselineCore.Diff d = data[i];
                    ListViewItem it = new ListViewItem(new string[] { d.Status, d.Path, d.Note });
                    if (d.Status == "内容变化") { it.ForeColor = EnhanceUi.RED; changed++; }
                    else if (d.Status == "缺失") { it.ForeColor = EnhanceUi.WARN; changed++; }
                    else if (d.Status == "新增") it.ForeColor = EnhanceUi.GREEN;
                    else it.ForeColor = EnhanceUi.SUB;
                    list.Items.Add(it);
                }
                status.Text = "巡检完成：发现 " + data.Count + " 项变化，错误 " + err.Count + "；基线 " + old.Count + " 个文件，当前 " + cur.Count + " 个";
            }
            catch (Exception ex) { status.Text = "巡检失败：" + ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        void Export()
        {
            if (data.Count == 0) { status.Text = "没有可导出的变化，请先巡检。"; return; }
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = "导出巡检结果";
                sd.Filter = "CSV|*.csv";
                sd.FileName = "哈希巡检_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                if (sd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("状态,相对路径,说明");
                    for (int i = 0; i < data.Count; i++)
                        sb.AppendLine(Csv(data[i].Status) + "," + Csv(data[i].Path) + "," + Csv(data[i].Note));
                    File.WriteAllText(sd.FileName, sb.ToString(), new UTF8Encoding(true));
                    status.Text = "已导出：" + sd.FileName;
                }
                catch (Exception ex) { status.Text = "导出失败：" + ex.Message; }
            }
        }

        static string Csv(string s)
        {
            s = (s ?? "").Replace("\"", "\"\"");
            return "\"" + s + "\"";
        }

        void OpenSelected()
        {
            if (list.SelectedIndices.Count == 0) return;
            string root = folderBox.Text.Trim();
            string rel = data[list.SelectedIndices[0]].Path.Replace('/', Path.DirectorySeparatorChar);
            string full = Path.Combine(root, rel);
            try { if (File.Exists(full)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + full + "\""); } catch { }
        }
    }
}
