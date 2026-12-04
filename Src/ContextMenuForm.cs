using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShutdownTool
{
    /// <summary>v19.35.3 右键菜单管理器：只做可恢复的启用/停用，改前先导出 .reg。</summary>
    static class ContextMenuCore
    {
        public class Item
        {
            public string Hive;
            public string Relative;
            public string Display;
            public string Scope;
            public string Kind;
            public bool Disabled;
            public string Backup;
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

        public static string BackupDir
        {
            get { return Path.Combine(Application.StartupPath, "右键菜单备份"); }
        }

        static string ManifestPath
        {
            get { return Path.Combine(BackupDir, "禁用清单.tsv"); }
        }

        static string[] Scopes = new string[]
        {
            @"*",
            @"Directory",
            @"Directory\Background",
            @"Folder",
            @"Drive",
            @"AllFilesystemObjects"
        };

        static string ScopeName(string scope)
        {
            if (scope == @"*") return "文件";
            if (scope == @"Directory") return "文件夹";
            if (scope == @"Directory\Background") return "桌面背景";
            if (scope == @"Folder") return "文件夹";
            if (scope == @"Drive") return "驱动器";
            return "所有对象";
        }

        public static List<Item> Scan()
        {
            List<Item> list = new List<Item>();
            for (int s = 0; s < Scopes.Length; s++)
            {
                ScanHive(list, "HKCU", Registry.CurrentUser, @"Software\Classes\" + Scopes[s], Scopes[s]);
                ScanHive(list, "HKLM", Registry.LocalMachine, @"Software\Classes\" + Scopes[s], Scopes[s]);
            }
            AddDisabled(list);
            return list;
        }

        static void ScanHive(List<Item> list, string hive, RegistryKey root, string rel, string scope)
        {
            try
            {
                using (RegistryKey shell = root.OpenSubKey(rel + @"\shell"))
                {
                    if (shell != null)
                    {
                        string[] names = shell.GetSubKeyNames();
                        for (int i = 0; i < names.Length; i++)
                            Add(list, hive, rel + @"\shell\" + names[i], names[i], scope, "动词", root);
                    }
                }
            }
            catch { }
            try
            {
                using (RegistryKey sh = root.OpenSubKey(rel + @"\shellex\ContextMenuHandlers"))
                {
                    if (sh != null)
                    {
                        string[] names = sh.GetSubKeyNames();
                        for (int i = 0; i < names.Length; i++)
                            Add(list, hive, rel + @"\shellex\ContextMenuHandlers\" + names[i], names[i], scope, "扩展", root);
                    }
                }
            }
            catch { }
        }

        static void Add(List<Item> list, string hive, string rel, string name, string scope, string kind, RegistryKey root)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(rel))
                {
                    if (key == null) return;
                    string display = name;
                    object muiverb = key.GetValue("MUIVerb");
                    object def = key.GetValue(null);
                    if (muiverb is string && ((string)muiverb).Length > 0)
                    {
                        string f = Friendly((string)muiverb);
                        display = f.Length > 0 ? f : name;
                    }
                    else if (def is string && ((string)def).Length > 0 && kind == "扩展") display = name + "  " + (string)def;
                    Item it = new Item();
                    it.Hive = hive;
                    it.Relative = rel;
                    it.Display = display;
                    it.Scope = scope;
                    it.Kind = kind;
                    it.Disabled = false;
                    list.Add(it);
                }
            }
            catch { }
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern int SHLoadIndirectString(string source, StringBuilder output, int outputLength, IntPtr reserved);

        static string Friendly(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (!text.StartsWith("@")) return text;
            try
            {
                StringBuilder sb = new StringBuilder(512);
                if (SHLoadIndirectString(text, sb, sb.Capacity, IntPtr.Zero) == 0 && sb.Length > 0)
                    return sb.ToString();
            }
            catch { }
            return "";
        }

        static void AddDisabled(List<Item> list)
        {
            try
            {
                if (!File.Exists(ManifestPath)) return;
                string[] lines = File.ReadAllLines(ManifestPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    string[] p = lines[i].Split('\t');
                    if (p.Length < 6) continue;
                    Item it = new Item();
                    it.Hive = p[0];
                    it.Backup = p[1];
                    it.Relative = p[2];
                    it.Display = p[3];
                    it.Scope = p[4];
                    it.Kind = p[5];
                    it.Disabled = true;
                    list.Add(it);
                }
            }
            catch { }
        }

        public static string Disable(Item it)
        {
            if (it == null) return "没有选中项。";
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            string safe = it.Display.Replace("\\", "_").Replace("/", "_").Replace(":", "_").Replace("*", "_");
            if (safe.Length > 40) safe = safe.Substring(0, 40);
            string file = Path.Combine(BackupDir, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + safe + ".reg");
            string full = it.Hive + @"\" + it.Relative;
            string err;
            if (!Reg("export \"" + full + "\" \"" + file + "\" /y", out err)) return "导出备份失败：" + err;
            try
            {
                RegistryKey root = it.Hive == "HKCU" ? Registry.CurrentUser : Registry.LocalMachine;
                root.DeleteSubKeyTree(it.Relative, false);
            }
            catch (Exception ex)
            {
                // 删除失败就把备份导回去，避免只删了一半。
                string e2;
                Reg("import \"" + file + "\"", out e2);
                return "停用失败，已尝试恢复：" + ex.Message;
            }
            AppendManifest(it.Hive, file, it.Relative, it.Display, it.Scope, it.Kind);
            return "已停用：" + it.Display + "（备份：" + Path.GetFileName(file) + "）";
        }

        public static string Enable(Item it)
        {
            if (it == null) return "没有选中项。";
            if (it.Backup == null || it.Backup.Length == 0 || !File.Exists(it.Backup))
            {
                string found = FindBackup(it.Hive, it.Relative);
                if (found.Length > 0) it.Backup = found;
            }
            if (it.Backup == null || it.Backup.Length == 0 || !File.Exists(it.Backup)) return "备份文件不存在，无法恢复：" + it.Backup;
            string err;
            if (!Reg("import \"" + it.Backup + "\"", out err)) return "恢复失败：" + err;
            RemoveManifest(it.Backup);
            return "已恢复：" + it.Display;
        }

        static string FindBackup(string hive, string rel)
        {
            try
            {
                if (!File.Exists(ManifestPath)) return "";
                string[] lines = File.ReadAllLines(ManifestPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('\t');
                    if (p.Length < 3) continue;
                    if (string.Equals(p[0], hive, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(p[2], rel, StringComparison.OrdinalIgnoreCase))
                        return p[1];
                }
            }
            catch { }
            return "";
        }

        static void AppendManifest(string hive, string backup, string rel, string display, string scope, string kind)
        {
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            string line = Clean(hive) + "\t" + Clean(backup) + "\t" + Clean(rel) + "\t" + Clean(display) + "\t" + Clean(scope) + "\t" + Clean(kind);
            File.AppendAllText(ManifestPath, line + "\r\n", Encoding.UTF8);
        }

        static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("\t", " ").Replace("\r", "").Replace("\n", " ");
        }

        static void RemoveManifest(string backup)
        {
            try
            {
                if (!File.Exists(ManifestPath)) return;
                string[] lines = File.ReadAllLines(ManifestPath, Encoding.UTF8);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Length == 0) continue;
                    string[] p = lines[i].Split('\t');
                    if (p.Length >= 2 && string.Equals(p[1], backup, StringComparison.OrdinalIgnoreCase)) continue;
                    sb.AppendLine(lines[i]);
                }
                File.WriteAllText(ManifestPath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        static bool Reg(string args, out string err)
        {
            err = "";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("reg.exe", args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Process p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode == 0) return true;
                err = (e + " " + o).Trim();
                return false;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
        }
    }

    class ContextMenuForm : Form
    {
        ListView list;
        Label adminState;
        Label status;
        TextBox log;
        volatile bool busy;

        public ContextMenuForm()
        {
            Text = "右键菜单管理 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 600);
            MinimumSize = new Size(860, 600);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "右键菜单管理", "只做可恢复的启用 / 停用；改前导出 .reg，不直接永久删除");

            adminState = new Label();
            adminState.ForeColor = ContextMenuCore.IsAdmin() ? EnhanceUi.GREEN : EnhanceUi.WARN;
            adminState.Font = new Font("Microsoft YaHei UI", 8.5F);
            adminState.Location = new Point(24, 96);
            adminState.Size = new Size(812, 20);
            adminState.Text = ContextMenuCore.IsAdmin()
                ? "当前为管理员：可管理系统级菜单项。"
                : "当前非管理员：可查看用户级菜单；系统级停用需要管理员权限。";
            Controls.Add(adminState);

            list = EnhanceUi.List(new string[] { "名称", "位置", "类型", "状态" },
                new int[] { 330, 150, 120, 120 }, 24, 122, 812, 310);
            Controls.Add(list);

            Button scan = EnhanceUi.Btn("扫描菜单", EnhanceUi.CYAN, 24, 452, 110, 32);
            scan.Click += delegate { ScanMenus(); };
            Controls.Add(scan);

            Button off = EnhanceUi.Btn("停用选中", UiKit.A(51, 65, 85), 142, 452, 110, 32);
            off.Click += delegate { DisableSelected(); };
            Controls.Add(off);

            Button on = EnhanceUi.Btn("恢复选中", UiKit.A(51, 65, 85), 260, 452, 110, 32);
            on.Click += delegate { EnableSelected(); };
            Controls.Add(on);

            Button open = EnhanceUi.Btn("打开备份目录", UiKit.A(51, 65, 85), 378, 452, 120, 32);
            open.Click += delegate { OpenBackupDir(); };
            Controls.Add(open);

            Button refresh = EnhanceUi.Btn("刷新", UiKit.A(51, 65, 85), 506, 452, 80, 32);
            refresh.Click += delegate { ScanMenus(); };
            Controls.Add(refresh);

            log = EnhanceUi.Multi(24, 498, 812, 48);
            Controls.Add(log);

            status = new Label();
            status.Text = "就绪";
            status.ForeColor = EnhanceUi.SUB;
            status.Font = new Font("Microsoft YaHei UI", 8.5F);
            status.Location = new Point(24, 556);
            status.Size = new Size(812, 20);
            Controls.Add(status);

            Shown += delegate { ScanMenus(); };
        }

        void ScanMenus()
        {
            if (busy) return;
            busy = true;
            status.Text = "扫描中…";
            Thread th = new Thread(delegate ()
            {
                try
                {
                    List<ContextMenuCore.Item> items = ContextMenuCore.Scan();
                    Ui(delegate
                    {
                        list.Items.Clear();
                        for (int i = 0; i < items.Count; i++)
                        {
                            ContextMenuCore.Item m = items[i];
                            ListViewItem it = new ListViewItem(m.Display);
                            it.SubItems.Add(m.Hive + "  " + m.Scope);
                            it.SubItems.Add(m.Kind);
                            it.SubItems.Add(m.Disabled ? "已停用" : "启用");
                            it.Tag = m;
                            if (m.Disabled) it.ForeColor = UiKit.A(250, 190, 90);
                            list.Items.Add(it);
                        }
                        status.Text = items.Count + " 个菜单项";
                        AppendLog("扫描完成：" + items.Count + " 个。");
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "扫描失败"; AppendLog("扫描失败：" + ex.Message); });
                }
                finally { Ui(delegate { busy = false; }); }
            });
            th.IsBackground = true;
            th.Start();
        }

        void DisableSelected()
        {
            if (busy) return;
            if (list.SelectedItems.Count == 0) { MessageBox.Show(this, "先选中一个菜单项。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            ContextMenuCore.Item m = list.SelectedItems[0].Tag as ContextMenuCore.Item;
            if (m == null || m.Disabled) return;
            if (!ContextMenuCore.IsAdmin() && m.Hive == "HKLM")
            {
                MessageBox.Show(this, "系统级菜单项需要管理员权限。\n请关闭栖岚匣，右键以管理员身份运行后再试。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show(this, "停用这个右键菜单项？\n\n" + m.Display + "\n\n会先导出 .reg 备份，之后可恢复。", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            busy = true;
            status.Text = "停用中…";
            Thread th = new Thread(delegate ()
            {
                string r = ContextMenuCore.Disable(m);
                Ui(delegate
                {
                    AppendLog(r);
                    status.Text = r;
                    busy = false;
                    ScanMenus();
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        void EnableSelected()
        {
            if (busy) return;
            if (list.SelectedItems.Count == 0) { MessageBox.Show(this, "先选中一个已停用项。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            ContextMenuCore.Item m = list.SelectedItems[0].Tag as ContextMenuCore.Item;
            if (m == null || !m.Disabled) return;
            if (MessageBox.Show(this, "恢复这个右键菜单项？\n\n" + m.Display, "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            busy = true;
            status.Text = "恢复中…";
            Thread th = new Thread(delegate ()
            {
                string r = ContextMenuCore.Enable(m);
                Ui(delegate
                {
                    AppendLog(r);
                    status.Text = r;
                    busy = false;
                    ScanMenus();
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenBackupDir()
        {
            try
            {
                if (!Directory.Exists(ContextMenuCore.BackupDir)) Directory.CreateDirectory(ContextMenuCore.BackupDir);
                Process.Start("explorer.exe", "\"" + ContextMenuCore.BackupDir + "\"");
            }
            catch (Exception ex) { AppendLog("打开目录失败：" + ex.Message); }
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
