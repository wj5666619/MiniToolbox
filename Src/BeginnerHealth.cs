using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using Microsoft.Win32;

namespace ShutdownTool
{
    // v19.24：只读体检的数据层。所有检查只读取系统状态，不清理、不写注册表、不下载。
    class HealthItem
    {
        public int Id;
        public int Sev;       // 0 正常 / 1 注意 / 2 建议优先处理
        public string Title;
        public string Detail;
        public string Hint;
        public string Action;      // 空 = 没有处理入口；clean/sys/startup/hub.link/winget
        public string ActionText;
    }

    class HealthReport
    {
        public int Score = 100;
        public int Ok, Warn, Bad;
        public string FocusName = "";
        public readonly List<HealthItem> Items = new List<HealthItem>();
    }

    static class BeginnerHealth
    {
        const long GB = 1024L * 1024L * 1024L;
        const long MB = 1024L * 1024L;

        public static string FocusName(int focus)
        {
            if (focus == 1) return Lang.T("C 盘空间", "C: drive space");
            if (focus == 2) return Lang.T("软件安装", "App install");
            if (focus == 3) return Lang.T("网络连接", "Network");
            if (focus == 0) return Lang.T("新机开荒", "New PC setup");
            return Lang.T("全机快检", "Full check");
        }

        public static HealthReport Run(int focus, Action<string> progress)
        {
            HealthReport r = new HealthReport();
            r.FocusName = FocusName(focus);

            progress(Lang.T("系统与内存", "System and memory"));
            Add(r, CheckSystem());
            progress(Lang.T("系统兼容", "Windows compatibility"));
            Add(r, CheckCompat());
            progress(Lang.T("C 盘空间", "C: drive space"));
            Add(r, CheckDisk());
            progress(Lang.T("临时文件", "Temporary files"));
            Add(r, CheckTemp());
            progress(Lang.T("启动项", "Startup items"));
            Add(r, CheckStartup());
            progress(Lang.T("安全软件", "Security software"));
            Add(r, CheckSecurity());
            progress(Lang.T("网络连接", "Network"));
            Add(r, CheckNetwork());
            progress(Lang.T("安装环境", "Installer"));
            Add(r, CheckInstall());
            progress(Lang.T("设备状态", "Devices"));
            Add(r, CheckDevices());
            progress(Lang.T("待重启更新", "Pending reboot"));
            Add(r, CheckReboot());

            r.Ok = r.Warn = r.Bad = 0;
            for (int i = 0; i < r.Items.Count; i++)
            {
                if (r.Items[i].Sev >= 2) r.Bad++;
                else if (r.Items[i].Sev == 1) r.Warn++;
                else r.Ok++;
            }
            r.Score = 100 - r.Bad * 15 - r.Warn * 6;
            if (r.Score < 0) r.Score = 0;

            // 专项卡把相关检查提到最前；其余仍全部保留，避免“专项”变成盲区。
            int[] order = FocusOrder(focus);
            if (order != null && order.Length > 0)
            {
                List<HealthItem> sorted = new List<HealthItem>();
                for (int k = 0; k < order.Length; k++)
                {
                    HealthItem it = Find(r.Items, order[k]);
                    if (it != null) sorted.Add(it);
                }
                for (int i = 0; i < r.Items.Count; i++)
                    if (!sorted.Contains(r.Items[i])) sorted.Add(r.Items[i]);
                r.Items.Clear();
                r.Items.AddRange(sorted);
            }
            return r;
        }

        static int[] FocusOrder(int focus)
        {
            if (focus == 0) return new int[] { 0, 9, 8, 7, 3, 4, 6, 1, 2, 5 };
            if (focus == 1) return new int[] { 1, 2, 3, 6, 8, 0, 4, 5, 7 };
            if (focus == 2) return new int[] { 6, 2, 1, 8, 5, 4, 0, 3, 7 };
            if (focus == 3) return new int[] { 5, 4, 6, 8, 0, 1, 2, 3, 7 };
            return null;
        }

