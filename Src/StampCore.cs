using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ShutdownTool
{
    /// <summary>v19.37 文件时间戳批量：统一设置 / 整体偏移，先预览后写入，可撤销最近一次。</summary>
    static class StampCore
    {
        public class Options
        {
            public bool Creation = true;
            public bool Modified = true;
            public bool Access = true;
            public bool Recursive = true;
            public bool Exact = false;
            public DateTime ExactTime = DateTime.Now;
            public long OffsetSeconds = 0;
        }

        public class Row
        {
            public string Path;
            public DateTime OldCreation;
            public DateTime OldModified;
            public DateTime OldAccess;
            public DateTime NewCreation;
            public DateTime NewModified;
            public DateTime NewAccess;
            public string Error;
        }

        public class Snapshot
        {
            public string Path;
            public DateTime Creation;
            public DateTime Modified;
            public DateTime Access;
        }

        public static List<string> Enumerate(string folder, bool recursive)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return list;
            string[] files;
            try
            {
                files = Directory.GetFiles(folder, "*.*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
            }
            catch (Exception) { return list; }
            for (int i = 0; i < files.Length; i++) list.Add(files[i]);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static List<Row> Preview(List<string> files, Options opt)
        {
            List<Row> rows = new List<Row>();
            if (files == null) return rows;
            for (int i = 0; i < files.Count; i++)
            {
                string p = files[i];
                Row r = new Row();
                r.Path = p;
                try
                {
                    r.OldCreation = File.GetCreationTime(p);
                    r.OldModified = File.GetLastWriteTime(p);
                    r.OldAccess = File.GetLastAccessTime(p);
                    r.NewCreation = opt.Exact ? opt.ExactTime : AddSeconds(r.OldCreation, opt.OffsetSeconds);
                    r.NewModified = opt.Exact ? opt.ExactTime : AddSeconds(r.OldModified, opt.OffsetSeconds);
                    r.NewAccess = opt.Exact ? opt.ExactTime : AddSeconds(r.OldAccess, opt.OffsetSeconds);
                }
                catch (Exception ex)
                {
                    r.Error = ex.Message;
                }
                rows.Add(r);
            }
            return rows;
        }

        static DateTime AddSeconds(DateTime t, long seconds)
        {
            try
            {
                DateTime n = t.AddSeconds(seconds);
                if (n.Year < 1601) return new DateTime(1601, 1, 1, 0, 0, 0, t.Kind);
                return n;
            }
            catch (Exception)
            {
                return seconds < 0 ? new DateTime(1601, 1, 1, 0, 0, 0, t.Kind) : new DateTime(9999, 12, 31, 23, 59, 59, t.Kind);
            }
        }

        public static int Apply(List<Row> rows, Options opt, out string error, List<Snapshot> undo)
        {
            error = "";
            int ok = 0;
            if (rows == null) return 0;
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                if (r.Error != null && r.Error.Length > 0) continue;
                try
                {
                    Snapshot s = new Snapshot();
                    s.Path = r.Path;
                    s.Creation = r.OldCreation;
                    s.Modified = r.OldModified;
                    s.Access = r.OldAccess;
                    if (undo != null) undo.Add(s);

                    if (opt.Creation) File.SetCreationTime(r.Path, r.NewCreation);
                    if (opt.Modified) File.SetLastWriteTime(r.Path, r.NewModified);
                    if (opt.Access) File.SetLastAccessTime(r.Path, r.NewAccess);
                    ok++;
                }
                catch (Exception ex)
                {
                    r.Error = ex.Message;
                }
            }
            return ok;
        }

        public static int Restore(List<Snapshot> undo, out string error)
        {
            error = "";
            int ok = 0;
            if (undo == null) return 0;
            for (int i = undo.Count - 1; i >= 0; i--)
            {
                Snapshot s = undo[i];
                try
                {
                    File.SetCreationTime(s.Path, s.Creation);
                    File.SetLastWriteTime(s.Path, s.Modified);
                    File.SetLastAccessTime(s.Path, s.Access);
                    ok++;
                }
                catch (Exception ex) { error = ex.Message; }
            }
            return ok;
        }

        public static string Format(DateTime t)
        {
            return t.ToString("yyyy-MM-dd HH:mm:ss");
        }

        public static string SelfTest()
        {
            StringBuilder sb = new StringBuilder();
            string d = Path.Combine(Path.GetTempPath(), "mtb_stamp_test");
            try
            {
                if (Directory.Exists(d)) Directory.Delete(d, true);
                Directory.CreateDirectory(d);
                string f = Path.Combine(d, "a.txt");
                File.WriteAllText(f, "stamp");
                DateTime baseTime = new DateTime(2026, 1, 2, 3, 4, 5);
                File.SetCreationTime(f, baseTime);
                File.SetLastWriteTime(f, baseTime);
                File.SetLastAccessTime(f, baseTime);

                Options o = new Options();
                o.Exact = false;
                o.OffsetSeconds = 3600;
                List<string> files = Enumerate(d, true);
                List<Row> rows = Preview(files, o);
                sb.AppendLine("files=" + files.Count + " rows=" + rows.Count);
                string err = "";
                List<Snapshot> undo = new List<Snapshot>();
                int n = Apply(rows, o, out err, undo);
                DateTime after = File.GetLastWriteTime(f);
                sb.AppendLine("apply=" + n + " err=" + err);
                sb.AppendLine("shift_ok=" + (Math.Abs((after - baseTime.AddHours(1)).TotalSeconds) < 2));
                int back = Restore(undo, out err);
                DateTime restored = File.GetLastWriteTime(f);
                sb.AppendLine("restore=" + back + " err=" + err);
                sb.AppendLine("restore_ok=" + (Math.Abs((restored - baseTime).TotalSeconds) < 2));
            }
            catch (Exception ex) { sb.AppendLine("EX " + ex); }
            finally { try { Directory.Delete(d, true); } catch (Exception dg) { Diag.Swallow("StampCore.cs:cleanup", dg); } }
            return sb.ToString();
        }
    }
}
