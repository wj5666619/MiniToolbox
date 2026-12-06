using System;
using System.Drawing;
using System.Windows.Forms;

namespace ShutdownTool
{
    class PowerToolsForm : Form
    {
        RoundCheck chkCaps;
        RoundCheck chkExpand;
        RoundCheck chkGesture;
        TextBox snippets;
        Label status;

        public PowerToolsForm()
        {
            Text = "全局输入增强 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(860, 660);
            MinimumSize = new Size(876, 699);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } Reload(); };

            EnhanceUi.Head(this, "全局输入增强", "文本扩展、CapsLock 方向层、右键鼠标手势；默认关闭，开启后才挂全局钩子，可随时一键停用");

            chkCaps = new RoundCheck();
            chkCaps.Text = "启用 CapsLock 方向层：按住 CapsLock + I/J/K/L 变成上/左/下/右，U/O 首尾，H 退格，N 删除";
            chkCaps.ForeColor = EnhanceUi.TEXT;
            chkCaps.BackColor = Color.Transparent;
            chkCaps.Location = new Point(24, 108);
            chkCaps.Size = new Size(812, 24);
            Controls.Add(chkCaps);

            chkExpand = new RoundCheck();
            chkExpand.Text = "启用文本扩展：在任意输入框输入 ;date / ;time / ;now / ;sig 等触发词后自动展开";
            chkExpand.ForeColor = EnhanceUi.TEXT;
            chkExpand.BackColor = Color.Transparent;
            chkExpand.Location = new Point(24, 140);
            chkExpand.Size = new Size(812, 24);
            Controls.Add(chkExpand);

            chkGesture = new RoundCheck();
            chkGesture.Text = "启用右键鼠标手势：按住右键拖动，L 后退 / R 前进 / U 下一个标签 / D 上一个标签";
            chkGesture.ForeColor = EnhanceUi.TEXT;
            chkGesture.BackColor = Color.Transparent;
            chkGesture.Location = new Point(24, 172);
            chkGesture.Size = new Size(812, 24);
            Controls.Add(chkGesture);

            Label ln = EnhanceUi.Note("只有显式勾选才会安装 WH_KEYBOARD_LL / WH_MOUSE_LL；关闭后立即卸载。管理员权限窗口、部分安全软件和远程桌面可能拦截注入按键。", 24, 202, 812, 18);
            Controls.Add(ln);

            Label ls = EnhanceUi.Note("文本扩展规则（每行一条，格式：触发词=替换内容；支持 {date} {time} {datetime} {weekday} {user} {clip}）", 24, 232, 812, 20);
            Controls.Add(ls);

            snippets = EnhanceUi.Multi(24, 258, 812, 220);
            snippets.Font = new Font("Microsoft YaHei UI", 9F);
            Controls.Add(snippets);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 550);
            status.Size = new Size(620, 20);

            Button save = EnhanceUi.Btn("保存并生效", EnhanceUi.GREEN, 24, 590, 120, 36);
            save.Click += delegate { SaveCfg(); };
            Controls.Add(save);

            Button stop = EnhanceUi.Btn("全部停用", UiKit.A(232, 82, 61), 156, 590, 110, 36);
            stop.Click += delegate
            {
                Cfg.Set("power.caps", "0");
                Cfg.Set("power.expand", "0");
                Cfg.Set("power.gesture", "0");
                PowerKeys.Apply(false, false, false);
                Reload();
                status.ForeColor = EnhanceUi.GREEN;
                status.Text = "已全部停用，钩子已卸载。";
            };
            Controls.Add(stop);

            Button reset = EnhanceUi.Btn("恢复默认规则", UiKit.A(148, 163, 184), 278, 590, 130, 36);
            reset.Click += delegate
            {
                PowerKeys.ResetSnippets(false);
                snippets.Text = PowerKeys.SnippetsText();
                status.ForeColor = EnhanceUi.SUB;
                status.Text = "已载入默认规则，点「保存并生效」后写入配置。";
            };
            Controls.Add(reset);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 732, 590, 96, 36);
            close.Click += delegate { Close(); };
            Controls.Add(close);
        }

        void Reload()
        {
            chkCaps.Checked = PowerKeys.CapsEnabled;
            chkExpand.Checked = PowerKeys.ExpandEnabled;
            chkGesture.Checked = PowerKeys.GestureEnabled;
            snippets.Text = PowerKeys.SnippetsText();
            status.ForeColor = EnhanceUi.SUB;
            status.Text = PowerKeys.StatusLine();
        }

        void SaveCfg()
        {
            try
            {
                PowerKeys.LoadSnippets(snippets.Text);
                Cfg.Set("power.snippets", snippets.Text);
                Cfg.Set("power.caps", chkCaps.Checked ? "1" : "0");
                Cfg.Set("power.expand", chkExpand.Checked ? "1" : "0");
                Cfg.Set("power.gesture", chkGesture.Checked ? "1" : "0");
                PowerKeys.Apply(chkCaps.Checked, chkExpand.Checked, chkGesture.Checked);
                status.ForeColor = PowerKeys.LastError.Length == 0 ? EnhanceUi.GREEN : EnhanceUi.WARN;
                status.Text = PowerKeys.StatusLine();
            }
            catch (Exception ex)
            {
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "保存失败：" + ex.Message;
            }
        }
    }
}
