using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    class LanForm : Form
    {
        LanXferServer srv;
        Label url;
        Label status;
        PictureBox qr;
        string firstUrl = "";

        public LanForm()
        {
            Text = "局域网互传 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(900, 660);
            MinimumSize = new Size(900, 660);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } StartServer(); };

            EnhanceUi.Head(this, "局域网互传", "手机浏览器直接传文件到电脑；跨平台收发可一键拉起 LocalSend（开源、同一 Wi-Fi）");

            Label l1 = EnhanceUi.Note("电脑地址（手机与电脑连同一个 Wi-Fi 后，在手机浏览器打开）", 24, 96, 500, 20);
            Controls.Add(l1);

            url = new Label();
            url.Text = "未启动";
            url.ForeColor = EnhanceUi.CYAN;
            url.Font = new Font("Consolas", 13F, FontStyle.Bold);
            url.Location = new Point(24, 118);
            url.Size = new Size(560, 28);
            Controls.Add(url);

            Button copy = EnhanceUi.Btn("复制地址", EnhanceUi.CYAN, 24, 154, 100, 34);
            copy.Click += delegate
            {
                if (firstUrl.Length == 0) return;
                try { Clipboard.SetText(firstUrl); status.Text = "地址已复制"; } catch { }
            };
            Controls.Add(copy);

            Button open = EnhanceUi.Btn("在电脑打开", UiKit.A(56, 189, 248), 134, 154, 108, 34);
            open.Click += delegate { if (firstUrl.Length > 0) Process.Start(firstUrl); };
            Controls.Add(open);

            Button inbox = EnhanceUi.Btn("收件箱", UiKit.A(148, 163, 184), 252, 154, 100, 34);
            inbox.Click += delegate { EnhanceRuntime.OpenPath(Path.Combine(Cfg.Dir, "互传", "收件箱")); };
            Controls.Add(inbox);

            Button outbox = EnhanceUi.Btn("发件箱", UiKit.A(148, 163, 184), 360, 154, 100, 34);
            outbox.Click += delegate { EnhanceRuntime.OpenPath(Path.Combine(Cfg.Dir, "互传", "发件箱")); };
            Controls.Add(outbox);

            qr = new PictureBox();
            qr.Location = new Point(610, 96);
            qr.Size = new Size(250, 250);
            qr.BackColor = Color.White;
            qr.SizeMode = PictureBoxSizeMode.Zoom;
            qr.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(qr);

            Label l2 = EnhanceUi.Note("手机扫码直达上传页", 610, 352, 250, 20);
            l2.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(l2);

            Panel card = EnhanceUi.Card(24, 224, 560, 264);
            Controls.Add(card);
            Label t = new Label();
            t.Text = "两种用法";
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            t.Location = new Point(20, 18);
            t.AutoSize = true;
            card.Controls.Add(t);

            Label d = new Label();
            d.Text = "① 手机浏览器（零安装）\r\n   打开上面的地址或扫码，选文件上传；电脑收到后落在「互传\\收件箱」。\r\n\r\n" +
                     "② 电脑 → 手机\r\n   点「发送文件到手机」，文件进入「发件箱」；手机页刷新后直接下载。\r\n\r\n" +
                     "③ LocalSend（跨平台）\r\n   手机装 LocalSend，电脑点下方按钮拉起同款客户端；同一 Wi-Fi 自动发现，\r\n   双向收发、传文件夹，协议与手机端完全兼容。";
            d.ForeColor = EnhanceUi.SUB;
            d.Font = new Font("Microsoft YaHei UI", 9.2F);
            d.Location = new Point(20, 48);
            d.Size = new Size(520, 210);
            card.Controls.Add(d);

            Button send = EnhanceUi.Btn("发送文件到手机", EnhanceUi.GREEN, 24, 508, 160, 38);
            send.Click += delegate { SendToPhone(); };
            Controls.Add(send);

            Button ls = EnhanceUi.Btn("启动 LocalSend", UiKit.A(56, 189, 248), 194, 508, 140, 38);
            ls.Click += delegate { LaunchLocalSend(); };
            Controls.Add(ls);

            Button dl = EnhanceUi.Btn("下载 LocalSend（20 MB）", UiKit.A(167, 139, 250), 344, 508, 180, 38);
            dl.Click += delegate { DownloadLocalSend(); };
            Controls.Add(dl);

            Button stop = EnhanceUi.Btn("停止服务", UiKit.A(71, 85, 105), 534, 508, 108, 38);
            stop.Click += delegate { StopServer(); };
            Controls.Add(stop);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 780, 596, 96, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 606);
            status.Size = new Size(736, 20);
        }

        void SendToPhone()
        {
            string outbox = Path.Combine(Cfg.Dir, "互传", "发件箱");
            try { Directory.CreateDirectory(outbox); }
            catch (Exception ex) { status.ForeColor = EnhanceUi.RED; status.Text = "发件箱不可用：" + ex.Message; return; }
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择要发送到手机的文件";
                dlg.Multiselect = true;
                dlg.Filter = "所有文件|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                int ok = 0, skip = 0;
                foreach (string src in dlg.FileNames)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(src);
                        if (fi.Length > 400L * 1024 * 1024) { skip++; continue; }
                        string name = fi.Name;
                        string dst = Path.Combine(outbox, name);
                        int n = 1;
                        while (File.Exists(dst))
                        {
                            name = Path.GetFileNameWithoutExtension(fi.Name) + "_" + n + Path.GetExtension(fi.Name);
                            dst = Path.Combine(outbox, name);
                            n++;
                        }
                        File.Copy(src, dst, false);
                        ok++;
                    }
                    catch (Exception dg) { skip++; Diag.Swallow("EnhanceLan.cs:SendToPhone", dg); }
                }
                status.ForeColor = ok > 0 ? EnhanceUi.GREEN : EnhanceUi.WARN;
                status.Text = ok > 0
                    ? "已放入发件箱 " + ok + " 个文件" + (skip > 0 ? "，跳过 " + skip + " 个" : "") + "；手机页刷新即可下载"
                    : "没有文件放入发件箱（单个文件需小于 400 MB）";
            }
        }

        void StartServer()
        {
            try
            {
                string root = Path.Combine(Cfg.Dir, "互传");
                srv = new LanXferServer(Path.Combine(root, "收件箱"), Path.Combine(root, "发件箱"));
                string err = srv.Start();
                if (err != null)
                {
                    status.ForeColor = EnhanceUi.RED;
                    status.Text = "启动失败：" + err;
                    return;
                }
                string[] us = srv.Urls();
                firstUrl = us.Length > 0 ? us[0] : "";
                url.Text = firstUrl;
                string qerr = "";
                Bitmap q = QrCore.Render(firstUrl, 250, Color.FromArgb(18, 24, 32), Color.White, out qerr);
                if (q != null) { if (qr.Image != null) qr.Image.Dispose(); qr.Image = q; }
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "服务已启动 · 收件箱：" + Path.Combine(root, "收件箱") + " · 发件箱：" + Path.Combine(root, "发件箱");
            }
            catch (Exception ex)
            {
                status.ForeColor = EnhanceUi.RED;
                status.Text = "启动失败：" + ex.Message;
            }
        }

        void StopServer()
        {
            try { if (srv != null) srv.Stop(); } catch { }
            url.Text = "已停止";
            if (qr.Image != null) { qr.Image.Dispose(); qr.Image = null; }
            status.ForeColor = EnhanceUi.SUB;
            status.Text = "局域网服务已停止";
        }

        void LaunchLocalSend()
        {
            string p = EnhanceRuntime.LocalSend();
            if (p.Length == 0) { DownloadLocalSend(); return; }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(p);
                psi.UseShellExecute = true;
                Process.Start(psi);
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "已启动 LocalSend";
            }
            catch (Exception ex) { status.ForeColor = EnhanceUi.RED; status.Text = "启动失败：" + ex.Message; }
        }

        void DownloadLocalSend()
        {
            if (EnhanceRuntime.LocalSend().Length > 0) { LaunchLocalSend(); return; }
            if (MessageBox.Show(this, "下载 LocalSend " + EnhanceRuntime.LOCAL_SEND_VER + " Windows 便携版？\r\n约 20 MB，官方 GitHub Release，下载后可直接拉起。",
                "下载 LocalSend", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 LocalSend…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadLocalSend(delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (total > 0) status.Text = "下载 LocalSend " + (got * 100 / total) + "% · " + EnhanceRuntime.Human(got);
                        });
                    }
                    catch { }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        status.ForeColor = ok ? EnhanceUi.GREEN : EnhanceUi.RED;
                        status.Text = ok ? "LocalSend 下载完成" : "下载失败：" + err;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopServer();
            base.OnFormClosed(e);
            EnhanceRuntime.TrimQuiet();
        }
    }
}
