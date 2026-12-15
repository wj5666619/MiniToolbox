using System;
using System.Drawing;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.37 日常效率包：只放本轮真正新增的离线工具，避免和已有二维码/端口/屏幕工具重复。</summary>
    class DailyPackForm : Form
    {
        public DailyPackForm()
        {
            Text = "日常效率包 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 560);
            MinimumSize = new Size(1000, 560);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };
            EnhanceUi.Head(this, "日常效率包", "三项新增：Office 元数据清理、JSON/CSV/XML 工具箱、文件时间戳批量；全部离线、零第三方服务。");

            Card(24, 108, 300, 270, "Office 元数据清理",
                "docx / xlsx / pptx 的作者、公司、自定义属性、修订时间一次清掉；正文不动，输出 _clean 文件。",
                "打开清理", delegate { Open(new OfficeMetaForm(false)); });
            Card(338, 108, 300, 270, "数据格式工具箱",
                "JSON 格式化 / 压缩、JSON ↔ CSV、XML 格式化；不装 Python，不上传数据。",
                "打开工具箱", delegate { Open(new DataToolForm(false)); });
            Card(652, 108, 300, 270, "文件时间戳批量",
                "整个文件夹的创建 / 修改 / 访问时间统一设置或整体偏移；先预览，应用后可撤销。",
                "打开时间戳", delegate { Open(new StampForm(false)); });

            Label note = new Label();
            note.Text = "已有能力不重复造：二维码生成在“图片压缩 / 二维码”，端口与连接在“端口与进程管家”，取色/标尺在“屏幕取色 / 标尺”。";
            note.ForeColor = EnhanceUi.SUB;
            note.Font = new Font("Microsoft YaHei UI", 8.5F);
            note.Location = new Point(24, 404);
            note.Size = new Size(920, 40);
            Controls.Add(note);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(52, 58, 70), 876, 504, 100, 32);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        void Card(int x, int y, int w, int h, string title, string desc, string action, EventHandler click)
        {
            Panel p = EnhanceUi.Card(x, y, w, h);
            Controls.Add(p);

            Label t = new Label();
            t.Text = title;
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
            t.Location = new Point(16, 14);
            t.Size = new Size(w - 32, 24);
            p.Controls.Add(t);

            Label d = new Label();
            d.Text = desc;
            d.ForeColor = EnhanceUi.SUB;
            d.Font = new Font("Microsoft YaHei UI", 8.5F);
            d.Location = new Point(16, 48);
            d.Size = new Size(w - 32, 128);
            p.Controls.Add(d);

            Button b = EnhanceUi.Btn(action, EnhanceUi.CYAN, 16, h - 50, 128, 32);
            b.Click += click;
            p.Controls.Add(b);
        }

        void Open(Form f)
        {
            MainForm.OpenToolAny(f);
            try { EnhanceRuntime.TrimQuiet(); } catch { }
        }
    }
}
