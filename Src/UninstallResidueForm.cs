using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShutdownTool
{
    static class UninstallResidueCore
    {
        public class Item
        {
            public string Kind;
            public string Name;
            public string Path;
            public string Detail;
        }

        public static List<Item> Scan()
        {
            List<Item> list = new List<Item>();
            List<Item> orphans = new List<Item>();
            ScanUninstall(list, orphans);
            ScanServices(list);
            ScanSuspectDirs(list, orphans);
            return list;
        }

        static void ScanUninstall(List<Item> list, List<Item> orphans)
        {
            string[] subs = new string[] { @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                                           @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall" };
            RegistryHive[] hives = new RegistryHive[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine };
            foreach (RegistryHive hive in hives)
            {
                foreach (string sub in subs)
                {
                    RegistryKey root = null;
                    try
                    {
                        root = RegistryKey.OpenBaseKey(hive, RegistryView.Default).OpenSubKey(sub);
                        if (root == null) continue;
                        string[] names = root.GetSubKeyNames();
                        for (int i = 0; i < names.Length; i++)
                        {
                            RegistryKey k = null;
                            try
                            {
                                k = root.OpenSubKey(names[i]);
                                if (k == null) continue;
                                string name = Str(k, "DisplayName");
                                if (name.Length == 0) continue;
                                if (Str(k, "SystemComponent") == "1") continue;
                                if (Str(k, "ParentKeyName").Length > 0) continue;
                                string release = Str(k, "ReleaseType");
                                if (release == "Update" || release == "Hotfix" || release == "Security Update") continue;

                                string loc = Expand(Str(k, "InstallLocation").Trim().Trim('"'));
                                string un = Str(k, "UninstallString");
                                string exe = ExeFromCommand(un);
                                bool badLoc = loc.Length > 0 && !Directory.Exists(loc);
                                bool badExe = exe.Length > 0 && !File.Exists(exe);
                                if (!badLoc && !badExe) continue;

                                Item it = new Item();
                                it.Kind = "孤立卸载项";
                                it.Name = name;
                                it.Path = badLoc ? loc : exe;
                                List<string> why = new List<string>();
                                if (badLoc) why.Add("安装目录不存在");
                                if (badExe) why.Add("卸载程序不存在");
                                it.Detail = string.Join("；", why.ToArray());
                                list.Add(it);
                                orphans.Add(it);
                            }
                            catch { }
                            finally { Close(k); }
                        }
                    }
                    catch { }
                    finally { Close(root); }
                }
            }
        }

        static void ScanServices(List<Item> list)
        {
            RegistryKey root = null;
            try
            {
                root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Default)
                    .OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
                if (root == null) return;
                string[] names = root.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegistryKey k = null;
                    try
                    {
                        k = root.OpenSubKey(names[i]);
                        if (k == null) continue;
                        string image = Str(k, "ImagePath");
                        string exe = ExeFromCommand(image);
                        if (exe.Length == 0 || File.Exists(exe)) continue;
                        if (exe.IndexOf("svchost.exe", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        Item it = new Item();
                        it.Kind = "孤立服务";
                        it.Name = names[i];
                        it.Path = exe;
                        it.Detail = "服务指向的可执行文件不存在";
                        list.Add(it);
                    }
                    catch { }
                    finally { Close(k); }
                }
            }
            catch { }
            finally { Close(root); }
        }

        static void ScanSuspectDirs(List<Item> list, List<Item> orphans)
        {
            if (orphans.Count == 0) return;
            List<string> roots = new List<string>();
            AddEnv(roots, "LOCALAPPDATA");
            AddEnv(roots, "APPDATA");
            AddEnv(roots, "ProgramData");
            AddEnv(roots, "ProgramFiles");
            AddEnv(roots, "ProgramFiles(x86)");
            if (roots.Count == 0) return;

            int checkedOrphans = 0;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Item o in orphans)
            {
                if (checkedOrphans++ >= 30) break;
                string key = Norm(o.Name);
                if (key.Length < 6 || Generic(key)) continue;
                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    string[] dirs;
                    try { dirs = Directory.GetDirectories(root); } catch { continue; }
                    for (int i = 0; i < dirs.Length && i < 800; i++)
                    {
                        string leaf = Norm(Path.GetFileName(dirs[i]));
                        if (leaf.Length < 6 || Generic(leaf)) continue;
                        if (!(leaf.StartsWith(key, StringComparison.Ordinal) || key.StartsWith(leaf, StringComparison.Ordinal))) continue;
                        if (Math.Abs(leaf.Length - key.Length) > 16) continue;
                        if (!seen.Add(dirs[i])) continue;
                        Item it = new Item();
                        it.Kind = "疑似残留目录";
                        it.Name = Path.GetFileName(dirs[i]);
                        it.Path = dirs[i];
                        it.Detail = "与孤立应用「" + o.Name + "」名称相近；只读，请人工确认";
                        list.Add(it);
                    }
                }
            }
        }

        static void AddEnv(List<string> roots, string name)
        {
            string v = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrEmpty(v) && Directory.Exists(v) && !roots.Contains(v)) roots.Add(v);
        }

        static string Norm(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = char.ToLowerInvariant(s[i]);
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        static bool Generic(string key)
        {
            string[] words = { "microsoft", "windows", "commonfiles", "programfiles", "programdata",
                               "temp", "packages", "system", "update", "visualstudio", "vcredist",
                               "dotnet", "nvidia", "intel", "realtek", "amd", "adobe", "google",
                               "mozilla", "apple", "steam", "epicgames", "tencent", "360",
                               "huorong", "kingsoft" };
            for (int i = 0; i < words.Length; i++)
                if (key == words[i] || key.StartsWith(words[i], StringComparison.Ordinal)) return true;
            return false;
        }

        public static string ExeFromCommand(string cmd)
        {
            if (cmd == null) return "";
            string s = cmd.Trim();
            if (s.Length == 0) return "";
            if (s.StartsWith("\""))
            {
                int e = s.IndexOf('"', 1);
                if (e > 0) s = s.Substring(1, e - 1);
            }
            else
            {
                int e = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                if (e >= 0) s = s.Substring(0, e + 4);
            }
            s = s.Trim();
            if (s.Length == 0) return "";
            if (s.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0) return "";
            if (s.StartsWith("\\??\\")) s = s.Substring(4);
            if (s.StartsWith("\\SystemRoot\\")) s = Path.Combine(Environment.GetEnvironmentVariable("SystemRoot") ?? "C:\\Windows", s.Substring(12));
            s = Environment.ExpandEnvironmentVariables(s);
            if (!s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "";
            // 裸命令名（rundll32.exe / cmd.exe 之类）先按 System32 解析；解析不到就当作系统命令，不报孤立。
            if (s.IndexOf('\\') < 0 && s.IndexOf('/') < 0 && s.IndexOf(':') < 0)
            {
                string sys = Path.Combine(Environment.SystemDirectory, s);
                if (File.Exists(sys)) return sys;
                string path = Environment.GetEnvironmentVariable("PATH") ?? "";
                string[] seg = path.Split(';');
                for (int i = 0; i < seg.Length; i++)
                {
                    string p = seg[i].Trim();
                    if (p.Length == 0) continue;
                    try { if (File.Exists(Path.Combine(p, s))) return Path.Combine(p, s); } catch { }
                }
                return "";
            }
            return s;
        }

        static string Str(RegistryKey k, string name)
        {
            try
            {
                object o = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                return o == null ? "" : Convert.ToString(o).Trim();
            }
            catch { return ""; }
        }

        static string Expand(string s)
        {
            if (s == null) return "";
            try { return Environment.ExpandEnvironmentVariables(s.Trim().Trim('"')); }
            catch { return s; }
        }

        static void Close(RegistryKey k)
        {
            if (k != null) try { k.Close(); } catch { }
        }

        public static void Export(List<Item> list, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("类型,名称,路径,说明");
            foreach (Item it in list)
            {
                sb.Append(Csv(it.Kind)).Append(',')
                  .Append(Csv(it.Name)).Append(',')
                  .Append(Csv(it.Path)).Append(',')
                  .Append(Csv(it.Detail)).AppendLine();
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        static string Csv(string s)
        {
            if (s == null) return "";
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        public static bool IsAdmin()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    class UninstallResidueForm : Form
    {
        ListView lv;
        Label info;
        Label status;
        List<UninstallResidueCore.Item> data = new List<UninstallResidueCore.Item>();

        public UninstallResidueForm()
        {
            Text = "卸载残留扫描 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(940, 620);
            MinimumSize = new Size(900, 620);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } Scan(); };
            EnhanceUi.Head(this, "卸载残留扫描", "只读检查孤立卸载项、孤立服务与疑似残留目录；不自动删除，导出报告后再人工确认");

            info = EnhanceUi.Note("", 24, 88, 620, 20);
            Controls.Add(info);

            Button scan = EnhanceUi.Btn("重新扫描", EnhanceUi.CYAN, 664, 84, 92, 30);
            scan.Click += delegate { Scan(); };
            Controls.Add(scan);

            Button export = EnhanceUi.Btn("导出 CSV", UiKit.A(148, 163, 184), 762, 84, 88, 30);
            export.Click += delegate { ExportCsv(); };
            Controls.Add(export);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 856, 84, 60, 30);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            lv = EnhanceUi.List(new string[] { "类型", "名称", "路径 / 服务", "说明" }, new int[] { 110, 190, 360, 210 }, 24, 120, 892, 430);
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.DoubleClick += delegate { OpenSel(); };
            Controls.Add(lv);

            Button folder = EnhanceUi.Btn("打开所在位置", UiKit.A(96, 165, 250), 24, 562, 130, 32);
            folder.Click += delegate { OpenSel(); };
            Controls.Add(folder);

            Label note = EnhanceUi.Note("删除残留不是本页动作；如需清理，请先导出 CSV 并逐项确认。", 168, 570, 500, 18);
            Controls.Add(note);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 592);
        }

        void Scan()
        {
            Cursor = Cursors.WaitCursor;
            info.Text = "正在扫描注册表、服务与常见目录…";
            Application.DoEvents();
            try
            {
                data = UninstallResidueCore.Scan();
                lv.BeginUpdate();
                lv.Items.Clear();
                for (int i = 0; i < data.Count; i++)
                {
                    UninstallResidueCore.Item it = data[i];
                    ListViewItem li = new ListViewItem(new string[] { it.Kind, it.Name, it.Path, it.Detail });
                    if (it.Kind == "孤立服务") li.ForeColor = EnhanceUi.WARN;
                    else if (it.Kind == "疑似残留目录") li.ForeColor = EnhanceUi.SUB;
                    else li.ForeColor = EnhanceUi.TEXT;
                    lv.Items.Add(li);
                }
                lv.EndUpdate();
                int orphan = 0, svc = 0, dir = 0;
                foreach (UninstallResidueCore.Item it in data)
                {
                    if (it.Kind == "孤立卸载项") orphan++;
                    else if (it.Kind == "孤立服务") svc++;
                    else dir++;
                }
                info.Text = "孤立卸载项 " + orphan + " · 孤立服务 " + svc + " · 疑似残留目录 " + dir +
                            (UninstallResidueCore.IsAdmin() ? " · 管理员" : " · 非管理员（系统级只读）");
                status.Text = data.Count == 0 ? "未发现明显残留；仍建议结合安装记录人工核对。" : "扫描完成，共 " + data.Count + " 项；只读结果，删除需另行确认。";
                status.ForeColor = data.Count == 0 ? EnhanceUi.GREEN : EnhanceUi.SUB;
            }
            catch (Exception ex)
            {
                status.Text = "扫描失败：" + ex.Message;
                status.ForeColor = EnhanceUi.RED;
            }
            finally { Cursor = Cursors.Default; }
        }

        void ExportCsv()
        {
            if (data.Count == 0) { EnhanceUi.Say(this, "没有可导出的结果，先扫描。"); return; }
            string p = EnhanceUi.PickSave(this, "CSV 文件|*.csv", "卸载残留_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            if (p.Length == 0) return;
            try
            {
                UninstallResidueCore.Export(data, p);
                status.Text = "已导出：" + p;
                status.ForeColor = EnhanceUi.GREEN;
            }
            catch (Exception ex)
            {
                status.Text = "导出失败：" + ex.Message;
                status.ForeColor = EnhanceUi.RED;
            }
        }

        void OpenSel()
        {
            if (lv.SelectedItems.Count == 0) { status.Text = "先选中一项。"; return; }
            int i = lv.SelectedIndices[0];
            if (i < 0 || i >= data.Count) return;
            string p = data[i].Path;
            if (p == null || p.Length == 0) { status.Text = "此项没有可打开的路径。"; return; }
            try
            {
                string dir = Directory.Exists(p) ? p : Path.GetDirectoryName(p);
                if (dir != null && Directory.Exists(dir)) System.Diagnostics.Process.Start("explorer.exe", dir);
                else status.Text = "路径不存在。";
            }
            catch (Exception ex) { status.Text = "打开失败：" + ex.Message; }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { EnhanceRuntime.TrimQuiet(); } catch { }
        }
    }
}
