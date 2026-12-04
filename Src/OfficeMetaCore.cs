using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace ShutdownTool
{
    /// <summary>v19.37 Office OOXML 元数据清理：只改 docProps，不碰正文、不改编码、不覆盖原文件。</summary>
    static class OfficeMetaCore
    {
        public static readonly string[] Exts = new string[] { ".docx", ".docm", ".xlsx", ".xlsm", ".pptx", ".pptm" };

        public class Options
        {
            public bool Author = true;
            public bool Company = true;
            public bool Custom = true;
            public bool Timestamps = true;
        }

        public class Field
        {
            public string Part;
            public string Name;
            public string Value;
        }

        public class Result
        {
            public bool Ok;
            public string Output;
            public string Error;
            public int Removed;
            public readonly List<string> Details = new List<string>();
        }

        public static bool Supported(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            for (int i = 0; i < Exts.Length; i++) if (Exts[i] == ext) return true;
            return false;
        }

        public static string Filter()
        {
            return "Office 文档|*.docx;*.docm;*.xlsx;*.xlsm;*.pptx;*.pptm|所有文件|*.*";
        }

        public static string DefaultOutput(string source)
        {
            string dir = Path.GetDirectoryName(source);
            string name = Path.GetFileNameWithoutExtension(source);
            string ext = Path.GetExtension(source);
            string dst = Path.Combine(dir, name + "_clean" + ext);
            int n = 2;
            while (File.Exists(dst))
            {
                dst = Path.Combine(dir, name + "_clean (" + n + ")" + ext);
                n++;
            }
            return dst;
        }

        public static List<Field> Inspect(string path)
        {
            List<Field> list = new List<Field>();
            if (!File.Exists(path)) return list;
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    ReadFields(zip, "docProps/core.xml", list);
                    ReadFields(zip, "docProps/app.xml", list);
                    ReadFields(zip, "docProps/custom.xml", list);
                }
            }
            catch (Exception ex)
            {
                Field f = new Field();
                f.Part = "读取";
                f.Name = "错误";
                f.Value = ex.Message;
                list.Add(f);
            }
            return list;
        }

        static void ReadFields(ZipArchive zip, string part, List<Field> list)
        {
            ZipArchiveEntry entry = zip.GetEntry(part);
            if (entry == null) return;
            try
            {
                XmlDocument doc = new XmlDocument();
                doc.PreserveWhitespace = true;
                using (Stream s = entry.Open()) doc.Load(s);
                XmlNodeList nodes = doc.GetElementsByTagName("*");
                foreach (XmlNode node in nodes)
                {
                    if (node.ChildNodes.Count != 1 || node.FirstChild.NodeType != XmlNodeType.Text) continue;
                    Field f = new Field();
                    f.Part = part.Replace("docProps/", "").Replace(".xml", "");
                    f.Name = node.LocalName;
                    f.Value = node.InnerText;
                    list.Add(f);
                }
            }
            catch (Exception dg)
            {
                Diag.Swallow("OfficeMetaCore.cs:read", dg);
            }
        }

        public static Result Clean(string source, string output, Options opt)
        {
            Result r = new Result();
            try
            {
                if (!File.Exists(source)) throw new FileNotFoundException("源文件不存在", source);
                if (!Supported(source)) throw new InvalidOperationException("只支持 docx / docm / xlsx / xlsm / pptx / pptm");
                if (opt == null) opt = new Options();
                if (string.IsNullOrEmpty(output)) output = DefaultOutput(source);
                if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(output), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("输出不能覆盖原文件");

                string dir = Path.GetDirectoryName(output);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.Copy(source, output, true);

                using (ZipArchive zip = ZipFile.Open(output, ZipArchiveMode.Update))
                {
                    CleanPart(zip, "docProps/core.xml", opt, r);
                    CleanPart(zip, "docProps/app.xml", opt, r);
                    CleanPart(zip, "docProps/custom.xml", opt, r);
                    if (opt.Timestamps) NormalizeZipTimes(zip);
                }

                r.Ok = true;
                r.Output = output;
                return r;
            }
            catch (Exception ex)
            {
                r.Ok = false;
                r.Error = ex.Message;
                try { if (File.Exists(output) && !string.Equals(source, output, StringComparison.OrdinalIgnoreCase)) File.Delete(output); }
                catch (Exception dg) { Diag.Swallow("OfficeMetaCore.cs:rollback", dg); }
                return r;
            }
        }

        static void CleanPart(ZipArchive zip, string part, Options opt, Result r)
        {
            ZipArchiveEntry entry = zip.GetEntry(part);
            if (entry == null) return;

            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            using (Stream s = entry.Open()) doc.Load(s);

            int removed = 0;
            if (part.EndsWith("core.xml", StringComparison.OrdinalIgnoreCase))
            {
                if (opt.Author) removed += Remove(doc, new string[] { "creator", "lastModifiedBy" });
                if (opt.Timestamps) removed += Remove(doc, new string[] { "created", "modified", "revision", "lastPrinted" });
            }
            else if (part.EndsWith("app.xml", StringComparison.OrdinalIgnoreCase))
            {
                if (opt.Company) removed += Remove(doc, new string[] { "Company", "Manager" });
            }
            else if (part.EndsWith("custom.xml", StringComparison.OrdinalIgnoreCase))
            {
                if (opt.Custom)
                {
                    XmlNode root = doc.DocumentElement;
                    if (root != null)
                    {
                        while (root.HasChildNodes)
                        {
                            root.RemoveChild(root.FirstChild);
                            removed++;
                        }
                    }
                }
            }

            if (removed <= 0) return;
            r.Removed += removed;
            r.Details.Add(part + " 清除 " + removed + " 个字段");

            using (Stream s = entry.Open())
            {
                s.SetLength(0);
                XmlWriterSettings ws = new XmlWriterSettings();
                ws.Encoding = new UTF8Encoding(false);
                ws.Indent = false;
                ws.OmitXmlDeclaration = false;
                using (XmlWriter w = XmlWriter.Create(s, ws))
                {
                    doc.Save(w);
                }
            }
        }

        // OOXML 的 docProps 清干净后，ZIP 条目自身仍会保留原文件的修改时间。
        // 统一重置条目时间，避免“元数据已清但时间戳还在”的隐私缺口。
        static void NormalizeZipTimes(ZipArchive zip)
        {
            DateTime stamp = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local);
            foreach (ZipArchiveEntry e in zip.Entries)
            {
                try { e.LastWriteTime = stamp; } catch (Exception dg) { Diag.Swallow("OfficeMetaCore.cs:zt", dg); }
            }
        }

        static int Remove(XmlDocument doc, string[] names)
        {
            int n = 0;
            foreach (string name in names)
            {
                List<XmlNode> hit = new List<XmlNode>();
                XmlNodeList all = doc.GetElementsByTagName("*");
                foreach (XmlNode node in all)
                    if (string.Equals(node.LocalName, name, StringComparison.OrdinalIgnoreCase)) hit.Add(node);
                for (int i = 0; i < hit.Count; i++)
                {
                    XmlNode node = hit[i];
                    if (node.ParentNode != null)
                    {
                        node.ParentNode.RemoveChild(node);
                        n++;
                    }
                }
            }
            return n;
        }

        public static string SelfTest()
        {
            StringBuilder sb = new StringBuilder();
            string d = Path.Combine(Path.GetTempPath(), "mtb_officemeta_test");
            try
            {
                if (Directory.Exists(d)) Directory.Delete(d, true);
                Directory.CreateDirectory(d);
                string src = Path.Combine(d, "test.docx");
                using (ZipArchive zip = ZipFile.Open(src, ZipArchiveMode.Create))
                {
                    Add(zip, "[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"xml\" ContentType=\"application/xml\"/></Types>");
                    Add(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"/>");
                    Add(zip, "word/document.xml", "<document>keep-me</document>");
                    Add(zip, "docProps/core.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\"><dc:creator>Alice</dc:creator><cp:lastModifiedBy>Bob</cp:lastModifiedBy><dcterms:created>2026-01-01T00:00:00Z</dcterms:created></cp:coreProperties>");
                    Add(zip, "docProps/app.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\"><Company>ACME</Company><Manager>Boss</Manager><Application>Word</Application></Properties>");
                    Add(zip, "docProps/custom.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/custom-properties\"><property name=\"secret\">x</property></Properties>");
                }

                Options o = new Options();
                Result r = Clean(src, DefaultOutput(src), o);
                sb.AppendLine("clean_ok=" + r.Ok + " removed=" + r.Removed + " err=" + r.Error);
                sb.AppendLine("out_exists=" + File.Exists(r.Output));
                using (ZipArchive zip = ZipFile.OpenRead(r.Output))
                {
                    string core = Read(zip, "docProps/core.xml");
                    string app = Read(zip, "docProps/app.xml");
                    string custom = Read(zip, "docProps/custom.xml");
                    string doc = Read(zip, "word/document.xml");
                    sb.AppendLine("creator_removed=" + (!core.Contains("Alice") && !core.Contains("creator")));
                    sb.AppendLine("company_removed=" + (!app.Contains("ACME") && !app.Contains("Company")));
                    sb.AppendLine("custom_empty=" + (!custom.Contains("secret")));
                    sb.AppendLine("document_kept=" + doc.Contains("keep-me"));
                }
                sb.AppendLine("source_untouched=" + File.Exists(src));
            }
            catch (Exception ex) { sb.AppendLine("EX " + ex); }
            finally { try { Directory.Delete(d, true); } catch (Exception dg) { Diag.Swallow("OfficeMetaCore.cs:cleanup", dg); } }
            return sb.ToString();
        }

        static void Add(ZipArchive zip, string name, string text)
        {
            ZipArchiveEntry e = zip.CreateEntry(name);
            using (Stream s = e.Open())
            using (StreamWriter w = new StreamWriter(s, new UTF8Encoding(false)))
                w.Write(text);
        }

        static string Read(ZipArchive zip, string name)
        {
            ZipArchiveEntry e = zip.GetEntry(name);
            if (e == null) return "";
            using (Stream s = e.Open())
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
        }
    }
}
