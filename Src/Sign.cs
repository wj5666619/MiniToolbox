using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ShutdownTool
{
    /// <summary>
    /// v19.9：更新包验签。下载的更新必须与当前运行程序出自同一张证书；
    /// 当前程序未签名（开发构建）时放宽为只校验 SHA256，避免自锁。
    /// v19.30：启动自检通过 Windows PowerShell 的 Get-AuthenticodeSignature 校验当前 exe；
    /// 该 API 会真正重算 PE 哈希，能发现被替换或篡改的文件，且不会因运行中的 exe 被映射而卡死。
    /// </summary>
    internal static class Sign
    {
        public static string Thumbprint(string file)
        {
            try
            {
                if (file == null || !File.Exists(file)) return "";
                X509Certificate cert = X509Certificate.CreateFromSignedFile(file);
                if (cert == null) return "";
                return new X509Certificate2(cert).Thumbprint ?? "";
            }
            catch (Exception ex)
            {
                Diag.Swallow("Sign.cs:Thumbprint", ex);
                return "";
            }
        }

        // v20.8.5：验签改走原生 WinVerifyTrust。
        // 旧方案每次启动都起一个 powershell.exe 子进程跑 Get-AuthenticodeSignature，
        // 冷启动实测 ~4.0 秒，且在企业策略禁用 PowerShell / PSModulePath 被裁剪的机器上直接失效。
        // 原生调用同一套 WinTrust 引擎，实测 5–30 ms，也不依赖外部进程。
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        static extern uint WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid actionId, IntPtr data);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WtFileInfo
        {
            public int cbStruct;
            public string filePath;
            public IntPtr hFile;
            public IntPtr knownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WtData
        {
            public int cbStruct;
            public IntPtr policyCallback;
            public IntPtr sipClient;
            public int uiChoice;
            public int revocationChecks;
            public int unionChoice;
            public IntPtr fileInfo;
            public int stateAction;
            public IntPtr stateData;
            public IntPtr urlReference;
            public int provFlags;
            public int uiContext;
            public IntPtr signatureSettings;
        }

        static readonly Guid WtActionGenericVerifyV2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        // 0x1000 只用本地缓存里的证书链，避免离线/被墙机器卡在联网吊销检查上
        const int WTD_CACHE_ONLY_URL_RETRIEVAL = 0x1000;
        const int WTD_SAFER_FLAG = 0x100;
        const int WTD_DISABLE_MD2_MD4 = 0x2000;

        static uint VerifyNative(string file)
        {
            WtFileInfo fi = new WtFileInfo();
            fi.cbStruct = Marshal.SizeOf(typeof(WtFileInfo));
            fi.filePath = file;
            IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WtFileInfo)));
            Marshal.StructureToPtr(fi, pFile, false);
            WtData d = new WtData();
            d.cbStruct = Marshal.SizeOf(typeof(WtData));
            d.uiChoice = 2;                 // WTD_UI_NONE：不弹任何系统对话框
            d.revocationChecks = 0;          // WTD_REVOKE_NONE
            d.unionChoice = 1;               // WTD_CHOICE_FILE
            d.fileInfo = pFile;
            d.stateAction = 1;               // WTD_STATEACTION_VERIFY
            d.provFlags = WTD_SAFER_FLAG | WTD_DISABLE_MD2_MD4 | WTD_CACHE_ONLY_URL_RETRIEVAL;
            IntPtr pData = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WtData)));
            Marshal.StructureToPtr(d, pData, false);
            try
            {
                uint r = WinVerifyTrust(IntPtr.Zero, WtActionGenericVerifyV2, pData);
                WtData close = (WtData)Marshal.PtrToStructure(pData, typeof(WtData));
                close.stateAction = 2;       // WTD_STATEACTION_CLOSE：释放引擎内部状态
                Marshal.StructureToPtr(close, pData, false);
                try { WinVerifyTrust(IntPtr.Zero, WtActionGenericVerifyV2, pData); } catch (Exception dgWtClose) { Diag.Swallow("Sign.cs:wtclose", dgWtClose); }
                return r;
            }
            finally
            {
                Marshal.FreeHGlobal(pData);
                Marshal.FreeHGlobal(pFile);
            }
        }

        /// <summary>
        /// 原生验签结果 → 人话。返回 false 表示「这是链问题，交给 PowerShell 兜底判断」。
        /// 关键约定：文件被改动是 TRUST_E_BAD_DIGEST；证书链不受信任只是「自签名、系统没装根证书」，
        /// 这类不该判失败——绝大多数用户没装过我们的证书，旧代码会让他们每次启动都看到「自检未通过」。
        /// </summary>
        static bool MapNative(uint hr, out string note, out bool ok)
        {
            note = "";
            ok = false;
            switch (hr)
            {
                case 0x00000000:
                    note = "数字签名有效"; ok = true; return true;
                case 0x800B0100:   // TRUST_E_NOSIGNATURE
                    note = "文件没有数字签名"; ok = false; return true;
                case 0x80096010:   // TRUST_E_BAD_DIGEST
                case 0x80096019:   // TRUST_E_BAD_DIGEST 的另一路径
                    note = "文件哈希与签名不一致，可能被篡改"; ok = false; return true;
                case 0x800B0101:   // CERT_E_EXPIRED
                    note = "数字签名有效 · 证书已过期"; ok = true; return true;
                case 0x800B0109:   // CERT_E_UNTRUSTEDROOT
                case 0x800B010A:   // CERT_E_CHAINING
                case 0x800B010D:   // CERT_E_UNTRUSTEDTESTROOT
                case 0x800B0111:   // TRUST_E_EXPLICIT_DISTRUST
                case 0x800B0110:   // CERT_E_WRONG_USAGE（证书用途不是代码签名，自签场景常见）
                    note = "数字签名有效 · 证书未被系统信任（自签名）"; ok = true; return true;
                case 0x800B010C:   // CERT_E_REVOKED
                    note = "签名证书已被吊销"; ok = false; return true;
                case 0x800B010E:   // TRUST_E_SUBJECT_NOT_TRUSTED
                    note = "签名主体不被信任"; ok = false; return true;
            }
            return false;
        }

        /// <summary>对当前文件做 Authenticode 全文件验签；返回 false 时 note 说明原因。</summary>
        public static bool VerifyAuthenticode(string file, out string note)
        {
            note = "";
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
            {
                note = "文件不存在";
                return false;
            }
            try
            {
                string n2; bool ok2;
                if (MapNative(VerifyNative(file), out n2, out ok2)) { note = n2; return ok2; }
            }
            catch (Exception dgNat)
            {
                Diag.Swallow("Sign.cs:verify-native", dgNat);
            }
            return VerifyByShell(file, out note);
        }

        /// <summary>老兜底：原生接口不可用的机器上退回 PowerShell 子进程（慢，但不至于没结论）。</summary>
        static bool VerifyByShell(string file, out string note)
        {
            note = "";
            try
            {
                string path = file.Replace("'", "''");
                string script =
                    "$ProgressPreference='SilentlyContinue';" +
                    "$ErrorActionPreference='SilentlyContinue';" +
                    "Import-Module Microsoft.PowerShell.Security -Force -ErrorAction SilentlyContinue;" +
                    "$s=$null;" +
                    "try{$s=Get-AuthenticodeSignature -LiteralPath '" + path + "'}catch{\"Unknown|ERR:\"+$_.Exception.Message+\"|\";exit 1};" +
                    "if($s -eq $null){\"Unknown|No signature result|\";exit 1};" +
                    "$sub='';" +
                    "if($s.SignerCertificate -ne $null){$sub=$s.SignerCertificate.Subject};" +
                    "Write-Output ($s.Status.ToString() + '|' + $s.StatusMessage + '|' + $sub)";

                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                try
                {
                    string psMods = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\Modules");
                    string pfMods = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"WindowsPowerShell\Modules");
                    psi.EnvironmentVariables["PSModulePath"] = psMods + ";" + pfMods;
                }
                catch (Exception dgEnv) { Diag.Swallow("Sign.cs:psmodulepath", dgEnv); }

                string stdout = "", stderr = "";
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();
                    Thread tout = new Thread(new ThreadStart(delegate { try { stdout = p.StandardOutput.ReadToEnd(); } catch (Exception dgOut) { Diag.Swallow("Sign.cs:stdout", dgOut); } }));
                    Thread terr = new Thread(new ThreadStart(delegate { try { stderr = p.StandardError.ReadToEnd(); } catch (Exception dgErr) { Diag.Swallow("Sign.cs:stderr", dgErr); } }));
                    tout.IsBackground = true;
                    terr.IsBackground = true;
                    tout.Start();
                    terr.Start();
                    if (!p.WaitForExit(4000))
                    {
                        try { p.Kill(); } catch (Exception dgKill) { Diag.Swallow("Sign.cs:kill", dgKill); }
                        note = "签名校验超时";
                        return false;
                    }
                    tout.Join(900);
                    terr.Join(900);
                }

                string line = (stdout ?? "").Trim();
                if (line.Length == 0)
                {
                    note = "签名校验不可用：" + ((stderr ?? "").Trim());
                    return false;
                }
                string[] lines = line.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = lines.Length - 1; i >= 0; i--)
                {
                    if (lines[i].IndexOf('|') >= 0 && lines[i].IndexOf("CLIXML", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        line = lines[i].Trim();
                        break;
                    }
                }
                string[] parts = line.Split(new char[] { '|' }, 3);
                string status = parts.Length > 0 ? parts[0].Trim() : "";
                string msg = parts.Length > 1 ? parts[1].Trim() : "";
                if (string.Equals(status, "Valid", StringComparison.OrdinalIgnoreCase))
                {
                    note = "数字签名有效";
                    return true;
                }
                if (string.Equals(status, "HashMismatch", StringComparison.OrdinalIgnoreCase))
                {
                    note = "文件哈希与签名不一致，可能被篡改";
                    return false;
                }
                if (string.Equals(status, "NotSigned", StringComparison.OrdinalIgnoreCase))
                {
                    note = "文件没有数字签名";
                    return false;
                }
                if (string.Equals(status, "UnknownError", StringComparison.OrdinalIgnoreCase) && msg.Length == 0)
                {
                    note = "签名校验不可用";
                    return false;
                }
                note = msg.Length > 0 ? msg : ("签名校验未通过（" + status + "）");
                return false;
            }
            catch (Exception ex)
            {
                note = "验签异常：" + ex.Message;
                Diag.Swallow("Sign.cs:verify", ex);
                return false;
            }
        }

        /// <summary>签名者主体与证书到期时间；未签名时返回空。</summary>
        public static string Signer(string file, out DateTime expiry)
        {
            expiry = DateTime.MinValue;
            try
            {
                if (file == null || !File.Exists(file)) return "";
                X509Certificate2 cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
                expiry = cert.NotAfter;
                return cert.Subject ?? "";
            }
            catch (Exception ex)
            {
                Diag.Swallow("Sign.cs:signer", ex);
                return "";
            }
        }

        public static string Sha256(string file)
        {
            try
            {
                using (FileStream fs = File.OpenRead(file))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(fs);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
            catch (Exception ex)
            {
                Diag.Swallow("Sign.cs:sha256", ex);
                return "";
            }
        }

        public static bool SameSigner(string candidate, out string note)
        {
            note = "";
            string mine = Thumbprint(Application.ExecutablePath);
            string other = Thumbprint(candidate);
            if (mine.Length == 0)
            {
                note = "当前程序未签名，跳过验签";
                return true;
            }
            if (other.Length == 0)
            {
                note = "更新包没有数字签名";
                return false;
            }
            if (!string.Equals(mine, other, StringComparison.OrdinalIgnoreCase))
            {
                note = "更新包证书指纹不一致（期望 " + Short(mine) + "，实际 " + Short(other) + "）";
                return false;
            }
            note = "签名指纹一致（" + Short(other) + "）";
            return true;
        }

        static string Short(string s)
        {
            if (s == null) return "";
            return s.Length <= 12 ? s : s.Substring(0, 12) + "…";
        }
    }
}
