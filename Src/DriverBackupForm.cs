using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.35.1 驱动备份 / 还原：调用系统 pnputil，不装服务、不写驱动。</summary>
    static class DriverStoreCore
    {
        public class DriverInfo
        {
            public string Published;
            public string Original;
            public string Provider;
            public string ClassName;
            public string Version;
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
            get { return Path.Combine(Application.StartupPath, "驱动备份"); }
        }

        public static string Run(string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo("pnputil.exe", args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                psi.StandardOutputEncoding = Encoding.GetEncoding(936);
                psi.StandardErrorEncoding = Encoding.GetEncoding(936);
            }
            catch { }
            Process p = Process.Start(psi);
            string o = p.StandardOutput.ReadToEnd();
            string e = p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (o + "\r\n" + e).Trim();
        }

        public static List<DriverInfo> Scan()
        {
            string text = Run("/enum-drivers");
            List<DriverInfo> list = new List<DriverInfo>();
            DriverInfo cur = null;
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) { cur = null; continue; }
                int c = line.IndexOf(':');
                if (c < 0) c = line.IndexOf('：');
                if (c < 0) continue;
                string key = line.Substring(0, c).Trim().ToLowerInvariant();
                string val = line.Substring(c + 1).Trim();
                if (key.Contains("发布名称") || key.Contains("published name"))
                {
                    cur = new DriverInfo();
                    cur.Published = val;
                    list.Add(cur);
                    continue;
                }
                if (cur == null) continue;
                if (key.Contains("原始名称") || key.Contains("original name")) cur.Original = val;
                else if (key.Contains("提供程序") || key.Contains("provider")) cur.Provider = val;
                else if (key.Contains("类名称") || key.Contains("类名") || key.Contains("class")) cur.ClassName = val;
                else if (key.Contains("驱动程序版本") || key.Contains("driver version")) cur.Version = val;
            }
            return list;
        }

        public static string ExportAll(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Run("/export-driver * \"" + dir + "\"");
        }

        public static string ExportOne(string published, string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Run("/export-driver \"" + published + "\" \"" + dir + "\"");
        }

        public static string AddDriver(string inf)
        {
            return Run("/add-driver \"" + inf + "\" /install");
        }

        public static string[] FindInf(string dir)
        {
            if (!Directory.Exists(dir)) return new string[0];
            return Directory.GetFiles(dir, "*.inf", SearchOption.AllDirectories);
        }
    }

    class DriverBackupForm : Form
    {
        ListView list;
        Label adminState;
        Label status;
        TextBox log;
        volatile bool busy;

        public DriverBackupForm()
        {
            Text = "驱动备份 / 还原 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(800, 600);
            MinimumSize = new Size(800, 600);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "驱动备份 / 还原", "读取系统驱动仓库；导出或还原第三方驱动，不装服务、不改驱动配置");

            adminState = new Label();
            adminState.ForeColor = DriverStoreCore.IsAdmin() ? EnhanceUi.GREEN : EnhanceUi.WARN;
            adminState.Font = new Font("Microsoft YaHei UI", 8.5F);
            adminState.Location = new Point(24, 96);
            adminState.Size = new Size(752, 20);
            adminState.Text = DriverStoreCore.IsAdmin()
                ? "当前为管理员：可以导出和还原驱动。"
                : "当前非管理员：可扫描；导出 / 还原需要在管理员权限下运行。";
            Controls.Add(adminState);

            list = EnhanceUi.List(new string[] { "发布名称", "原始名称", "提供程序", "类", "版本" },
                new int[] { 130, 230, 180, 120, 100 }, 24, 120, 752, 260);
            Controls.Add(list);

            Button scan = EnhanceUi.Btn("扫描驱动", EnhanceUi.CYAN, 24, 392, 100, 32);
            scan.Click += delegate { ScanDrivers(); };
            Controls.Add(scan);

            Button all = EnhanceUi.Btn("导出全部", UiKit.A(51, 65, 85), 132, 392, 100, 32);
            all.Click += delegate { ExportAll(); };
            Controls.Add(all);

            Button one = EnhanceUi.Btn("导出选中", UiKit.A(51, 65, 85), 240, 392, 100, 32);
            one.Click += delegate { ExportSelected(); };
            Controls.Add(one);

            Button restore = EnhanceUi.Btn("从文件夹还原", UiKit.A(51, 65, 85), 348, 392, 118, 32);
            restore.Click += delegate { RestoreFolder(); };
            Controls.Add(restore);

            Button open = EnhanceUi.Btn("打开备份目录", UiKit.A(51, 65, 85), 474, 392, 118, 32);
            open.Click += delegate { OpenBackupDir(); };
            Controls.Add(open);

            Button safety = EnhanceUi.Btn("系统护栏", UiKit.A(51, 65, 85), 600, 392, 100, 32);
            safety.Click += delegate { MainForm.OpenToolAny(new SafetyForm()); };
            Controls.Add(safety);

            Label hint = new Label();
            hint.Text = "还原驱动有蓝屏风险：只还原自己导出的、来源可信的驱动；系统会自动保留旧驱动。";
            hint.ForeColor = UiKit.A(120, 132, 150);
            hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            hint.Location = new Point(24, 432);
            hint.Size = new Size(752, 20);
            Controls.Add(hint);

            log = EnhanceUi.Multi(24, 458, 752, 90);
            Controls.Add(log);

            status = new Label();
            status.Text = "就绪";
            status.ForeColor = EnhanceUi.SUB;
            status.Font = new Font("Microsoft YaHei UI", 8.5F);
            status.Location = new Point(24, 558);
            status.Size = new Size(752, 20);
            Controls.Add(status);

            Shown += delegate { ScanDrivers(); };
        }

        void ScanDrivers()
        {
            if (busy) return;
            busy = true;
            status.Text = "扫描中…";
            Thread th = new Thread(delegate ()
            {
                try
                {
                    List<DriverStoreCore.DriverInfo> ds = DriverStoreCore.Scan();
                    Ui(delegate
                    {
                        list.Items.Clear();
                        for (int i = 0; i < ds.Count; i++)
                        {
                            DriverStoreCore.DriverInfo d = ds[i];
                            ListViewItem it = new ListViewItem(d.Published);
                            it.SubItems.Add(d.Original);
                            it.SubItems.Add(d.Provider);
                            it.SubItems.Add(d.ClassName);
                            it.SubItems.Add(d.Version);
                            it.Tag = d;
                            list.Items.Add(it);
                        }
                        status.Text = ds.Count + " 个第三方驱动";
                        AppendLog("扫描完成：" + ds.Count + " 个驱动。");
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "扫描失败"; AppendLog("扫描失败：" + ex.Message); });
                }
                finally
                {
                    Ui(delegate { busy = false; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ExportAll()
        {
            if (busy) return;
            if (!DriverStoreCore.IsAdmin()) { NeedAdmin(); return; }
            string dir = Path.Combine(DriverStoreCore.BackupDir, "全部_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            if (MessageBox.Show(this, "导出全部第三方驱动到：\n" + dir + "\n\n继续？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            busy = true;
            status.Text = "导出中…";
            AppendLog("开始导出全部驱动：" + dir);
            Thread th = new Thread(delegate ()
            {
                try
                {
                    string r = DriverStoreCore.ExportAll(dir);
                    Ui(delegate
                    {
                        status.Text = "全部导出完成";
                        AppendLog("导出完成：" + dir + "\r\n" + Trim(r));
                    });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "导出失败"; AppendLog("导出失败：" + ex.Message); });
                }
                finally
                {
                    Ui(delegate { busy = false; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ExportSelected()
        {
            if (busy) return;
            if (!DriverStoreCore.IsAdmin()) { NeedAdmin(); return; }
            if (list.SelectedItems.Count == 0) { MessageBox.Show(this, "先在列表里选中驱动。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string dir = Path.Combine(DriverStoreCore.BackupDir, "选中_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            if (MessageBox.Show(this, "导出选中的 " + list.SelectedItems.Count + " 个驱动到：\n" + dir + "\n\n继续？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            List<string> pubs = new List<string>();
            for (int i = 0; i < list.SelectedItems.Count; i++)
            {
                DriverStoreCore.DriverInfo d = list.SelectedItems[i].Tag as DriverStoreCore.DriverInfo;
                if (d != null) pubs.Add(d.Published);
            }
            busy = true;
            status.Text = "导出中…";
            Thread th = new Thread(delegate ()
            {
                try
                {
                    for (int i = 0; i < pubs.Count; i++)
                    {
                        string pub = pubs[i];
                        string r = DriverStoreCore.ExportOne(pub, dir);
                        Ui(delegate { AppendLog(pub + "：" + Trim(r)); });
                    }
                    Ui(delegate { status.Text = "选中导出完成"; AppendLog("导出完成：" + dir); });
                }
                catch (Exception ex)
                {
                    Ui(delegate { status.Text = "导出失败"; AppendLog("导出失败：" + ex.Message); });
                }
                finally
                {
                    Ui(delegate { busy = false; });
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void RestoreFolder()
        {
            if (busy) return;
            if (!DriverStoreCore.IsAdmin()) { NeedAdmin(); return; }
            string dir = EnhanceUi.PickFolder(this, "选择包含 .inf 的驱动备份目录");
            if (dir.Length == 0) return;
            string[] infs = DriverStoreCore.FindInf(dir);
            if (infs.Length == 0) { MessageBox.Show(this, "这个目录里没有找到 .inf 驱动文件。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (MessageBox.Show(this, "将安装 " + infs.Length + " 个驱动。\n\n只还原自己导出的、来源可信的驱动；继续？", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            busy = true;
            status.Text = "还原中…";
            AppendLog("开始还原：" + dir);
            Thread th = new Thread(delegate ()
            {
                int ok = 0, fail = 0;
                for (int i = 0; i < infs.Length; i++)
                {
                    try
                    {
                        string r = DriverStoreCore.AddDriver(infs[i]);
                        if (r.IndexOf("成功", StringComparison.OrdinalIgnoreCase) >= 0 || r.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0) ok++;
                        else fail++;
                        string line = Path.GetFileName(infs[i]) + "：" + Trim(r);
                        Ui(delegate { AppendLog(line); });
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        string line = Path.GetFileName(infs[i]) + "：" + ex.Message;
                        Ui(delegate { AppendLog(line); });
                    }
                }
                Ui(delegate
                {
                    status.Text = "还原结束：成功 " + ok + "，失败 " + fail;
                    AppendLog("还原结束：成功 " + ok + "，失败 " + fail);
                    busy = false;
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenBackupDir()
        {
            try
            {
                if (!Directory.Exists(DriverStoreCore.BackupDir)) Directory.CreateDirectory(DriverStoreCore.BackupDir);
                Process.Start("explorer.exe", "\"" + DriverStoreCore.BackupDir + "\"");
            }
            catch (Exception ex) { AppendLog("打开目录失败：" + ex.Message); }
        }

        void NeedAdmin()
        {
            MessageBox.Show(this, "这个操作需要管理员权限。\n\n请关闭栖岚匣，右键「以管理员身份运行」后再试。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        static string Trim(string s)
        {
            if (s == null) return "";
            s = s.Replace("\r", "").Trim();
            if (s.Length > 400) s = s.Substring(0, 400) + "…";
            return s;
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
