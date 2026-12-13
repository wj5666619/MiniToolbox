using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace ShutdownTool
{
    /// <summary>
    /// v21 · 浏览器接管（本地端口版）：只监听 127.0.0.1，凭令牌把链接塞进下载队列。
    /// 不需要装扩展——浏览器书签小工具或任何能发 GET 的地方都能调。
    /// </summary>
    static class DlHook
    {
        public static int Port = 0;
        public static string Token = "";
        public static string Err = "";

        static HttpListener li;
        static Thread th;

        public static bool Running { get { return li != null && li.IsListening; } }

        public static string AddUrl(string target)
        {
            int port = Port > 0 ? Port : 47801;
            string tk = Token.Length > 0 ? Token : "";
            return "http://127.0.0.1:" + port + "/add?token=" + Uri.EscapeDataString(tk) + "&url=" + Uri.EscapeDataString(target == null ? "" : target);
        }

        public static string Bookmarklet()
        {
            int port = Port > 0 ? Port : 47801;
            string tk = Token.Length > 0 ? Token : "";
            string baseUrl = "http://127.0.0.1:" + port + "/add?token=" + Uri.EscapeDataString(tk) + "&url=";
            // 顶层跳转不受 https→http 混用限制，用新标签页打开更稳
            return "javascript:(function(){window.open('" + baseUrl + "'+encodeURIComponent(location.href),'_blank')})()";
        }

        public static bool Start(int wantPort, string token)
        {
            Stop();
            Err = "";
            Token = token == null ? "" : token.Trim();

            int[] ports = new int[] { wantPort, 47801, 47802, 47803, 47804, 47811, 47821 };
            for (int i = 0; i < ports.Length; i++)
            {
                int p = ports[i];
                if (p <= 0 || p > 65535) continue;
                HttpListener l = new HttpListener();
                l.Prefixes.Add("http://127.0.0.1:" + p + "/");
                try { l.Start(); }
                catch { try { l.Close(); } catch { } continue; }

                li = l;
                Port = p;
                th = new Thread(delegate () { Loop(l); });
                th.IsBackground = true;
                th.Start();
                return true;
            }
            Err = "端口被占用，换一个端口再试。";
            return false;
        }

        static void Loop(HttpListener l)
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = l.GetContext(); }
                catch { break; }
                try { Handle(c); }
                catch { }
                try { c.Response.Close(); } catch { }
            }
        }

        static void Handle(HttpListenerContext c)
        {
            string path = (c.Request.Url.AbsolutePath ?? "/").ToLowerInvariant();
            string token = c.Request.QueryString["token"];
            string url = c.Request.QueryString["url"];

            if (path == "/ping")
            {
                Write(c, 200, "MiniToolbox DL ok");
                return;
            }

            if (Token.Length > 0 && (token == null || token != Token))
            {
                Write(c, 403, "令牌不对。");
                return;
            }

            if (path != "/add")
            {
                Write(c, 404, "只有 /add 和 /ping。");
                return;
            }

            if (url == null || url.Trim().Length < 9 ||
                (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            {
                Write(c, 400, "链接无效。");
                return;
            }

            DlKit.Task t = DlEngine.Add(url.Trim(), DlEngine.DefaultDir, DlEngine.DefaultConn, "", "", "");
            DlEngine.Save();
            DlEngine.StartAll();
            Write(c, 200, "已加入队列：" + t.Name + "\n" + url.Trim());
        }

        static void Write(HttpListenerContext c, int code, string text)
        {
            try
            {
                byte[] buf = Encoding.UTF8.GetBytes("<html><head><meta charset=\"utf-8\"><title>小工具箱</title></head><body style=\"font:14px/1.6 'Microsoft YaHei UI',sans-serif;background:#0f1420;color:#dfe8f5;padding:28px\">"
                    + "<pre style=\"white-space:pre-wrap\">" + Escape(text) + "</pre></body></html>");
                c.Response.StatusCode = code;
                c.Response.ContentType = "text/html; charset=utf-8";
                c.Response.OutputStream.Write(buf, 0, buf.Length);
            }
            catch { }
        }

        static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        public static void Stop()
        {
            try
            {
                if (li != null)
                {
                    try { li.Stop(); } catch { }
                    try { li.Close(); } catch { }
                }
            }
            catch { }
            li = null;
            Port = 0;
        }
    }
}
