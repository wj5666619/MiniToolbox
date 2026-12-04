using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace ShutdownTool
{
    static class CalcEval
    {
        public static double Evaluate(string text)
        {
            Parser p = new Parser(text);
            double v = p.Expression();
            p.End();
            if (double.IsNaN(v) || double.IsInfinity(v)) throw new FormatException("结果不是有限数值");
            return v;
        }

        class Parser
        {
            string s;
            int i;
            public Parser(string text) { s = (text ?? "").Replace('×', '*').Replace('÷', '/').Replace('，', ','); }
            public void End() { Skip(); if (i < s.Length) throw new FormatException("无法识别：" + s.Substring(i)); }
            public double Expression()
            {
                double v = Term();
                while (true)
                {
                    Skip();
                    if (Take('+')) v += Term();
                    else if (Take('-')) v -= Term();
                    else return v;
                }
            }
            double Term()
            {
                double v = Factor();
                while (true)
                {
                    Skip();
                    if (Take('*')) v *= Factor();
                    else if (Take('/'))
                    {
                        double d = Factor();
                        if (Math.Abs(d) < 1e-15) throw new FormatException("不能除以 0");
                        v /= d;
                    }
                    else return v;
                }
            }
            double Factor()
            {
                Skip();
                if (Take('+')) return Factor();
                if (Take('-')) return -Factor();
                if (Take('('))
                {
                    double v = Expression();
                    Skip();
                    if (!Take(')')) throw new FormatException("缺少右括号");
                    return v;
                }
                return Number();
            }
            double Number()
            {
                Skip();
                int start = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                if (i == start) throw new FormatException("这里需要数字");
                string part = s.Substring(start, i - start);
                double v;
                if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) throw new FormatException("数字格式不对：" + part);
                return v;
            }
            bool Take(char c) { Skip(); if (i < s.Length && s[i] == c) { i++; return true; } return false; }
            void Skip() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        }

        public static string Format(double v)
        {
            if (Math.Abs(v - Math.Round(v)) < 1e-12 && Math.Abs(v) < 1e15)
                return Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
            return v.ToString("0.############", CultureInfo.InvariantCulture);
        }
    }

    class QuickCalcForm : Form
    {
        TextBox box;
        Label result;
        Label status;

        public QuickCalcForm()
        {
            Text = "计算器 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 250);
            MinimumSize = new Size(460, 250);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            KeyPreview = true;
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } box.Focus(); };
            EnhanceUi.Head(this, "计算器", "四则运算与括号；不执行脚本，不访问网络；Enter 计算，Esc 关闭");

            box = EnhanceUi.Box(24, 96, 412, 38);
            box.Font = new Font("Consolas", 14F);
            Ui2.Cue(box, "例如 (12+8)*3 / 5");
            box.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { Calc(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Close(); }
            };
            Controls.Add(box);

            result = EnhanceUi.Note("", 24, 142, 412, 30);
            result.Font = new Font("Consolas", 12F, FontStyle.Bold);
            result.ForeColor = EnhanceUi.CYAN;
            Controls.Add(result);

            Button calc = EnhanceUi.Btn("计算", EnhanceUi.CYAN, 24, 184, 96, 32);
            calc.Click += delegate { Calc(); };
            Controls.Add(calc);

            Button copy = EnhanceUi.Btn("复制结果", UiKit.A(148, 163, 184), 130, 184, 100, 32);
            copy.Click += delegate
            {
                try { if (result.Text.Length > 0) { Clipboard.SetText(result.Text); status.Text = "已复制结果。"; } }
                catch (Exception ex) { status.Text = "复制失败：" + ex.Message; }
            };
            Controls.Add(copy);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 340, 184, 96, 32);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 222);
        }

        void Calc()
        {
            try
            {
                double v = CalcEval.Evaluate(box.Text);
                result.Text = CalcEval.Format(v);
                result.ForeColor = EnhanceUi.CYAN;
                status.Text = "计算完成。";
            }
            catch (Exception ex)
            {
                result.Text = "无法计算";
                result.ForeColor = EnhanceUi.RED;
                status.Text = ex.Message;
            }
        }
    }
}
