using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShutdownTool
{
    /// <summary>
    /// v20.4：显示 / 电源状态变更守卫（对齐 Tools3000 v1.6.45 的 #212 重入崩溃修复思路）。
    ///
    /// 背景：Windows 11 在休眠唤醒、合盖、外接屏插拔、全屏游戏切换分辨率时，会连续抛出
    /// DisplaySettingsChanged / UserPreferenceChanged / PowerModeChanged，并且期间
    /// SystemInformation.VirtualScreen 可能瞬时是 0x0。此时若有代码在消息循环里重排窗口
    /// 或取屏幕信息，就可能递归触发同一事件（重入）→ 栈溢出 / 句柄失效 / 白屏。
    ///
    /// 这里的做法：
    /// 1) 所有回调入口统一 try/catch 完全吞掉（绝不让异常穿回消息循环）；
    /// 2) 一律 BeginInvoke 回 UI 线程再动窗口，绝不在事件线程里操作控件；
    /// 3) 400ms 去抖 + 重入锁，连抛 10 次只处理 1 次；
    /// 4) 先校验虚拟屏尺寸，0x0 或异常值直接放弃这一轮；
    /// 5) 只做"把窗口拉回可见工作区"这一件保守的事，不做布局重建。
    /// </summary>
    static class DisplayGuard
    {
        static bool attached;
        static Form host;
        static DateTime lastRun = DateTime.MinValue;
        static bool inFlight;

        public static void Attach(Form f)
        {
            if (attached || f == null) return;
            attached = true;
            host = f;
            try
            {
                SystemEvents.DisplaySettingsChanged += OnAny;
                SystemEvents.UserPreferenceChanged += OnAny;
                SystemEvents.PowerModeChanged += OnPower;
                SystemEvents.SessionSwitch += OnAny;
            }
            catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:Attach", ex); }
        }

        static void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            try
            {
                // 只在"恢复"与"状态变化"时动作：挂起前不做任何事，避免和系统关机流程抢窗口。
                if (e.Mode == PowerModes.Suspend) return;
            }
            catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:Power1", ex); }
            OnAny(sender, EventArgs.Empty);
        }

        static void OnAny(object sender, EventArgs e)
        {
            try
            {
                Form h = host;
                if (h == null || h.IsDisposed || !h.IsHandleCreated) return;
                h.BeginInvoke((MethodInvoker)delegate { Apply(); });
            }
            catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:OnAny", ex); }
        }

        static void Apply()
        {
            try
            {
                if (inFlight) return;
                if ((DateTime.UtcNow - lastRun).TotalMilliseconds < 400) return;
                inFlight = true;
                try
                {
                    // 虚拟屏在切换分辨率的瞬间会是 0x0（或负数），这一帧直接跳过。
                    Rectangle vs;
                    try { vs = SystemInformation.VirtualScreen; }
                    catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:vs", ex); return; }
                    if (vs.Width < 200 || vs.Height < 200) return;

                    Form h = host;
                    if (h == null || h.IsDisposed) return;

                    ClampOne(h, vs);

                    for (int i = 0; i < Application.OpenForms.Count; i++)
                    {
                        Form f = null;
                        try { f = Application.OpenForms[i]; } catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:of", ex); }
                        if (f == null || f.IsDisposed || !f.IsHandleCreated || ReferenceEquals(f, h)) continue;
                        ClampOne(f, vs);
                    }

                    lastRun = DateTime.UtcNow;
                }
                finally { inFlight = false; }
            }
            catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:Apply", ex); }
        }

        // 把窗口约束到当前虚拟屏内：最大化的先还原再判断，标题栏至少留 60px 在屏幕里。
        static void ClampOne(Form f, Rectangle vs)
        {
            try
            {
                if (f.WindowState == FormWindowState.Minimized) return;
                bool max = f.WindowState == FormWindowState.Maximized;
                Rectangle b = max ? f.RestoreBounds : f.Bounds;
                if (b.Width <= 0 || b.Height <= 0) return;

                int w = Math.Min(b.Width, Math.Max(f.MinimumSize.Width, vs.Width - 20));
                int hgt = Math.Min(b.Height, Math.Max(f.MinimumSize.Height, vs.Height - 20));
                int x = b.X, y = b.Y;
                if (x < vs.Left - w + 120) x = vs.Left + 20;
                if (x > vs.Right - 120) x = vs.Right - w - 20;
                if (y < vs.Top) y = vs.Top + 20;
                if (y > vs.Bottom - 60) y = vs.Bottom - 60;
                Rectangle target = new Rectangle(x, y, w, hgt);
                if (target == b && max) return;

                if (max) f.WindowState = FormWindowState.Normal;
                if (f.Bounds != target) f.Bounds = target;
                try { f.Invalidate(true); } catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:inv", ex); }
            }
            catch (Exception ex) { Diag.Swallow("DisplayGuard.cs:Clamp", ex); }
        }
    }
}
