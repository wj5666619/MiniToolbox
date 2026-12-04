using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.34 文件占用急救：选中文件 / 文件夹，查出占用进程，确认后结束并复测。</summary>
    class FileLockForm : Form
    {
        TextBox pathBox;
        ListView list;
        Label status;
        Button btnScan, btnKill, btnOpen;
        string currentPath = "";

        public FileLockForm()
        {
            Text = "文件占用急救 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(900, 610);
            MinimumSize = new Size(900, 610);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            AllowDrop = true;
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "文件占用急救", "选中删不掉的文件或文件夹，查出谁在占用；只读扫描，确认后才结束进程");

            Label lp = new Label();
            lp.Text = "文件 / 文件夹";
            lp.ForeColor = EnhanceUi.SUB;
            lp.Font = new Font("Microsoft YaHei UI", 8.5F);
            lp.Location = new Point(24, 96);
            lp.AutoSize = true;
            Controls.Add(lp);

            pathBox = new TextBox();
            pathBox.BackColor = EnhanceUi.INPUT;
            pathBox.ForeColor = EnhanceUi.TEXT;
            pathBox.BorderStyle = BorderStyle.FixedSingle;
            pathBox.Font = new Font("Microsoft YaHei UI", 9F);
            pathBox.Location = new Point(24, 118);
            pathBox.Size = new Size(574, 26);
            pathBox.ReadOnly = true;
            Controls.Add(pathBox);

            Button pickFile = EnhanceUi.Btn("选择文件", UiKit.A(51, 65, 85), 608, 116, 84, 30);
            pickFile.Click += delegate
            {
                string p = EnhanceUi.PickOpen(this, "所有文件|*.*");
                if (p.Length > 0) SetPath(p);
            };
            Controls.Add(pickFile);

            Button pickDir = EnhanceUi.Btn("选择文件夹", UiKit.A(51, 65, 85), 698, 116, 84, 30);
            pickDir.Click += delegate
            {
                string p = EnhanceUi.PickFolder(this, "选择要检查的文件夹");
                if (p.Length > 0) SetPath(p);
            };
            Controls.Add(pickDir);

            Button drop = EnhanceUi.Btn("拖放也行", UiKit.A(30, 41, 55), 788, 116, 88, 30);
            drop.Enabled = false;
            Controls.Add(drop);

            btnScan = EnhanceUi.Btn("扫描占用", EnhanceUi.CYAN, 24, 158, 112, 34);
            btnScan.Click += delegate { Scan(); };
            Controls.Add(btnScan);

            btnKill = EnhanceUi.Btn("结束选中进程", EnhanceUi.RED, 144, 158, 132, 34);
            btnKill.Enabled = false;
            btnKill.Click += delegate { KillSelected(); };
            Controls.Add(btnKill);

            btnOpen = EnhanceUi.Btn("打开所在位置", UiKit.A(51, 65, 85), 764, 158, 112, 34);
            btnOpen.Enabled = false;
            btnOpen.Click += delegate { EnhanceRuntime.SelectInExplorer(currentPath); };
            Controls.Add(btnOpen);

            list = EnhanceUi.List(new string[] { "进程", "PID", "类型", "可执行文件" },
                new int[] { 160, 70, 70, 440 }, 24, 206, 852, 336);
            list.FullRowSelect = true;
            list.MultiSelect = true;
            list.HideSelection = false;
            list.ShowItemToolTips = true;
            list.SelectedIndexChanged += delegate { btnKill.Enabled = list.SelectedItems.Count > 0; };
            Controls.Add(list);

            status = EnhanceUi.Status(this);
            status.Text = "就绪：选择文件或文件夹后点「扫描占用」";
            status.Location = new Point(24, 552);
            status.Size = new Size(852, 20);

            Label tip = new Label();
            tip.Text = "说明：只读扫描，不会自动结束任何进程；结束进程前会二次确认。系统关键进程会被跳过。";
            tip.ForeColor = UiKit.A(120, 134, 154);
            tip.Font = new Font("Microsoft YaHei UI", 8F);
            tip.Location = new Point(24, 578);
            tip.Size = new Size(852, 20);
            Controls.Add(tip);

            DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate (object s, DragEventArgs e)
            {
                string[] fs = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (fs != null && fs.Length > 0) SetPath(fs[0]);
            };
        }

        void SetPath(string path)
        {
            currentPath = path;
            pathBox.Text = FileLockCore.PathLabel(path);
            btnOpen.Enabled = File.Exists(path);
            status.Text = "已选择：" + path;
            list.Items.Clear();
            btnKill.Enabled = false;
        }

        void Scan()
        {
            if (string.IsNullOrEmpty(currentPath) || (!File.Exists(currentPath) && !Directory.Exists(currentPath)))
            {
                EnhanceUi.Bad(this, "请先选择一个存在的文件或文件夹。");
                return;
            }
            Cursor = Cursors.WaitCursor;
            status.Text = "正在扫描占用进程…";
            Application.DoEvents();
            try
            {
                string err = "";
                List<FileLockCore.LockInfo> locks = FileLockCore.Scan(currentPath, out err);
                list.BeginUpdate();
                list.Items.Clear();
                for (int i = 0; i < locks.Count; i++)
                {
                    FileLockCore.LockInfo it = locks[i];
                    ListViewItem row = new ListViewItem(it.Name);
                    row.SubItems.Add(it.Pid.ToString());
                    row.SubItems.Add(it.Protected ? it.Type + " · 受保护" : it.Type);
                    row.SubItems.Add(it.Path.Length > 0 ? it.Path : "—");
                    row.Tag = it;
                    if (it.Protected) row.ForeColor = EnhanceUi.WARN;
                    list.Items.Add(row);
                }
                list.EndUpdate();
                if (err.Length > 0) status.Text = "扫描失败：" + err;
                else if (locks.Count == 0) status.Text = "没有被占用，文件可以正常删除或移动。";
                else status.Text = "发现 " + locks.Count + " 个占用进程；选中后点「结束选中进程」。";
                btnKill.Enabled = list.SelectedItems.Count > 0;
            }
            catch (Exception ex) { status.Text = "扫描失败：" + ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        void KillSelected()
        {
            if (list.SelectedItems.Count == 0) return;
            List<FileLockCore.LockInfo> items = new List<FileLockCore.LockInfo>();
            for (int i = 0; i < list.SelectedItems.Count; i++)
            {
                FileLockCore.LockInfo it = list.SelectedItems[i].Tag as FileLockCore.LockInfo;
                if (it != null) items.Add(it);
            }
            if (items.Count == 0) return;

            int protectedCount = 0;
            for (int i = 0; i < items.Count; i++) if (items[i].Protected) protectedCount++;
            string msg = "将结束 " + (items.Count - protectedCount) + " 个占用进程。\r\n"
                + "未保存的数据可能丢失，确定继续？";
            if (protectedCount > 0) msg += "\r\n有 " + protectedCount + " 个系统关键进程会被跳过。";
            if (MessageBox.Show(this, msg, "结束占用进程", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;

            Cursor = Cursors.WaitCursor;
            try
            {
                int killed = 0, failed = 0;
                string detail = FileLockCore.KillProcesses(items, out killed, out failed);
                status.Text = "已结束 " + killed + " 个进程" + (failed > 0 ? "，" + failed + " 个未结束" : "") + "；正在复测…";
                Application.DoEvents();
                System.Threading.Thread.Sleep(600);

                string err = "";
                List<FileLockCore.LockInfo> after = FileLockCore.Scan(currentPath, out err);
                list.BeginUpdate();
                list.Items.Clear();
                for (int i = 0; i < after.Count; i++)
                {
                    FileLockCore.LockInfo it = after[i];
                    ListViewItem row = new ListViewItem(it.Name);
                    row.SubItems.Add(it.Pid.ToString());
                    row.SubItems.Add(it.Protected ? it.Type + " · 受保护" : it.Type);
                    row.SubItems.Add(it.Path.Length > 0 ? it.Path : "—");
                    row.Tag = it;
                    if (it.Protected) row.ForeColor = EnhanceUi.WARN;
                    list.Items.Add(row);
                }
                list.EndUpdate();
                if (err.Length > 0) status.Text = "进程已处理，但复测失败：" + err;
                else if (after.Count == 0) status.Text = "已解锁：当前没有进程占用，可以删除或移动了。";
                else status.Text = "仍有 " + after.Count + " 个进程占用；可继续结束，或重启电脑再试。";
                if (detail.Length > 0 && failed > 0) status.Text += " " + detail.Replace("\r\n", "；");
            }
            catch (Exception ex) { status.Text = "操作失败：" + ex.Message; }
            finally { Cursor = Cursors.Default; btnKill.Enabled = list.SelectedItems.Count > 0; }
        }
    }
}
