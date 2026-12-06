using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ShutdownTool
{
    // v19.48：Tools3000 的全局输入能力按行为独立实现，不复制其源码。
    // 默认全部关闭；只有用户显式开启后才安装 WH_KEYBOARD_LL / WH_MOUSE_LL，
    // 关闭时立刻卸载钩子，不常驻后台，也不改系统键盘布局。
    static class PowerKeys
    {
        public static bool CapsEnabled = false;
        public static bool ExpandEnabled = false;
        public static bool GestureEnabled = false;
        public static string LastError = "";

        static readonly Dictionary<string, string> snippets = new Dictionary<string, string>();
        static string snippetText = "";
        static bool capsHeld = false;
        static string buffer = "";
        static IntPtr kHook = IntPtr.Zero;
        static IntPtr mHook = IntPtr.Zero;
        static LowLevelKeyboardProc kProc;
        static LowLevelMouseProc mProc;

        // 鼠标手势
        static bool rightDown = false;
        static bool dragging = false;
        static int startX, startY, lastX, lastY;
        static long lastMoveTick = 0;
        static string path = "";

        const int WH_KEYBOARD_LL = 13;
        const int WH_MOUSE_LL = 14;
        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;
        const int WM_SYSKEYDOWN = 0x0104;
        const int WM_SYSKEYUP = 0x0105;
        const int WM_RBUTTONDOWN = 0x0204;
        const int WM_RBUTTONUP = 0x0205;
        const int WM_MOUSEMOVE = 0x0200;
        const int LLKHF_INJECTED = 0x10;
        const int LLMHF_INJECTED = 0x01;

        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT
        {
            public int type;
            public InputUnion u;
        }

        delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        const int INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_KEYUP = 0x0002;
        const uint KEYEVENTF_UNICODE = 0x0004;

        public static readonly string[] DefaultSnippetLines = new string[]
        {
            ";date=今天 {date}",
            ";time=现在 {time}",
            ";now={datetime}",
            ";sig=—— 栖岚匣，轻量但不将就",
            ";mail=your@mail.com"
        };

        public static void ApplyFromConfig()
        {
            LoadSnippets(Cfg.Get("power.snippets", ""));
            Apply(Cfg.GetBool("power.caps", false), Cfg.GetBool("power.expand", false), Cfg.GetBool("power.gesture", false));
        }

        public static void Apply(bool caps, bool expand, bool gesture)
        {
            LastError = "";
            CapsEnabled = caps;
            ExpandEnabled = expand;
            GestureEnabled = gesture;
            if (!caps) capsHeld = false;
            if (!expand) buffer = "";

            bool needKeyboard = caps || expand;
            try
            {
                if (needKeyboard && kHook == IntPtr.Zero)
                {
                    kProc = KbHook;
                    kHook = SetWindowsHookEx(WH_KEYBOARD_LL, kProc, GetModuleHandle(null), 0);
                    if (kHook == IntPtr.Zero) LastError = "键盘钩子安装失败（错误 " + Marshal.GetLastWin32Error() + "）";
                }
                else if (!needKeyboard && kHook != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(kHook);
                    kHook = IntPtr.Zero;
                    kProc = null;
                }
            }
            catch (Exception ex) { LastError = "键盘钩子异常：" + ex.Message; }

            try
            {
                if (gesture && mHook == IntPtr.Zero)
                {
                    mProc = MsHook;
                    mHook = SetWindowsHookEx(WH_MOUSE_LL, mProc, GetModuleHandle(null), 0);
                    if (mHook == IntPtr.Zero) LastError += " 鼠标钩子安装失败（错误 " + Marshal.GetLastWin32Error() + "）";
                }
                else if (!gesture && mHook != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(mHook);
                    mHook = IntPtr.Zero;
                    mProc = null;
                }
            }
            catch (Exception ex) { LastError += " 鼠标钩子异常：" + ex.Message; }

            if (NeedKeyboard() && kHook == IntPtr.Zero) { CapsEnabled = false; ExpandEnabled = false; }
            if (GestureEnabled && mHook == IntPtr.Zero) GestureEnabled = false;
        }

        static bool NeedKeyboard() { return CapsEnabled || ExpandEnabled; }

        public static string StatusLine()
        {
            string s = "CapsLayer " + (CapsEnabled ? "开" : "关")
                + " · 文本扩展 " + (ExpandEnabled ? "开" : "关")
                + " · 鼠标手势 " + (GestureEnabled ? "开" : "关");
            if (LastError.Length > 0) s += " · " + LastError;
            return s;
        }

        public static void LoadSnippets(string text)
        {
            snippetText = text == null ? "" : text;
            snippets.Clear();
            string[] lines = snippetText.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0 || eq >= line.Length - 1) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k.Length > 0) snippets[k] = v;
            }
            if (snippets.Count == 0) ResetSnippets(false);
        }

        public static void ResetSnippets(bool save)
        {
            snippetText = string.Join("\r\n", DefaultSnippetLines);
            snippets.Clear();
            for (int i = 0; i < DefaultSnippetLines.Length; i++)
            {
                string line = DefaultSnippetLines[i];
                int eq = line.IndexOf('=');
                if (eq > 0) snippets[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
            if (save) Cfg.Set("power.snippets", snippetText);
        }

        public static string SnippetsText()
        {
            if (snippetText.Length == 0) ResetSnippets(false);
            return snippetText;
        }

        public static string ExpandForTest(string trigger)
        {
            string v;
            return snippets.TryGetValue(trigger, out v) ? Resolve(v) : "";
        }

        public static int CapsMapForTest(int vk) { return CapsMap(vk); }

        public static string NormalizeGestureForTest(string raw) { return NormalizeGesture(raw); }

        static IntPtr KbHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return CallNextHookEx(kHook, nCode, wParam, lParam);
            try
            {
                KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                if ((k.flags & LLKHF_INJECTED) != 0) return CallNextHookEx(kHook, nCode, wParam, lParam);
                bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                bool up = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;
                int vk = (int)k.vkCode;

                if (CapsEnabled)
                {
                    if (vk == 0x14)
                    {
                        capsHeld = down;
                        buffer = "";
                        return (IntPtr)1;
                    }
                    if (capsHeld && (down || up))
                    {
                        int mapped = CapsMap(vk);
                        if (mapped != 0)
                        {
                            SendVk(mapped, down);
                            return (IntPtr)1;
                        }
                    }
                }

                if (ExpandEnabled && down && HandleKey(vk, true)) return (IntPtr)1;
                if (ExpandEnabled && up) { /* 不拦截普通按键的抬起 */ }
            }
            catch { }
            return CallNextHookEx(kHook, nCode, wParam, lParam);
        }

        static bool HandleKey(int vk, bool down)
        {
            bool ctrl = (GetAsyncKeyState(0x11) & 0x8000) != 0;
            bool alt = (GetAsyncKeyState(0x12) & 0x8000) != 0;
            bool win = (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0;
            if (ctrl || alt || win) { buffer = ""; return false; }

            bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
            if (vk == 0x08) { if (buffer.Length > 0) buffer = buffer.Substring(0, buffer.Length - 1); return false; }
            if (vk == 0x1B) { buffer = ""; return false; }
            if (vk == 0x25 || vk == 0x26 || vk == 0x27 || vk == 0x28 || vk == 0x24 || vk == 0x23 || vk == 0x2E)
            { buffer = ""; return false; }

            if (vk == 0x20 || vk == 0x09 || vk == 0x0D)
            {
                string hit = FindTrigger(buffer);
                if (hit.Length > 0)
                {
                    string rep = Resolve(snippets[hit]);
                    buffer = "";
                    TypeExpansion(rep, hit.Length, vk);
                    return true;
                }
                buffer = "";
                return false;
            }

            char c = VkToChar(vk, shift);
            if (c != 0) { buffer += c; if (buffer.Length > 48) buffer = buffer.Substring(buffer.Length - 48); }
            return false;
        }

        static string FindTrigger(string buf)
        {
            string best = "";
            foreach (KeyValuePair<string, string> kv in snippets)
            {
                if (kv.Key.Length == 0) continue;
                if (buf.EndsWith(kv.Key, StringComparison.Ordinal) && kv.Key.Length >= best.Length) best = kv.Key;
            }
            return best;
        }

        static char VkToChar(int vk, bool shift)
        {
            if (vk >= 65 && vk <= 90) return shift ? (char)vk : char.ToLowerInvariant((char)vk);
            if (vk >= 48 && vk <= 57)
            {
                if (!shift) return (char)vk;
                string s = ")!@#$%^&*(";
                return s[vk - 48];
            }
            switch (vk)
            {
                case 186: return shift ? ':' : ';';
                case 187: return shift ? '+' : '=';
                case 188: return shift ? '<' : ',';
                case 189: return shift ? '_' : '-';
                case 190: return shift ? '>' : '.';
                case 191: return shift ? '?' : '/';
                case 192: return shift ? '~' : '`';
                case 219: return shift ? '{' : '[';
                case 220: return shift ? '|' : '\\';
                case 221: return shift ? '}' : ']';
                case 222: return shift ? '"' : '\'';
            }
            return '\0';
        }

        static int CapsMap(int vk)
        {
            switch (vk)
            {
                case 0x49: return 0x26; // I 上
                case 0x4A: return 0x25; // J 左
                case 0x4B: return 0x28; // K 下
                case 0x4C: return 0x27; // L 右
                case 0x55: return 0x24; // U Home
                case 0x4F: return 0x23; // O End
                case 0x48: return 0x08; // H Backspace
                case 0x4E: return 0x2E; // N Delete
                case 0x20: return 0x0D; // Space Enter
            }
            return 0;
        }

        static void TypeExpansion(string text, int triggerLen, int delimiterVk)
        {
            try
            {
                for (int i = 0; i < triggerLen; i++) { SendVk(0x08, true); SendVk(0x08, false); }
                SendText(text == null ? "" : text);
                if (delimiterVk != 0) { SendVk(delimiterVk, true); SendVk(delimiterVk, false); }
            }
            catch { }
        }

        static void SendText(string text)
        {
            if (text == null || text.Length == 0) return;
            List<INPUT> list = new List<INPUT>();
            for (int i = 0; i < text.Length; i++)
            {
                INPUT down = new INPUT();
                down.type = INPUT_KEYBOARD;
                down.u.ki.wVk = 0;
                down.u.ki.wScan = (ushort)text[i];
                down.u.ki.dwFlags = KEYEVENTF_UNICODE;
                list.Add(down);
                INPUT up = new INPUT();
                up.type = INPUT_KEYBOARD;
                up.u.ki.wVk = 0;
                up.u.ki.wScan = (ushort)text[i];
                up.u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                list.Add(up);
            }
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        static void SendVk(int vk, bool down)
        {
            keybd_event((byte)vk, 0, down ? 0 : KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        static void SendShortcut(int modifier, int vk)
        {
            if (modifier != 0) SendVk(modifier, true);
            SendVk(vk, true);
            SendVk(vk, false);
            if (modifier != 0) SendVk(modifier, false);
        }

        static void SendShortcut2(int modifier1, int modifier2, int vk)
        {
            SendVk(modifier1, true);
            SendVk(modifier2, true);
            SendVk(vk, true);
            SendVk(vk, false);
            SendVk(modifier2, false);
            SendVk(modifier1, false);
        }

        static string Resolve(string v)
        {
            DateTime now = DateTime.Now;
            if (v == null) return "";
            v = v.Replace("{{date}}", now.ToString("yyyy-MM-dd"))
                 .Replace("{{time}}", now.ToString("HH:mm"))
                 .Replace("{{datetime}}", now.ToString("yyyy-MM-dd HH:mm:ss"))
                 .Replace("{{weekday}}", "周" + "日一二三四五六"[(int)now.DayOfWeek])
                 .Replace("{{user}}", Environment.UserName);
            v = v.Replace("{date}", now.ToString("yyyy-MM-dd"))
                 .Replace("{time}", now.ToString("HH:mm"))
                 .Replace("{datetime}", now.ToString("yyyy-MM-dd HH:mm:ss"))
                 .Replace("{weekday}", "周" + "日一二三四五六"[(int)now.DayOfWeek])
                 .Replace("{user}", Environment.UserName);
            if (v.IndexOf("{clip}", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string clip = "";
                try { clip = Clipboard.GetText(); } catch { }
                v = v.Replace("{clip}", clip);
            }
            return v;
        }

        static IntPtr MsHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0) return CallNextHookEx(mHook, nCode, wParam, lParam);
            try
            {
                MSLLHOOKSTRUCT m = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                if ((m.flags & LLMHF_INJECTED) != 0) return CallNextHookEx(mHook, nCode, wParam, lParam);
                if (!GestureEnabled) return CallNextHookEx(mHook, nCode, wParam, lParam);
                if (OwnForeground()) return CallNextHookEx(mHook, nCode, wParam, lParam);

                int msg = wParam.ToInt32();
                if (msg == WM_RBUTTONDOWN)
                {
                    rightDown = true; dragging = false; path = "";
                    startX = lastX = m.pt.x; startY = lastY = m.pt.y;
                    lastMoveTick = Environment.TickCount;
                    return CallNextHookEx(mHook, nCode, wParam, lParam);
                }
                if (msg == WM_MOUSEMOVE && rightDown)
                {
                    int dx = m.pt.x - lastX, dy = m.pt.y - lastY;
                    int total = Math.Abs(m.pt.x - startX) + Math.Abs(m.pt.y - startY);
                    if (total > 10) dragging = true;
                    if (Math.Abs(dx) >= 12 || Math.Abs(dy) >= 12)
                    {
                        char d = Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? 'R' : 'L') : (dy > 0 ? 'D' : 'U');
                        if (path.Length == 0 || path[path.Length - 1] != d) path += d;
                        lastX = m.pt.x; lastY = m.pt.y; lastMoveTick = Environment.TickCount;
                    }
                    return CallNextHookEx(mHook, nCode, wParam, lParam);
                }
                if (msg == WM_RBUTTONUP && rightDown)
                {
                    rightDown = false;
                    string p = NormalizeGesture(path);
                    int idle = Environment.TickCount - (int)lastMoveTick;
                    bool cancelled = idle > 900;
                    dragging = false; path = "";
                    if (dragging || (p.Length > 0 && !cancelled))
                    {
                        if (p.Length > 0 && !cancelled && RunGesture(p)) return (IntPtr)1;
                    }
                }
            }
            catch { }
            return CallNextHookEx(mHook, nCode, wParam, lParam);
        }

        static bool RunGesture(string p)
        {
            switch (p)
            {
                case "L": SendShortcut(0x12, 0x25); return true;   // Alt+Left
                case "R": SendShortcut(0x12, 0x27); return true;   // Alt+Right
                case "U": SendShortcut(0x11, 0x09); return true;   // Ctrl+Tab
                case "D": SendShortcut2(0x11, 0x10, 0x09); return true; // Ctrl+Shift+Tab
                case "DU":
                case "UD": SendShortcut(0x11, 0x09); return true;
            }
            return false;
        }

        static string NormalizeGesture(string raw)
        {
            if (raw == null) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c != 'L' && c != 'R' && c != 'U' && c != 'D') continue;
                if (sb.Length == 0 || sb[sb.Length - 1] != c) sb.Append(c);
            }
            return sb.ToString();
        }

        static bool OwnForeground()
        {
            try
            {
                IntPtr h = GetForegroundWindow();
                if (h == IntPtr.Zero) return false;
                uint pid = 0;
                GetWindowThreadProcessId(h, out pid);
                return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            }
            catch { return false; }
        }
    }
}
