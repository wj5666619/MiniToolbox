using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v21：下载中心入口（不改 MainForm 主体，只用 partial 挂一个方法 + 指令舱一条）
    partial class MainForm
    {
        static DlForm dlWin;

        public void OpenDownloadManager()
        {
            try
            {
                if (dlWin == null || dlWin.IsDisposed)
                {
                    dlWin = new DlForm(langEn, BASE_DIR);
                    dlWin.Show();
                    dlWin.FormClosed += delegate { dlWin = null; };
                }
                else
                {
                    dlWin.Activate();
                    dlWin.BringToFront();
                }
            }
            catch (Exception ex) { Log("[下载中心] " + ex.Message); }
        }
    }

    // 外部工具探测：ffmpeg / yt-dlp（下载器后续阶段直接用，先集中一处）
    static class DlTools
    {
        public static string Ffmpeg(string baseDir)
        {
            string[] cands = new string[]
            {
                Path.Combine(baseDir, "组件", "ffmpeg", "ffmpeg.exe"),
                Path.Combine(baseDir, "组件", "ffmpeg.exe"),
                Path.Combine(baseDir, "ffmpeg.exe")
            };
            for (int i = 0; i < cands.Length; i++) if (File.Exists(cands[i])) return cands[i];
            return Which("ffmpeg.exe");
        }

        public static string YtDlp(string baseDir)
        {
            string[] cands = new string[]
            {
                Path.Combine(baseDir, "组件", "yt-dlp", "yt-dlp.exe"),
                Path.Combine(baseDir, "组件", "yt-dlp.exe"),
                Path.Combine(baseDir, "yt-dlp.exe")
            };
            for (int i = 0; i < cands.Length; i++) if (File.Exists(cands[i])) return cands[i];
            return Which("yt-dlp.exe");
        }

        static string Which(string exe)
        {
            try
            {
                string path = Environment.GetEnvironmentVariable("PATH");
                if (string.IsNullOrEmpty(path)) return "";
                string[] dirs = path.Split(';');
                for (int i = 0; i < dirs.Length; i++)
                {
                    if (dirs[i].Trim().Length == 0) continue;
                    try
                    {
                        string f = Path.Combine(dirs[i].Trim(), exe);
                        if (File.Exists(f)) return f;
                    }
                    catch { }
                }
            }
            catch { }
            return "";
        }
    }
}
