using System;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>v19.35.3 显示亮度与默认播放设备：WMI + Core Audio，不装驱动。</summary>
    static class DisplayAudioCore
    {
        public class MonitorInfo
        {
            public string Instance;
            public string Name;
            public int Current;
            public IntPtr Handle;
            public uint Min;
            public uint Max;
        }

        public class AudioInfo
        {
            public string Id;
            public string Name;
            public bool IsDefault;
        }

        public static List<MonitorInfo> Monitors()
        {
            List<MonitorInfo> list = new List<MonitorInfo>();
            try
            {
                ManagementObjectSearcher s = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM WmiMonitorBrightness");
                foreach (ManagementObject mo in s.Get())
                {
                    MonitorInfo m = new MonitorInfo();
                    try { m.Instance = Convert.ToString(mo["InstanceName"]); } catch { m.Instance = ""; }
                    try { m.Current = Convert.ToInt32(mo["CurrentBrightness"]); } catch { m.Current = 0; }
                    m.Name = "内置屏 " + (list.Count + 1);
                    list.Add(m);
                }
            }
            catch { }
            CountDdc(list);
            return list;
        }

        static void CountDdc(List<MonitorInfo> list)
        {
            try
            {
                MonitorEnumProc cb = delegate (IntPtr hMon, IntPtr hdc, ref RECT rect, IntPtr data)
                {
                    uint min = 0, cur = 0, max = 0;
                    if (GetMonitorBrightness(hMon, out min, out cur, out max))
                    {
                        MonitorInfo m = new MonitorInfo();
                        m.Handle = hMon;
                        m.Min = min;
                        m.Max = max;
                        m.Current = (int)cur;
                        m.Name = "外接屏 " + (list.Count + 1);
                        list.Add(m);
                    }
                    return true;
                };
                EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            }
            catch { }
        }

        public static string SetBrightness(MonitorInfo m, int percent)
        {
            if (percent < 0) percent = 0;
            if (percent > 100) percent = 100;
            if (m == null) return "没有选中显示器。";
            if (m.Handle != IntPtr.Zero)
            {
                try
                {
                    uint v = m.Min;
                    if (m.Max > m.Min) v = m.Min + (uint)((m.Max - m.Min) * percent / 100);
                    if (SetMonitorBrightness(m.Handle, v)) return "亮度已设为 " + percent + "%";
                    return "外接屏拒绝了 DDC/CI 亮度命令，请用显示器按键。";
                }
                catch (Exception ex) { return "设置亮度失败：" + ex.Message; }
            }
            try
            {
                ManagementObjectSearcher s = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM WmiMonitorBrightnessMethods");
                foreach (ManagementObject mo in s.Get())
                {
                    string name = "";
                    try { name = Convert.ToString(mo["InstanceName"]); } catch { }
                    if (m.Instance.Length > 0 && name.Length > 0 && name != m.Instance) continue;
                    mo.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
                    return "亮度已设为 " + percent + "%";
                }
                return "没有找到可调亮度的显示器。";
            }
            catch (Exception ex)
            {
                return "设置亮度失败：" + ex.Message;
            }
        }

        public static List<AudioInfo> AudioDevices()
        {
            List<AudioInfo> list = new List<AudioInfo>();
            try
            {
                IMMDeviceEnumerator en = (IMMDeviceEnumerator)Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                string defId = "";
                IMMDevice def;
                if (en.GetDefaultAudioEndpoint(0, 0, out def) == 0 && def != null)
                {
                    try { def.GetId(out defId); } catch { }
                    Marshal.ReleaseComObject(def);
                }
                IMMDeviceCollection col;
                if (en.EnumAudioEndpoints(0, 1, out col) != 0 || col == null) return list;
                int count = 0;
                col.GetCount(out count);
                for (int i = 0; i < count; i++)
                {
                    IMMDevice dev;
                    if (col.Item(i, out dev) != 0 || dev == null) continue;
                    AudioInfo a = new AudioInfo();
                    try { dev.GetId(out a.Id); } catch { a.Id = ""; }
                    a.Name = FriendlyName(dev);
                    if (a.Name.Length == 0) a.Name = a.Id;
                    a.IsDefault = a.Id.Length > 0 && string.Equals(a.Id, defId, StringComparison.OrdinalIgnoreCase);
                    list.Add(a);
                    Marshal.ReleaseComObject(dev);
                }
                Marshal.ReleaseComObject(col);
                Marshal.ReleaseComObject(en);
            }
            catch { }
            return list;
        }

        static string FriendlyName(IMMDevice dev)
        {
            try
            {
                IPropertyStore store;
                if (dev.OpenPropertyStore(0, out store) != 0 || store == null) return "";
                PROPERTYKEY key = new PROPERTYKEY();
                key.fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");
                key.pid = 14;
                PROPVARIANT pv;
                string name = "";
                if (store.GetValue(ref key, out pv) == 0)
                {
                    if (pv.vt == 31 && pv.p != IntPtr.Zero) name = Marshal.PtrToStringUni(pv.p);
                    PropVariantClear(ref pv);
                }
                Marshal.ReleaseComObject(store);
                return name;
            }
            catch { return ""; }
        }

        public static string SetDefaultAudio(string id)
        {
            try
            {
                IPolicyConfig policy = (IPolicyConfig)Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")));
                int hr = 0;
                for (int role = 0; role < 3; role++)
                {
                    int r = policy.SetDefaultEndpoint(id, role);
                    if (r != 0) hr = r;
                }
                Marshal.ReleaseComObject(policy);
                if (hr != 0) return "切换失败：HRESULT 0x" + hr.ToString("X8");
                return "默认播放设备已切换。";
            }
            catch (Exception ex)
            {
                return "切换失败：" + ex.Message;
            }
        }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice(string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore properties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out int state);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int Commit();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPERTYKEY
        {
            public Guid fmtid;
            public int pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROPVARIANT
        {
            public ushort vt;
            public ushort wReserved1;
            public ushort wReserved2;
            public ushort wReserved3;
            public IntPtr p;
            public int p2;
        }

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PROPVARIANT pvar);

        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool GetMonitorBrightness(IntPtr monitor, out uint minimum, out uint current, out uint maximum);

        [DllImport("dxva2.dll", SetLastError = true)]
        static extern bool SetMonitorBrightness(IntPtr monitor, uint brightness);

        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat(string device, IntPtr format);
            [PreserveSig] int GetDeviceFormat(string device, bool isDefault, IntPtr format);
            [PreserveSig] int ResetDeviceFormat(string device);
            [PreserveSig] int SetDeviceFormat(string device, IntPtr endpointFormat, IntPtr mixFormat);
            [PreserveSig] int GetProcessingPeriod(string device, bool isDefault, IntPtr defaultPeriod, IntPtr minimumPeriod);
            [PreserveSig] int SetProcessingPeriod(string device, IntPtr period);
            [PreserveSig] int GetShareMode(string device, IntPtr mode);
            [PreserveSig] int SetShareMode(string device, IntPtr mode);
            [PreserveSig] int GetPropertyValue(string device, bool store, ref PROPERTYKEY key, IntPtr value);
            [PreserveSig] int SetPropertyValue(string device, bool store, ref PROPERTYKEY key, IntPtr value);
            [PreserveSig] int SetDefaultEndpoint(string device, int role);
            [PreserveSig] int SetEndpointVisibility(string device, int visible);
        }
    }

    class DisplayAudioForm : Form
    {
        ComboBox monitors;
        ComboBox levels;
        Button applyBtn;
        Label brightState;
        ComboBox audio;
        Label audioState;
        TextBox log;
        List<DisplayAudioCore.MonitorInfo> monitorList;
        List<DisplayAudioCore.AudioInfo> audioList;
        volatile bool busy;

        public DisplayAudioForm()
        {
            Text = "显示与音频 · 栖岚匣";
            BackColor = EnhanceUi.BG;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 560);
            MinimumSize = new Size(760, 560);
            ShowIcon = false;
            MaximizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            Shown += delegate { try { UiKit.DarkCaption(this); } catch { } };

            EnhanceUi.Head(this, "显示与音频", "屏幕亮度走 WMI；默认播放设备走 Core Audio；不装驱动、不改系统音频服务");

            Label lm = Lbl("可调亮度显示器", 24, 100, 280);
            Controls.Add(lm);
            monitors = Combo(24, 122, 470);
            Controls.Add(monitors);
            levels = Combo(504, 122, 100);
            for (int i = 0; i <= 100; i += 5) levels.Items.Add(i);
            levels.SelectedIndex = 10;
            Controls.Add(levels);
            applyBtn = EnhanceUi.Btn("应用亮度", EnhanceUi.CYAN, 614, 121, 110, 30);
            applyBtn.Enabled = false;
            applyBtn.Click += delegate { ApplyBrightness(); };
            Controls.Add(applyBtn);
            brightState = Lbl("未扫描", 24, 158, 700);
            Controls.Add(brightState);

            Label la = Lbl("默认播放设备", 24, 198, 280);
            Controls.Add(la);
            audio = Combo(24, 220, 560);
            Controls.Add(audio);
            Button aset = EnhanceUi.Btn("设为默认", EnhanceUi.CYAN, 594, 219, 120, 30);
            aset.Click += delegate { SetAudio(); };
            Controls.Add(aset);
            Button refresh = EnhanceUi.Btn("刷新设备", UiKit.A(51, 65, 85), 24, 260, 110, 30);
            refresh.Click += delegate { LoadAll(); };
            Controls.Add(refresh);
            audioState = Lbl("未扫描", 144, 266, 590);
            Controls.Add(audioState);

            Label hint = new Label();
            hint.Text = "注意：笔记本内置屏通常支持 WMI 亮度；外接显示器多走 DDC/CI，本机不支持时请用显示器按键。";
            hint.ForeColor = UiKit.A(120, 132, 150);
            hint.Font = new Font("Microsoft YaHei UI", 8.5F);
            hint.Location = new Point(24, 306);
            hint.Size = new Size(700, 36);
            Controls.Add(hint);

            log = EnhanceUi.Multi(24, 356, 700, 130);
            Controls.Add(log);

            Label foot = Lbl("就绪", 24, 500, 700);
            foot.ForeColor = EnhanceUi.SUB;
            Controls.Add(foot);
            Shown += delegate { LoadAll(); };
        }

        static Label Lbl(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.ForeColor = EnhanceUi.SUB;
            l.Font = new Font("Microsoft YaHei UI", 8.5F);
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            return l;
        }

        static ComboBox Combo(int x, int y, int w)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.BackColor = EnhanceUi.INPUT;
            c.ForeColor = EnhanceUi.TEXT;
            c.Font = new Font("Microsoft YaHei UI", 9F);
            c.Location = new Point(x, y);
            c.Size = new Size(w, 28);
            return c;
        }

        void LoadAll()
        {
            if (busy) return;
            busy = true;
            brightState.Text = "扫描中…";
            audioState.Text = "扫描中…";
            Thread th = new Thread(delegate ()
            {
                List<DisplayAudioCore.MonitorInfo> ms = DisplayAudioCore.Monitors();
                List<DisplayAudioCore.AudioInfo> ads = DisplayAudioCore.AudioDevices();
                Ui(delegate
                {
                    monitorList = ms;
                    monitors.Items.Clear();
                    for (int i = 0; i < ms.Count; i++)
                    {
                        monitors.Items.Add((i + 1) + " · " + ms[i].Name + "（当前 " + ms[i].Current + "%）");
                    }
                    if (ms.Count > 0)
                    {
                        monitors.SelectedIndex = 0;
                        levels.SelectedIndex = Math.Max(0, Math.Min(20, ms[0].Current / 5));
                        brightState.Text = ms.Count + " 个显示器可调亮度。";
                    }
                    else
                    {
                        brightState.Text = "未检测到可调亮度显示器（WMI / DDC/CI 均不支持）。";
                    }
                    applyBtn.Enabled = ms.Count > 0;

                    audioList = ads;
                    audio.Items.Clear();
                    for (int i = 0; i < ads.Count; i++)
                    {
                        audio.Items.Add((ads[i].IsDefault ? "★ " : "  ") + ads[i].Name);
                    }
                    if (ads.Count > 0)
                    {
                        for (int i = 0; i < ads.Count; i++) if (ads[i].IsDefault) { audio.SelectedIndex = i; break; }
                        if (audio.SelectedIndex < 0) audio.SelectedIndex = 0;
                        audioState.Text = ads.Count + " 个播放设备；★ 为当前默认。";
                    }
                    else audioState.Text = "未检测到播放设备。";
                    busy = false;
                    AppendLog("设备扫描完成：显示器 " + ms.Count + "，音频 " + ads.Count + "。");
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "显示器";
            int slash = s.LastIndexOf('\\');
            return slash >= 0 ? s.Substring(slash + 1) : s;
        }

        void ApplyBrightness()
        {
            if (busy || monitorList == null) return;
            int idx = monitors.SelectedIndex;
            if (idx < 0 || idx >= monitorList.Count) { MessageBox.Show(this, "先选择一个显示器。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            int level = levels.SelectedIndex * 5;
            string r = DisplayAudioCore.SetBrightness(monitorList[idx], level);
            brightState.Text = r;
            AppendLog(r);
            if (r.IndexOf("已设为", StringComparison.OrdinalIgnoreCase) >= 0) LoadAll();
        }

        void SetAudio()
        {
            if (busy || audioList == null) return;
            int idx = audio.SelectedIndex;
            if (idx < 0 || idx >= audioList.Count) { MessageBox.Show(this, "先选择一个播放设备。", "栖岚匣", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (MessageBox.Show(this, "把默认播放设备切换为？\n\n" + audioList[idx].Name, "栖岚匣", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string r = DisplayAudioCore.SetDefaultAudio(audioList[idx].Id);
            audioState.Text = r;
            AppendLog(r);
            if (r.IndexOf("已切换", StringComparison.OrdinalIgnoreCase) >= 0) LoadAll();
        }

        void AppendLog(string s)
        {
            try { log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s + "\r\n"); }
            catch { }
        }

        void Ui(Action a)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch { }
        }
    }
}
