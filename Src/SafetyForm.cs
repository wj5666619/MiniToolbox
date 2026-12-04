using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.35.1 系统安全护栏：还原点 + 注册表备份；只做可回退操作。</summary>
    static class SafetyCore
    {
        public static string BackupDir
        {
            get { return Path.Combine(Application.StartupPath, "安全备份"); }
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

        public static string CreateRestorePoint(string desc)
        {
            try
            {
                ManagementClass mc = new ManagementClass("\\\\.\\root\\default:SystemRestore");
                ManagementBaseObject inParams = mc.GetMethodParameters("CreateRestorePoint");
                inParams["Description"] = desc;
                inParams["RestorePointType"] = 12;
                inParams["EventType"] = 100;
                ManagementBaseObject outParams = mc.InvokeMethod("CreateRestorePoint", inParams, null);
                uint ret = 0;
                try { ret = Convert.ToUInt32(outParams["ReturnValue"]); } catch { }
                if (ret == 0) return "还原点已创建：" + desc;
                return "创建失败，返回码 " + ret + "（系统保护可能未开启，或需要管理员权限）";
            }
            catch (Exception ex)
            {
                return "创建失败：" + ex.Message;
            }
        }

        public static string BackupRegistry()
        {
            if (!Directory.Exists(BackupDir)) Directory.CreateDirectory(BackupDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            StringBuilder sb = new StringBuilder();
            sb.Append(ExportKey("HKLM\\SOFTWARE", Path.Combine(BackupDir, "HKLM_SOFTWARE_" + stamp + ".reg")));
            sb.Append(ExportKey("HKCU\\SOFTWARE", Path.Combine(BackupDir, "HKCU_SOFTWARE_" + stamp + ".reg")));
            sb.Append(ExportKey("HKLM\\SYSTEM\\CurrentControlSet\\Control", Path.Combine(BackupDir, "HKLM_CONTROL_" + stamp + ".reg")));
            return sb.ToString().Trim();
        }

        static string ExportKey(string key, string file)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("reg.exe", "export \"" + key + "\" \"" + file + "\" /y");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                Process p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode == 0 && File.Exists(file))
                    return key + "：已备份 " + new FileInfo(file).Length + " 字节\r\n";
                return key + "：失败 " + (e + o).Trim() + "\r\n";
            }
            catch (Exception ex)
            {
                return key + "：失败 " + ex.Message + "\r\n";
            }
        }

        public class Row
        {
            public string Time;
            public string Kind;
            public string Name;
            public string Size;
            public string Path;
        }

        public static List<Row> ListAll()
        {
            List<Row> rows = new List<Row>();
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("root\\default", "SELECT * FROM SystemRestore");
                foreach (ManagementObject mo in searcher.Get())
                {
                    Row r = new Row();
                    r.Kind = "系统还原点";
                    try { r.Time = ManagementDateTimeConverter.ToDateTime(mo["CreationTime"].ToString()).ToString("yyyy-MM-dd HH:mm"); }
                    catch { r.Time = "-"; }
                    try { r.Name = Convert.ToString(mo["Description"]); } catch { r.Name = ""; }
                    r.Size = "-";
                    r.Path = "";
                    rows.Add(r);
                }
            }
            catch { }
            try
            {
                if (Directory.Exists(BackupDir))
                {
                    string[] fs = Directory.GetFiles(BackupDir, "*.reg");
                    for (int i = 0; i < fs.Length; i++)
                    {
                        FileInfo fi = new FileInfo(fs[i]);
                        Row r = new Row();
                        r.Time = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
                        r.Kind = "注册表备份";
                        r.Name = fi.Name;
                        r.Size = SizeText(fi.Length);
                        r.Path = fi.FullName;
                        rows.Add(r);
                    }
                }
            }
            catch { }
            rows.Sort(delegate (Row a, Row b) { return string.Compare(b.Time, a.Time); });
            return rows;
        }

        static string SizeText(long n)
        {
            if (n < 1024) return n + " B";
            if (n < 1024 * 1024) return (n / 1024) + " KB";
            return (n / (1024 * 1024)) + " MB";
        }
    }

    class SafetyForm : Form
    {
        ListView list;
        Label adminState;
        Label status;
        TextBox log;
        volatile bool busy;

        public SafetyForm()
        {
            Text = "系统安全护栏 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 560);
            MinimumSize = new Size(760, 560);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "系统安全护栏", "清理或改设置前先留后路：创建还原点、备份注册表；不做不可逆操作");

            adminState = new Label();
            adminState.ForeColor = SafetyCore.IsAdmin() ? EnhanceUi.GREEN : EnhanceUi.WARN;
            adminState.Font = new Font("Microsoft YaHei UI", 8.5F);
            adminState.Location = new Point(24, 96);
            adminState.Size = new Size(712, 20);
            adminState.Text = SafetyCore.IsAdmin()
                ? "当前为管理员：可以创建还原点和备份注册表。"
                : "当前非管理员：可以查看备份；创建操作需要在管理员权限下运行。";
            Controls.Add(adminState);

            Button rp = EnhanceUi.Btn("创建还原点", EnhanceUi.CYAN, 24, 124, 120, 32);
            rp.Click += delegate { CreatePoint(); };
            Controls.Add(rp);

            Button reg = EnhanceUi.Btn("备份注册表", UiKit.A(51, 65, 85), 152, 124, 120, 32);
            reg.Click += delegate { BackupReg(); };
            Controls.Add(reg);

            Button refresh = EnhanceUi.Btn("刷新列表", UiKit.A(51, 65, 85), 280, 124, 100, 32);
            refresh.Click += delegate { LoadRows(); };
            Controls.Add(refresh);

            Button open = EnhanceUi.Btn("打开备份目录", UiKit.A(51, 65, 85), 388, 124, 120, 32);
            open.Click += delegate { OpenDir(); };
            Controls.Add(open);

            list = EnhanceUi.List(new string[] { "时间", "类型", "名称", "大小" },
                new int[] { 150, 110, 340, 100 }, 24, 172, 712, 240);
            Controls.Add(list);

            Label hint = new Label();
            hint.Text = "还原点依赖系统保护；若创建失败，先到「系统属性 → 系统保护」为目标盘开启保护。";
            hint.ForeColor = UiKit.A(120, 132, 150);
            hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            hint.Location = new Point(24, 420);
            hint.Size = new Size(712, 20);
            Controls.Add(hint);

            log = EnhanceUi.Multi(24, 444, 712, 52);
            Controls.Add(log);

            status = new Label();
            status.Text = "就绪";
            status.ForeColor = EnhanceUi.SUB;
            status.Font = new Font("Microsoft YaHei UI", 8.5F);
            status.Location = new Point(24, 510);
            status.Size = new Size(712, 20);
            Controls.Add(status);

            Shown += delegate { LoadRows(); };
        }

        void LoadRows()
        {
            try
            {
                list.Items.Clear();
                List<SafetyCore.Row> rows = SafetyCore.ListAll();
                for (int i = 0; i < rows.Count; i++)
                {
                    SafetyCore.Row r = rows[i];
                    ListViewItem it = new ListViewItem(r.Time);
                    it.SubItems.Add(r.Kind);
                    it.SubItems.Add(r.Name);
                    it.SubItems.Add(r.Size);
                    it.Tag = r;
                    list.Items.Add(it);
                }
                status.Text = rows.Count + " 条可回退记录";
            }
            catch (Exception ex)
            {
                status.Text = "列表读取失败";
                AppendLog("列表读取失败：" + ex.Message);
            }
        }

        void CreatePoint()
        {
            if (busy) return;
            if (!SafetyCore.IsAdmin()) { NeedAdmin(); return; }
            string desc = "栖岚匣手动护栏 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            if (MessageBox.Show(this, "创建一个系统还原点？\n\n" + desc, "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            busy = true;
            status.Text = "创建还原点中…";
            AppendLog("开始创建还原点。");
            Thread th = new Thread(delegate ()
            {
                string r = SafetyCore.CreateRestorePoint(desc);
                Ui(delegate
                {
                    AppendLog(r);
                    status.Text = r.IndexOf("已创建", StringComparison.OrdinalIgnoreCase) >= 0 ? "还原点已创建" : "创建失败";
                    busy = false;
                    LoadRows();
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        void BackupReg()
        {
            if (busy) return;
            if (!SafetyCore.IsAdmin()) { NeedAdmin(); return; }
            if (MessageBox.Show(this, "备份常用注册表到「安全备份」目录？\n\nHKLM\\SOFTWARE、HKCU\\SOFTWARE、HKLM\\SYSTEM\\CurrentControlSet\\Control", "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
            busy = true;
            status.Text = "备份注册表中…";
            AppendLog("开始备份注册表。");
            Thread th = new Thread(delegate ()
            {
                string r = SafetyCore.BackupRegistry();
                Ui(delegate
                {
                    AppendLog(r);
                    status.Text = "注册表备份完成";
                    busy = false;
                    LoadRows();
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        void OpenDir()
        {
            try
            {
                if (!Directory.Exists(SafetyCore.BackupDir)) Directory.CreateDirectory(SafetyCore.BackupDir);
                Process.Start("explorer.exe", "\"" + SafetyCore.BackupDir + "\"");
            }
            catch (Exception ex) { AppendLog("打开目录失败：" + ex.Message); }
        }

        void NeedAdmin()
        {
            MessageBox.Show(this, "这个操作需要管理员权限。\n\n请关闭栖岚匣，右键「以管理员身份运行」后再试。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
