using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    class StampForm : Form
    {
        readonly bool en;
        string folder = "";
        TextBox tbDir;
        ListView lv;
        ListView lvPrev;
        Label st;
        CheckBox chkCreate;
        CheckBox chkWrite;
        CheckBox chkAccess;
        CheckBox chkSub;
        ComboBox cbMode;
        TextBox tbDate;
        TextBox tbOffset;
        List<StampCore.Row> rows = new List<StampCore.Row>();
        List<StampCore.Snapshot> undo = new List<StampCore.Snapshot>();

        public StampForm(bool langEn)
        {
            en = langEn;
            Text = en ? "Batch timestamps · PerchMist" : "文件时间戳批量 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1060, 700);
            MinimumSize = new Size(1060, 700);
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            EnhanceUi.Head(this, en ? "Batch file timestamps" : "文件时间戳批量",
                en ? "Set or shift creation / modified / access times for a whole folder. Preview first; one-click undo of the last apply."
                   : "把整个文件夹的创建 / 修改 / 访问时间统一设置或整体偏移；先预览，应用后一键撤销。");

            Panel left = EnhanceUi.Card(20, 96, 620, 560);
            Controls.Add(left);
            left.Controls.Add(Label(en ? "① Folder" : "① 文件夹", 14, 12, 200, 22, 10F, EnhanceUi.TEXT));
            tbDir = ToolUi.Field(left, 14, 42, 480, 32, en ? "Pick a folder" : "选择文件夹");
            tbDir.ReadOnly = true;
            Button bPick = EnhanceUi.Btn(en ? "Browse" : "浏览", EnhanceUi.BLUE, 502, 40, 100, 32);
            bPick.Click += delegate { Pick(); };
            left.Controls.Add(bPick);

            chkSub = new RoundCheck();
            chkSub.Text = en ? "Include subfolders" : "包含子文件夹";
            chkSub.ForeColor = EnhanceUi.SUB;
            chkSub.BackColor = Color.Transparent;
            chkSub.Checked = true;
            chkSub.Location = new Point(14, 84);
            chkSub.Size = new Size(240, 22);
            left.Controls.Add(chkSub);

            Button bScan = EnhanceUi.Btn(en ? "Scan files" : "扫描文件", EnhanceUi.CYAN, 14, 112, 118, 30);
            bScan.Click += delegate { Scan(); };
            left.Controls.Add(bScan);
            Label hint = Label(en ? "Files are never opened or modified in content." : "只改文件时间，不打开、不改内容。", 142, 118, 450, 20, 8.5F, EnhanceUi.SUB);
            left.Controls.Add(hint);

            lv = ToolUi.DarkList(new string[] { en ? "File" : "文件", en ? "Modified" : "修改时间", en ? "Creation" : "创建时间" },
                new int[] { 300, 145, 145 }, 14, 154, 592, 218);
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            left.Controls.Add(lv);

            left.Controls.Add(Label(en ? "Preview" : "预览结果", 14, 378, 200, 22, 9F, EnhanceUi.SUB));
            lvPrev = ToolUi.DarkList(new string[] { en ? "File" : "文件", en ? "Old modified" : "原修改", en ? "New modified" : "新修改" },
                new int[] { 270, 155, 155 }, 14, 402, 592, 100);
            lvPrev.FullRowSelect = true;
            lvPrev.HideSelection = false;
            left.Controls.Add(lvPrev);

            Panel right = EnhanceUi.Card(660, 96, 380, 560);
            Controls.Add(right);
            right.Controls.Add(Label(en ? "② Rule" : "② 规则", 14, 12, 200, 22, 10F, EnhanceUi.TEXT));
            chkCreate = Check(en ? "Creation time" : "创建时间", 14, 46, true);
            right.Controls.Add(chkCreate);
            chkWrite = Check(en ? "Modified time" : "修改时间", 14, 78, true);
            right.Controls.Add(chkWrite);
            chkAccess = Check(en ? "Access time" : "访问时间", 14, 110, true);
            right.Controls.Add(chkAccess);

            cbMode = V71Ui.Combo(new string[] {
                en ? "Shift every file by offset" : "整体偏移",
                en ? "Set every file to one time" : "统一设置为"
            }, 14, 152, 330);
            cbMode.SelectedIndex = 0;
            cbMode.SelectedIndexChanged += delegate { SyncMode(); };
            right.Controls.Add(cbMode);

            right.Controls.Add(Label(en ? "Seconds (negative allowed)" : "偏移秒数（可负）", 14, 194, 250, 20, 8.5F, EnhanceUi.SUB));
            tbOffset = ToolUi.Field(right, 14, 216, 150, 32, "0");
            tbOffset.Text = "0";
            right.Controls.Add(Label(en ? "e.g. 3600 = +1 hour" : "例如 3600 = +1 小时", 174, 222, 180, 20, 8.5F, EnhanceUi.SUB));

            right.Controls.Add(Label(en ? "Fixed time" : "固定时间", 14, 262, 250, 20, 8.5F, EnhanceUi.SUB));
            tbDate = ToolUi.Field(right, 14, 284, 330, 32, "yyyy-MM-dd HH:mm:ss");
            tbDate.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            tbDate.Enabled = false;

            Button bPreview = EnhanceUi.Btn(en ? "Preview" : "预览", EnhanceUi.BLUE, 14, 342, 150, 34);
            bPreview.Click += delegate { Preview(); };
            right.Controls.Add(bPreview);
            Button bApply = EnhanceUi.Btn(en ? "Apply" : "应用", EnhanceUi.GREEN, 174, 342, 150, 34);
            bApply.Click += delegate { Apply(); };
            right.Controls.Add(bApply);

            Button bUndo = EnhanceUi.Btn(en ? "Undo last apply" : "撤销上次应用", UiKit.A(52, 58, 70), 14, 390, 330, 32);
            bUndo.Click += delegate { Undo(); };
            right.Controls.Add(bUndo);

            st = new Label();
            st.Text = en ? "Ready" : "就绪";
            st.ForeColor = EnhanceUi.SUB;
            st.Font = new Font("Microsoft YaHei UI", 8.5F);
            st.Location = new Point(14, 444);
            st.Size = new Size(330, 92);
            right.Controls.Add(st);

            Button close = EnhanceUi.Btn(en ? "Close" : "关闭", UiKit.A(52, 58, 70), 940, 668, 100, 30);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        Label Label(string text, int x, int y, int w, int h, float size, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = color;
            l.Font = new Font("Microsoft YaHei UI", size, size >= 10F ? FontStyle.Bold : FontStyle.Regular);
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            return l;
        }

        CheckBox Check(string text, int x, int y, bool value)
        {
            RoundCheck c = new RoundCheck();
            c.Text = text;
            c.ForeColor = EnhanceUi.TEXT;
            c.BackColor = Color.Transparent;
            c.Checked = value;
            c.Location = new Point(x, y);
            c.Size = new Size(260, 24);
            return c;
        }

        void SyncMode()
        {
            bool exact = cbMode.SelectedIndex == 1;
            tbDate.Enabled = exact;
            tbOffset.Enabled = !exact;
        }

        void Pick()
        {
            string p = EnhanceUi.PickFolder(this, en ? "Select a folder" : "选择文件夹");
            if (p.Length == 0) return;
            folder = p;
            tbDir.Text = p;
            Scan();
        }

        void Scan()
        {
            lv.Items.Clear();
            lvPrev.Items.Clear();
            rows.Clear();
            if (folder.Length == 0 || !Directory.Exists(folder))
            {
                st.Text = en ? "Pick a folder first." : "请先选择文件夹。";
                return;
            }
            List<string> files = StampCore.Enumerate(folder, chkSub.Checked);
            for (int i = 0; i < files.Count; i++)
            {
                FileInfo fi = new FileInfo(files[i]);
                ListViewItem li = new ListViewItem(new string[] { fi.Name, StampCore.Format(fi.LastWriteTime), StampCore.Format(fi.CreationTime) });
                li.Tag = files[i];
                lv.Items.Add(li);
            }
            st.Text = (en ? "Found " : "找到 ") + files.Count + (en ? " files." : " 个文件。");
        }

        StampCore.Options Options()
        {
            StampCore.Options o = new StampCore.Options();
            o.Creation = chkCreate.Checked;
            o.Modified = chkWrite.Checked;
            o.Access = chkAccess.Checked;
            o.Recursive = chkSub.Checked;
            o.Exact = cbMode.SelectedIndex == 1;
            if (o.Exact)
            {
                DateTime dt;
                if (!DateTime.TryParse(tbDate.Text, out dt))
                    throw new InvalidOperationException(en ? "Bad fixed time. Use yyyy-MM-dd HH:mm:ss." : "固定时间格式不对，用 yyyy-MM-dd HH:mm:ss。");
                o.ExactTime = dt;
            }
            else
            {
                long sec;
                if (!long.TryParse(tbOffset.Text.Trim(), out sec))
                    throw new InvalidOperationException(en ? "Offset must be a number of seconds." : "偏移必须是秒数。");
                if (sec < -315360000L || sec > 315360000L)
                    throw new InvalidOperationException(en ? "Offset is too large (max 10 years)." : "偏移过大（最多 10 年）。");
                o.OffsetSeconds = sec;
            }
            if (!o.Creation && !o.Modified && !o.Access)
                throw new InvalidOperationException(en ? "Select at least one time field." : "至少勾选一个时间字段。");
            return o;
        }

        void Preview()
        {
            try
            {
                if (folder.Length == 0) { Scan(); if (folder.Length == 0) return; }
                StampCore.Options o = Options();
                List<string> files = StampCore.Enumerate(folder, chkSub.Checked);
                rows = StampCore.Preview(files, o);
                lvPrev.Items.Clear();
                for (int i = 0; i < rows.Count; i++)
                {
                    StampCore.Row r = rows[i];
                    ListViewItem li = new ListViewItem(new string[] { Path.GetFileName(r.Path), StampCore.Format(r.OldModified), r.Error != null && r.Error.Length > 0 ? r.Error : StampCore.Format(r.NewModified) });
                    lvPrev.Items.Add(li);
                }
                st.Text = (en ? "Previewed " : "已预览 ") + rows.Count + (en ? " files. Nothing written yet." : " 个文件；尚未写入。");
            }
            catch (Exception ex) { st.Text = ex.Message; }
        }

        void Apply()
        {
            try
            {
                if (rows.Count == 0) Preview();
                if (rows.Count == 0) return;
                StampCore.Options o = Options();
                if (MessageBox.Show(this, en ? "Write the new timestamps to " + rows.Count + " files?" : "将新的时间写入 " + rows.Count + " 个文件？",
                    "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                undo.Clear();
                string err = "";
                int n = StampCore.Apply(rows, o, out err, undo);
                st.Text = (en ? "Applied " : "已应用 ") + n + (en ? " files." : " 个文件。") + (err.Length > 0 ? " " + err : "");
                lvPrev.Items.Clear();
                st.ForeColor = n > 0 ? EnhanceUi.GREEN : EnhanceUi.RED;
                rows.Clear();
            }
            catch (Exception ex) { st.Text = ex.Message; st.ForeColor = EnhanceUi.RED; }
        }

        void Undo()
        {
            if (undo.Count == 0) { st.Text = en ? "Nothing to undo." : "没有可撤销的记录。"; return; }
            string err = "";
            int n = StampCore.Restore(undo, out err);
            st.Text = (en ? "Restored " : "已恢复 ") + n + (en ? " files." : " 个文件。") + (err.Length > 0 ? " " + err : "");
            undo.Clear();
            st.ForeColor = n > 0 ? EnhanceUi.GREEN : EnhanceUi.RED;
        }
    }
}
