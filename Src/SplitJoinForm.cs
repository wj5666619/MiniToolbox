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
    /// <summary>v19.36 文件拆分/合并：分片清单 + 逐片 SHA256，先校验再落盘。</summary>
    static class SplitCore
    {
        public class Part
        {
            public string Name = "";
            public long Size;
            public string Sha256 = "";
        }

        public class Manifest
        {
            public string Name = "";
            public long Size;
            public string Sha256 = "";
            public long PartSize;
            public List<Part> Parts = new List<Part>();
        }

        static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2"));
            return sb.ToString();
        }

        public static string Split(string file, string outDir, long partBytes, Action<string> progress)
        {
            if (!File.Exists(file)) throw new Exception("源文件不存在。");
            if (partBytes < 1024 * 1024) throw new Exception("分片不能小于 1 MB。");
            FileInfo fi = new FileInfo(file);
            long parts = (fi.Length + partBytes - 1) / partBytes;
            if (parts < 1 || parts > 9999) throw new Exception("分片数量必须在 1–9999 之间。");
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);

            string name = Path.GetFileName(file);
            string manifestPath = Path.Combine(outDir, name + ".split.json");
            if (File.Exists(manifestPath)) throw new Exception("清单已存在，请换输出目录：" + manifestPath);
            for (int i = 1; i <= parts; i++)
            {
                string p = Path.Combine(outDir, name + ".part" + i.ToString("000"));
                if (File.Exists(p)) throw new Exception("分片已存在，请换输出目录：" + p);
            }

            Manifest m = new Manifest();
            m.Name = name; m.Size = fi.Length; m.PartSize = partBytes;
            List<string> made = new List<string>();
            try
            {
                using (FileStream src = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (SHA256 whole = SHA256.Create())
                {
                    byte[] buf = new byte[1024 * 1024];
                    for (int i = 0; i < parts; i++)
                    {
                        string p = Path.Combine(outDir, name + ".part" + (i + 1).ToString("000"));
                        long remain = Math.Min(partBytes, fi.Length - (long)i * partBytes);
                        long wrote = 0;
                        using (FileStream dst = new FileStream(p, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        using (SHA256 ph = SHA256.Create())
                        {
                            while (wrote < remain)
                            {
                                int want = (int)Math.Min(buf.Length, remain - wrote);
                                int got = src.Read(buf, 0, want);
                                if (got <= 0) throw new Exception("读取源文件时提前结束。");
                                dst.Write(buf, 0, got);
                                ph.TransformBlock(buf, 0, got, null, 0);
                                whole.TransformBlock(buf, 0, got, null, 0);
                                wrote += got;
                            }
                            ph.TransformFinalBlock(new byte[0], 0, 0);
                            Part part = new Part();
                            part.Name = Path.GetFileName(p);
                            part.Size = wrote;
                            part.Sha256 = Hex(ph.Hash);
                            m.Parts.Add(part);
                        }
                        made.Add(p);
                        if (progress != null) progress("已拆分 " + (i + 1) + " / " + parts + " 片：" + Path.GetFileName(p));
                        Application.DoEvents();
                    }
                    whole.TransformFinalBlock(new byte[0], 0, 0);
                    m.Sha256 = Hex(whole.Hash);
                }
                Dictionary<string, object> obj = new Dictionary<string, object>();
                obj["name"] = m.Name; obj["size"] = m.Size; obj["sha256"] = m.Sha256; obj["partSize"] = m.PartSize;
                List<object> ps = new List<object>();
                for (int i = 0; i < m.Parts.Count; i++)
                {
                    Dictionary<string, object> po = new Dictionary<string, object>();
                    po["name"] = m.Parts[i].Name; po["size"] = m.Parts[i].Size; po["sha256"] = m.Parts[i].Sha256;
                    ps.Add(po);
                }
                obj["parts"] = ps;
                File.WriteAllText(manifestPath, new JavaScriptSerializer().Serialize(obj), new UTF8Encoding(false));
                return manifestPath;
            }
            catch
            {
                for (int i = 0; i < made.Count; i++) { try { File.Delete(made[i]); } catch { } }
                try { if (File.Exists(manifestPath)) File.Delete(manifestPath); } catch { }
                throw;
            }
        }

        public static string ManifestFor(string path)
        {
            if (Directory.Exists(path))
            {
                string[] fs = Directory.GetFiles(path, "*.split.json");
                if (fs.Length == 0) throw new Exception("目录里没有 *.split.json 清单。");
                return fs[0];
            }
            if (!File.Exists(path)) throw new Exception("文件不存在：" + path);
            if (path.EndsWith(".split.json", StringComparison.OrdinalIgnoreCase)) return path;
            int p = path.LastIndexOf(".part", StringComparison.OrdinalIgnoreCase);
            if (p >= 0) return path.Substring(0, p) + ".split.json";
            throw new Exception("请选择 .split.json 清单或 .part001 分片。");
        }

        public static Manifest LoadManifest(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            Dictionary<string, object> o = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            Manifest m = new Manifest();
            m.Name = Convert.ToString(o["name"]);
            m.Size = Convert.ToInt64(o["size"]);
            m.Sha256 = Convert.ToString(o["sha256"]);
            m.PartSize = Convert.ToInt64(o["partSize"]);
            ArrayList arr = o["parts"] as ArrayList;
            if (arr == null) throw new Exception("清单缺少 parts。");
            for (int i = 0; i < arr.Count; i++)
            {
                Dictionary<string, object> po = arr[i] as Dictionary<string, object>;
                if (po == null) throw new Exception("分片条目损坏。");
                Part p = new Part();
                p.Name = Convert.ToString(po["name"]);
                p.Size = Convert.ToInt64(po["size"]);
                p.Sha256 = Convert.ToString(po["sha256"]);
                m.Parts.Add(p);
            }
            return m;
        }

        public static string Join(string manifestOrPart, string output, bool overwrite, Action<string> progress)
        {
            string mp = ManifestFor(manifestOrPart);
            Manifest m = LoadManifest(mp);
            if (output == null || output.Trim().Length == 0)
                output = Path.Combine(Path.GetDirectoryName(mp), m.Name);
            if (File.Exists(output) && !overwrite) throw new Exception("目标已存在：" + output);
            string dir = Path.GetDirectoryName(mp);
            for (int i = 0; i < m.Parts.Count; i++)
            {
                string p = Path.Combine(dir, m.Parts[i].Name);
                if (!File.Exists(p)) throw new Exception("缺少分片：" + m.Parts[i].Name);
                FileInfo fi = new FileInfo(p);
                if (fi.Length != m.Parts[i].Size) throw new Exception("分片大小不符：" + m.Parts[i].Name);
                string h = Hash(p);
                if (!string.Equals(h, m.Parts[i].Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("分片哈希不符：" + m.Parts[i].Name);
            }
            string tmp = output + ".joining";
            try
            {
                using (FileStream dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (SHA256 whole = SHA256.Create())
                {
                    for (int i = 0; i < m.Parts.Count; i++)
                    {
                        string p = Path.Combine(dir, m.Parts[i].Name);
                        using (FileStream src = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            byte[] buf = new byte[1024 * 1024];
                            int got;
                            while ((got = src.Read(buf, 0, buf.Length)) > 0)
                            {
                                dst.Write(buf, 0, got);
                                whole.TransformBlock(buf, 0, got, null, 0);
                            }
                        }
                        if (progress != null) progress("已合并 " + (i + 1) + " / " + m.Parts.Count + " 片");
                        Application.DoEvents();
                    }
                    whole.TransformFinalBlock(new byte[0], 0, 0);
                    if (!string.Equals(Hex(whole.Hash), m.Sha256, StringComparison.OrdinalIgnoreCase))
                        throw new Exception("合并后整体 SHA256 与清单不一致，已保留 .joining 文件供排查。");
                }
                long len = new FileInfo(tmp).Length;
                if (len != m.Size) throw new Exception("合并后大小不符：" + len + " / " + m.Size);
                if (File.Exists(output)) File.Delete(output);
                File.Move(tmp, output);
                return output;
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }

        public static string Hash(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] buf = new byte[81920];
                int got;
                while ((got = fs.Read(buf, 0, buf.Length)) > 0) sha.TransformBlock(buf, 0, got, null, 0);
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Hex(sha.Hash);
            }
        }

        public static string SelfTest(string tempDir)
        {
            string src = Path.Combine(tempDir, "split_source.bin");
            byte[] data = new byte[5 * 1024 * 1024 + 17];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i * 31 % 251);
            File.WriteAllBytes(src, data);
            string outDir = Path.Combine(tempDir, "parts");
            try { if (Directory.Exists(outDir)) Directory.Delete(outDir, true); } catch { }
            string manifest = Split(src, outDir, 1024 * 1024, null);
            string joined = Path.Combine(tempDir, "joined.bin");
            Join(manifest, joined, true, null);
            string h1 = Hash(src), h2 = Hash(joined);
            if (h1 != h2) return "split_join_fail";
            File.Delete(src); File.Delete(joined);
            foreach (string f in Directory.GetFiles(outDir)) File.Delete(f);
            Directory.Delete(outDir, true);
            return "split_join_ok " + data.Length + " " + h1.Substring(0, 12);
        }
    }

    class SplitJoinForm : Form
    {
        TextBox srcBox, outBox, joinBox, joinOutBox;
        NumericUpDown partMb;
        ProgressBar bar;
        Label status, splitSt, joinSt;
        Button splitBtn, joinBtn;
        bool busy;

        public SplitJoinForm()
        {
            Text = "文件拆分 / 合并 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 640);
            MinimumSize = new Size(1000, 640);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "文件拆分 / 合并", "按大小切片、生成 SHA256 清单；合并前逐片校验，缺片/错片不落盘");

            Panel p1 = EnhanceUi.Card(24, 96, 466, 410);
            Controls.Add(p1);
            Label t1 = new Label();
            t1.Text = "拆分成多个分片";
            t1.ForeColor = EnhanceUi.TEXT;
            t1.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            t1.Location = new Point(18, 16); t1.Size = new Size(300, 24);
            p1.Controls.Add(t1);

            Label l1 = EnhanceUi.Note("源文件", 18, 54, 80, 20); p1.Controls.Add(l1);
            srcBox = ToolUi.Field(p1, 18, 76, 330, 32, "选择要拆分的文件");
            Button b1 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 358, 76, 84, 32); b1.Click += delegate { PickFile(srcBox); }; p1.Controls.Add(b1);

            Label l2 = EnhanceUi.Note("输出目录", 18, 120, 80, 20); p1.Controls.Add(l2);
            outBox = ToolUi.Field(p1, 18, 142, 330, 32, "分片与清单保存位置");
            Button b2 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 358, 142, 84, 32); b2.Click += delegate { PickFolder(outBox); }; p1.Controls.Add(b2);

            Label l3 = EnhanceUi.Note("每片大小（MB）", 18, 190, 140, 20); p1.Controls.Add(l3);
            partMb = new NumericUpDown();
            partMb.Minimum = 1; partMb.Maximum = 1024; partMb.Value = 20;
            partMb.BackColor = EnhanceUi.INPUT; partMb.ForeColor = EnhanceUi.TEXT;
            partMb.BorderStyle = BorderStyle.FixedSingle;
            partMb.Location = new Point(18, 212); partMb.Size = new Size(110, 28);
            p1.Controls.Add(partMb);

            Label l4 = EnhanceUi.Note("分片命名：原名.part001、part002…；清单：原名.split.json", 18, 248, 420, 40);
            l4.ForeColor = EnhanceUi.SUB; p1.Controls.Add(l4);

            splitSt = EnhanceUi.Note("等待选择文件", 18, 300, 420, 20); splitSt.ForeColor = EnhanceUi.SUB; p1.Controls.Add(splitSt);
            splitBtn = EnhanceUi.Btn("开始拆分", EnhanceUi.CYAN, 18, 354, 120, 34);
            splitBtn.Click += delegate { DoSplit(); };
            p1.Controls.Add(splitBtn);

            Panel p2 = EnhanceUi.Card(510, 96, 466, 410);
            Controls.Add(p2);
            Label t2 = new Label();
            t2.Text = "合并回原文件";
            t2.ForeColor = EnhanceUi.TEXT;
            t2.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            t2.Location = new Point(18, 16); t2.Size = new Size(300, 24);
            p2.Controls.Add(t2);

            Label j1 = EnhanceUi.Note("清单或 part001", 18, 54, 120, 20); p2.Controls.Add(j1);
            joinBox = ToolUi.Field(p2, 18, 76, 330, 32, "选择 .split.json 或 .part001");
            Button jb1 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 358, 76, 84, 32); jb1.Click += delegate { PickFile(joinBox); }; p2.Controls.Add(jb1);

            Label j2 = EnhanceUi.Note("输出文件（留空自动）", 18, 120, 150, 20); p2.Controls.Add(j2);
            joinOutBox = ToolUi.Field(p2, 18, 142, 330, 32, "留空 = 清单同目录的原文件名");
            Button jb2 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 358, 142, 84, 32); jb2.Click += delegate { PickSave(joinOutBox); }; p2.Controls.Add(jb2);

            Label j3 = EnhanceUi.Note("合并前会逐片核对大小与 SHA256；缺片、错片、整体哈希不符都会中止，不会覆盖已有目标。", 18, 196, 420, 44);
            j3.ForeColor = EnhanceUi.SUB; p2.Controls.Add(j3);

            joinSt = EnhanceUi.Note("等待选择清单", 18, 300, 420, 20); joinSt.ForeColor = EnhanceUi.SUB; p2.Controls.Add(joinSt);
            joinBtn = EnhanceUi.Btn("开始合并", EnhanceUi.CYAN, 18, 354, 120, 34);
            joinBtn.Click += delegate { DoJoin(); };
            p2.Controls.Add(joinBtn);

            bar = new ProgressBar();
            bar.Location = new Point(24, 522); bar.Size = new Size(952, 18);
            bar.Style = ProgressBarStyle.Continuous;
            Controls.Add(bar);
            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 604);

            Label tip = EnhanceUi.Note("只在本机读写；分片清单是纯文本 JSON，可随分片一起拷贝。", 24, 552, 952, 22);
            tip.ForeColor = EnhanceUi.SUB; Controls.Add(tip);
        }

        void PickFile(TextBox box)
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = "选择文件";
                od.Filter = "所有文件|*.*";
                if (od.ShowDialog(this) == DialogResult.OK) box.Text = od.FileName;
            }
        }

        void PickFolder(TextBox box)
        {
            using (FolderBrowserDialog fd = new FolderBrowserDialog())
            {
                if (fd.ShowDialog(this) == DialogResult.OK) box.Text = fd.SelectedPath;
            }
        }

        void PickSave(TextBox box)
        {
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = "选择合并输出位置";
                sd.Filter = "所有文件|*.*";
                if (sd.ShowDialog(this) == DialogResult.OK) box.Text = sd.FileName;
            }
        }

        void SetBusy(bool b)
        {
            busy = b;
            splitBtn.Enabled = !b;
            joinBtn.Enabled = !b;
            Cursor = b ? Cursors.WaitCursor : Cursors.Default;
        }

        void DoSplit()
        {
            if (busy) return;
            try
            {
                string src = srcBox.Text.Trim(), outDir = outBox.Text.Trim();
                if (!File.Exists(src)) { status.Text = "请选择存在的源文件。"; return; }
                if (outDir.Length == 0) { status.Text = "请选择输出目录。"; return; }
                if (MessageBox.Show(this, "将按 " + partMb.Value + " MB 切片写入：\r\n" + outDir + "\r\n\r\n不会修改源文件，是否继续？", "确认拆分", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                SetBusy(true);
                bar.Value = 0;
                string manifest = SplitCore.Split(src, outDir, (long)partMb.Value * 1024 * 1024, delegate (string s) { splitSt.Text = s; status.Text = s; bar.Value = Math.Min(100, bar.Value + 1); });
                splitSt.Text = "完成：" + Path.GetFileName(manifest);
                status.Text = "拆分完成，清单：" + manifest;
            }
            catch (Exception ex) { status.Text = "拆分失败：" + ex.Message; splitSt.Text = "拆分失败"; }
            finally { SetBusy(false); }
        }

        void DoJoin()
        {
            if (busy) return;
            try
            {
                string input = joinBox.Text.Trim();
                if (input.Length == 0) { status.Text = "请选择清单或 .part001。"; return; }
                string output = joinOutBox.Text.Trim();
                if (output.Length > 0 && File.Exists(output))
                {
                    if (MessageBox.Show(this, "目标已存在，合并会覆盖它：\r\n" + output + "\r\n\r\n是否继续？", "确认覆盖", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                }
                SetBusy(true);
                bar.Value = 0;
                string outp = SplitCore.Join(input, output, true, delegate (string s) { joinSt.Text = s; status.Text = s; bar.Value = Math.Min(100, bar.Value + 1); });
                joinSt.Text = "完成：" + Path.GetFileName(outp);
                status.Text = "合并完成：" + outp;
                if (joinOutBox.Text.Length == 0) joinOutBox.Text = outp;
            }
            catch (Exception ex) { status.Text = "合并失败：" + ex.Message; joinSt.Text = "合并失败"; }
            finally { SetBusy(false); }
        }
    }
}
