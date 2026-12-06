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
    class ClipHistStore
    {
        public class Entry
        {
            public string Time;
            public string Text;
            public bool Pinned;
            public string Kind = "t";   // v14.0：t = 文本，i = 图片
            public string Img = "";     // 图片项：剪贴板图片目录里的文件名
        }

        public List<Entry> Items = new List<Entry>();
        public string FilePath = "";
        public bool Enabled = true;
        public int Max = 200;
        string last = "";

        public ClipHistStore(string file)
        {
            FilePath = file;
            Load();
        }

        // DPAPI 当前用户加密，存盘不落明文
        public static string Prot(string s)
        {
            try
            {
                byte[] b = System.Security.Cryptography.ProtectedData.Protect(
                    Encoding.UTF8.GetBytes(s), null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(b);
            }
            catch
            {
                // 不再退化成 Base64 明文落盘；DPAPI 不可用时宁可不保存
                return "";
            }
        }

        static byte[] ProtBytes(byte[] raw)
        {
            try
            {
                return System.Security.Cryptography.ProtectedData.Protect(
                    raw, null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            }
            catch { return null; }
        }

        static byte[] UnprotBytes(byte[] enc)
        {
            try
            {
                return System.Security.Cryptography.ProtectedData.Unprotect(
                    enc, null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
            }
            catch { return null; }
        }

        public static string Unprot(string s)
        {
            if (s == null || s.Length == 0) return "";
            if (s.StartsWith("P:"))
            {
                try { return Encoding.UTF8.GetString(Convert.FromBase64String(s.Substring(2))); } catch { return ""; }
            }
            try
            {
                byte[] b = Convert.FromBase64String(s);
                return Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(
                    b, null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
            }
            catch { return ""; }
        }

        public void Capture()
        {
            if (!Enabled) return;
            // v14.0：先看剪贴板里是不是图片。图片按「尺寸 + 两个采样点」去重，
            // 每次轮询不做整图编码（4K 截图整图转 PNG 会把界面卡住）。
            bool isImg = false;
            try { isImg = Clipboard.ContainsImage(); } catch { return; }
            // v20：WPS / Excel 复制单元格时剪贴板同时带 Bitmap 与 HTML / CSV。
            // 优先保留可粘贴的纯文本，避免把表格单元格误存成图片、破坏表内粘贴格式。
            bool preferText = false;
            try
            {
                if (Clipboard.ContainsText())
                {
                    string probe = Clipboard.GetText();
                    IDataObject dobj = Clipboard.GetDataObject();
                    preferText = !string.IsNullOrWhiteSpace(probe) && dobj != null && (dobj.GetDataPresent("HTML Format")
                        || dobj.GetDataPresent("Csv") || dobj.GetDataPresent("XML Spreadsheet"));
                }
            }
            catch (Exception dg100fmt_1) { Diag.Swallow("ClipHistStore.cs:100fmt", dg100fmt_1); }
            if (isImg && !preferText)
            {
                try
                {
                    Bitmap im = Clipboard.GetImage() as Bitmap;
                    if (im == null) return;
                    int w0 = im.Width, h0 = im.Height;
                    if (w0 < 8 || h0 < 8) { im.Dispose(); return; }
                    Color c1 = im.GetPixel(w0 / 2, h0 / 2);
                    Color c2 = im.GetPixel(0, 0);
                    string key = "I:" + w0 + "x" + h0 + ":" + c1.ToArgb() + ":" + c2.ToArgb();
                    if (key == last) { im.Dispose(); return; }
                    last = key;
                    AddImage(im, w0, h0);
                }
                catch (Exception dg100_1) { Diag.Swallow("ClipHistStore.cs:100", dg100_1); }
                return;
            }
            string t = "";
            try { if (Clipboard.ContainsText()) t = Clipboard.GetText(); }
            catch { return; }
            if (t == null || t.Length == 0 || t == last) return;
            last = t;
            Add(t);
        }

        public string ImgDir()
        {
            string d = Path.Combine(Path.GetDirectoryName(FilePath), "剪贴板图片");
            try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); } catch (Exception dg114_1) { Diag.Swallow("ClipHistStore.cs:114", dg114_1); }
            return d;
        }

        public string ImgFull(Entry e)
        {
            if (e == null || e.Img == null || e.Img.Length == 0) return "";
            return Path.Combine(ImgDir(), e.Img);
        }

        // v19.16：图片文件也走 DPAPI；预览/复制只从内存解密，不再把明文 PNG 留在临时目录
        public Image ImgLoad(Entry e)
        {
            string f = ImgFull(e);
            if (f.Length == 0 || !File.Exists(f)) return null;
            try
            {
                byte[] raw = File.ReadAllBytes(f);
                if (e.Img.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
                {
                    byte[] dec = UnprotBytes(raw);
                    if (dec == null || dec.Length == 0) return null;
                    raw = dec;
                }
                using (MemoryStream ms = new MemoryStream(raw))
                using (Image im = Image.FromStream(ms))
                    return new Bitmap(im);
            }
            catch { return null; }
        }

        public void AddImage(Image im, int w, int h)
        {
            try
            {
                string name = "img_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".bin";
                string full = Path.Combine(ImgDir(), name);
                byte[] png;
                using (MemoryStream ms = new MemoryStream())
                {
                    im.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    png = ms.ToArray();
                }
                byte[] enc = ProtBytes(png);
                if (enc == null || enc.Length == 0) return;   // DPAPI 失败不写明文
                File.WriteAllBytes(full, enc);
                long sz = png.Length;
                Entry e = new Entry();
                e.Time = DateTime.Now.ToString("MM-dd HH:mm:ss");
                e.Kind = "i";
                e.Img = name;
                e.Text = "图片 " + w + "x" + h + " · " + (sz / 1024) + " KB";
                e.Pinned = false;
                Items.Insert(0, e);
                TrimAndDropImages();
                Save();
            }
            catch (Exception dg143_1) { Diag.Swallow("ClipHistStore.cs:143", dg143_1); }
            finally { try { im.Dispose(); } catch (Exception dg144_1) { Diag.Swallow("ClipHistStore.cs:144", dg144_1); } }
        }

        // 旧版本的明文 PNG 在首次加载时迁移成 DPAPI .bin，迁移失败则保留旧图但不新增明文
        bool MigratePlainImages()
        {
            bool changed = false;
            for (int i = 0; i < Items.Count; i++)
            {
                Entry e = Items[i];
                if (e == null || e.Kind != "i" || e.Img == null || e.Img.Length == 0) continue;
                if (e.Img.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)) continue;
                string old = Path.Combine(ImgDir(), e.Img);
                if (!File.Exists(old)) continue;
                try
                {
                    byte[] png = File.ReadAllBytes(old);
                    byte[] enc = ProtBytes(png);
                    if (enc == null || enc.Length == 0) continue;
                    string name = Path.GetFileNameWithoutExtension(e.Img) + ".bin";
                    string neu = Path.Combine(ImgDir(), name);
                    File.WriteAllBytes(neu, enc);
                    e.Img = name;
                    changed = true;
                    try { File.Delete(old); } catch (Exception dg145_1) { Diag.Swallow("ClipHistStore.cs:145", dg145_1); }
                }
                catch (Exception dg146_1) { Diag.Swallow("ClipHistStore.cs:146", dg146_1); }
            }
            return changed;
        }

        // 图片最多留 30 张（磁盘友好），被挤出去的图片连文件一起删
        void TrimAndDropImages()
        {
            try
            {
                int imgCount = 0;
                for (int i = 0; i < Items.Count; i++) if (Items[i].Kind == "i") imgCount++;
                for (int i = Items.Count - 1; i >= 0 && imgCount > 30; i--)
                {
                    if (Items[i].Kind != "i" || Items[i].Pinned) continue;
                    string f = ImgFull(Items[i]);
                    Items.RemoveAt(i);
                    imgCount--;
                    try { if (f.Length > 0 && File.Exists(f)) File.Delete(f); } catch (Exception dg160_1) { Diag.Swallow("ClipHistStore.cs:160", dg160_1); }
                }
            }
            catch (Exception dg163_1) { Diag.Swallow("ClipHistStore.cs:163", dg163_1); }
        }

        public void Add(string t)
        {
            if (t == null || t.Length == 0) return;
            Entry e = new Entry();
            e.Time = DateTime.Now.ToString("MM-dd HH:mm:ss");
            e.Text = t;
            e.Pinned = false;
            Items.Insert(0, e);
            int i = Items.Count - 1;
            while (Items.Count > Max && i >= 0)
            {
                if (!Items[i].Pinned) Items.RemoveAt(i);
                i--;
            }
            Save();
        }

        public void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{\"items\":[");
                for (int i = 0; i < Items.Count; i++)
                {
                    if (i > 0) sb.Append(",");
                    sb.Append("{\"t\":\"").Append(Items[i].Time).Append("\",\"x\":\"").Append(Prot(Items[i].Text))
                      .Append("\",\"p\":").Append(Items[i].Pinned ? "true" : "false")
                      .Append(",\"k\":\"").Append(Items[i].Kind).Append("\",\"f\":\"").Append(Items[i].Img).Append("\"}");
                }
                sb.Append("]}");
                string payload = sb.ToString();
                string enc = Prot(payload);
                if (enc.Length == 0) return;   // DPAPI 失败时不写明文
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, "C1:" + enc, new UTF8Encoding(false));
                try { if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); }
                catch (Exception dg203_1)
                {
                    Diag.Swallow("ClipHistStore.cs:203", dg203_1);
                    // File.Replace 在不支持的目标卷上会失败，退化为覆盖复制
                    File.Copy(tmp, FilePath, true);
                    try { File.Delete(tmp); } catch (Exception dg207_1) { Diag.Swallow("ClipHistStore.cs:207", dg207_1); }
                }
            }
            catch (Exception dg199_1) { Diag.Swallow("ClipHistStore.cs:199", dg199_1); }
        }

        public void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                string raw = File.ReadAllText(FilePath, Encoding.UTF8);
                if (raw.Length < 10) return;
                if (raw.StartsWith("C1:", StringComparison.Ordinal))
                {
                    string js0 = Unprot(raw.Substring(3));
                    if (js0.Length == 0) return;
                    raw = js0;
                }
                JavaScriptSerializer js = new JavaScriptSerializer();
                object root = js.DeserializeObject(raw);
                System.Collections.Generic.IDictionary<string, object> rd = root as System.Collections.Generic.IDictionary<string, object>;
                if (rd == null || !rd.ContainsKey("items")) return;
                System.Collections.IEnumerable arr = rd["items"] as System.Collections.IEnumerable;
                if (arr == null) return;
                foreach (object o in arr)
                {
                    System.Collections.Generic.IDictionary<string, object> d = o as System.Collections.Generic.IDictionary<string, object>;
                    if (d == null) continue;
                    Entry e = new Entry();
                    e.Time = d.ContainsKey("t") ? Convert.ToString(d["t"]) : "";
                    e.Text = d.ContainsKey("x") ? Unprot(Convert.ToString(d["x"])) : "";
                    e.Pinned = d.ContainsKey("p") && Convert.ToBoolean(d["p"]);
                    if (d.ContainsKey("k")) e.Kind = Convert.ToString(d["k"]);
                    if (d.ContainsKey("f")) e.Img = Convert.ToString(d["f"]);
                    if (e.Text.Length > 0) Items.Add(e);
                }
                if (MigratePlainImages()) Save();
            }
            catch
            {
                // v14.0：解析失败不要静默吞掉再被下一次 Save 覆盖 —— 先把坏文件备份成 .bad
                try
                {
                    if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bad", true);
                }
                catch (Exception dg235_1) { Diag.Swallow("ClipHistStore.cs:235", dg235_1); }
            }
        }

        public void ClearUnpinned()
        {
            for (int i = Items.Count - 1; i >= 0; i--)
            {
                if (Items[i].Pinned) continue;
                string f = ImgFull(Items[i]);
                if (Items[i].Kind == "i" && f.Length > 0) { try { if (File.Exists(f)) File.Delete(f); } catch (Exception dg245_1) { Diag.Swallow("ClipHistStore.cs:245", dg245_1); } }
                Items.RemoveAt(i);
            }
            Save();
        }

        static bool NotPinned(Entry e) { return !e.Pinned; }

        public static string Preview(string s, int max)
        {
            if (s == null) return "";
            string t = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (t.IndexOf("  ") >= 0) t = t.Replace("  ", " ");
            if (t.Length > max) t = t.Substring(0, max) + "…";
            return t;
        }
    }
}

