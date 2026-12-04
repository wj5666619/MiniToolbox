using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    class EnhanceHubForm : Form
    {
        Label mem;

        public EnhanceHubForm()
        {
            Text = "2027 新工具包 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1110, 900);
            MinimumSize = new Size(1110, 900);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } ShowMem(); };

            EnhanceUi.Head(this, "2027 新工具包", "十三项本地能力：新增文件占用急救、新机硬件验收；重组件仍按需下载，不把安装包撑大");

            int x0 = 24, y0 = 104, cw = 250, ch = 176, gx = 14, gy = 14;
            Card(x0, y0, cw, ch, "OCR 取字", "截图、图片、扫描件直接认字；Windows 引擎，零组件。", "打开 OCR", delegate { Open(new OcrForm()); });
            Card(x0 + cw + gx, y0, cw, ch, "PDF 工具箱", "合并、拆分、旋转、加密；PDF 转文字走 OCR。", "打开 PDF", delegate { Open(new PdfForm()); });
            Card(x0 + (cw + gx) * 2, y0, cw, ch, "媒体信息", "分辨率、帧率、码率、音轨、编码一次看清。", "查看媒体", delegate { Open(new MediaForm()); });
            Card(x0 + (cw + gx) * 3, y0, cw, ch, "磁盘健康", "WMI 基础健康免管理员；可选 smartctl 读温度、通电与磨损。", "查看磁盘", delegate { Open(new DiskHealthForm()); });

            Card(x0, y0 + ch + gy, cw, ch, "窗口增强", "置顶、半屏、透明度、截图、复制标题。", "管理窗口", delegate { Open(new WindowBoostForm()); });
            Card(x0 + cw + gx, y0 + ch + gy, cw, ch, "屏幕取色 / 标尺", "全局取色 + 10 倍放大镜；两点测距与角度。", "开始取色", delegate { Open(new ColorRulerForm()); });
            Card(x0 + (cw + gx) * 2, y0 + ch + gy, cw, ch, "本地语音转文字", "whisper.cpp 离线转写；未装组件用系统听写兜底。", "转写音频", delegate { Open(new SpeechForm()); });
            Card(x0 + (cw + gx) * 3, y0 + ch + gy, cw, ch, "全文搜索", "ripgrep 按内容搜目录，支持正则、glob 与上下文。", "打开搜索", delegate { Open(new SearchForm()); });

            Card(x0, y0 + (ch + gy) * 2, cw, ch, "转码 / 压缩", "FFmpeg 转 MP4/MKV/MP3/GIF，按目标 MB 压缩。", "打开转码", delegate { Open(new TranscodeForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 2, cw, ch, "局域网互传", "手机扫码上传；LocalSend 双向互传文件夹。", "开始互传", delegate { Open(new LanForm()); });
            Card(x0 + (cw + gx) * 2, y0 + (ch + gy) * 2, cw, ch, "清理第二季", "相似图、坏文件、大文件、空目录、重复、临时文件。", "开始清理", delegate { Open(new CleanForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 2, cw, ch, "组件与许可", "qpdf / whisper / smartctl / ripgrep 按需下载；GPL 组件独立存放，许可与来源见 SBOM。", "查看组件", delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); });

            Card(x0, y0 + (ch + gy) * 3, cw, ch, "文件占用急救", "选中删不掉的文件或文件夹，查出占用进程；只读扫描，确认后才结束。", "开始排查", delegate { Open(new FileLockForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 3, cw, ch, "新机硬件验收", "屏幕坏点、键盘鼠标、电池健康一次测完；只读，不装驱动。", "开始验收", delegate { Open(new HardwareCheckForm()); });

            mem = new Label();
            mem.Text = "";
            mem.ForeColor = EnhanceUi.SUB;
            mem.Font = new Font("Consolas", 9F);
            mem.Location = new Point(28, 862);
            mem.Size = new Size(420, 20);
            Controls.Add(mem);

            Button trim = EnhanceUi.Btn("整理内存", UiKit.A(56, 189, 248), 470, 854, 100, 32);
            trim.Click += delegate { TrimNow(); };
            Controls.Add(trim);

            Button comp = EnhanceUi.Btn("组件目录", UiKit.A(148, 163, 184), 582, 854, 96, 32);
            comp.Click += delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); };
            Controls.Add(comp);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 986, 854, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);
        }

        void Open(Form f)
        {
            f.ShowDialog(this);
            EnhanceRuntime.TrimQuiet();
            ShowMem();
        }

        void ShowMem()
        {
            // 打开面板不主动 GC/清工作集：那会让首屏卡一下，并把刚热起来的页面全部换出。
            mem.Text = "当前工作集 " + EnhanceRuntime.WorkingSetMB + " MB · 私有 " + EnhanceRuntime.PrivateMB + " MB";
        }

        void TrimNow()
        {
            string r = "";
            try { r = EnhanceRuntime.TrimMemory(); }
            catch { }
            mem.Text = "内存整理：" + r + "（私有 " + EnhanceRuntime.PrivateMB + " MB）";
        }

        void Card(int x, int y, int w, int h, string title, string desc, string btn, EventHandler act)
        {
            Panel card = EnhanceUi.Card(x, y, w, h);
            Controls.Add(card);

            Label t = new Label();
            t.Text = title;
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            t.Location = new Point(18, 16);
            t.Size = new Size(w - 36, 24);
            card.Controls.Add(t);

            Label d = new Label();
            d.Text = desc;
            d.ForeColor = EnhanceUi.SUB;
            d.Font = new Font("Microsoft YaHei UI", 9F);
            d.Location = new Point(18, 46);
            d.Size = new Size(w - 36, 70);
            card.Controls.Add(d);

            Button b = EnhanceUi.Btn(btn, EnhanceUi.CYAN, w - 18 - 96, h - 16 - 32, 96, 32);
            b.Click += act;
            card.Controls.Add(b);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            EnhanceRuntime.TrimQuiet();
        }
    }
}