        static HealthItem Find(List<HealthItem> list, int id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return list[i];
            return null;
        }

        static void Add(HealthReport r, HealthItem it)
        {
            if (it != null) r.Items.Add(it);
        }

        static HealthItem Item(int id, int sev, string title, string detail, string hint)
        {
            HealthItem it = new HealthItem();
            it.Id = id; it.Sev = sev; it.Title = title; it.Detail = detail; it.Hint = hint;
            return it;
        }

        static HealthItem CheckSystem()
        {
            string name = "";
            string ver = "";
            long total = 0, free = 0;
            try
            {
                using (ManagementObjectSearcher se = new ManagementObjectSearcher(
                    "SELECT Caption,Version,TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject mo in se.Get())
                    {
                        name = Convert.ToString(mo["Caption"]).Trim();
                        ver = Convert.ToString(mo["Version"]).Trim();
                        total = ToLong(mo["TotalVisibleMemorySize"]) * 1024L;
                        free = ToLong(mo["FreePhysicalMemory"]) * 1024L;
                    }
                }
            }
            catch (Exception dgH1) { Diag.Swallow("BeginnerHealth.cs:system", dgH1); }
            if (name.Length == 0) name = Environment.OSVersion.VersionString;
            int sev = 0;
            string hint = Lang.T("只读取系统版本和内存，不修改任何设置。", "Read-only OS and memory info.");
            if (total > 0 && total < 4L * GB)
            {
                sev = 1;
                hint = Lang.T("内存小于 4 GB，开多个网页或办公软件容易卡；先别急着加内存，优先关后台和开机自启。",
                    "Under 4 GB RAM; close background apps and startup items first.");
            }
            else if (ver.Length > 0 && ver.StartsWith("6."))
            {
                sev = 1;
                hint = Lang.T("系统版本偏旧，部分新软件会装不上；建议先确认系统是否还能正常更新。",
                    "Older Windows; some new apps may refuse to install.");
            }
            string detail = name;
            if (ver.Length > 0) detail += " · " + ver;
            if (total > 0) detail += Lang.T(" · 内存 ", " · RAM ") + Size(total) + Lang.T("（可用 ", " (free ") + Size(free) + "）";
            return Item(0, sev, Lang.T("系统与内存", "System and memory"), detail, hint);
        }

        static HealthItem CheckCompat()
        {
            SystemCompat.Info i = SystemCompat.Get();
            int sev = 0;
            string hint = Lang.T("Windows 10/11 兼容正常；本工具不写系统设置，也不需要管理员权限。",
                "Windows 10/11 compatible; no system changes and no admin required.");
            if (!i.IsSupported)
            {
                sev = 2;
                hint = Lang.T("本工具只支持 Windows 10/11；当前系统版本过旧，部分功能会启动失败。",
                    "Windows 10/11 only; this build is too old for some tools.");
            }
            else if (i.Build < 17763)
            {
                sev = 1;
                hint = Lang.T("Windows 10 版本低于 1809：OCR、PDF 等系统组件可能不可用，建议更新到 22H2。",
                    "Windows 10 older than 1809; OCR/PDF may be unavailable. Update to 22H2.");
            }
            else if (!i.HasOcr)
            {
                sev = 1;
                hint = Lang.T("系统未安装 OCR 语言包：OCR 取字不可用；可在「设置 → 时间和语言 → 语言和区域」安装。",
                    "No OCR language pack; install one in Settings → Time & Language → Language & Region.");
            }
            string detail = i.FullName;
            if (i.OcrLanguages > 0) detail += Lang.T(" · OCR ", " · OCR ") + i.OcrLanguages + Lang.T(" 种语言", " languages");
            return Item(9, sev, Lang.T("Windows 10/11 兼容", "Windows 10/11 compatibility"), detail, hint);
        }

        static HealthItem CheckDisk()
        {
            try
            {
                string root = Path.GetPathRoot(Environment.SystemDirectory);
                if (root == null || root.Length == 0) root = "C:\\";
                DriveInfo d = new DriveInfo(root);
                long total = d.TotalSize;
                long free = d.AvailableFreeSpace;
                double pct = total > 0 ? free * 100.0 / total : 0;
                int sev = 0;
                string hint = Lang.T("空间够用；仍建议每月看一眼，不让它掉到 10% 以下。", "Enough space; keep it above 10%.");
                if (pct < 10)
                {
                    sev = 2;
                    hint = Lang.T("低于 10% 会让系统更新、临时文件和软件安装接连失败；先清缓存，再搬大文件。",
                        "Below 10% breaks updates, temp files and installs. Clean cache, then move large files.");
                }
                else if (pct < 20)
                {
                    sev = 1;
                    hint = Lang.T("已低于 20%，建议清理缓存并检查下载/视频缓存目录。", "Below 20%; clean cache and download folders.");
                }
                HealthItem it = Item(1, sev, Lang.T("C 盘空间", "C: drive space"),
                    root + Lang.T(" 可用 ", " free ") + Size(free) + " / " + Size(total) + Lang.T("（", " (") + pct.ToString("0.0") + "%）",
                    hint);
                it.Action = "clean"; it.ActionText = Lang.T("去 C 盘清理", "Open Disk Clean");
                return it;
            }
            catch (Exception)
            {
                return Item(1, 1, Lang.T("C 盘空间", "C: drive space"),
                    Lang.T("无法读取 C 盘容量", "Could not read C: capacity"),
                    Lang.T("可能是权限或磁盘异常；可在电脑配置页查看磁盘列表。", "Check the disk list in System."));
            }
        }

        static HealthItem CheckTemp()
        {
            long size = 0;
            int files = 0;
            bool timedOut = false;
            try
            {
                string temp = Path.GetTempPath();
                Stopwatch sw = Stopwatch.StartNew();
                ScanDir(new DirectoryInfo(temp), ref size, ref files, sw, 3500, ref timedOut);
            }
            catch (Exception dgH3) { Diag.Swallow("BeginnerHealth.cs:temp", dgH3); }
            int sev = 0;
            if (size > 5L * GB) sev = 2;
            else if (size > 1500L * MB) sev = 1;
            string detail = Size(size) + Lang.T(" · ", " · ") + files + Lang.T(" 个文件", " files");
            if (timedOut) detail += Lang.T("（扫描超时，仅统计了一部分）", " (scan timed out, partial)");
            string hint = Lang.T("临时文件可以安全清理，但请到 C 盘清理页勾选后再执行；体检本身不会删任何文件。",
                "Temp files are safe to clean, but do it in Disk Clean; this check deletes nothing.");
            HealthItem it = Item(2, sev, Lang.T("临时文件", "Temporary files"), detail, hint);
            if (sev > 0) { it.Action = "clean"; it.ActionText = Lang.T("去清理", "Open Clean"); }
            return it;
        }

        static void ScanDir(DirectoryInfo dir, ref long size, ref int files, Stopwatch sw, int limitMs, ref bool timedOut)
        {
            if (dir == null || timedOut || sw.ElapsedMilliseconds > limitMs) { timedOut = true; return; }
            try
            {
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return;
            }
            catch { return; }
            FileInfo[] fs;
            try { fs = dir.GetFiles(); } catch { fs = new FileInfo[0]; }
            for (int i = 0; i < fs.Length; i++)
            {
                if (sw.ElapsedMilliseconds > limitMs) { timedOut = true; return; }
                try { size += fs[i].Length; files++; } catch { }
            }
            DirectoryInfo[] ds;
            try { ds = dir.GetDirectories(); } catch { ds = new DirectoryInfo[0]; }
            for (int i = 0; i < ds.Length; i++)
                ScanDir(ds[i], ref size, ref files, sw, limitMs, ref timedOut);
        }

        static HealthItem CheckStartup()
        {
            int hklm = CountRun(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run")
                     + CountRun(Registry.LocalMachine, @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run");
            int hkcu = CountRun(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run");
            int folder = CountStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup))
                       + CountStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
            int total = hklm + hkcu + folder;
            int sev = 0;
            if (total > 25) sev = 2;
            else if (total > 15) sev = 1;
            string hint = Lang.T("启动项多会拖慢开机；到启动项管理里逐个禁用，不确定的先别动。",
                "Too many startup items slow boot; disable one by one, leave unknown ones alone.");
            HealthItem it = Item(3, sev, Lang.T("启动项", "Startup items"),
                Lang.T("共 ", "Total ") + total + Lang.T(" 项（系统 ", " (system ") + hklm + Lang.T(" / 当前用户 ", " / user ") + hkcu
                + Lang.T(" / 启动文件夹 ", " / startup folder ") + folder + "）", hint);
            it.Action = "startup"; it.ActionText = Lang.T("管理启动项", "Manage startup");
            return it;
        }

        static int CountRun(RegistryKey root, string path)
        {
            RegistryKey k = null;
            try
            {
                k = root.OpenSubKey(path, false);
                return k == null ? 0 : k.ValueCount;
            }
            catch { return 0; }
            finally { try { if (k != null) k.Close(); } catch { } }
        }

        static int CountStartupFolder(string path)
        {
            int n = 0;
            try
            {
                if (path == null || path.Length == 0 || !Directory.Exists(path)) return 0;
                DirectoryInfo d = new DirectoryInfo(path);
                FileInfo[] fs = d.GetFiles();
                for (int i = 0; i < fs.Length; i++)
                {
                    string ext = fs[i].Extension.ToLowerInvariant();
                    if (ext == ".lnk" || ext == ".url" || ext == ".exe" || ext == ".bat" || ext == ".cmd") n++;
                }
            }
            catch (Exception dgH4) { Diag.Swallow("BeginnerHealth.cs:startupfolder", dgH4); }
            return n;
        }

        static HealthItem CheckSecurity()
        {
            int count = 0;
            string names = "";
            bool multiple = false;
            try
            {
                using (ManagementObjectSearcher se = new ManagementObjectSearcher(
                    "root\\SecurityCenter2", "SELECT displayName,productState FROM AntiVirusProduct"))
                {
                    foreach (ManagementObject mo in se.Get())
                    {
                        string nm = Convert.ToString(mo["displayName"]).Trim();
                        if (nm.Length == 0) continue;
                        count++;
                        if (names.Length > 0) names += "、";
                        names += nm;
                    }
                }
            }
            catch (Exception dgH5) { Diag.Swallow("BeginnerHealth.cs:security", dgH5); }
            int sev = 0;
            if (count == 0)
            {
                sev = 2;
                names = Lang.T("未检测到安全软件", "No security software detected");
            }
            else if (count > 1)
            {
                sev = 1;
                multiple = true;
            }
            string hint = multiple
                ? Lang.T("检测到多个安全软件，可能互相拦截；保留一个主力防护即可。", "Multiple security products may block each other.")
                : (count == 0
                    ? Lang.T("没有读到杀毒软件状态；先确认 Windows 安全中心是否被关闭。", "Check whether Windows Security is turned off.")
                    : Lang.T("只读取安全中心状态，不打开、不关闭任何防护。", "Read-only security status."));
            return Item(4, sev, Lang.T("安全软件", "Security software"),
                Lang.T("检测到 ", "Detected ") + count + Lang.T(" 个：", " product(s): ") + names, hint);
        }

        static HealthItem CheckNetwork()
        {
            string detail = "";
            int sev = 0;
            string hint = Lang.T("只读取网卡和网关状态，不修改 DNS、代理或防火墙。", "Read-only adapter and gateway status.");
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                NetworkInterface active = null;
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface ni = nics[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    active = ni; break;
                }
                if (active == null)
                {
                    sev = 2;
                    detail = Lang.T("没有已连接的网络适配器", "No connected network adapter");
                    hint = Lang.T("先检查网线、Wi-Fi 开关和飞行模式；网卡驱动异常也会这样。", "Check cable, Wi-Fi and airplane mode.");
                }
                else
                {
                    string nm = active.Name;
                    string type = active.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                        ? Lang.T("Wi-Fi", "Wi-Fi") : Lang.T("有线", "Ethernet");
                    long mbps = 0;
                    try { mbps = active.Speed / 1000000L; } catch { }
                    detail = Lang.T("已连接：", "Connected: ") + type + " · " + nm + (mbps > 0 ? " · " + mbps + " Mbps" : "");
                    IPAddress gateway = null;
                    try
                    {
                        IPInterfaceProperties ip = active.GetIPProperties();
                        GatewayIPAddressInformationCollection gw = ip.GatewayAddresses;
                        for (int i = 0; i < gw.Count; i++)
                        {
                            IPAddress a = gw[i].Address;
                            if (a != null && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) { gateway = a; break; }
                        }
                    }
                    catch (Exception dgH6) { Diag.Swallow("BeginnerHealth.cs:gateway", dgH6); }
                    if (gateway != null)
                    {
                        try
                        {
                            PingReply pr = new Ping().Send(gateway, 900);
                            if (pr != null && pr.Status == IPStatus.Success)
                                detail += Lang.T(" · 网关 ", " · gateway ") + pr.RoundtripTime + " ms";
                            else
                            {
                                sev = 1;
                                detail += Lang.T(" · 网关无响应", " · gateway no reply");
                                hint = Lang.T("网卡连着但网关不通，常见于路由器/光猫或 IP 冲突；先重启路由器，再查网卡体检。",
                                    "Adapter is up but gateway is unreachable; reboot the router, then check the adapter.");
                            }
                        }
                        catch (Exception dgH7) { Diag.Swallow("BeginnerHealth.cs:ping", dgH7); }
                    }
                    bool proxyOn = false;
                    string proxy = "";
                    try
                    {
                        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings", false))
                        {
                            if (k != null)
                            {
                                proxyOn = Convert.ToInt32(k.GetValue("ProxyEnable", 0)) != 0;
                                object pv = k.GetValue("ProxyServer", null);
                                if (pv != null) proxy = Convert.ToString(pv);
                            }
                        }
                    }
                    catch (Exception dgH8) { Diag.Swallow("BeginnerHealth.cs:proxy", dgH8); }
                    if (proxyOn)
                    {
                        if (sev < 1) sev = 1;
                        detail += Lang.T(" · 系统代理已开启", " · system proxy on");
                        hint = Lang.T("代理可能导致浏览器能上网、软件不能更新；到资源中枢的网卡体检里确认。",
                            "A proxy can make browsers work while apps fail; check it in the network kit.");
                    }
                }
            }
            catch (Exception)
            {
                sev = 1;
                detail = Lang.T("网络状态读取失败", "Could not read network status");
                hint = Lang.T("可能是系统服务异常；可到资源中枢的网卡体检再查一次。", "Try the network kit in Resource Hub.");
            }
            HealthItem it = Item(5, sev, Lang.T("网络连接", "Network"), detail, hint);
            if (sev > 0) { it.Action = "hub.link"; it.ActionText = Lang.T("打开网卡体检", "Open network kit"); }
            return it;
        }

        static HealthItem CheckInstall()
        {
            bool winget = false;
            try
            {
                string w = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Microsoft\WindowsApps\winget.exe");
                winget = File.Exists(w);
                if (!winget)
                {
                    string w2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        @"WindowsApps\winget.exe");
                    winget = File.Exists(w2);
                }
            }
            catch (Exception dgH10) { Diag.Swallow("BeginnerHealth.cs:winget", dgH10); }
            bool msi = false;
            try { msi = File.Exists(Path.Combine(Environment.SystemDirectory, "msiexec.exe")); }
            catch (Exception dgH11) { Diag.Swallow("BeginnerHealth.cs:msi", dgH11); }
            long free = 0;
            try { free = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).AvailableFreeSpace; }
            catch (Exception dgH12) { Diag.Swallow("BeginnerHealth.cs:installfree", dgH12); }
            int sev = 0;
            if (!msi) sev = 2;
            else if (!winget) sev = 1;
            else if (free < 2L * GB) sev = 2;
            string detail = (winget ? Lang.T("winget 可用", "winget available") : Lang.T("winget 未找到", "winget missing"))
                + Lang.T(" · Windows Installer ", " · Windows Installer ") + (msi ? Lang.T("可用", "available") : Lang.T("缺失", "missing"))
                + Lang.T(" · C 盘可用 ", " · C: free ") + Size(free);
            string hint = Lang.T("装不上常见原因：C 盘/临时目录满、安装服务被安全软件拦截、下载源不可达。",
                "Common causes: low disk/temp space, security software blocking, or unreachable download source.");
            HealthItem it = Item(6, sev, Lang.T("安装环境", "Installer"), detail, hint);
            it.Action = "winget"; it.ActionText = Lang.T("打开软件安装", "Open Install Apps");
            return it;
        }

