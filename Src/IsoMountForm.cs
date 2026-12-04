using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 ISO 只读挂载：调用 Windows Mount-DiskImage，不安装虚拟光驱。</summary>
    static class IsoCore
    {
        public class Drive
        {
            public string Letter = "";
            public string Label = "";
            public long Size;
        }

        static string PsQuote(string s)
        {
            return "'" + (s ?? "").Replace("'", "''") + "'";
        }

        static string RunPs(string script, out string err)
        {
            err = "";
            try
            {
                string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'\r\n" + script));
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + enc);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                using (Process p = Process.Start(psi))
                {
                    if (!p.WaitForExit(20000))
                    {
                        try { p.Kill(); } catch { }
                        err = "PowerShell 超时。";
                        return "";
                    }
                    string o = p.StandardOutput.ReadToEnd();
                    string e = p.StandardError.ReadToEnd();
                    if (p.ExitCode != 0 || e.Trim().Length > 0) err = e.Trim();
                    return o;
                }
            }
            catch (Exception ex) { err = ex.Message; return ""; }
        }

        public static string Mount(string iso, out string err)
        {
            err = "";
            if (!File.Exists(iso)) { err = "ISO 不存在。"; return ""; }
            string script =
                "$ErrorActionPreference='Stop'\r\n" +
                "try {\r\n" +
                "  $p=" + PsQuote(iso) + "\r\n" +
                "  $img=Mount-DiskImage -ImagePath $p -PassThru -ErrorAction Stop\r\n" +
                "  Start-Sleep -Milliseconds 900\r\n" +
                "  $v=Get-DiskImage -ImagePath $p | Get-Volume -ErrorAction SilentlyContinue\r\n" +
                "  if($v){ Write-Output ('__OK__' + $v.DriveLetter) } else { Write-Output '__OK__' }\r\n" +
                "} catch { Write-Output ('__ERR__' + $_.Exception.Message) }\r\n";
            string o = RunPs(script, out err);
            if (o.IndexOf("__ERR__", StringComparison.Ordinal) >= 0)
            {
                string e = o.Substring(o.IndexOf("__ERR__", StringComparison.Ordinal) + 7).Trim();
                err = e;
                return "";
            }
            int p = o.IndexOf("__OK__", StringComparison.Ordinal);
            if (p < 0) { if (err.Length == 0) err = "挂载没有返回结果。"; return ""; }
            return o.Substring(p + 6).Trim();
        }

        public static bool Unmount(string iso, out string err)
        {
            err = "";
            string script =
                "$ErrorActionPreference='Stop'\r\n" +
                "try { Dismount-DiskImage -ImagePath " + PsQuote(iso) + " -ErrorAction Stop; Write-Output '__OK__' }\r\n" +
                "catch { Write-Output ('__ERR__' + $_.Exception.Message) }\r\n";
            string o = RunPs(script, out err);
            if (o.IndexOf("__ERR__", StringComparison.Ordinal) >= 0)
            {
                err = o.Substring(o.IndexOf("__ERR__", StringComparison.Ordinal) + 7).Trim();
                return false;
            }
            return o.IndexOf("__OK__", StringComparison.Ordinal) >= 0;
        }

        public static List<Drive> Drives(out string err)
        {
            err = "";
            List<Drive> list = new List<Drive>();
            string script =
                "$ProgressPreference='SilentlyContinue'\r\n" +
                "$ErrorActionPreference='SilentlyContinue'\r\n" +
                "Get-CimInstance Win32_LogicalDisk -Filter \"DriveType=5\" | ForEach-Object { Write-Output ('__VOL__' + $_.DeviceID + '|' + $_.VolumeName + '|' + $_.Size) }\r\n";
            string o = RunPs(script, out err);
            if (o.IndexOf("< CLIXML", StringComparison.Ordinal) >= 0) err = "";
            if (o.IndexOf("__VOL__", StringComparison.Ordinal) >= 0) err = "";
            string[] lines = o.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i].Trim();
                if (!s.StartsWith("__VOL__", StringComparison.Ordinal)) continue;
                s = s.Substring(7);
                string[] a = s.Split('|');
                Drive d = new Drive();
                d.Letter = a.Length > 0 ? a[0] : "";
                d.Label = a.Length > 1 ? a[1] : "";
                long sz;
                if (a.Length > 2 && long.TryParse(a[2], out sz)) d.Size = sz;
                list.Add(d);
            }
            return list;
        }

        public static string SelfTest()
        {
            string err;
            List<Drive> d = Drives(out err);
            string ps = RunPs("Write-Output '__PSOK__'", out err);
            if (ps.IndexOf("__PSOK__", StringComparison.Ordinal) < 0) return "iso_ps_fail " + err;
            return "iso_ok cdroms=" + d.Count;
        }
    }

    class IsoMountForm : Form
    {
        TextBox isoBox;
        ListView list;
        Label status;
        string mountedPath = "";
        List<IsoCore.Drive> drives = new List<IsoCore.Drive>();

        public IsoMountForm()
        {
            Text = "ISO 挂载 / 卸载 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(820, 500);
            MinimumSize = new Size(820, 500);
            ShowIcon = false; MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "ISO 挂载 / 卸载", "调用 Windows 原生虚拟光驱，只读挂载；不安装第三方光驱，不写引导盘");

            Label l1 = EnhanceUi.Note("ISO 文件", 24, 92, 80, 20); Controls.Add(l1);
            isoBox = ToolUi.Field(this, 24, 114, 620, 34, "选择 .iso 文件");
            Button b1 = EnhanceUi.Btn("选择", UiKit.A(71, 85, 105), 654, 114, 76, 34); b1.Click += delegate { PickIso(); }; Controls.Add(b1);

            Button mount = EnhanceUi.Btn("只读挂载", EnhanceUi.CYAN, 24, 166, 120, 36);
            mount.Click += delegate { DoMount(); }; Controls.Add(mount);
            Button unmount = EnhanceUi.Btn("卸载", UiKit.A(51, 65, 85), 156, 166, 100, 36);
            unmount.Click += delegate { DoUnmount(); }; Controls.Add(unmount);
            Button refresh = EnhanceUi.Btn("刷新光驱", UiKit.A(51, 65, 85), 268, 166, 110, 36);
            refresh.Click += delegate { LoadDrives(); }; Controls.Add(refresh);
            Button open = EnhanceUi.Btn("打开盘符", UiKit.A(96, 165, 250), 390, 166, 110, 36);
            open.Click += delegate { OpenDrive(); }; Controls.Add(open);

            list = EnhanceUi.List(new string[] { "盘符", "卷标", "容量" }, new int[] { 100, 460, 200 }, 24, 220, 772, 180);
            list.DoubleClick += delegate { OpenDrive(); };
            Controls.Add(list);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 466);
            Label note = EnhanceUi.Note("挂载通常需要管理员权限；若提示 Access Denied，请右键以管理员身份运行本程序。卸载后盘符会消失。", 24, 410, 772, 40);
            note.ForeColor = EnhanceUi.SUB; Controls.Add(note);
            LoadDrives();
        }

        void PickIso()
        {
            using (OpenFileDialog od = new OpenFileDialog())
            {
                od.Title = "选择 ISO";
                od.Filter = "ISO 镜像|*.iso|所有文件|*.*";
                if (od.ShowDialog(this) == DialogResult.OK) isoBox.Text = od.FileName;
            }
        }

        void LoadDrives()
        {
            string err;
            drives = IsoCore.Drives(out err);
            list.Items.Clear();
            for (int i = 0; i < drives.Count; i++)
            {
                IsoCore.Drive d = drives[i];
                list.Items.Add(new ListViewItem(new string[] { d.Letter, d.Label, FormatSize(d.Size) }));
            }
            if (err.Length > 0) status.Text = "读取光驱失败：" + err;
            else status.Text = "当前虚拟/物理光驱 " + drives.Count + " 个。";
        }

        static string FormatSize(long b)
        {
            if (b <= 0) return "";
            if (b >= 1024L * 1024 * 1024) return (b / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
            return (b / (1024.0 * 1024)).ToString("0.0") + " MB";
        }

        void DoMount()
        {
            string iso = isoBox.Text.Trim();
            if (!File.Exists(iso)) { status.Text = "请选择存在的 ISO 文件。"; return; }
            string err;
            Cursor = Cursors.WaitCursor;
            string letter = IsoCore.Mount(iso, out err);
            Cursor = Cursors.Default;
            if (err.Length > 0 && letter.Length == 0) { status.Text = "挂载失败：" + err; return; }
            mountedPath = iso;
            status.Text = "已挂载：" + iso + (letter.Length > 0 ? " → " + letter + ":" : "（盘符未返回，请刷新）");
            LoadDrives();
            if (letter.Length > 0 && MessageBox.Show(this, "已挂载到 " + letter + ":，是否打开？", "挂载成功", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                OpenLetter(letter);
        }

        void DoUnmount()
        {
            string iso = mountedPath.Length > 0 ? mountedPath : isoBox.Text.Trim();
            if (iso.Length == 0) { status.Text = "请先选择或挂载 ISO。"; return; }
            if (MessageBox.Show(this, "卸载镜像：\r\n" + iso + "\r\n\r\n不会删除 ISO 文件，是否继续？", "确认卸载", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            string err;
            Cursor = Cursors.WaitCursor;
            bool ok = IsoCore.Unmount(iso, out err);
            Cursor = Cursors.Default;
            if (!ok) { status.Text = "卸载失败：" + err; return; }
            mountedPath = "";
            status.Text = "已卸载：" + iso;
            LoadDrives();
        }

        void OpenDrive()
        {
            if (list.SelectedIndices.Count == 0) { status.Text = "请先选择光驱。"; return; }
            string letter = drives[list.SelectedIndices[0]].Letter;
            OpenLetter(letter);
        }

        void OpenLetter(string letter)
        {
            letter = (letter ?? "").Trim().TrimEnd(':', '\\');
            if (letter.Length == 0) return;
            try { Process.Start("explorer.exe", letter + ":\\"); }
            catch (Exception ex) { status.Text = "打开失败：" + ex.Message; }
        }
    }
}
