using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    class OfficeMetaForm : Form
    {
        readonly bool en;
        string folder = "";
        ListView lvFiles;
        ListView lvMeta;
        TextBox tbDir;
        Label st;
        Button btnClean;
        CheckBox chkAuthor;
        CheckBox chkCompany;
        CheckBox chkCustom;
        CheckBox chkTime;
        CheckBox chkSub;
        int scanned = 0;

        public OfficeMetaForm(bool langEn)
        {
            en = langEn;
            Text = en ? "Office metadata cleaner · PerchMist" : "Office 元数据清理 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1020, 680);
            MinimumSize = new Size(1020, 680);
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            EnhanceUi.Head(this, en ? "Office metadata cleaner" : "Office 元数据清理",
                en ? "Strip author, company, custom properties and timestamps from docx / xlsx / pptx. Body is never touched; output is a new _clean file."
                   : "清掉 docx / xlsx / pptx 里的作者、公司、自定义属性与时间戳；正文不动，输出新的 _clean 文件，原文件保留。");

            Panel left = EnhanceUi.Card(20, 96, 480, 540);
            Controls.Add(left);
            left.Controls.Add(Label(en ? "① Source folder" : "① 源文件夹", 14, 12, 220, 22, 10F, EnhanceUi.TEXT));
            tbDir = ToolUi.Field(left, 14, 42, 350, 32, en ? "Pick a folder" : "选择文件夹");
            tbDir.ReadOnly = true;
            Button bPick = EnhanceUi.Btn(en ? "Browse" : "浏览", EnhanceUi.BLUE, 374, 40, 88, 32);
            bPick.Click += delegate { Pick(); };
            left.Controls.Add(bPick);

            chkSub = new RoundCheck();
            chkSub.Text = en ? "Include subfolders" : "包含子文件夹";
            chkSub.ForeColor = EnhanceUi.SUB;
            chkSub.BackColor = Color.Transparent;
            chkSub.Checked = true;
            chkSub.Location = new Point(14, 84);
            chkSub.Size = new Size(220, 22);
            left.Controls.Add(chkSub);

            Button bScan = EnhanceUi.Btn(en ? "Scan" : "扫描", EnhanceUi.CYAN, 14, 112, 100, 30);
            bScan.Click += delegate { Scan(); };
            left.Controls.Add(bScan);
            Label hint = Label(en ? "Only Office Open XML files are listed." : "只列出 Office Open XML 文档。", 124, 118, 330, 20, 8.5F, EnhanceUi.SUB);
            left.Controls.Add(hint);

            lvFiles = ToolUi.DarkList(new string[] { en ? "File" : "文件", en ? "Type" : "类型", en ? "Size" : "大小" },
                new int[] { 292, 80, 80 }, 14, 154, 452, 330);
            lvFiles.FullRowSelect = true;
            lvFiles.MultiSelect = true;
            lvFiles.HideSelection = false;
            lvFiles.SelectedIndexChanged += delegate { ShowMeta(); };
            left.Controls.Add(lvFiles);

            st = Label("", 14, 496, 452, 34, 8.5F, EnhanceUi.SUB);
            left.Controls.Add(st);

            Panel right = EnhanceUi.Card(520, 96, 480, 540);
            Controls.Add(right);
            right.Controls.Add(Label(en ? "② What to remove" : "② 清理选项", 14, 12, 220, 22, 10F, EnhanceUi.TEXT));

            chkAuthor = Check(en ? "Author / last modified by" : "作者 / 最后修改者", 14, 46, true);
            right.Controls.Add(chkAuthor);
            chkCompany = Check(en ? "Company / manager" : "公司 / 管理器", 14, 78, true);
            right.Controls.Add(chkCompany);
            chkCustom = Check(en ? "All custom properties" : "全部自定义属性", 14, 110, true);
            right.Controls.Add(chkCustom);
            chkTime = Check(en ? "Created / modified / revision" : "创建 / 修改 / 修订时间", 14, 142, true);
            right.Controls.Add(chkTime);

            right.Controls.Add(Label(en ? "Selected file metadata" : "选中文件的元数据", 14, 186, 300, 22, 9F, EnhanceUi.SUB));
            lvMeta = ToolUi.DarkList(new string[] { en ? "Part" : "位置", en ? "Field" : "字段", en ? "Value" : "值" },
                new int[] { 88, 116, 244 }, 14, 212, 452, 210);
            lvMeta.FullRowSelect = true;
            lvMeta.HideSelection = false;
            right.Controls.Add(lvMeta);

            btnClean = EnhanceUi.Btn(en ? "Clean selected" : "清理选中", EnhanceUi.GREEN, 14, 440, 160, 34);
            btnClean.Enabled = false;
            btnClean.Click += delegate { CleanSelected(); };
            right.Controls.Add(btnClean);
            Button bOpen = EnhanceUi.Btn(en ? "Open folder" : "打开目录", EnhanceUi.BLUE, 182, 440, 130, 34);
            bOpen.Click += delegate { OpenFolder(); };
            right.Controls.Add(bOpen);

            Label note = Label(en ? "Output: same folder, name_clean.ext. Existing originals stay untouched." : "输出：同一目录下的 文件名_clean.扩展名，原文件保持不动。",
                14, 486, 452, 34, 8.5F, EnhanceUi.SUB);
            right.Controls.Add(note);

            Button close = EnhanceUi.Btn(en ? "Close" : "关闭", UiKit.A(52, 58, 70), 900, 648, 100, 30);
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
            l.AutoSize = false;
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
            c.Size = new Size(320, 24);
            return c;
        }

        void Pick()
        {
            string p = EnhanceUi.PickFolder(this, en ? "Select Office document folder" : "选择 Office 文档文件夹");
            if (p.Length == 0) return;
            folder = p;
            tbDir.Text = p;
            Scan();
        }

        void Scan()
        {
            lvFiles.Items.Clear();
            lvMeta.Items.Clear();
            scanned = 0;
            btnClean.Enabled = false;
            if (folder.Length == 0 || !Directory.Exists(folder))
            {
                st.Text = en ? "Pick a folder first." : "请先选择文件夹。";
                return;
            }
            string[] files;
            try { files = Directory.GetFiles(folder, "*.*", chkSub.Checked ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly); }
            catch (Exception ex) { st.Text = ex.Message; return; }
            for (int i = 0; i < files.Length; i++)
            {
                if (!OfficeMetaCore.Supported(files[i])) continue;
                FileInfo fi = new FileInfo(files[i]);
                string type = fi.Extension.TrimStart('.').ToUpperInvariant();
                ListViewItem li = new ListViewItem(new string[] { fi.Name, type, SizeText(fi.Length) });
                li.Tag = fi.FullName;
                lvFiles.Items.Add(li);
                scanned++;
            }
            st.Text = (en ? "Scanned " : "已扫描 ") + scanned + (en ? " Office files. Select one or more, then clean." : " 个 Office 文件；选中一个或多个后清理。");
        }

        static string SizeText(long n)
        {
            if (n < 1024) return n + " B";
            if (n < 1024 * 1024) return (n / 1024.0).ToString("0.0") + " KB";
            return (n / 1048576.0).ToString("0.0") + " MB";
        }

        void ShowMeta()
        {
            lvMeta.Items.Clear();
            btnClean.Enabled = lvFiles.SelectedItems.Count > 0;
            if (lvFiles.SelectedItems.Count == 0) return;
            string p = (string)lvFiles.SelectedItems[0].Tag;
            List<OfficeMetaCore.Field> fs = OfficeMetaCore.Inspect(p);
            for (int i = 0; i < fs.Count; i++)
            {
                OfficeMetaCore.Field f = fs[i];
                lvMeta.Items.Add(new ListViewItem(new string[] { f.Part, f.Name, f.Value }));
            }
            if (fs.Count == 0)
                lvMeta.Items.Add(new ListViewItem(new string[] { "-", "-", en ? "No metadata found" : "未发现元数据" }));
        }

        void CleanSelected()
        {
            if (lvFiles.SelectedItems.Count == 0) return;
            OfficeMetaCore.Options o = new OfficeMetaCore.Options();
            o.Author = chkAuthor.Checked;
            o.Company = chkCompany.Checked;
            o.Custom = chkCustom.Checked;
            o.Timestamps = chkTime.Checked;
            int ok = 0, fail = 0;
            string last = "";
            for (int i = 0; i < lvFiles.SelectedItems.Count; i++)
            {
                string p = (string)lvFiles.SelectedItems[i].Tag;
                OfficeMetaCore.Result r = OfficeMetaCore.Clean(p, OfficeMetaCore.DefaultOutput(p), o);
                if (r.Ok) { ok++; last = r.Output; }
                else { fail++; last = r.Error; }
            }
            st.Text = (en ? "Cleaned " : "已清理 ") + ok + (en ? ", failed " : "，失败 ") + fail + (last.Length > 0 ? " · " + last : "");
            ShowMeta();
        }

        void OpenFolder()
        {
            string p = folder;
            if (p.Length == 0) p = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            try { System.Diagnostics.Process.Start("explorer.exe", p); } catch (Exception ex) { st.Text = ex.Message; }
        }
    }
}
