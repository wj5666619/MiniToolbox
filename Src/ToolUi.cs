using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 新工具统一输入槽：外圈可点、内圈单行框，避免只点到 17px 的编辑区。</summary>
    static class ToolUi
    {
        public static ListView DarkList(string[] cols, int[] widths, int x, int y, int w, int h)
        {
            DarkListView lv = new DarkListView();
            int total = 0;
            for (int i = 0; i < cols.Length; i++)
            {
                lv.Columns.Add(cols[i], widths[i]);
                total += widths[i];
            }
            if (lv.Columns.Count > 0 && w > total) lv.Columns[lv.Columns.Count - 1].Width += w - total;
            lv.Location = new Point(x, y);
            lv.Size = new Size(w, h);
            return lv;
        }

        public static TextBox Field(Control parent, int x, int y, int w, int h, string cue)
        {
            Panel slot = new Panel();
            slot.Location = new Point(x, y);
            slot.Size = new Size(w, h);
            slot.BackColor = EnhanceUi.INPUT;
            slot.Cursor = Cursors.IBeam;
            slot.Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, slot.Width - 1, slot.Height - 1);
                using (GraphicsPath p = UiKit.RoundedPath(r, 7))
                using (Pen pen = new Pen(UiKit.A(52, 64, 80), 1f))
                    e.Graphics.DrawPath(pen, p);
            };
            parent.Controls.Add(slot);

            TextBox t = new TextBox();
            t.BorderStyle = BorderStyle.None;
            t.BackColor = EnhanceUi.INPUT;
            t.ForeColor = EnhanceUi.TEXT;
            t.Font = new Font("Microsoft YaHei UI", 9.5F);
            t.Location = new Point(8, Math.Max(2, (h - t.PreferredHeight) / 2));
            t.Width = w - 16;
            slot.Controls.Add(t);
            if (cue != null && cue.Length > 0) Ui2.Cue(t, cue);
            Ui2.PadTextBox(t, 4);

            slot.MouseDown += delegate { try { t.Focus(); t.Select(); } catch { } };
            slot.Click += delegate { try { t.Focus(); t.Select(); } catch { } };
            return t;
        }
    }
}
