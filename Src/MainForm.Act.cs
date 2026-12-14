using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShutdownTool
{
    // v20.3：Windows 系统激活页
    // 只走微软官方通道：注册表 + WMI 只读取状态，slmgr.vbs 负责装密钥 / 激活 / 卸载。
    // 不内置任何密钥、不做 KMS 破解与 HWID 绕过，密钥一律由使用者自己输入。
    partial class MainForm
    {
        // pageAct 字段已在 MainForm.cs 声明（和其他页面容器放一起）
        Panel acCard;
        Label acState;
        Label acVer;
        Label acMeta;
        Label acLog;
        ListView lvAct;
        TextBox txtActKey;
        Color acTone = Color.FromArgb(212, 166, 72);
        ActData acData;
        bool acBusy;

        // ================= 数据模型 =================
        class ActData
        {
            public string ProductName = "";
            public string EditionId = "";
            public string DisplayVersion = "";
            public string Build = "";
            public string LicenseName = "";
            public string LicenseDesc = "";
            public string Channel = "";
            public string PartialKey = "";
            public int LicenseStatus = -1;
            public long GraceDays = 0;
            public string OA3 = "";
            public string Err = "";
        }

        // ================= 页面构建 =================
        void BuildActPage()
        {
            pageAct = new PagePanel();
            pageAct.Dock = DockStyle.Fill;
            pageAct.BackColor = Color.Transparent;
            pageAct.Visible = false;
            content.Controls.Add(pageAct);

            Label acTitle = new Label();
            acTitle.Text = T("Windows 激活", "Windows Activation");
            acTitle.ForeColor = C_TEXT;
            acTitle.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            acTitle.Location = new Point(30, 26);
            acTitle.AutoSize = true;
            pageAct.Controls.Add(acTitle);

            Label acSub = new Label();
            acSub.Text = T("查看本机授权状态与产品密钥渠道，可用官方 slmgr 安装密钥、在线激活、导出安装 ID",
                "Check license status and key channel, install a key or activate online via official slmgr");
            acSub.ForeColor = C_SUB;
            acSub.Font = new Font("Microsoft YaHei UI", 9F);
            acSub.Location = new Point(30, 68);
            acSub.AutoSize = true;
            pageAct.Controls.Add(acSub);

            Button acBack = MakeBtn(T("返回工作台", "Back"), UiKit.A(34, 41, 53), UiKit.A(198, 208, 222), 640, 26, 90, 28);
            acBack.Click += delegate { SelectAction(0); };
            pageAct.Controls.Add(acBack);

            // —— 状态卡 ——
            acCard = new Panel();
            acCard.BackColor = Color.Transparent;
            acCard.Location = new Point(30, 100);
            acCard.Size = new Size(700, 92);
            acCard.Paint += delegate(object s, PaintEventArgs e)
            {
                try
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle cr = new Rectangle(0, 0, Math.Max(8, acCard.Width - 1), Math.Max(8, acCard.Height - 1));
                    Color st = UiKit.Blend(UiKit.Current.Surface, acTone, UiKit.Paper ? 0.12f : 0.20f);
                    Color sb = UiKit.Paper
                        ? UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.AuraB, 0.10f)
                        : UiKit.Blend(UiKit.Current.SurfaceAlt, UiKit.Current.BgBottom, 0.46f);
                    UiKit.PaintLiquidGlass(e.Graphics, cr, 12, st, sb, 94);
                    using (SolidBrush b = new SolidBrush(acTone))
                        e.Graphics.FillRectangle(b, 0, 0, acCard.Width, 3);
                }
                catch (Exception dgAct1) { Diag.Swallow("MainForm.Act.cs:card", dgAct1); }
            };
            pageAct.Controls.Add(acCard);

            acState = new Label();
            acState.Text = T("正在读取…", "Reading…");
            acState.ForeColor = C_TEXT;
            acState.Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold);
            acState.Location = new Point(18, 12);
            acState.AutoSize = true;
            acState.BackColor = Color.Transparent;
            acCard.Controls.Add(acState);

            acVer = new Label();
            // 空文本的 AutoSize 标签宽 0，会被启动时的碎块清理（Ui2.SquashTiny）当成占位灰条藏掉，先放一个占位符
            acVer.Text = "—";
            acVer.ForeColor = C_TEXT;
            acVer.Font = new Font("Microsoft YaHei UI", 9.5F);
            acVer.Location = new Point(20, 46);
            acVer.AutoSize = true;
            acVer.BackColor = Color.Transparent;
            acCard.Controls.Add(acVer);

            acMeta = new Label();
            acMeta.Text = T("正在读取授权信息…", "Reading license…");
            acMeta.ForeColor = UiKit.A(150, 162, 182);
            acMeta.Font = new Font("Microsoft YaHei UI", 8.5F);
            acMeta.Location = new Point(20, 68);
            acMeta.AutoSize = true;
            acMeta.BackColor = Color.Transparent;
            acCard.Controls.Add(acMeta);

            // —— 授权明细列表 ——
            lvAct = MakeDarkList(new string[] { T("项目", "Item"), T("详情", "Details") },
                new int[] { 160, 534 }, 30, 200, 700, 272);
            pageAct.Controls.Add(lvAct);

            // —— 密钥输入行 ——
            Label acKeyCap = new Label();
            acKeyCap.Text = T("产品密钥", "Product key");
            acKeyCap.ForeColor = C_SUB;
            acKeyCap.Font = new Font("Microsoft YaHei UI", 9F);
            acKeyCap.Location = new Point(30, 482);
            acKeyCap.AutoSize = true;
            pageAct.Controls.Add(acKeyCap);

            txtActKey = MakeInput(112, 474, 286, 34, "XXXXX-XXXXX-XXXXX-XXXXX-XXXXX");
            txtActKey.MaxLength = 32;
            txtActKey.CharacterCasing = CharacterCasing.Upper;
            pageAct.Controls.Add(txtActKey);

            Button acInstall = MakeBtn(T("安装密钥", "Install key"), UiKit.A(59, 130, 246), Color.White, 406, 475, 108, 32);
            acInstall.Click += delegate { ActInstallKey(); };
            pageAct.Controls.Add(acInstall);

            Button acOnline = MakeBtn(T("在线激活", "Activate"), UiKit.A(212, 166, 72), Color.FromArgb(26, 22, 14), 520, 475, 104, 32);
            acOnline.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            acOnline.Click += delegate { ActRunOfficial("/ato", T("在线激活", "Activate online")); };
            pageAct.Controls.Add(acOnline);

            // —— 第二行操作 ——
            Button acDetail = MakeBtn(T("详细状态", "Details"), UiKit.A(52, 60, 74), UiKit.A(198, 208, 222), 30, 518, 100, 32);
            acDetail.Click += delegate { ActRunOfficial("/dlv", T("详细授权状态", "Detailed license")); };
            pageAct.Controls.Add(acDetail);

            Button acPhone = MakeBtn(T("电话激活", "Phone ID"), UiKit.A(52, 60, 74), UiKit.A(198, 208, 222), 138, 518, 100, 32);
            acPhone.Click += delegate { ActRunOfficial("/dti", T("电话激活安装 ID", "Installation ID")); };
            pageAct.Controls.Add(acPhone);

            Button acUninstall = MakeBtn(T("卸载密钥", "Uninstall"), UiKit.A(52, 60, 74), UiKit.A(240, 150, 140), 246, 518, 100, 32);
            acUninstall.Click += delegate { ActUninstallKey(); };
            pageAct.Controls.Add(acUninstall);

            Button acCopy = MakeBtn(T("复制信息", "Copy"), UiKit.A(52, 60, 74), UiKit.A(198, 208, 222), 354, 518, 100, 32);
            acCopy.Click += delegate { ActCopyInfo(); };
            pageAct.Controls.Add(acCopy);

            Button acRefresh = MakeBtn(T("刷新", "Refresh"), UiKit.A(52, 60, 74), UiKit.A(198, 208, 222), 462, 518, 86, 32);
            acRefresh.Click += delegate { Sfx.Click(); ActRefresh(); };
            pageAct.Controls.Add(acRefresh);

            acLog = new Label();
            acLog.Text = "";
            acLog.ForeColor = UiKit.A(146, 158, 178);
            acLog.Font = new Font("Microsoft YaHei UI", 8.5F);
            acLog.Location = new Point(30, 560);
            acLog.Size = new Size(700, 20);
            acLog.AutoSize = false;
            acLog.BackColor = Color.Transparent;
            pageAct.Controls.Add(acLog);

            Label acTip = new Label();
            acTip.Text = T("提示：安装密钥、在线激活、卸载密钥都需要管理员权限，会弹出 UAC 确认。",
                "Note: installing, activating and removing a key need administrator rights (UAC prompt).");
            acTip.ForeColor = UiKit.A(120, 132, 152);
            acTip.Font = new Font("Microsoft YaHei UI", 8F);
            acTip.Location = new Point(30, 582);
            acTip.AutoSize = true;
            acTip.BackColor = Color.Transparent;
            pageAct.Controls.Add(acTip);
        }

        void ShowActPage(bool show)
        {
            if (pageAct == null) return;
            pageTimer.Visible = !show;
            if (pageReset != null) pageReset.Visible = false;
            if (pageClean != null) pageClean.Visible = false;
            if (pageSam != null) pageSam.Visible = false;
            if (pageVideo != null) pageVideo.Visible = false;
            if (pageMusic != null) pageMusic.Visible = false;
            if (pageWatermark != null) pageWatermark.Visible = false;
            if (pageValue != null) pageValue.Visible = false;
            if (pageSys != null) pageSys.Visible = false;
            if (pageHub != null) pageHub.Visible = false;
            pageAct.Visible = show;
            if (show)
            {
                lblPeer.Text = T("系统激活", "Activation");
                lblPeer.ForeColor = ActCol("act");
                ActRefresh();
            }
            else RestoreTimerHeader();
        }

        // ================= 状态读取 =================
        void ActRefresh()
        {
            if (pageAct == null || acBusy) return;
            acBusy = true;
            acState.Text = T("正在读取…", "Reading…");
            acLog.Text = "";
            ThreadPool.QueueUserWorkItem(delegate
            {
                ActData d = null;
                try { d = ActQuery(); }
                catch (Exception ex)
                {
                    d = new ActData();
                    d.Err = ex.Message;
                }
                ActUi(delegate
                {
                    acBusy = false;
                    ActBind(d);
                });
            });
        }

        void ActUi(MethodInvoker a)
        {
            try
            {
                if (IsDisposed) return;
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch (Exception dgAct2) { Diag.Swallow("MainForm.Act.cs:ui", dgAct2); }
        }

        static ActData ActQuery()
        {
            ActData d = new ActData();

            // —— 系统版本：注册表最快也最准 ——
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        d.ProductName = ActStr(k.GetValue("ProductName"));
                        d.EditionId = ActStr(k.GetValue("EditionID"));
                        d.DisplayVersion = ActStr(k.GetValue("DisplayVersion"));
                        string cb = ActStr(k.GetValue("CurrentBuild"));
                        string ubr = ActStr(k.GetValue("UBR"));
                        d.Build = cb + (ubr.Length > 0 ? "." + ubr : "");
                        if (d.DisplayVersion.Length == 0) d.DisplayVersion = ActStr(k.GetValue("ReleaseId"));
                        if (d.ProductName.Length == 0) d.ProductName = "Windows";
                    }
                }
            }
            catch (Exception ex) { d.Err = ex.Message; }

            // —— 授权状态：SoftwareLicensingProduct ——
            try
            {
                string q = "SELECT Name, Description, LicenseStatus, GracePeriodRemaining, PartialProductKey, ProductKeyChannel " +
                           "FROM SoftwareLicensingProduct WHERE ApplicationId='55c92734-d682-4d71-983e-d6ec3f16059f' " +
                           "AND PartialProductKey IS NOT NULL";
                using (System.Management.ManagementObjectSearcher se =
                    new System.Management.ManagementObjectSearcher("root\\CIMV2", q))
                {
                    long bestGrace = 0;
                    int bestStatus = -1;
                    foreach (System.Management.ManagementObject mo in se.Get())
                    {
                        try
                        {
                            int st = mo["LicenseStatus"] == null ? -1 : Convert.ToInt32(mo["LicenseStatus"]);
                            long gp = mo["GracePeriodRemaining"] == null ? 0 : Convert.ToInt64(mo["GracePeriodRemaining"]);
                            string nm = ActStr(mo["Name"]);
                            // 优先取「已激活」那条；同状态取宽限期更长的那条
                            bool better = (bestStatus != 1 && st == 1) ||
                                          (bestStatus == st && gp > bestGrace) ||
                                          (bestStatus < 0);
                            if (better)
                            {
                                bestStatus = st;
                                bestGrace = gp;
                                d.LicenseName = nm;
                                d.LicenseDesc = ActStr(mo["Description"]);
                                d.PartialKey = ActStr(mo["PartialProductKey"]);
                                d.Channel = ActStr(mo["ProductKeyChannel"]);
                            }
                        }
                        catch (Exception dgActMo) { Diag.Swallow("MainForm.Act.cs:mo", dgActMo); }
                    }
                    d.LicenseStatus = bestStatus;
                    d.GraceDays = bestGrace / 1440;   // 分钟 → 天
                }
            }
            catch (Exception ex) { if (d.Err.Length == 0) d.Err = ex.Message; }

            // —— 主板内嵌的 OA3 密钥（OEM 机才有） ——
            try
            {
                using (System.Management.ManagementObjectSearcher se =
                    new System.Management.ManagementObjectSearcher("root\\CIMV2", "SELECT OA3xOriginalProductKey FROM SoftwareLicensingService"))
                {
                    foreach (System.Management.ManagementObject mo in se.Get())
                    {
                        string k = ActStr(mo["OA3xOriginalProductKey"]);
                        if (k.Length > 0) { d.OA3 = k; break; }
                    }
                }
            }
            catch (Exception dgActOa3) { Diag.Swallow("MainForm.Act.cs:oa3", dgActOa3); }

            return d;
        }

        static string ActStr(object o)
        {
            if (o == null) return "";
            string s = o.ToString();
            return s == null ? "" : s.Trim();
        }

        static string ActReadableKey(string raw)
        {
            string k = ActNormKey(raw);
            if (k == null) return raw;
            return k.Substring(0, 5) + "-" + k.Substring(5, 5) + "-" + k.Substring(10, 5) + "-" +
                   k.Substring(15, 5) + "-" + k.Substring(20, 5);
        }

        // 去掉空格与连字符、转大写；不是 25 位 A-Z/0-9 就返回 null
        static string ActNormKey(string raw)
        {
            if (raw == null) return null;
            StringBuilder sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (c == '-' || c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\u3000') continue;
                char u = char.ToUpperInvariant(c);
                if ((u >= 'A' && u <= 'Z') || (u >= '0' && u <= '9')) sb.Append(u);
                else return null;
            }
            return sb.Length == 25 ? sb.ToString() : null;
        }

        static string ActStatusText(int st, bool en)
        {
            switch (st)
            {
                case 0: return en ? "Not activated" : "未激活";
                case 1: return en ? "Activated" : "已激活";
                case 2: return en ? "Grace period" : "宽限期";
                case 3: return en ? "Additional grace" : "延长宽限期";
                case 4: return en ? "Non-genuine grace" : "非正版宽限期";
                case 5: return en ? "Notification mode" : "通知模式（未激活）";
                case 6: return en ? "Extended grace" : "扩展宽限期";
                default: return en ? "Unknown" : "未识别";
            }
        }

        // ================= 绑定到界面 =================
        void ActBind(ActData d)
        {
            if (pageAct == null || d == null) return;
            acData = d;
            bool en = Lang.Id != Lang.ZH;

            int st = d.LicenseStatus;
            if (st == 1) acTone = Color.FromArgb(72, 190, 140);
            else if (st == 2 || st == 3 || st == 6) acTone = Color.FromArgb(232, 176, 72);
            else if (st == 4 || st == 5 || st == 0) acTone = Color.FromArgb(232, 110, 104);
            else acTone = Color.FromArgb(150, 162, 182);

            acState.Text = ActStatusText(st, en);
            acState.ForeColor = acTone;
            string ver = d.ProductName;
            if (d.EditionId.Length > 0 && d.EditionId != d.ProductName) ver += "  ·  " + d.EditionId;
            if (d.DisplayVersion.Length > 0) ver += "  " + d.DisplayVersion;
            if (d.Build.Length > 0) ver += "  (Build " + d.Build + ")";
            acVer.Text = ver;

            List<string> meta = new List<string>();
            if (d.Channel.Length > 0) meta.Add((en ? "Channel: " : "渠道：") + ActChannelText(d.Channel, en));
            if (d.GraceDays > 0) meta.Add((en ? "Grace left: " : "剩余宽限：") + d.GraceDays + (en ? " days" : " 天"));
            if (d.PartialKey.Length > 0) meta.Add((en ? "Key: " : "密钥：") + "*****-*****-*****-*****-" + d.PartialKey);
            if (d.Err.Length > 0) meta.Add((en ? "Err: " : "异常：") + d.Err);
            if (meta.Count == 0) meta.Add(en ? "No license record found" : "未读到授权记录");
            acMeta.Text = string.Join("    ", meta.ToArray());
            acCard.Invalidate();

            // —— 明细列表 ——
            lvAct.BeginUpdate();
            try
            {
                lvAct.Items.Clear();
                ActRow(T("Windows 版本", "Windows"), d.ProductName + (d.EditionId.Length > 0 ? "  ·  " + d.EditionId : ""));
                ActRow(T("功能更新/内部版本", "Version / build"), d.DisplayVersion + (d.Build.Length > 0 ? "  (Build " + d.Build + ")" : ""));
                ActRow(T("授权名称", "License name"), d.LicenseName);
                ActRow(T("授权说明", "Description"), d.LicenseDesc);
                ActRow(T("授权渠道", "Channel"), d.Channel.Length > 0 ? ActChannelText(d.Channel, en) + "  (" + d.Channel + ")" : "");
                ActRow(T("部分产品密钥", "Partial key"), d.PartialKey.Length > 0 ? "*****-*****-*****-*****-" + d.PartialKey : T("未提供", "none"));
                ActRow(T("激活状态", "Status"), ActStatusText(st, en) + (st >= 0 ? "  (" + st + ")" : ""));
                ActRow(T("剩余宽限期", "Grace left"), d.GraceDays > 0 ? d.GraceDays + (en ? " days" : " 天") : "—");
                ActRow(T("主板内嵌密钥", "OA3 key"), d.OA3.Length > 0 ? ActReadableKey(d.OA3) : T("未检测到（零售/批量授权机型正常）", "not found (normal for retail/volume)"));
                ActRow(T("管理员权限", "Administrator"), BoostCore.IsAdmin() ? T("已具备", "yes") : T("未具备", "no"));
            }
            catch (Exception dgAct3) { Diag.Swallow("MainForm.Act.cs:bind", dgAct3); }
            finally { try { lvAct.EndUpdate(); } catch (Exception dgAct4) { Diag.Swallow("MainForm.Act.cs:endupd", dgAct4); } }
        }

        static string ActChannelText(string ch, bool en)
        {
            if (ch == null) return "";
            if (ch.IndexOf("Volume:GVLK", StringComparison.OrdinalIgnoreCase) >= 0) return en ? "Volume (KMS client)" : "批量授权（KMS 客户端）";
            if (ch.IndexOf("Volume", StringComparison.OrdinalIgnoreCase) >= 0) return en ? "Volume (MAK)" : "批量授权（MAK）";
            if (ch.IndexOf("OEM", StringComparison.OrdinalIgnoreCase) >= 0) return en ? "OEM" : "OEM 预装";
            if (ch.IndexOf("Retail", StringComparison.OrdinalIgnoreCase) >= 0) return en ? "Retail" : "零售版";
            return ch;
        }

        void ActRow(string k, string v)
        {
            ListViewItem it = new ListViewItem(k == null ? "" : k);
            it.SubItems.Add(v == null ? "" : v);
            lvAct.Items.Add(it);
        }

        // ================= slmgr 调用 =================
        static string ActSlmgr(string args, out int code)
        {
            code = -1;
            string vbs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "slmgr.vbs");
            if (!File.Exists(vbs)) return "找不到 slmgr.vbs";
            ProcessStartInfo psi = new ProcessStartInfo("cscript.exe", "//nologo \"" + vbs + "\" " + args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                psi.StandardOutputEncoding = Encoding.Default;
                psi.StandardErrorEncoding = Encoding.Default;
            }
            catch (Exception dgAct5) { Diag.Swallow("MainForm.Act.cs:enc", dgAct5); }
            try
            {
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return "无法启动 cscript.exe";
                    string o = p.StandardOutput.ReadToEnd();
                    string er = p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(120000))
                    {
                        try { p.Kill(); } catch (Exception dgAct6) { Diag.Swallow("MainForm.Act.cs:kill", dgAct6); }
                        return "slmgr 超时未返回";
                    }
                    code = p.ExitCode;
                    string all = (o + "\r\n" + er).Trim();
                    return all;
                }
            }
            catch (Exception ex)
            {
                return "调用失败：" + ex.Message;
            }
        }

        void ActLog(string msg)
        {
            if (acLog == null) return;
            try { acLog.Text = msg; acLog.ForeColor = UiKit.A(168, 180, 198); } catch (Exception dgAct7) { Diag.Swallow("MainForm.Act.cs:log", dgAct7); }
        }

        // 非管理员：开一个提权窗口跑同一条命令，用户在新窗口里看完按回车即可
        void ActElevated(string args)
        {
            string vbs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "slmgr.vbs");
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cscript.exe", "//nologo \"" + vbs + "\" " + args);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Normal;
                Process.Start(psi);
                ActLog(T("已在管理员窗口执行，完成后再点「刷新」查看新状态。", "Ran in an elevated window; hit Refresh when it finishes."));
            }
            catch (Exception ex)
            {
                ActLog(T("提权被取消或失败：", "Elevation cancelled: ") + ex.Message);
                Ui2.Toast(this, T("未获得管理员权限，操作取消", "Administrator rights not granted"), Color.FromArgb(255, 120, 100), 3000);
            }
        }

        // /dlv、/dti 这类只读命令：结果原样弹窗展示
        void ActRunOfficial(string args, string title)
        {
            if (acBusy) return;
            acBusy = true;
            ActLog(T("正在执行 slmgr " + args + " …", "Running slmgr " + args + " …"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                int code;
                string txt = ActSlmgr(args, out code);
                ActUi(delegate
                {
                    acBusy = false;
                    ActLog("slmgr " + args + (code >= 0 ? "  →  exit " + code : ""));
                    ActShowText(title + "  ·  slmgr " + args, txt.Length == 0 ? T("（无输出）", "(no output)") : txt);
                });
            });
        }

        void ActInstallKey()
        {
            string key = ActNormKey(txtActKey.Text);
            if (key == null)
            {
                Ui2.Toast(this, T("密钥应为 25 位字母或数字", "A key is 25 letters or digits"), Color.FromArgb(255, 120, 100), 3000);
                ActLog(T("密钥格式不对：需要 25 位 A–Z / 0–9", "Bad key format: 25 chars A-Z / 0-9"));
                txtActKey.Focus();
                return;
            }
            if (acBusy) return;
            if (!BoostCore.IsAdmin())
            {
                ActElevated("/ipk " + key);
                return;
            }
            acBusy = true;
            ActLog(T("正在安装密钥…", "Installing key…"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                int code;
                string txt = ActSlmgr("/ipk " + key, out code);
                ActData fresh = null;
                try { fresh = ActQuery(); } catch (Exception dgAct8) { Diag.Swallow("MainForm.Act.cs:re", dgAct8); }
                ActUi(delegate
                {
                    acBusy = false;
                    ActBind(fresh);
                    ActLog("slmgr /ipk  " + (code == 0 ? T("成功", "ok") : T("退出码 ", "exit ") + code) + "  ·  " + ActFirstLine(txt));
                    if (code == 0) Ui2.Toast(this, T("密钥已安装，可以点「在线激活」", "Key installed, now activate"), Color.FromArgb(72, 190, 140), 3000);
                    else ActShowText(T("安装密钥结果", "Install key result"), txt);
                });
            });
        }

        void ActUninstallKey()
        {
            if (acBusy) return;
            if (MessageBox.Show(this,
                T("卸载产品密钥会让本机回到未激活状态，需要重新安装密钥才能激活。确定继续？",
                  "Removing the product key puts Windows back to not activated. Continue?"),
                T("卸载密钥", "Uninstall key"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            if (!BoostCore.IsAdmin())
            {
                ActElevated("/upk");
                return;
            }
            acBusy = true;
            ActLog(T("正在卸载密钥…", "Removing key…"));
            ThreadPool.QueueUserWorkItem(delegate
            {
                int code;
                string txt = ActSlmgr("/upk", out code);
                ActData fresh = null;
                try { fresh = ActQuery(); } catch (Exception dgAct9) { Diag.Swallow("MainForm.Act.cs:re2", dgAct9); }
                ActUi(delegate
                {
                    acBusy = false;
                    ActBind(fresh);
                    ActLog("slmgr /upk  " + (code == 0 ? T("成功", "ok") : T("退出码 ", "exit ") + code) + "  ·  " + ActFirstLine(txt));
                });
            });
        }

        static string ActFirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string[] ls = s.Replace("\r", "").Split('\n');
            foreach (string l in ls)
            {
                string t = l.Trim();
                if (t.Length > 0) return t.Length > 90 ? t.Substring(0, 90) + "…" : t;
            }
            return "";
        }

        void ActCopyInfo()
        {
            ActData d = acData;
            if (d == null) { Ui2.Toast(this, T("还没有读到信息，先点「刷新」", "Refresh first")); return; }
            bool en = Lang.Id != Lang.ZH;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("MiniToolbox " + UiKit.VER + "  ·  Windows " + (en ? "activation report" : "激活信息"));
            sb.AppendLine(new string('-', 46));
            sb.AppendLine((en ? "Windows      : " : "Windows 版本  : ") + d.ProductName);
            sb.AppendLine((en ? "Edition ID   : " : "版本 ID       : ") + d.EditionId);
            sb.AppendLine((en ? "Version      : " : "功能更新版本  : ") + d.DisplayVersion);
            sb.AppendLine((en ? "Build        : " : "内部版本号    : ") + d.Build);
            sb.AppendLine((en ? "Status       : " : "激活状态      : ") + ActStatusText(d.LicenseStatus, en));
            sb.AppendLine((en ? "License      : " : "授权名称      : ") + d.LicenseName);
            sb.AppendLine((en ? "Description  : " : "授权说明      : ") + d.LicenseDesc);
            sb.AppendLine((en ? "Channel      : " : "授权渠道      : ") + ActChannelText(d.Channel, en) + " (" + d.Channel + ")");
            sb.AppendLine((en ? "Partial key  : " : "部分产品密钥  : ") + d.PartialKey);
            sb.AppendLine((en ? "Grace days   : " : "剩余宽限期    : ") + d.GraceDays);
            sb.AppendLine((en ? "OA3 key      : " : "主板内嵌密钥  : ") + d.OA3);
            try
            {
                Clipboard.SetText(sb.ToString());
                Ui2.Toast(this, T("已复制到剪贴板", "Copied"), Color.FromArgb(72, 190, 140), 2200);
            }
            catch (Exception ex)
            {
                ActLog(T("复制失败：", "Copy failed: ") + ex.Message);
            }
        }

        // ================= 只读文本窗 =================
        void ActShowText(string title, string body)
        {
            Form f = new Form();
            f.Text = title;
            f.ClientSize = new Size(660, 470);
            f.StartPosition = FormStartPosition.CenterParent;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.BackColor = UiKit.A(31, 35, 41);
            f.Font = new Font("Microsoft YaHei UI", 9F);
            try { f.Icon = UiKit.AppIcon(); } catch (Exception dgAct10) { Diag.Swallow("MainForm.Act.cs:icon", dgAct10); }

            Panel foot = new Panel();
            foot.Dock = DockStyle.Bottom;
            foot.Height = 54;
            foot.BackColor = UiKit.A(30, 34, 41);
            f.Controls.Add(foot);

            TextBox tb = new TextBox();
            tb.Multiline = true;
            tb.ReadOnly = true;
            tb.ScrollBars = ScrollBars.Both;
            tb.WordWrap = false;
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = UiKit.A(25, 29, 36);
            tb.ForeColor = UiKit.A(206, 214, 226);
            tb.Font = new Font("Consolas", 9.5F);
            tb.Dock = DockStyle.Fill;
            tb.Text = body;

            Panel pad = new Panel();
            pad.Dock = DockStyle.Fill;
            pad.BackColor = UiKit.A(25, 29, 36);
            pad.Padding = new Padding(14);
            pad.Controls.Add(tb);
            f.Controls.Add(pad);

            Button cp = MakeBtn(T("复制全文", "Copy"), UiKit.A(59, 130, 246), Color.White, 16, 11, 96, 32);
            cp.Click += delegate
            {
                try { Clipboard.SetText(tb.Text); Ui2.Toast(this, T("已复制", "Copied"), Color.FromArgb(72, 190, 140), 1800); }
                catch (Exception dgAct11) { Diag.Swallow("MainForm.Act.cs:cp", dgAct11); }
            };
            foot.Controls.Add(cp);

            Button cl = MakeBtn(T("关闭", "Close"), UiKit.A(52, 60, 74), UiKit.A(198, 208, 222), 120, 11, 96, 32);
            cl.Click += delegate { f.Close(); };
            foot.Controls.Add(cl);

            try { f.ShowDialog(this); }
            catch (Exception dgAct12) { Diag.Swallow("MainForm.Act.cs:dlg", dgAct12); }
            finally { try { f.Dispose(); } catch (Exception dgAct13) { Diag.Swallow("MainForm.Act.cs:dispose", dgAct13); } }
        }
    }
}
