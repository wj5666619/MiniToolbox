using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.36 事件日志只读查看：System / Application / Setup，按级别和时间过滤。</summary>
    static class EventLogCore
    {
        public class Item
        {
            public DateTime Time;
            public string Level = "";
            public string Source = "";
            public long EventId;
            public string Message = "";
            public string Log = "";
        }

        public class Query
        {
            public string Log = "Application";
            public int Hours;
            public int Max = 500;
            public string Level = "";
            public string Id = "";
            public List<Item> Items = new List<Item>();
            public List<string> Errors = new List<string>();
        }

        public static string LevelOf(EventLogEntryType t)
        {
            if (t == EventLogEntryType.Error) return "错误";
            if (t == EventLogEntryType.Warning) return "警告";
            if (t == EventLogEntryType.Information) return "信息";
            if (t == EventLogEntryType.SuccessAudit) return "审核成功";
            if (t == EventLogEntryType.FailureAudit) return "审核失败";
            return Convert.ToString(t);
        }

        public static Query Read(string logName, int hours, int max, string level, string id)
        {
            Query q = new Query(); q.Log = logName; q.Hours = hours; q.Max = max; q.Level = level; q.Id = id;
            try
            {
                if (!EventLog.Exists(logName))
                {
                    q.Errors.Add("日志不存在或无权访问：" + logName);
                    return q;
                }
                EventLog log = new EventLog(logName);
                DateTime since = hours > 0 ? DateTime.Now.AddHours(-hours) : DateTime.MinValue;
                int total = log.Entries.Count;
                for (int i = total - 1; i >= 0 && q.Items.Count < max; i--)
                {
                    try
                    {
                        EventLogEntry e = log.Entries[i];
                        if (since != DateTime.MinValue && e.TimeGenerated < since) break; // 日志按时间大致递增
                        string lv = LevelOf(e.EntryType);
                        if (level != null && level.Length > 0 && lv != level) continue;
                        long eid = e.InstanceId;
                        if (id != null && id.Length > 0)
                        {
                            string s = eid.ToString();
                            if (s.IndexOf(id, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        }
                        Item it = new Item();
                        it.Time = e.TimeGenerated;
                        it.Level = lv;
                        it.Source = e.Source;
                        it.EventId = eid;
                        it.Message = e.Message == null ? "" : e.Message;
                        it.Log = logName;
                        q.Items.Add(it);
                    }
                    catch (Exception ex) { if (q.Errors.Count < 5) q.Errors.Add(ex.Message); }
                }
                try { log.Close(); } catch { }
            }
            catch (Exception ex) { q.Errors.Add(ex.Message); }
            return q;
        }

        public static string SelfTest()
        {
            Query q = Read("Application", 24, 50, "", "");
            if (q.Errors.Count > 0 && q.Items.Count == 0) return "eventlog_read_warn " + q.Errors[0];
            return "eventlog_ok count=" + q.Items.Count;
        }
    }

    class EventLogForm : Form
    {
        ComboBox logBox, rangeBox, levelBox, maxBox;
        TextBox idBox;
        ListView list;
        RichTextBox detail;
        Label status;
        List<EventLogCore.Item> data = new List<EventLogCore.Item>();

        public EventLogForm()
        {
            Text = "事件日志查看器 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1040, 700);
            MinimumSize = new Size(1040, 700);
            ShowIcon = false; MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } LoadLog(); };
            EnhanceUi.Head(this, "事件日志查看器", "只读查看 System / Application / Setup；按级别、时间和 Event ID 过滤，不清理日志");

            Label l1 = EnhanceUi.Note("日志", 24, 92, 40, 20); Controls.Add(l1);
            logBox = new ComboBox();
            logBox.DropDownStyle = ComboBoxStyle.DropDownList;
            logBox.Items.AddRange(new object[] { "Application", "System", "Setup", "Security" });
            logBox.SelectedIndex = 0;
            logBox.Location = new Point(24, 114); logBox.Size = new Size(170, 28);
            logBox.BackColor = EnhanceUi.INPUT; logBox.ForeColor = EnhanceUi.TEXT;
            Controls.Add(logBox);

            Label l2 = EnhanceUi.Note("时间范围", 210, 92, 80, 20); Controls.Add(l2);
            rangeBox = new ComboBox();
            rangeBox.DropDownStyle = ComboBoxStyle.DropDownList;
            rangeBox.Items.AddRange(new object[] { "最近 1 小时", "最近 24 小时", "最近 7 天", "最近 30 天", "全部（最多 2000 条）" });
            rangeBox.SelectedIndex = 1;
            rangeBox.Location = new Point(210, 114); rangeBox.Size = new Size(150, 28);
            rangeBox.BackColor = EnhanceUi.INPUT; rangeBox.ForeColor = EnhanceUi.TEXT;
            Controls.Add(rangeBox);

            Label l3 = EnhanceUi.Note("级别", 376, 92, 40, 20); Controls.Add(l3);
            levelBox = new ComboBox();
            levelBox.DropDownStyle = ComboBoxStyle.DropDownList;
            levelBox.Items.AddRange(new object[] { "全部", "错误", "警告", "信息", "审核成功", "审核失败" });
            levelBox.SelectedIndex = 0;
            levelBox.Location = new Point(376, 114); levelBox.Size = new Size(110, 28);
            levelBox.BackColor = EnhanceUi.INPUT; levelBox.ForeColor = EnhanceUi.TEXT;
            Controls.Add(levelBox);

            Label l4 = EnhanceUi.Note("Event ID 包含", 502, 92, 100, 20); Controls.Add(l4);
            idBox = ToolUi.Field(this, 502, 114, 120, 30, "可留空");

            Label l5 = EnhanceUi.Note("最多条数", 638, 92, 70, 20); Controls.Add(l5);
            maxBox = new ComboBox();
            maxBox.DropDownStyle = ComboBoxStyle.DropDownList;
            maxBox.Items.AddRange(new object[] { "200", "500", "1000", "2000" });
            maxBox.SelectedIndex = 1;
            maxBox.Location = new Point(638, 114); maxBox.Size = new Size(90, 28);
            maxBox.BackColor = EnhanceUi.INPUT; maxBox.ForeColor = EnhanceUi.TEXT;
            Controls.Add(maxBox);

            Button refresh = EnhanceUi.Btn("刷新", EnhanceUi.CYAN, 758, 112, 90, 34);
            refresh.Click += delegate { LoadLog(); };
            Controls.Add(refresh);
            Button export = EnhanceUi.Btn("导出 CSV", UiKit.A(51, 65, 85), 858, 112, 100, 34);
            export.Click += delegate { Export(); };
            Controls.Add(export);

            list = ToolUi.DarkList(new string[] { "时间", "级别", "来源", "Event ID", "摘要" }, new int[] { 142, 72, 180, 92, 494 }, 24, 164, 992, 280);
            list.SelectedIndexChanged += delegate { ShowDetail(); };
            Controls.Add(list);

            detail = new RichTextBox();
            detail.BackColor = EnhanceUi.INPUT; detail.ForeColor = EnhanceUi.TEXT;
            detail.BorderStyle = BorderStyle.FixedSingle; detail.ReadOnly = true; detail.WordWrap = true;
            detail.Font = new Font("Consolas", 9F);
            detail.Location = new Point(24, 456); detail.Size = new Size(992, 176);
            Controls.Add(detail);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 666);
            Label note = EnhanceUi.Note("只读：不清理、不停用、不修改任何日志。Security 日志通常需要管理员权限。", 24, 642, 992, 20);
            note.ForeColor = EnhanceUi.SUB; Controls.Add(note);
        }

        int Hours()
        {
            if (rangeBox.SelectedIndex == 0) return 1;
            if (rangeBox.SelectedIndex == 1) return 24;
            if (rangeBox.SelectedIndex == 2) return 24 * 7;
            if (rangeBox.SelectedIndex == 3) return 24 * 30;
            return 0;
        }

        void LoadLog()
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                string log = Convert.ToString(logBox.SelectedItem);
                int max = int.Parse(Convert.ToString(maxBox.SelectedItem));
                string level = levelBox.SelectedIndex == 0 ? "" : Convert.ToString(levelBox.SelectedItem);
                EventLogCore.Query q = EventLogCore.Read(log, Hours(), max, level, idBox.Text.Trim());
                data = q.Items; list.Items.Clear();
                for (int i = 0; i < data.Count; i++)
                {
                    EventLogCore.Item it = data[i];
                    string msg = (it.Message ?? "").Replace("\r", " ").Replace("\n", " ");
                    if (msg.Length > 120) msg = msg.Substring(0, 120) + "…";
                    ListViewItem row = new ListViewItem(new string[] { it.Time.ToString("MM-dd HH:mm:ss"), it.Level, it.Source, it.EventId.ToString(), msg });
                    if (it.Level == "错误" || it.Level == "审核失败") row.ForeColor = EnhanceUi.RED;
                    else if (it.Level == "警告") row.ForeColor = EnhanceUi.WARN;
                    list.Items.Add(row);
                }
                status.Text = "共 " + data.Count + " 条；日志 " + log + "，范围 " + Convert.ToString(rangeBox.SelectedItem) + (q.Errors.Count > 0 ? "；" + q.Errors[0] : "");
                try { DarkScrollBar.HideVert(list); DarkScrollBar.HideHorz(list); } catch { }
            }
            catch (Exception ex) { status.Text = "读取失败：" + ex.Message; }
            finally { Cursor = Cursors.Default; }
        }

        void ShowDetail()
        {
            if (list.SelectedIndices.Count == 0) return;
            int i = list.SelectedIndices[0];
            if (i < 0 || i >= data.Count) return;
            EventLogCore.Item it = data[i];
            detail.Text = "时间：" + it.Time.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n级别：" + it.Level + "\r\n来源：" + it.Source + "\r\nEvent ID：" + it.EventId + "\r\n日志：" + it.Log + "\r\n\r\n" + it.Message;
        }

        void Export()
        {
            if (data.Count == 0) { status.Text = "没有可导出的记录，请先刷新。"; return; }
            using (SaveFileDialog sd = new SaveFileDialog())
            {
                sd.Title = "导出事件日志";
                sd.Filter = "CSV|*.csv";
                sd.FileName = "事件日志_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                if (sd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("时间,级别,来源,EventID,日志,消息");
                    for (int i = 0; i < data.Count; i++)
                    {
                        EventLogCore.Item it = data[i];
                        sb.AppendLine(Csv(it.Time.ToString("yyyy-MM-dd HH:mm:ss")) + "," + Csv(it.Level) + "," + Csv(it.Source) + "," + it.EventId + "," + Csv(it.Log) + "," + Csv(it.Message));
                    }
                    File.WriteAllText(sd.FileName, sb.ToString(), new UTF8Encoding(true));
                    status.Text = "已导出：" + sd.FileName;
                }
                catch (Exception ex) { status.Text = "导出失败：" + ex.Message; }
            }
        }

        static string Csv(string s)
        {
            s = (s ?? "").Replace("\"", "\"\"");
            return "\"" + s + "\"";
        }
    }
}
