using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    class DataToolForm : Form
    {
        readonly bool en;
        ComboBox cbMode;
        TextBox tbIn;
        TextBox tbOut;
        Label st;
        Label lbIn;
        Label lbOut;

        public DataToolForm(bool langEn)
        {
            en = langEn;
            Text = en ? "Data format toolbox · PerchMist" : "数据格式工具箱 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1060, 700);
            MinimumSize = new Size(1060, 700);
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            EnhanceUi.Head(this, en ? "Data format toolbox" : "数据格式工具箱",
                en ? "JSON / CSV / XML formatting and conversion. All local, no Python, no upload."
                   : "JSON / CSV / XML 的格式化、压缩与互转；完全本地，不装 Python、不上传数据。");

            cbMode = V71Ui.Combo(new string[] {
                en ? "JSON format" : "JSON 格式化",
                en ? "JSON minify" : "JSON 压缩",
                en ? "JSON → CSV" : "JSON → CSV",
                en ? "CSV → JSON" : "CSV → JSON",
                en ? "XML format" : "XML 格式化"
            }, 98, 96, 180);
            cbMode.SelectedIndex = 0;
            Controls.Add(cbMode);
            Controls.Add(TagLabel(en ? "Mode" : "模式", 22, 100, 70));

            Button bOpen = EnhanceUi.Btn(en ? "Open file" : "打开文件", EnhanceUi.BLUE, 292, 94, 104, 30);
            bOpen.Click += delegate { OpenFile(); };
            Controls.Add(bOpen);
            Button bRun = EnhanceUi.Btn(en ? "Run" : "执行", EnhanceUi.GREEN, 406, 94, 88, 30);
            bRun.Click += delegate { Run(); };
            Controls.Add(bRun);
            Button bSave = EnhanceUi.Btn(en ? "Save result" : "保存结果", EnhanceUi.WARN, 504, 94, 110, 30);
            bSave.Click += delegate { SaveFile(); };
            Controls.Add(bSave);
            Button bCopy = EnhanceUi.Btn(en ? "Copy result" : "复制结果", EnhanceUi.CYAN, 624, 94, 110, 30);
            bCopy.Click += delegate { Copy(); };
            Controls.Add(bCopy);
            Button bClear = EnhanceUi.Btn(en ? "Clear" : "清空", UiKit.A(52, 58, 70), 744, 94, 80, 30);
            bClear.Click += delegate { tbIn.Text = ""; tbOut.Text = ""; st.Text = en ? "Ready" : "就绪"; };
            Controls.Add(bClear);

            lbIn = TagLabel(en ? "Input" : "输入", 22, 138, 200);
            Controls.Add(lbIn);
            tbIn = Area(22, 162, 490, 470, false);
            Controls.Add(tbIn);

            lbOut = TagLabel(en ? "Output" : "输出", 540, 138, 200);
            Controls.Add(lbOut);
            tbOut = Area(540, 162, 498, 470, true);
            Controls.Add(tbOut);

            st = new Label();
            st.Text = en ? "Ready" : "就绪";
            st.ForeColor = EnhanceUi.SUB;
            st.Font = new Font("Microsoft YaHei UI", 8.5F);
            st.Location = new Point(22, 646);
            st.Size = new Size(900, 20);
            Controls.Add(st);

            Button close = EnhanceUi.Btn(en ? "Close" : "关闭", UiKit.A(52, 58, 70), 938, 652, 100, 30);
            close.Click += delegate { Close(); };
            Controls.Add(close);
            KeyDown += delegate (object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        }

        Label TagLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = EnhanceUi.SUB;
            l.Font = new Font("Microsoft YaHei UI", 9F);
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            return l;
        }

        TextBox Area(int x, int y, int w, int h, bool readOnly)
        {
            TextBox t = new TextBox();
            t.Multiline = true;
            t.ScrollBars = ScrollBars.Vertical;
            t.WordWrap = true;
            t.AcceptsReturn = true;
            t.BackColor = EnhanceUi.INPUT;
            t.ForeColor = EnhanceUi.TEXT;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = new Font("Consolas", 9F);
            t.Location = new Point(x, y);
            t.Size = new Size(w, h);
            t.ReadOnly = readOnly;
            try { DarkScrollBar.Attach(t); DarkScrollBar.HideHorz(t); } catch { }
            return t;
        }

        void OpenFile()
        {
            string p = EnhanceUi.PickOpen(this, en ? "JSON / CSV / XML|*.json;*.csv;*.xml;*.txt|All files|*.*" : "JSON / CSV / XML|*.json;*.csv;*.xml;*.txt|所有文件|*.*");
            if (p.Length == 0) return;
            try
            {
                tbIn.Text = File.ReadAllText(p, Encoding.UTF8);
                string ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext == ".json") cbMode.SelectedIndex = 0;
                else if (ext == ".csv") cbMode.SelectedIndex = 3;
                else if (ext == ".xml") cbMode.SelectedIndex = 4;
                st.Text = (en ? "Loaded " : "已载入 ") + Path.GetFileName(p);
            }
            catch (Exception ex) { st.Text = ex.Message; }
        }

        void SaveFile()
        {
            if (tbOut.TextLength == 0) { st.Text = en ? "Output is empty." : "输出为空。"; return; }
            string p = EnhanceUi.PickSave(this, "Text|*.txt|JSON|*.json|CSV|*.csv|XML|*.xml", "result.txt");
            if (p.Length == 0) return;
            try { File.WriteAllText(p, tbOut.Text, new UTF8Encoding(false)); st.Text = (en ? "Saved " : "已保存 ") + p; }
            catch (Exception ex) { st.Text = ex.Message; }
        }

        void Copy()
        {
            if (tbOut.TextLength == 0) return;
            try { Clipboard.SetText(tbOut.Text); st.Text = en ? "Copied" : "已复制"; }
            catch (Exception ex) { st.Text = ex.Message; }
        }

        void Run()
        {
            string err = "";
            string result = "";
            string input = tbIn.Text;
            int mode = cbMode.SelectedIndex;
            if (mode == 0) result = DataToolCore.PrettyJson(input, out err);
            else if (mode == 1) result = DataToolCore.MinifyJson(input, out err);
            else if (mode == 2) result = DataToolCore.JsonToCsv(input, out err);
            else if (mode == 3) result = DataToolCore.CsvToJson(input, out err);
            else if (mode == 4) result = DataToolCore.FormatXml(input, out err);

            if (err.Length > 0)
            {
                tbOut.Text = "";
                st.ForeColor = EnhanceUi.RED;
                st.Text = (en ? "Error: " : "错误：") + err;
                return;
            }
            tbOut.Text = result;
            st.ForeColor = EnhanceUi.SUB;
            st.Text = (en ? "Done · " : "完成 · ") + result.Length + (en ? " chars" : " 字符");
        }
    }
}
