using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    class EnhanceHubForm : Form
    {
        Label mem;
        Panel canvas;

        public EnhanceHubForm()
        {
            Text = "2027 新工具包 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1110, 1000);
            MinimumSize = new Size(1110, 1000);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } ShowMem(); };

            EnhanceUi.Head(this, "2027 新工具包", "三十二项本地能力：新增全局语音听写、无损视频剪切、PDF 页面管理");

            canvas = new Panel();
            canvas.Location = new Point(0, 104);
            canvas.Size = new Size(1110, 840);
            canvas.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            canvas.AutoScroll = true;
            canvas.BackColor = EnhanceUi.BG;
            Controls.Add(canvas);
            try { DarkScrollBar.Attach(canvas); } catch { }

            int x0 = 24, y0 = 0, cw = 250, ch = 150, gx = 14, gy = 10;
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
            Card2(x0 + (cw + gx) * 2, y0 + (ch + gy) * 2, cw, ch, "清理第二季", "相似图、坏文件、大文件、空目录、重复、临时文件。", "开始清理", delegate { Open(new CleanForm()); }, "卸载残留", delegate { Open(new UninstallResidueForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 2, cw, ch, "组件与许可", "qpdf / whisper / smartctl / ripgrep 按需下载；GPL 组件独立存放，许可与来源见 SBOM。", "查看组件", delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); });

            Card(x0, y0 + (ch + gy) * 3, cw, ch, "文件占用急救", "选中删不掉的文件或文件夹，查出占用进程；只读扫描，确认后才结束。", "开始排查", delegate { Open(new FileLockForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 3, cw, ch, "新机硬件验收", "屏幕坏点、键盘鼠标、电池健康一次测完；只读，不装驱动。", "开始验收", delegate { Open(new HardwareCheckForm()); });
            Card(x0 + (cw + gx) * 2, y0 + (ch + gy) * 3, cw, ch, "压缩包管理", "原生 ZIP 压缩 / 解压；中文名、目录结构、覆盖确认；不捆绑 7-Zip。", "打开压缩", delegate { Open(new ArchiveForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 3, cw, ch, "驱动备份 / 系统护栏", "pnputil 导出/还原驱动；清理前创建还原点、备份注册表。", "打开工具", delegate { Open(new DriverBackupForm()); });

            Card(x0, y0 + (ch + gy) * 4, cw, ch, "右键菜单管理", "启用 / 停用菜单项；改前导出 .reg，一键恢复，不直接永久删除。", "管理菜单", delegate { Open(new ContextMenuForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 4, cw, ch, "显示 / 音频", "屏幕亮度与默认播放设备切换；不支持设备明确提示，不装驱动。", "打开切换", delegate { Open(new DisplayAudioForm()); });
            Card(x0 + (cw + gx) * 2, y0 + (ch + gy) * 4, cw, ch, "文件夹备份", "单向备份、先试运行、覆盖保留旧版本；不双向同步、不静默删除。", "开始备份", delegate { Open(new FolderBackupForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 4, cw, ch, "文件快速预览", "资源管理器选中文件按空格预览；文本、图片、压缩包目录、文件夹；Esc 关闭。", "打开预览", delegate { Open(new FilePreviewForm()); });

            Card(x0, y0 + (ch + gy) * 5, cw, ch, "文本 / 文件夹对比", "只读比较两个文件或两个目录；忽略空白/大小写；差异逐行展开。", "打开对比", delegate { Open(new DiffForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 5, cw, ch, "文件拆分 / 合并", "按 MB 切片，生成 SHA256 清单；合并前逐片校验，缺片/错片不落盘。", "打开拆分", delegate { Open(new SplitJoinForm()); });
            Card(x0 + (cw + gx) * 2, y0 + (ch + gy) * 5, cw, ch, "文件哈希基线", "建立一次 SHA256 基线；巡检新增、缺失、内容变化与仅时间变化。", "打开基线", delegate { Open(new HashBaselineForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 5, cw, ch, "图片元数据清理", "删除 JPEG 的 EXIF/XMP/IPTC/注释、PNG 文本；不重新编码。", "打开清理", delegate { Open(new ExifCleanForm()); });

            Card(x0, y0 + (ch + gy) * 6, cw, ch, "事件日志查看器", "只读查看 System / Application / Setup；按级别、时间、Event ID 过滤。", "查看日志", delegate { Open(new EventLogForm()); });
            Card(x0 + cw + gx, y0 + (ch + gy) * 6, cw, ch, "ISO 挂载 / 卸载", "调用 Windows 原生虚拟光驱，只读挂载；不安装第三方光驱。", "打开 ISO", delegate { Open(new IsoMountForm()); });
            Card(x0 + (cw + gx) * 2, y0 + (ch + gy) * 6, cw, ch, "全局语音听写", "按住热键说话，松开自动转写并粘贴；录音与识别全部本机完成。", "开始听写", delegate { Open(new DictationForm()); });
            Card(x0 + (cw + gx) * 3, y0 + (ch + gy) * 6, cw, ch, "无损视频剪切", "关键帧无损剪切、删中段、拼接；默认不重编码，画质不掉。", "打开剪切", delegate { Open(new VideoCutForm("")); });
            Card(x0, y0 + (ch + gy) * 7, cw, ch, "PDF 页面管理", "缩略图排序、删页、旋转、拆分、压缩；原 PDF 不动。", "管理页面", delegate { Open(new PdfPagesForm("")); });

            mem = new Label();
            mem.Text = "";
            mem.ForeColor = EnhanceUi.SUB;
            mem.Font = new Font("Consolas", 9F);
            mem.Location = new Point(28, 960);
            mem.Size = new Size(420, 20);
            Controls.Add(mem);
            mem.BringToFront();

            Button trim = EnhanceUi.Btn("整理内存", UiKit.A(56, 189, 248), 470, 952, 100, 32);
            trim.Click += delegate { TrimNow(); };
            Controls.Add(trim);
            trim.BringToFront();

            Button comp = EnhanceUi.Btn("组件目录", UiKit.A(148, 163, 184), 582, 952, 96, 32);
            comp.Click += delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); };
            Controls.Add(comp);
            comp.BringToFront();

            Button daily = EnhanceUi.Btn("日常效率包", EnhanceUi.CYAN, 690, 952, 116, 32);
            daily.Click += delegate
            {
                using (DailyPackForm f = new DailyPackForm()) f.ShowDialog(this);
                EnhanceRuntime.TrimQuiet();
                ShowMem();
            };
            Controls.Add(daily);
            daily.BringToFront();

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 986, 952, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            close.BringToFront();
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

        void Card2(int x, int y, int w, int h, string title, string desc, string btn1, EventHandler act1, string btn2, EventHandler act2)
        {
            Panel card = EnhanceUi.Card(x, y, w, h);
            canvas.Controls.Add(card);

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
            d.Size = new Size(w - 36, h - 94);
            card.Controls.Add(d);

            Button b1 = EnhanceUi.Btn(btn1, EnhanceUi.CYAN, 18, h - 14 - 32, 96, 32);
            b1.Click += act1;
            card.Controls.Add(b1);

            Button b2 = EnhanceUi.Btn(btn2, UiKit.A(96, 165, 250), 120, h - 14 - 32, 96, 32);
            b2.Click += act2;
            card.Controls.Add(b2);
        }

        void Card(int x, int y, int w, int h, string title, string desc, string btn, EventHandler act)
        {
            Panel card = EnhanceUi.Card(x, y, w, h);
            canvas.Controls.Add(card);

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
            d.Size = new Size(w - 36, h - 94);
            card.Controls.Add(d);

            Button b = EnhanceUi.Btn(btn, EnhanceUi.CYAN, w - 18 - 96, h - 14 - 32, 96, 32);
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
