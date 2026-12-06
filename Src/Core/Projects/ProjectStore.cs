using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ShutdownTool
{
    /// <summary>
    /// v20 Phase 0：工程文件存储。先支持 JSON 文本和对象，原子写 + .bak 回退。
    /// 媒体工程、系统变更计划后续都走这里，不再散落多个 txt。
    /// </summary>
    internal static class ProjectStore
    {
        static string root = "";

        public static void Init(string baseDir)
        {
            if (baseDir == null || baseDir.Length == 0) return;
            try
            {
                root = Path.Combine(baseDir, "projects");
                if (!Directory.Exists(root)) Directory.CreateDirectory(root);
            }
            catch (Exception ex) { Diag.Swallow("ProjectStore.Init", ex); }
        }

        public static string Root { get { return root; } }

        public static string Resolve(string relative)
        {
            if (root.Length == 0) throw new InvalidOperationException("ProjectStore 未初始化");
            string rel = relative == null ? "" : relative.Trim();
            if (rel.Length == 0) return root;
            string full = Path.GetFullPath(Path.Combine(root, rel));
            string rootFull = Path.GetFullPath(root);
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("工程路径越界：" + rel);
            return full;
        }

        public static bool SaveText(string relative, string text)
        {
            try
            {
                string path = Resolve(relative);
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text ?? "", new UTF8Encoding(false));

                if (File.Exists(path))
                {
                    string bak = path + ".bak";
                    try { File.Replace(tmp, path, bak, true); }
                    catch
                    {
                        try { File.Copy(path, bak, true); } catch { }
                        File.Delete(path);
                        File.Move(tmp, path);
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }
                return true;
            }
            catch (Exception ex)
            {
                Diag.Warn("工程保存失败 " + relative + "：" + ex.Message);
                return false;
            }
        }

        public static string LoadText(string relative, string fallback)
        {
            try
            {
                string path = Resolve(relative);
                if (File.Exists(path)) return File.ReadAllText(path, Encoding.UTF8);
                string bak = path + ".bak";
                if (File.Exists(bak)) return File.ReadAllText(bak, Encoding.UTF8);
            }
            catch (Exception ex) { Diag.Warn("工程读取失败 " + relative + "：" + ex.Message); }
            return fallback;
        }

        public static bool SaveObject<T>(string relative, T value)
        {
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                return SaveText(relative, js.Serialize(value));
            }
            catch (Exception ex)
            {
                Diag.Warn("工程对象序列化失败 " + relative + "：" + ex.Message);
                return false;
            }
        }

        public static T LoadObject<T>(string relative, T fallback)
        {
            try
            {
                string text = LoadText(relative, null);
                if (text == null || text.Trim().Length == 0) return fallback;
                JavaScriptSerializer js = new JavaScriptSerializer();
                T value = js.Deserialize<T>(text);
                return value == null ? fallback : value;
            }
            catch (Exception ex)
            {
                Diag.Warn("工程对象解析失败 " + relative + "：" + ex.Message);
                return fallback;
            }
        }
    }
}
