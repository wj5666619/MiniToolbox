using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace ShutdownTool
{
    /// <summary>PDF 页面管理：缩略图用 Windows 自带渲染，页序/删页/旋转/拆分/压缩用 qpdf。</summary>
    static class PdfPagesCore
    {
        public static bool QpdfReady { get { return EnhanceRuntime.Qpdf().Length > 0; } }

        public static string RunQpdf(string args, out int code)
        {
            code = -1;
            string log = EnhanceRuntime.Run(EnhanceRuntime.Qpdf(), args, 180000, out code);
            if (code != 0) return "qpdf 退出码 " + code + "\n" + EnhanceRuntime.Tail(log, 1000);
            return "";
        }

        public static bool RenderAll(string file, int maxPages, int width, Action<int, int, Bitmap> onPage, out string err)
        {
            err = "";
            PdfDocument doc = null;
            try
            {
                // WinRT 的 GetFileFromPathAsync 不接受带 .. 的相对路径；统一先转绝对路径。
                file = Path.GetFullPath(file);
                StorageFile sf = StorageFile.GetFileFromPathAsync(file).AsTask().Result;
                doc = PdfDocument.LoadFromFileAsync(sf).AsTask().Result;
                int count = (int)doc.PageCount;
                int n = maxPages > 0 && count > maxPages ? maxPages : count;
                for (int i = 0; i < n; i++)
                {
                    PdfPage page = null;
                    InMemoryRandomAccessStream stream = null;
                    Bitmap bmp = null;
                    try
                    {
                        page = doc.GetPage((uint)i);
                        PdfPageRenderOptions opt = new PdfPageRenderOptions();
                        opt.DestinationWidth = (uint)Math.Max(80, width);
                        stream = new InMemoryRandomAccessStream();
                        page.RenderToStreamAsync(stream, opt).AsTask().Wait();
                        stream.Seek(0);
                        using (MemoryStream ms = new MemoryStream())
                        {
                            stream.AsStreamForRead().CopyTo(ms);
                            bmp = new Bitmap(new MemoryStream(ms.ToArray()));
                        }
                        if (onPage != null) onPage(i, count, bmp);
                        bmp = null; // 交给界面接管
                    }
                    catch (Exception ex)
                    {
                        if (bmp != null) { try { bmp.Dispose(); } catch { } }
                        err = "第 " + (i + 1) + " 页渲染失败：" + ex.Message;
                        return false;
                    }
                    finally
                    {
                        try { if (stream != null) stream.Dispose(); } catch { }
                        try { if (page != null) page.Dispose(); } catch { }
                        EnhanceRuntime.TrimQuiet();
                    }
                }
                return true;
            }
            catch (Exception ex) { err = ex.GetType().Name + "：" + ex.Message + (ex.InnerException != null ? " / " + ex.InnerException.Message : ""); return false; }
        }

        static string Range(List<int> pages)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < pages.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(pages[i]);
            }
            return sb.ToString();
        }

        public static string Save(string src, string outFile, List<int> pages, List<int> rotations)
        {
            if (!QpdfReady) return "缺少 qpdf 组件：先在「PDF 工具箱」下载";
            if (pages == null || pages.Count == 0) return "没有可保存的页面";
            if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(outFile), StringComparison.OrdinalIgnoreCase))
                return "输出不能覆盖原 PDF";
            string temp1 = Path.Combine(Path.GetTempPath(), "mtb_pdfsel_" + DateTime.Now.Ticks + ".pdf");
            string temp2 = Path.Combine(Path.GetTempPath(), "mtb_pdfrot_" + DateTime.Now.Ticks + ".pdf");
            string current = "";
            try
            {
                int code = -1;
                string err = RunQpdf(PdfCore.Quote(src) + " --pages " + PdfCore.Quote(src) + " " + Range(pages) + " -- " + PdfCore.Quote(temp1), out code);
                if (err.Length > 0) return err;

                bool needRot = false;
                for (int i = 0; i < rotations.Count; i++) if (rotations[i] % 360 != 0) { needRot = true; break; }
                current = temp1;
                if (needRot)
                {
                    // 按输出页序分组旋转；qpdf 的页号从 1 开始。
                    int[] groups = new int[] { 90, 180, 270 };
                    foreach (int ang in groups)
                    {
                        List<int> idx = new List<int>();
                        for (int i = 0; i < rotations.Count; i++)
                            if (((rotations[i] % 360) + 360) % 360 == ang) idx.Add(i + 1);
                        if (idx.Count == 0) continue;
                        err = RunQpdf("--rotate=+" + ang + ":" + Range(idx) + " -- " + PdfCore.Quote(current) + " " + PdfCore.Quote(temp2), out code);
                        if (err.Length > 0) return err;
                        try { if (File.Exists(current) && current != temp2) File.Delete(current); } catch { }
                        current = temp2;
                        temp2 = Path.Combine(Path.GetTempPath(), "mtb_pdfrot2_" + DateTime.Now.Ticks + ".pdf");
                    }
                }
                string dir = Path.GetDirectoryName(outFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(outFile)) File.Delete(outFile);
                File.Copy(current, outFile, true);
                return "";
            }
            catch (Exception ex) { return ex.Message; }
            finally
            {
                try { if (File.Exists(temp1)) File.Delete(temp1); } catch { }
                try { if (File.Exists(temp2)) File.Delete(temp2); } catch { }
                try { if (current.Length > 0 && current != temp1 && current != temp2 && File.Exists(current)) File.Delete(current); } catch { }
            }
        }

        public static string Compress(string src, string outFile)
        {
            if (!QpdfReady) return "缺少 qpdf 组件";
            int code = -1;
            return RunQpdf("--compress-streams=y --object-streams=generate --recompress-flate --compression-level=9 " +
                PdfCore.Quote(src) + " " + PdfCore.Quote(outFile), out code);
        }
    }
}
