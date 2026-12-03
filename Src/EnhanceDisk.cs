using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Management;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ShutdownTool
{
    class DiskInfo
    {
        public int Index;
        public string Model = "";
        public string Serial = "";
        public string Interface = "";
        public string MediaType = "";
        public long Size;
        public string Status = "";
        public string Health = "";
        public string Firmware = "";
        public string Note = "";
        public bool Nvme;
    }

    static class DiskCore
    {
        public static List<DiskInfo> Drives(out string err)
        {
            err = "";
            List<DiskInfo> list = new List<DiskInfo>();
            Dictionary<string, string[]> phys = new Dictionary<string, string[]>();
            Dictionary<string, string[]> rel = new Dictionary<string, string[]>();
            try
            {
                ManagementObjectSearcher ps = new ManagementObjectSearcher(
                    new ManagementScope(@"root\Microsoft\Windows\Storage"), new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk"));
                foreach (ManagementObject o in ps.Get())
                {
                    string id = Convert.ToString(o["DeviceId"]);
                    string health = HealthText(Convert.ToInt32(o["HealthStatus"]));
                    string op = OpText(o["OperationalStatus"]);
                    phys[id] = new string[] { health, op, Convert.ToString(o["MediaType"]) };
                    try { o.Dispose(); } catch { }
                }
                ps.Dispose();
            }
            catch (Exception dg) { Diag.Swallow("DiskCore.Physical", dg); }

            try
            {
                ManagementObjectSearcher rs = new ManagementObjectSearcher(
                    new ManagementScope(@"root\Microsoft\Windows\Storage"), new ObjectQuery("SELECT * FROM MSFT_StorageReliabilityCounter"));
                foreach (ManagementObject o in rs.Get())
                {
                    string id = Convert.ToString(o["DeviceId"]);
                    rel[id] = new string[] {
                        Safe(o, "Temperature"), Safe(o, "PowerOnHours"), Safe(o, "Wear"), Safe(o, "ReadErrorsTotal"), Safe(o, "WriteErrorsTotal")
                    };
                    try { o.Dispose(); } catch { }
                }
                rs.Dispose();
            }
            catch (Exception dg2) { Diag.Swallow("DiskCore.Reliability", dg2); }

            try
            {
                ManagementObjectSearcher ws = new ManagementObjectSearcher("SELECT * FROM Win32_DiskDrive");
                foreach (ManagementObject o in ws.Get())
                {
                    DiskInfo d = new DiskInfo();
                    try
                    {
                        d.Index = Convert.ToInt32(o["Index"]);
                        d.Model = Convert.ToString(o["Model"]).Trim();
                        d.Serial = Convert.ToString(o["SerialNumber"]).Trim();
                        d.Interface = Convert.ToString(o["InterfaceType"]).Trim();
                        d.MediaType = Convert.ToString(o["MediaType"]).Trim();
                        d.Firmware = Convert.ToString(o["FirmwareRevision"]).Trim();
                        d.Size = Convert.ToInt64(o["Size"]);
                        d.Status = Convert.ToString(o["Status"]).Trim();
                        d.Nvme = d.Model.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    catch (Exception dg3) { Diag.Swallow("DiskCore.DriveFields", dg3); }
                    string id = d.Index.ToString();
                    string[] p = null;
                    if (phys.TryGetValue(id, out p))
                    {
                        d.Health = p[0];
                        d.Note = p[1];
                    }
                    else
                    {
                        d.Health = d.Status.Length > 0 ? d.Status : "未知";
                    }
                    string[] r = null;
                    if (rel.TryGetValue(id, out r))
                    {
                        if (r[0].Length > 0) d.Note = (d.Note.Length > 0 ? d.Note + " · " : "") + "温度 " + r[0] + "℃";
                        if (r[1].Length > 0) d.Note += " · 通电 " + r[1] + " 小时";
                        if (r[2].Length > 0) d.Note += " · 磨损 " + r[2] + "%";
                    }
                    list.Add(d);
                    try { o.Dispose(); } catch { }
                }
                ws.Dispose();
            }
            catch (Exception ex) { err = ex.Message; }

            list.Sort(delegate (DiskInfo a, DiskInfo b) { return a.Index.CompareTo(b.Index); });
            if (list.Count == 0 && err.Length == 0) err = "没有读到物理磁盘";
            return list;
        }

        static string Safe(ManagementObject o, string name)
        {
            try
            {
                object v = o[name];
                if (v == null) return "";
                return Convert.ToString(v);
            }
            catch { return ""; }
        }

        static string HealthText(int v)
        {
            if (v == 0) return "Healthy";
            if (v == 1) return "Warning";
            if (v == 2) return "Unhealthy";
            return "Unknown(" + v + ")";
        }

        static string OpText(object v)
        {
            if (v == null) return "";
            try
            {
                ushort[] a = (ushort[])v;
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < a.Length; i++)
                {
                    if (sb.Length > 0) sb.Append("/");
                    sb.Append(OpName(a[i]));
                }
                return sb.ToString();
            }
            catch
            {
                try { return Convert.ToString(v); } catch { return ""; }
            }
        }

        static string OpName(ushort v)
        {
            switch (v)
            {
                case 2: return "OK";
                case 3: return "Degraded";
                case 4: return "Stressed";
                case 6: return "Error";
                case 8: return "Starting";
                case 9: return "Stopping";
                case 11: return "In Service";
                case 12: return "No Contact";
                case 13: return "Lost Communication";
                case 15: return "Dormant";
                case 17: return "Completed";
                case 18: return "Power Mode";
                default: return "状态" + v;
            }
        }

        public static string BasicText(DiskInfo d)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("磁盘 PhysicalDrive" + d.Index);
            sb.AppendLine("型号：" + (d.Model.Length > 0 ? d.Model : "—"));
            sb.AppendLine("序列号：" + (d.Serial.Length > 0 ? d.Serial : "—"));
            sb.AppendLine("固件：" + (d.Firmware.Length > 0 ? d.Firmware : "—"));
            sb.AppendLine("接口：" + (d.Interface.Length > 0 ? d.Interface : "—"));
            sb.AppendLine("容量：" + EnhanceRuntime.Human(d.Size));
            sb.AppendLine("系统状态：" + (d.Status.Length > 0 ? d.Status : "—"));
            sb.AppendLine("健康：" + (d.Health.Length > 0 ? d.Health : "—") + (d.Note.Length > 0 ? "（" + d.Note + "）" : ""));
            sb.AppendLine();
            sb.AppendLine("说明：以上来自 Windows 存储管理 WMI，不需要管理员；温度、通电时间、磨损等深度 SMART 需要 smartctl。");
            if (EnhanceRuntime.Smartctl().Length > 0)
                sb.AppendLine("smartctl 已就绪：选中磁盘后点「读取 SMART」。读取 NVMe 通常需要管理员权限。");
            else
                sb.AppendLine("smartctl 未安装：可点「下载 smartctl」，或手动放到 components\\smartmontools\\bin\\。");
            return sb.ToString();
        }

        public static string Smart(int index, bool nvme, out string err)
        {
            err = "";
            string exe = EnhanceRuntime.Smartctl();
            if (exe.Length == 0) { err = "未安装 smartctl"; return ""; }
            string proto = nvme ? "nvme" : "sat";
            string args = "-a -j -d " + proto + " \"\\\\.\\PhysicalDrive" + index + "\"";
            int code = -1;
            string raw = EnhanceRuntime.Run(exe, args, 25000, out code);
            if (raw.Trim().Length == 0) { err = "smartctl 没有输出（退出码 " + code + "）；请确认管理员权限"; return ""; }
            if (raw.TrimStart().StartsWith("{"))
            {
                string fmt = Format(raw, out err);
                if (fmt.Length > 0) return fmt;
            }
            err = "smartctl 未能读取（退出码 " + code + "）";
            return EnhanceRuntime.Tail(raw, 2200);
        }

        static string Format(string json, out string err)
        {
            err = "";
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                object rootObj = js.DeserializeObject(json);
                Dictionary<string, object> root = rootObj as Dictionary<string, object>;
                if (root == null) { err = "SMART JSON 解析失败"; return ""; }
                StringBuilder sb = new StringBuilder();
                string model = S(root, "model_name");
                string serial = S(root, "serial_number");
                string temp = S(root, "temperature", "current");
                string hours = S(root, "power_on_time", "hours");
                string exit = S(root, "smartctl", "exit_status");
                Dictionary<string, object> smart = D(root, "smartctl");
                Dictionary<string, object> nvme = D(root, "nvme_smart_health_information_log");
                Dictionary<string, object> ata = D(root, "ata_smart_attributes");
                bool useful = model.Length > 0 || temp.Length > 0 || nvme != null || ata != null;
                if (!useful)
                {
                    sb.AppendLine("未能读取 SMART 数据");
                    if (exit.Length > 0 && exit != "0")
                    {
                        sb.AppendLine("smartctl 退出码：" + exit + "（常见原因：需要管理员权限、设备不支持或驱动未透传）");
                        err = "未能读取 SMART（退出码 " + exit + "）";
                    }
                    AppendMessages(smart != null ? smart : root, sb);
                    return sb.ToString();
                }
                sb.AppendLine("SMART 报告（smartctl）");
                sb.AppendLine("型号：" + V(model) + "    序列号：" + V(serial));
                sb.AppendLine("固件：" + V(S(root, "firmware_version")) + "    协议：" + V(S(root, "device", "protocol")));
                sb.AppendLine("结果：" + (S(root, "smart_status", "passed") == "True" || S(root, "smart_status", "passed") == "true" ? "通过" : "未通过/未知"));
                sb.AppendLine("温度：" + V(temp) + " ℃    通电：" + V(hours) + " 小时    通电次数：" + V(S(root, "power_cycle_count")));
                if (nvme != null)
                {
                    sb.AppendLine("已用寿命：" + Pct(nvme, "percentage_used") + "    可用备用：" + Pct(nvme, "available_spare") + "    介质错误：" + V(S(nvme, "media_errors")));
                    sb.AppendLine("读取：" + V(S(nvme, "data_units_read")) + "    写入：" + V(S(nvme, "data_units_written")) + "    不安全关机：" + V(S(nvme, "unsafe_shutdowns")));
                }
                if (ata != null)
                {
                    object tableObj = null;
                    try { tableObj = ata["table"]; } catch { }
                    IList table = tableObj as IList;
                    if (table != null)
                    {
                        sb.AppendLine();
                        sb.AppendLine("ID   属性                 当前  最差  阈值  原始值");
                        foreach (object row in table)
                        {
                            Dictionary<string, object> r = row as Dictionary<string, object>;
                            if (r == null) continue;
                            sb.AppendLine(Pad(S(r, "id"), 4) + " " + Pad(S(r, "name"), 18) + " " + Pad(S(r, "value"), 5) + " " + Pad(S(r, "worst"), 5) + " " + Pad(S(r, "thresh"), 5) + " " + S(r, "raw", "string"));
                        }
                    }
                }
                AppendMessages(smart != null ? smart : root, sb);
                if (exit.Length > 0 && exit != "0")
                {
                    sb.AppendLine("退出码：" + exit + "（部分字段可能不可用）");
                    err = "部分读取（退出码 " + exit + "）";
                }
                return sb.ToString();
            }
            catch (Exception ex) { err = ex.Message; return ""; }
        }

        static string S(Dictionary<string, object> d, params string[] path)
        {
            try
            {
                object v = d;
                for (int i = 0; i < path.Length; i++)
                {
                    Dictionary<string, object> cur = v as Dictionary<string, object>;
                    if (cur == null) return "";
                    v = cur[path[i]];
                }
                if (v == null) return "";
                return Convert.ToString(v);
            }
            catch { return ""; }
        }

        static Dictionary<string, object> D(Dictionary<string, object> d, string key)
        {
            try { return d[key] as Dictionary<string, object>; }
            catch { return null; }
        }

        static string Pct(Dictionary<string, object> d, string key)
        {
            string v = S(d, key);
            return v.Length > 0 ? v + "%" : "—";
        }

        static string V(string s)
        {
            return s != null && s.Length > 0 ? s : "—";
        }

        static void AppendMessages(Dictionary<string, object> root, StringBuilder sb)
        {
            object msgObj = null;
            try { msgObj = root["messages"]; } catch { }
            IList msgs = msgObj as IList;
            if (msgs == null || msgs.Count == 0) return;
            sb.AppendLine();
            sb.AppendLine("smartctl 提示：");
            foreach (object m in msgs)
            {
                Dictionary<string, object> md = m as Dictionary<string, object>;
                if (md != null) sb.AppendLine("· " + S(md, "string"));
            }
        }

        static string Pad(string s, int n)
        {
            if (s.Length >= n) return s.Substring(0, n);
            return s + new string(' ', n - s.Length);
        }
    }

    class DiskHealthForm : Form
    {
        ListView list;
        TextBox detail;
        Label status;
        Button smart;
        Button download;
        volatile bool busy;
        List<DiskInfo> drives = new List<DiskInfo>();

        public DiskHealthForm()
        {
            Text = "磁盘健康 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1000, 700);
            MinimumSize = new Size(1000, 700);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate
            {
                try { UiKit.DarkCaption(this); } catch { }
                LoadDrives();
            };

            EnhanceUi.Head(this, "磁盘健康", "基础信息来自 Windows 存储 WMI，无需管理员；SMART 深度信息由 smartctl 可选组件读取（NVMe 通常需要管理员）");

            Button refresh = EnhanceUi.Btn("刷新磁盘", EnhanceUi.CYAN, 24, 90, 100, 32);
            refresh.Click += delegate { LoadDrives(); };
            Controls.Add(refresh);

            smart = EnhanceUi.Btn("读取 SMART", EnhanceUi.BLUE, 132, 90, 116, 32);
            smart.Click += delegate { ReadSmart(); };
            Controls.Add(smart);

            download = EnhanceUi.Btn("下载 smartctl", UiKit.A(71, 85, 105), 256, 90, 128, 32);
            download.Click += delegate { DownloadSmart(); };
            Controls.Add(download);

            Button copy = EnhanceUi.Btn("复制报告", UiKit.A(71, 85, 105), 392, 90, 96, 32);
            copy.Click += delegate
            {
                try { Clipboard.SetText(detail.Text); status.Text = "报告已复制"; } catch { status.Text = "复制失败"; }
            };
            Controls.Add(copy);

            list = new ListView();
            list.Location = new Point(24, 136);
            list.Size = new Size(952, 212);
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = false;
            list.BackColor = EnhanceUi.INPUT;
            list.ForeColor = EnhanceUi.TEXT;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Font = new Font("Microsoft YaHei UI", 9F);
            list.Columns.Add("磁盘", 64);
            list.Columns.Add("型号", 280);
            list.Columns.Add("接口", 84);
            list.Columns.Add("容量", 90);
            list.Columns.Add("状态", 90);
            list.Columns.Add("健康", 110);
            list.Columns.Add("序列号", 220);
            list.SelectedIndexChanged += delegate { ShowSelected(); };
            Controls.Add(list);

            detail = new TextBox();
            detail.Location = new Point(24, 366);
            detail.Size = new Size(952, 232);
            detail.Multiline = true;
            detail.ReadOnly = true;
            detail.ScrollBars = ScrollBars.Vertical;
            detail.BackColor = EnhanceUi.INPUT;
            detail.ForeColor = EnhanceUi.TEXT;
            detail.BorderStyle = BorderStyle.FixedSingle;
            detail.Font = new Font("Consolas", 9.5F);
            Controls.Add(detail);

            status = EnhanceUi.Status(this);
            status.Location = new Point(24, 610);
            status.Size = new Size(700, 20);

            Button close = EnhanceUi.Btn("关闭", UiKit.A(51, 65, 85), 880, 604, 96, 34);
            close.Click += delegate { if (!busy) Close(); else status.Text = "正在读取，稍等"; };
            Controls.Add(close);
        }

        void LoadDrives()
        {
            if (busy) return;
            list.Items.Clear();
            detail.Clear();
            string err = "";
            drives = DiskCore.Drives(out err);
            foreach (DiskInfo d in drives)
            {
                ListViewItem it = new ListViewItem("磁盘 " + d.Index);
                it.SubItems.Add(d.Model);
                it.SubItems.Add(d.Interface);
                it.SubItems.Add(EnhanceRuntime.Human(d.Size));
                it.SubItems.Add(d.Status);
                it.SubItems.Add(d.Health + (d.Note.Length > 0 ? "（" + d.Note + "）" : ""));
                it.SubItems.Add(d.Serial);
                it.Tag = d;
                list.Items.Add(it);
            }
            if (list.Items.Count > 0) list.Items[0].Selected = true;
            status.ForeColor = err.Length > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN;
            status.Text = err.Length > 0 ? err : "发现 " + drives.Count + " 块物理磁盘";
            try { UiKit.DarkCaption(this); } catch { }
        }

        DiskInfo Selected()
        {
            if (list.SelectedItems.Count == 0) return null;
            return list.SelectedItems[0].Tag as DiskInfo;
        }

        void ShowSelected()
        {
            DiskInfo d = Selected();
            if (d == null) return;
            detail.Text = DiskCore.BasicText(d);
        }

        void ReadSmart()
        {
            if (busy) return;
            DiskInfo d = Selected();
            if (d == null) { status.Text = "先选一块磁盘"; return; }
            if (EnhanceRuntime.Smartctl().Length == 0)
            {
                status.ForeColor = EnhanceUi.WARN;
                status.Text = "未安装 smartctl；先点「下载 smartctl」";
                detail.AppendText("\r\n未安装 smartctl：基础信息仍可用，深度 SMART 需组件。\r\n");
                return;
            }
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在读取 PhysicalDrive" + d.Index + " 的 SMART…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                string report = DiskCore.Smart(d.Index, d.Nvme, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        detail.Text = report.Length > 0 ? report : ("读取失败：" + err);
                        status.ForeColor = report.Length > 0 ? (err.Length > 0 ? EnhanceUi.WARN : EnhanceUi.GREEN) : EnhanceUi.RED;
                        status.Text = report.Length > 0 ? (err.Length > 0 ? err : "SMART 读取完成") : err;
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void DownloadSmart()
        {
            if (busy) return;
            busy = true;
            status.ForeColor = EnhanceUi.WARN;
            status.Text = "正在下载 smartctl 组件…";
            Thread t = new Thread(delegate ()
            {
                string err = "";
                bool ok = EnhanceRuntime.DownloadSmartctl(delegate (long got, long total)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            status.Text = "下载 smartctl " + EnhanceRuntime.Human(got) + " / " + EnhanceRuntime.Human(total);
                        });
                    }
                    catch { }
                }, out err);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        busy = false;
                        if (ok)
                        {
                            status.ForeColor = EnhanceUi.GREEN;
                            status.Text = "smartctl 已就绪：" + EnhanceRuntime.Smartctl();
                            LoadDrives();
                        }
                        else
                        {
                            status.ForeColor = EnhanceUi.RED;
                            status.Text = err;
                            detail.AppendText("\r\n下载失败：" + err + "\r\n");
                        }
                        EnhanceRuntime.TrimQuiet();
                    });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
