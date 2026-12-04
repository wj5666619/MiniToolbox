using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 深色自绘列表：表头、行、选中态都由程序绘制，避免系统白底。</summary>
    class DarkListView : ListView
    {
        public DarkListView()
        {
            View = View.Details;
            FullRowSelect = true;
            GridLines = false;
            BorderStyle = BorderStyle.None;
            BackColor = Color.FromArgb(23, 28, 36);
            ForeColor = EnhanceUi.TEXT;
            Font = new Font("Microsoft YaHei UI", 9F);
            HideSelection = false;
            OwnerDraw = true;
            Scrollable = false;
            DoubleBuffered = true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Scrollable) { base.OnMouseWheel(e); return; }
            if (Items.Count == 0) return;
            int top = TopItem == null ? 0 : TopItem.Index;
            int step = e.Delta > 0 ? -3 : 3;
            int target = Math.Max(0, Math.Min(Items.Count - 1, top + step));
            if (target != top)
            {
                TopItem = Items[target];
                Invalidate();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(23, 28, 36)))
                e.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { DarkScrollBar.Attach(this); DarkScrollBar.HideHorz(this); DarkScrollBar.HideVert(this); } catch { }
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(EnhanceUi.HEAD))
                e.Graphics.FillRectangle(b, e.Bounds);
            Rectangle text = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top, Math.Max(1, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, text, EnhanceUi.SUB,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (Pen p = new Pen(UiKit.A(48, 58, 72), 1f))
                e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            bool selected = e.Item.Selected;
            // 列表本身始终是深色数据面（纸感主题里也一样，和页内控制台保持同一块墨色）。
            // 不能再用 UiKit.A 取底色：浅色主题会把深青映射成浅色，白字直接消失。
            Color back = selected ? Color.FromArgb(24, 72, 84)
                : (e.ItemIndex % 2 == 0 ? Color.FromArgb(23, 28, 36) : Color.FromArgb(18, 23, 30));
            using (SolidBrush b = new SolidBrush(back))
                e.Graphics.FillRectangle(b, e.Bounds);

            int x = e.Bounds.Left;
            for (int i = 0; i < Columns.Count && i < e.Item.SubItems.Count; i++)
            {
                int width = Columns[i].Width;
                Rectangle cell = new Rectangle(x, e.Bounds.Top, width, e.Bounds.Height);
                if (cell.Right > e.Bounds.Right) cell.Width = Math.Max(1, e.Bounds.Right - cell.Left);
                Color fg = selected ? Color.White : Color.FromArgb(220, 228, 238);
                TextRenderer.DrawText(e.Graphics, e.Item.SubItems[i].Text, Font, cell, fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                x += width;
            }
        }
    }

    /// <summary>v19.36 深色数字输入：自绘边框与上下按钮，替代系统白色步进器。</summary>
    class NumberBox : Panel
    {
        TextBox box;
        Button up, down;
        decimal _value;
        decimal _min;
        decimal _max;

        public event EventHandler ValueChanged;

        public NumberBox(int w, int h, decimal min, decimal max, decimal value)
        {
            _min = min;
            _max = max;
            _value = Clamp(value);
            Size = new Size(w, h);
            BackColor = EnhanceUi.INPUT;
            ForeColor = EnhanceUi.TEXT;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);

            box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = EnhanceUi.INPUT;
            box.ForeColor = EnhanceUi.TEXT;
            box.Font = new Font("Microsoft YaHei UI", 9.5F);
            box.Text = _value.ToString("0");
            box.Width = Math.Max(10, w - 42);
            box.Location = new Point(8, Math.Max(2, (h - box.PreferredHeight) / 2));
            box.KeyPress += delegate (object s, KeyPressEventArgs e)
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
            };
            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Up) { Step(1); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Down) { Step(-1); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; }
            };
            box.Leave += delegate { Commit(); };
            Controls.Add(box);

            int arrowW = 24;
            int arrowH = Math.Max(11, (h - 4) / 2);
            up = MakeArrow(true, w - arrowW - 4, 2, arrowW, arrowH);
            down = MakeArrow(false, w - arrowW - 4, h - arrowH - 2, arrowW, arrowH);
            up.Click += delegate { Step(1); };
            down.Click += delegate { Step(-1); };
            Controls.Add(up);
            Controls.Add(down);

            Paint += delegate (object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (GraphicsPath p = UiKit.RoundedPath(r, 7))
                using (Pen pen = new Pen(UiKit.A(52, 64, 80), 1f))
                    e.Graphics.DrawPath(pen, p);
            };
        }

        Button MakeArrow(bool upward, int x, int y, int w, int h)
        {
            ArrowButton b = new ArrowButton(upward);
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            return b;
        }

        class ArrowButton : Button
        {
            readonly bool upward;
            public ArrowButton(bool upward)
            {
                this.upward = upward;
                Text = "";
                ForeColor = UiKit.A(130, 190, 210);
                BackColor = EnhanceUi.INPUT;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                FlatAppearance.MouseOverBackColor = UiKit.A(34, 45, 56);
                FlatAppearance.MouseDownBackColor = UiKit.A(45, 62, 76);
                Cursor = Cursors.Hand;
                TabStop = false;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(BackColor))
                    e.Graphics.FillRectangle(b, ClientRectangle);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float cx = ClientRectangle.Width / 2f;
                float cy = ClientRectangle.Height / 2f;
                float s = Math.Min(5f, Math.Min(ClientRectangle.Width, ClientRectangle.Height) / 2f);
                using (SolidBrush b = new SolidBrush(ForeColor))
                {
                    PointF[] pts = upward
                        ? new PointF[] { new PointF(cx - s, cy + 2), new PointF(cx + s, cy + 2), new PointF(cx, cy - 3) }
                        : new PointF[] { new PointF(cx - s, cy - 2), new PointF(cx + s, cy - 2), new PointF(cx, cy + 3) };
                    e.Graphics.FillPolygon(b, pts);
                }
            }
        }

        decimal Clamp(decimal v)
        {
            if (v < _min) return _min;
            if (v > _max) return _max;
            return v;
        }

        public decimal Minimum
        {
            get { return _min; }
            set { _min = value; if (_value < _min) Value = _min; }
        }

        public decimal Maximum
        {
            get { return _max; }
            set { _max = value; if (_value > _max) Value = _max; }
        }

        public decimal Value
        {
            get
            {
                decimal v;
                if (decimal.TryParse(box.Text.Trim(), out v)) return Clamp(v);
                return _value;
            }
            set
            {
                decimal v = Clamp(value);
                if (v == _value && box.Text == v.ToString("0")) return;
                _value = v;
                box.Text = v.ToString("0");
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        void Step(int dir)
        {
            Value = Value + dir;
        }

        void Commit()
        {
            decimal v;
            if (!decimal.TryParse(box.Text.Trim(), out v)) v = _value;
            Value = v;
        }
    }
}