        static HealthItem CheckDevices()
        {
            int count = 0;
            string names = "";
            try
            {
                using (ManagementObjectSearcher se = new ManagementObjectSearcher(
                    "SELECT Name,ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                {
                    foreach (ManagementObject mo in se.Get())
                    {
                        string nm = Convert.ToString(mo["Name"]).Trim();
                        count++;
                        if (nm.Length > 0 && names.Length < 120)
                        {
                            if (names.Length > 0) names += "、";
                            names += nm;
                        }
                    }
                }
            }
            catch (Exception dgH13) { Diag.Swallow("BeginnerHealth.cs:devices", dgH13); }
            int sev = count > 0 ? 1 : 0;
            string detail = count == 0
                ? Lang.T("没有发现带黄色感叹号的设备", "No devices with errors")
                : Lang.T("发现 ", "Found ") + count + Lang.T(" 个设备异常：", " device issue(s): ") + names;
            string hint = Lang.T("设备异常不一定影响使用；先看电脑配置页的详情，别急着重装驱动。",
                "Device warnings do not always matter; check details before reinstalling drivers.");
            HealthItem it = Item(7, sev, Lang.T("设备状态", "Devices"), detail, hint);
            if (sev > 0) { it.Action = "sys"; it.ActionText = Lang.T("查看配置", "Open System"); }
            return it;
        }

        static HealthItem CheckReboot()
        {
            bool pending = false;
            try
            {
                pending = KeyExists(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")
                       || KeyExists(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");
            }
            catch (Exception dgH14) { Diag.Swallow("BeginnerHealth.cs:reboot", dgH14); }
            string detail = pending ? Lang.T("有更新等待重启", "Updates are waiting for a reboot")
                                    : Lang.T("没有待重启的更新", "No pending reboot");
            string hint = pending
                ? Lang.T("重启前先保存工作；体检不会替你重启。", "Save your work first; this check will not reboot.")
                : Lang.T("只读取更新标记，不触发更新或重启。", "Read-only update flags.");
            return Item(8, pending ? 1 : 0, Lang.T("待重启更新", "Pending reboot"), detail, hint);
        }

        static bool KeyExists(RegistryKey root, string path)
        {
            RegistryKey k = null;
            try { k = root.OpenSubKey(path, false); return k != null; }
            catch { return false; }
            finally { try { if (k != null) k.Close(); } catch { } }
        }

        static long ToLong(object o)
        {
            try { return o == null ? 0 : Convert.ToInt64(o); } catch { return 0; }
        }

        static string Size(long bytes)
        {
            if (bytes >= GB) return (bytes / (double)GB).ToString("0.0") + " GB";
            if (bytes >= MB) return (bytes / (double)MB).ToString("0") + " MB";
            return bytes + " B";
        }
    }
}


