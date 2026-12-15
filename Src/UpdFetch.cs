using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v20.3：更新包下载器。相比旧的 WebClient.DownloadFile：
    //  1) 分段续传——中断后保留 .part，下次从断点继续，不必重头下 5 MB；
    //  2) 卡顿超时——响应头 20 秒、单次读 15 秒，挂死的连接会抛错换源，不会一直卡在“正在下载”；
    //  3) 进度回调——带总长度、瞬时速度与剩余秒数，供界面画进度条。
    public static class UpdFetch
    {
        public sealed class Stat
        {
            public long Got;
            public long Total;
            public double Speed;          // 字节/秒

            public int Percent
            {
                get
                {
                    if (Total <= 0) return -1;
                    long p = Got * 100 / Total;
                    if (p < 0) p = 0;
                    if (p > 100) p = 100;
                    return (int)p;
                }
            }

            public long EtaSeconds
            {
                get
                {
                    if (Total <= 0 || Speed < 2048 || Got >= Total) return -1;
                    double s = (Total - Got) / Speed;
                    if (s <= 0 || s > 3599) return -1;
                    return (long)Math.Ceiling(s);
                }
            }
        }

        // 返回空串表示成功（文件已落到 final）；否则返回错误文本，part 保留以便续传
        public static string Fetch(string url, string part, string final, long expectSize,
                                   Action<Stat> onTick, Func<bool> cancelled, int stallMs, int connectMs)
        {
            try
            {
                string dir = Path.GetDirectoryName(part);
                if (dir != null && dir.Length > 0 && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

                // TLS 1.2/1.3 与 100-continue：独立于清单拉取，单独调用也成立
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(0xF00 | 0xC00); }
                catch (Exception dgTls) { Diag.Swallow("UpdFetch.cs:tls", dgTls); }
                try { ServicePointManager.Expect100Continue = false; }
                catch (Exception dgE100) { Diag.Swallow("UpdFetch.cs:e100", dgE100); }

                long have = 0;
                try { if (File.Exists(part)) have = new FileInfo(part).Length; }
                catch (Exception dgHave) { Diag.Swallow("UpdFetch.cs:have", dgHave); have = 0; }

                // 清单给了长度且本地片段已经够长：直接收尾，不再发请求
                if (expectSize > 0 && have == expectSize)
                {
                    try { if (File.Exists(final)) File.Delete(final); File.Move(part, final); return ""; }
                    catch (Exception dgMv0) { Diag.Swallow("UpdFetch.cs:mv0", dgMv0); have = 0; }
                }
                if (expectSize > 0 && have > expectSize)
                {
                    try { File.Delete(part); } catch (Exception dgDel0) { Diag.Swallow("UpdFetch.cs:del0", dgDel0); }
                    have = 0;
                }

                // v20.8.4：续传的自适应。实测这类镜像的「带 Range 的请求」走的是慢速通道
                // （同一文件 2.2 MB/s vs 400 KB/s），续传反而比从头下更慢。
                // 所以续传开始 1.2 秒内如果拿不到 250 KB，就直接放弃续传、从 0 用普通 GET 重下。
                for (int pass = 0; pass < 2; pass++)
                {
                    long startPos = have;
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Timeout = connectMs > 0 ? connectMs : 20000;
                    req.ReadWriteTimeout = stallMs > 0 ? stallMs : 15000;
                    req.UserAgent = "MiniToolboxUpdater/2.0";
                    req.AllowAutoRedirect = true;
                    req.MaximumAutomaticRedirections = 12;
                    req.KeepAlive = true;
                    if (have > 0) req.AddRange(have);

                    long total = 0;
                    bool restart = false;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        if (resp.StatusCode == HttpStatusCode.PartialContent)
                        {
                            total = TotalFromRange(resp.Headers["Content-Range"]);
                            if (total <= 0 && expectSize > 0) total = expectSize;
                        }
                        else
                        {
                            // 源不支持 Range（或本来就没有片段）：从 0 覆盖写
                            have = 0;
                            total = resp.ContentLength > 0 ? resp.ContentLength : expectSize;
                        }
                        if (total > 0 && expectSize > 0 && total != expectSize)
                            return "源文件大小不符（源 " + total + " 字节 / 清单 " + expectSize + " 字节）";

                        using (FileStream fs = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create,
                                                              FileAccess.Write, FileShare.None, 262144))
                        using (Stream rs = resp.GetResponseStream())
                        {
                            byte[] buf = new byte[262144];
                            long got = have, lastTick = Environment.TickCount, lastBytes = have;
                            double speed = 0;
                            int tStart = Environment.TickCount;
                            while (true)
                            {
                                if (cancelled != null && cancelled()) return "已取消";
                                int n = rs.Read(buf, 0, buf.Length);
                                if (n <= 0) break;
                                fs.Write(buf, 0, n);
                                got += n;
                                long now = Environment.TickCount;
                                if (onTick != null && now - lastTick >= 120)
                                {
                                    double dt = (now - lastTick) / 1000.0;
                                    if (dt > 0)
                                    {
                                        double inst = (got - lastBytes) / dt;
                                        speed = speed <= 0 ? inst : speed * 0.65 + inst * 0.35;
                                    }
                                    lastTick = now; lastBytes = got;
                                    Stat s = new Stat(); s.Got = got; s.Total = total; s.Speed = speed;
                                    onTick(s);
                                }
                                if (pass == 0 && have > 0 && total > 1024 * 1024
                                    && now - tStart > 1200 && got - startPos < 960 * 1024
                                    && total - startPos > 1024 * 1024)
                                {
                                    Diag.Info("续传通道太慢（1.2 秒只拿到 " + (got - startPos) + " 字节），改为从 0 重下");
                                    restart = true;
                                    break;
                                }
                            }
                            if (restart) { have = 0; continue; }
                            fs.Flush();
                            got = fs.Length;
                            if (onTick != null)
                            {
                                Stat s = new Stat(); s.Got = got; s.Total = total; s.Speed = speed;
                                onTick(s);
                            }
                            if (total > 0 && got != total)
                                return "下载不完整（" + got + " / " + total + " 字节）";
                            if (got < 100 * 1024)
                                return "下载到的文件过小（" + got + " 字节）";
                        }
                    }

                    try
                    {
                        if (File.Exists(final)) File.Delete(final);
                        File.Move(part, final);
                    }
                    catch (Exception ex) { return "落盘失败：" + ex.Message; }
                    return "";
                }
                return "下载失败";
            }
            catch (Exception ex)
            {
                return Friendly(ex);
            }
        }

        // v20.8.4：实测结论——GitHub 直链与 gh-proxy/ghfast 这类镜像对同 IP 有总带宽上限
        // （单连接就能跑满 2~2.5 MB/s，切 4~8 连接总速度反而掉到 0.2~0.4 MB/s，
        //  还常有一条连接被分到极慢路由把整包拖到十几倍时间）。
        // 所以更新包固定走单连接 + Range 续传，不再做多连接分段。
        static void NetPrep(int stallMs, int connectMs)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(0xF00 | 0xC00); }
            catch (Exception dgTls2) { Diag.Swallow("UpdFetch.cs:tls2", dgTls2); }
            try { ServicePointManager.Expect100Continue = false; } catch { }
            try { if (ServicePointManager.DefaultConnectionLimit < 16) ServicePointManager.DefaultConnectionLimit = 16; } catch { }
        }

        // 顺手探一下源的总长度（清单没给 size 时用，避免下完才知道多大）
        public static long ProbeSize(string url, int connectMs)
        {
            NetPrep(15000, connectMs);
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = connectMs > 0 ? connectMs : 20000;
                req.ReadWriteTimeout = 15000;
                req.UserAgent = "MiniToolboxUpdater/2.0";
                req.AllowAutoRedirect = true;
                req.MaximumAutomaticRedirections = 12;
                req.KeepAlive = false;
                req.AddRange(0, 0);
                using (HttpWebResponse r = (HttpWebResponse)req.GetResponse())
                {
                    long t = TotalFromRange(r.Headers["Content-Range"]);
                    if (t > 0) return t;
                    return r.ContentLength > 0 ? r.ContentLength : 0;
                }
            }
            catch { return 0; }
        }
        static long TotalFromRange(string cr)
        {
            // bytes 100-999/1000  →  1000
            try
            {
                if (string.IsNullOrEmpty(cr)) return 0;
                int k = cr.LastIndexOf('/');
                if (k < 0 || k >= cr.Length - 1) return 0;
                long v = 0;
                long.TryParse(cr.Substring(k + 1).Trim(), out v);
                return v;
            }
            catch { return 0; }
        }

        public static string Friendly(Exception ex)
        {
            WebException we = ex as WebException;
            if (we != null)
            {
                if (we.Status == WebExceptionStatus.Timeout) return "连接超时（15 秒无数据）";
                if (we.Status == WebExceptionStatus.NameResolutionFailure) return "域名解析失败";
                if (we.Status == WebExceptionStatus.ConnectFailure) return "连不上服务器";
                if (we.Status == WebExceptionStatus.TrustFailure) return "证书校验失败";
                HttpWebResponse r = we.Response as HttpWebResponse;
                if (r != null) return "HTTP " + (int)r.StatusCode + " " + r.StatusDescription;
                return we.Status.ToString();
            }
            IOException io = ex as IOException;
            if (io != null && io.InnerException != null) return io.InnerException.Message;
            return ex.Message;
        }

        // 供界面复用：0.0 ~ 1.0 的速度格式化（B/s / KB/s / MB/s）
        public static string FormatSpeed(double bps)
        {
            if (bps <= 0) return "";
            if (bps < 1024) return ((long)bps) + " B/s";
            if (bps < 1024 * 1024) return (bps / 1024).ToString("0.0") + " KB/s";
            return (bps / 1024 / 1024).ToString("0.00") + " MB/s";
        }
    }

    // 细进度条：3px 圆角轨 + 主题蓝填充，只做展示，不接收焦点
    class DlBar : Control
    {
        double v;
        public double Value { get { return v; } set { v = value; if (v < 0) v = 0; if (v > 1) v = 1; } }

        public DlBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            // 叠在版本卡上时要能透出卡片渐变，纯 Control 默认不允许透明背景
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 5;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = UiKit.RoundedPath(r, Math.Max(1, Height / 2)))
            {
                using (SolidBrush b = new SolidBrush(UiKit.A(46, 52, 64))) g.FillPath(b, p);
                double w = (Width - 1) * v;
                if (w >= 1)
                {
                    Rectangle rf = new Rectangle(0, 0, (int)Math.Round(w), Height - 1);
                    using (GraphicsPath pf = UiKit.RoundedPath(rf, Math.Max(1, Height / 2)))
                    using (LinearGradientBrush lb = new LinearGradientBrush(rf, UiKit.A(94, 148, 236), UiKit.A(126, 196, 255), 0f))
                        g.FillPath(lb, pf);
                }
            }
        }
    }
}
