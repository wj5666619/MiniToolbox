using System;
using System.Diagnostics;
using System.IO;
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
