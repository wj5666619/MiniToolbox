using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    class WindowBoostForm : Form
    {
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")]
        static extern int SetWindowLong(IntPtr h, int idx, int val);
        [DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr h, uint crKey, byte alpha, uint flags);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr h, out WinCore.RECT r);
        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);

        const int GWL_EXSTYLE = -20;
        const int WS_EX_LAYERED = 0x80000;

        ListView lv;
        TrackBar alpha;
        Label alphaVal;
        Label status;
        List<WinCore.Item> data = new List<WinCore.Item>();

        public WindowBoostForm()
        {
            Text = "窗口增强 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1040, 700);
            MinimumSize = new Size(1040, 700);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } Reload(); };

            EnhanceUi.Head(this, "窗口增强", "置顶 · 半屏 · 四分区 · 透明度 · 截图 · 复制标题；对任意可见窗口生效");

            lv = V71Ui.List(new string[] { "窗口标题", "进程", "PID", "状态" }, new int[] { 360, 140, 70, 110 }, 24, 110, 680, 430);
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            Controls.Add(lv);

            Button refresh = EnhanceUi.Btn("刷新窗口", EnhanceUi.BLUE, 724, 110, 130, 38);
            refresh.Click += delegate { Reload(); };
            Controls.Add(refresh);

            Button top = EnhanceUi.Btn("置顶 / 取消", UiKit.A(167, 139, 250), 866, 110, 130, 38);
            top.Click += delegate
            {
                WinCore.Item it = Sel();
                if (it == null) return;
                WinCore.Topmost(it.H, !it.Topmost);
                Reload();
            };
            Controls.Add(top);

            Button left = EnhanceUi.Btn("左半屏", EnhanceUi.CYAN, 724, 160, 130, 38);
            left.Click += delegate { WinCore.Snap(Sel(), 1); Reload(); };
            Controls.Add(left);

            Button right = EnhanceUi.Btn("右半屏", EnhanceUi.CYAN, 866, 160, 130, 38);
            right.Click += delegate { WinCore.Snap(Sel(), 2); Reload(); };
            Controls.Add(right);

            Button max = EnhanceUi.Btn("最大化", UiKit.A(56, 189, 248), 724, 210, 130, 38);
            max.Click += delegate { WinCore.Snap(Sel(), 3); Reload(); };
            Controls.Add(max);

            Button min = EnhanceUi.Btn("最小化", UiKit.A(148, 163, 184), 866, 210, 130, 38);
            min.Click += delegate { WinCore.Snap(Sel(), 4); Reload(); };
            Controls.Add(min);

            Button shot = EnhanceUi.Btn("截图窗口", UiKit.A(250, 190, 90), 724, 260, 130, 38);
            shot.Click += delegate { Shot(); };
            Controls.Add(shot);

            Button copy = EnhanceUi.Btn("复制标题", UiKit.A(71, 85, 105), 866, 260, 130, 38);
            copy.Click += delegate
            {
                WinCore.Item it = Sel();
                if (it == null) return;
                try { Clipboard.SetText(it.Title); SetStatus("已复制标题", EnhanceUi.GREEN); }
                catch (Exception ex) { SetStatus("复制失败：" + ex.Message, EnhanceUi.RED); }
            };
            Controls.Add(copy);

            Label zoneLbl = EnhanceUi.Note("四分区", 724, 306, 80, 18);
            Controls.Add(zoneLbl);
            Button z1 = EnhanceUi.Btn("左上", UiKit.A(45, 212, 191), 724, 326, 62, 30);
            z1.Click += delegate { SnapZone(5); };
            Controls.Add(z1);
            Button z2 = EnhanceUi.Btn("右上", UiKit.A(45, 212, 191), 790, 326, 62, 30);
            z2.Click += delegate { SnapZone(6); };
            Controls.Add(z2);
            Button z3 = EnhanceUi.Btn("左下", UiKit.A(45, 212, 191), 856, 326, 62, 30);
            z3.Click += delegate { SnapZone(7); };
            Controls.Add(z3);
            Button z4 = EnhanceUi.Btn("右下", UiKit.A(45, 212, 191), 922, 326, 62, 30);
            z4.Click += delegate { SnapZone(8); };
            Controls.Add(z4);

            Button closeWin = EnhanceUi.Btn("关闭窗口", EnhanceUi.RED, 724, 580, 272, 34);
            closeWin.Click += delegate
            {
                WinCore.Item it = Sel();
                if (it == null) return;
                if (MessageBox.Show(this, "关闭「" + it.Title + "」？未保存的修改会丢失。", "关闭窗口",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                WinCore.CloseWin(it.H);
                Thread.Sleep(350);
                Reload();
            };
            Controls.Add(closeWin);

            Panel op = EnhanceUi.Card(724, 372, 272, 150);
            Controls.Add(op);
            Label ol = EnhanceUi.Note("选中窗口透明度", 16, 14, 200, 18);
            op.Controls.Add(ol);
            alpha = new TrackBar();
            alpha.Minimum = 30;
            alpha.Maximum = 100;
            alpha.Value = 100;
            alpha.TickFrequency = 10;
            alpha.Location = new Point(10, 38);
            alpha.Size = new Size(250, 45);
            alpha.BackColor = EnhanceUi.CARD;
            op.Controls.Add(alpha);
            alphaVal = EnhanceUi.Note("100%", 16, 88, 60, 18);
            op.Controls.Add(alphaVal);
            alpha.ValueChanged += delegate { alphaVal.Text = alpha.Value + "%"; };

            Button apply = EnhanceUi.Btn("应用", EnhanceUi.GREEN, 120, 108, 72, 30);
            apply.Click += delegate { ApplyAlpha(); };
            op.Controls.Add(apply);

            Button reset = EnhanceUi.Btn("恢复", UiKit.A(71, 85, 105), 198, 108, 62, 30);
            reset.Click += delegate { ResetAlpha(); };
            op.Controls.Add(reset);

            Button folder = EnhanceUi.Btn("打开组件目录", UiKit.A(148, 163, 184), 724, 536, 130, 34);
            folder.Click += delegate { EnhanceRuntime.OpenPath(EnhanceRuntime.ComponentDir); };
            Controls.Add(folder);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 866, 536, 130, 34);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 640);
            status.Size = new Size(900, 20);
        }

        void Reload()
        {
            data = WinCore.Collect();
            lv.Items.Clear();
            for (int i = 0; i < data.Count; i++)
            {
                WinCore.Item it = data[i];
                ListViewItem li = new ListViewItem(new string[] { it.Title, it.Proc, it.Pid.ToString(), (it.Min ? "最小化" : "显示") + (it.Topmost ? " · 置顶" : "") });
                li.Tag = it;
                if (it.Topmost) li.ForeColor = EnhanceUi.CYAN;
                lv.Items.Add(li);
            }
            SetStatus("共 " + data.Count + " 个可见窗口", EnhanceUi.SUB);
        }

        WinCore.Item Sel()
        {
            if (lv.SelectedItems.Count == 0) { SetStatus("先选中一个窗口", EnhanceUi.WARN); return null; }
            return lv.SelectedItems[0].Tag as WinCore.Item;
        }

        void SnapZone(int mode)
        {
            WinCore.Item it = Sel();
            if (it == null) return;
            WinCore.Snap(it, mode);
            Thread.Sleep(250);
            Reload();
        }

        void ApplyAlpha()
        {            WinCore.Item it = Sel();
            if (it == null) return;
            try
            {
                int ex = GetWindowLong(it.H, GWL_EXSTYLE);
                SetWindowLong(it.H, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                SetLayeredWindowAttributes(it.H, 0, (byte)(alpha.Value * 255 / 100), 2);
                SetStatus("透明度已设为 " + alpha.Value + "%", EnhanceUi.GREEN);
            }
            catch (Exception ex) { SetStatus("应用失败：" + ex.Message, EnhanceUi.RED); }
        }

        void ResetAlpha()
        {
            WinCore.Item it = Sel();
            if (it == null) return;
            try
            {
                SetLayeredWindowAttributes(it.H, 0, 255, 2);
                alpha.Value = 100;
                SetStatus("已恢复不透明", EnhanceUi.GREEN);
            }
            catch (Exception ex) { SetStatus("恢复失败：" + ex.Message, EnhanceUi.RED); }
        }

        void Shot()
        {
            WinCore.Item it = Sel();
            if (it == null) return;
            string p = EnhanceUi.PickSave(this, "PNG 图片|*.png", "窗口截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            if (p.Length == 0) return;
            WinCore.RECT r;
            if (!GetWindowRect(it.H, out r)) { SetStatus("读不到窗口位置", EnhanceUi.RED); return; }
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) { SetStatus("窗口尺寸无效", EnhanceUi.RED); return; }
            try
            {
                using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    bool ok = false;
                    using (Graphics g = Graphics.FromImage(b))
                    {
                        IntPtr hdc = g.GetHdc();
                        try { ok = PrintWindow(it.H, hdc, 2); }
                        finally { g.ReleaseHdc(hdc); }
                    }
                    if (!ok)
                    {
                        using (Graphics g = Graphics.FromImage(b))
                            g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, h));
                    }
                    b.Save(p, ImageFormat.Png);
                }
                SetStatus("已保存：" + p, EnhanceUi.GREEN);
            }
            catch (Exception ex) { SetStatus("截图失败：" + ex.Message, EnhanceUi.RED); }
        }

        void SetStatus(string s, Color c)
        {
            status.ForeColor = c;
            status.Text = s;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            try { EnhanceRuntime.TrimQuiet(); } catch { }
        }
    }
}

