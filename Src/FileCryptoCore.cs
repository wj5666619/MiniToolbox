using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Text;
using System.Media;
using Microsoft.Win32;
using System.Reflection;
using System.Collections.Generic;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Accessibility;

namespace ShutdownTool
{
    // v19.30：单文件加密升级为「版本化信封 + 认证加密」。
    // 新文件写 MTBX2：PBKDF2-HMAC-SHA256（迭代次数写进文件头）+ AES-256-CBC + HMAC-SHA256（Encrypt-then-MAC）。
    // 旧 MTBX1 仍可解密；新文件不再被 19.29 及更早版本识别，这是格式升级的预期边界。
    // 设计参考 age / Picocrypt 的“认证优先、版本化文件头、先写临时文件再原子换入”思路，未引入外部依赖。
    class FileCryptoCore
    {
        const int V1_ITER = 12000;
        const int V2_ITER = 120000;
        const int V2_SALT = 16;
        const int V2_IV = 16;
        const int V2_TAG = 32;
        const int V2_MIN_ITER = 50000;
        const int V2_MAX_ITER = 1000000;
        const int NAME_LIMIT = 4096;

        public static bool Encrypt(string src, string dst, string pwd, out string err)
        {
            err = "";
            string tmp = "";
            try
            {
                if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst)) { err = "路径不能为空"; return false; }
                if (!File.Exists(src)) { err = "文件不存在"; return false; }
                if (string.IsNullOrEmpty(pwd)) { err = "密码不能为空"; return false; }
                if (SamePath(src, dst)) { err = "源文件和目标文件不能相同"; return false; }
                if (Directory.Exists(dst)) { err = "目标路径是一个目录"; return false; }
                string dir = Path.GetDirectoryName(Path.GetFullPath(dst));
                if (dir.Length == 0 || !Directory.Exists(dir)) { err = "目标目录不存在"; return false; }

                tmp = TempPath(dst);
                WriteV2(tmp, src, pwd);
                Commit(tmp, dst);
                tmp = "";
                return true;
            }
            catch (Exception ex)
            {
                err = ex.Message;
                return false;
            }
            finally
            {
                if (tmp.Length > 0) TryDelete(tmp);
            }
        }

        public static string OriginalName(string boxFile)
        {
            try
            {
                using (FileStream fs = new FileStream(boxFile, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] b5 = ReadExact(fs, 5);
                    string magic = Encoding.ASCII.GetString(b5);
                    if (magic != "MTBX1" && magic != "MTBX2") return "";
                    byte[] b2 = ReadExact(fs, 2);
                    int len = BitConverter.ToUInt16(b2, 0);
                    if (len <= 0 || len > NAME_LIMIT) return "";
                    byte[] nb = ReadExact(fs, len);
                    return Encoding.UTF8.GetString(nb);
                }
            }
            catch { return ""; }
        }

        public static bool Decrypt(string src, string dst, string pwd, out string err)
        {
            err = "";
            string tmp = "";
            try
            {
                if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst)) { err = "路径不能为空"; return false; }
                if (!File.Exists(src)) { err = "文件不存在"; return false; }
                if (string.IsNullOrEmpty(pwd)) { err = "密码不能为空"; return false; }
                if (SamePath(src, dst)) { err = "源文件和目标文件不能相同"; return false; }
                if (Directory.Exists(dst)) { err = "目标路径是一个目录"; return false; }
                string dir = Path.GetDirectoryName(Path.GetFullPath(dst));
                if (dir.Length == 0 || !Directory.Exists(dir)) { err = "目标目录不存在"; return false; }

                using (FileStream fs = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] b5 = ReadExact(fs, 5);
                    string magic = Encoding.ASCII.GetString(b5);
                    if (magic == "MTBX1")
                    {
                        tmp = TempPath(dst);
                        DecryptV1(fs, tmp, pwd);
                        Commit(tmp, dst);
                        tmp = "";
                        return true;
                    }
                    if (magic == "MTBX2")
                    {
                        tmp = TempPath(dst);
                        DecryptV2(fs, tmp, pwd);
                        Commit(tmp, dst);
                        tmp = "";
                        return true;
                    }
                    err = "不是 .mtbx 加密文件";
                    return false;
                }
            }
            catch (Exception ex)
            {
                err = "密码错误或文件损坏";
                if (!(ex is System.Security.Cryptography.CryptographicException))
                    err = ex.Message;
                return false;
            }
            finally
            {
                if (tmp.Length > 0) TryDelete(tmp);
            }
        }

        static void WriteV2(string tmp, string src, string pwd)
        {
            byte[] salt = new byte[V2_SALT];
            byte[] iv = new byte[V2_IV];
            System.Security.Cryptography.RandomNumberGenerator rng = System.Security.Cryptography.RandomNumberGenerator.Create();
            rng.GetBytes(salt);
            rng.GetBytes(iv);

            byte[] nb = Encoding.UTF8.GetBytes(Path.GetFileName(src));
            if (nb.Length <= 0 || nb.Length > NAME_LIMIT) throw new Exception("文件名过长");
            byte[] header = BuildV2Header(nb, salt, iv, V2_ITER);
            int macOffset = header.Length + V2_TAG;
            byte[] key = Pbkdf2(pwd, salt, V2_ITER, 64);
            byte[] encKey = new byte[32];
            byte[] macKey = new byte[32];
            Buffer.BlockCopy(key, 0, encKey, 0, 32);
            Buffer.BlockCopy(key, 32, macKey, 0, 32);

            using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                fs.Write(header, 0, header.Length);
                fs.Write(new byte[V2_TAG], 0, V2_TAG);
                using (System.Security.Cryptography.Aes aes = System.Security.Cryptography.Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Mode = System.Security.Cryptography.CipherMode.CBC;
                    aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                    aes.Key = encKey;
                    aes.IV = iv;
                    using (System.Security.Cryptography.CryptoStream cs =
                        new System.Security.Cryptography.CryptoStream(fs, aes.CreateEncryptor(), System.Security.Cryptography.CryptoStreamMode.Write))
                    using (FileStream input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        byte[] buf = new byte[65536];
                        int n;
                        while ((n = input.Read(buf, 0, buf.Length)) > 0) cs.Write(buf, 0, n);
                        cs.FlushFinalBlock();
                    }
                }
            }

            // CryptoStream 关闭时会连带关闭底层 FileStream；重新打开同一临时文件补 MAC。
            using (FileStream fs = new FileStream(tmp, FileMode.Open, FileAccess.ReadWrite))
            {
                byte[] tag = ComputeMac(fs, header.Length, macOffset, macKey);
                fs.Seek(macOffset - V2_TAG, SeekOrigin.Begin);
                fs.Write(tag, 0, tag.Length);
                fs.Flush();
            }
        }

        static byte[] BuildV2Header(byte[] nameBytes, byte[] salt, byte[] iv, int iterations)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] magic = Encoding.ASCII.GetBytes("MTBX2");
                ms.Write(magic, 0, magic.Length);
                byte[] nl = BitConverter.GetBytes((ushort)nameBytes.Length);
                ms.Write(nl, 0, 2);
                ms.Write(nameBytes, 0, nameBytes.Length);
                ms.Write(salt, 0, salt.Length);
                ms.Write(iv, 0, iv.Length);
                byte[] it = BitConverter.GetBytes(iterations);
                ms.Write(it, 0, 4);
                return ms.ToArray();
            }
        }

        static byte[] ComputeMac(FileStream fs, int headerLength, int macOffset, byte[] macKey)
        {
            using (System.Security.Cryptography.HMACSHA256 h =
                new System.Security.Cryptography.HMACSHA256(macKey))
            {
                byte[] header = new byte[headerLength];
                fs.Seek(0, SeekOrigin.Begin);
                ReadExact(fs, header, 0, header.Length);
                h.TransformBlock(header, 0, header.Length, header, 0);
                fs.Seek(macOffset, SeekOrigin.Begin);
                byte[] buf = new byte[65536];
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0)
                    h.TransformBlock(buf, 0, n, buf, 0);
                h.TransformFinalBlock(new byte[0], 0, 0);
                return h.Hash;
            }
        }

        static void DecryptV2(FileStream fs, string tmp, string pwd)
        {
            fs.Seek(5, SeekOrigin.Begin);
            byte[] b2 = ReadExact(fs, 2);
            int nameLen = BitConverter.ToUInt16(b2, 0);
            if (nameLen <= 0 || nameLen > NAME_LIMIT) throw new Exception("文件头损坏");
            ReadExact(fs, nameLen);
            byte[] salt = ReadExact(fs, V2_SALT);
            byte[] iv = ReadExact(fs, V2_IV);
            byte[] itb = ReadExact(fs, 4);
            int iterations = BitConverter.ToInt32(itb, 0);
            if (iterations < V2_MIN_ITER || iterations > V2_MAX_ITER) throw new Exception("不支持的加密参数");
            int macOffset = (int)fs.Position;
            byte[] stored = ReadExact(fs, V2_TAG);
            long cipherOffset = fs.Position;
            long cipherLen = fs.Length - cipherOffset;
            if (cipherLen <= 0 || cipherLen % 16 != 0) throw new Exception("加密数据长度异常");

            byte[] header = new byte[macOffset];
            fs.Seek(0, SeekOrigin.Begin);
            ReadExact(fs, header, 0, header.Length);

            byte[] key = Pbkdf2(pwd, salt, iterations, 64);
            byte[] encKey = new byte[32];
            byte[] macKey = new byte[32];
            Buffer.BlockCopy(key, 0, encKey, 0, 32);
            Buffer.BlockCopy(key, 32, macKey, 0, 32);

            // 先验签再解密：MAC 不通过时不在磁盘上落任何明文。
            byte[] calc = ComputeMac(fs, macOffset, macOffset + V2_TAG, macKey);
            if (!FixedTimeEquals(stored, calc))
                throw new System.Security.Cryptography.CryptographicException("认证失败");

            fs.Seek(cipherOffset, SeekOrigin.Begin);
            using (System.Security.Cryptography.Aes aes = System.Security.Cryptography.Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = System.Security.Cryptography.CipherMode.CBC;
                aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                aes.Key = encKey;
                aes.IV = iv;
                using (FileStream outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (System.Security.Cryptography.CryptoStream cs =
                    new System.Security.Cryptography.CryptoStream(fs, aes.CreateDecryptor(), System.Security.Cryptography.CryptoStreamMode.Read))
                {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = cs.Read(buf, 0, buf.Length)) > 0) outFs.Write(buf, 0, n);
                }
            }
        }

        static void DecryptV1(FileStream fs, string tmp, string pwd)
        {
            fs.Seek(5, SeekOrigin.Begin);
            byte[] b2 = ReadExact(fs, 2);
            int len = BitConverter.ToUInt16(b2, 0);
            if (len <= 0 || len > NAME_LIMIT) throw new Exception("文件头损坏");
            ReadExact(fs, len);
            byte[] salt = ReadExact(fs, 16);
            byte[] iv = ReadExact(fs, 16);
            System.Security.Cryptography.Rfc2898DeriveBytes k =
                new System.Security.Cryptography.Rfc2898DeriveBytes(pwd, salt, V1_ITER);
            using (System.Security.Cryptography.Aes aes = System.Security.Cryptography.Aes.Create())
            {
                aes.KeySize = 256;
                aes.Mode = System.Security.Cryptography.CipherMode.CBC;
                aes.Padding = System.Security.Cryptography.PaddingMode.PKCS7;
                aes.Key = k.GetBytes(32);
                aes.IV = iv;
                using (FileStream outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (System.Security.Cryptography.CryptoStream cs =
                    new System.Security.Cryptography.CryptoStream(fs, aes.CreateDecryptor(), System.Security.Cryptography.CryptoStreamMode.Read))
                {
                    byte[] buf = new byte[65536];
                    int n;
                    while ((n = cs.Read(buf, 0, buf.Length)) > 0) outFs.Write(buf, 0, n);
                }
            }
        }

        // PBKDF2-HMAC-SHA256。本机编译目标是 .NET 4.0，没有带 HashAlgorithmName 的
        // Rfc2898DeriveBytes 重载，因此这里自己实现，避免偷偷退回 SHA1。
        static byte[] Pbkdf2(string pwd, byte[] salt, int iterations, int length)
        {
            byte[] pb = Encoding.UTF8.GetBytes(pwd);
            using (System.Security.Cryptography.HMACSHA256 h =
                new System.Security.Cryptography.HMACSHA256(pb))
            {
                int blocks = (length + 31) / 32;
                byte[] all = new byte[blocks * 32];
                byte[] sb = new byte[salt.Length + 4];
                Buffer.BlockCopy(salt, 0, sb, 0, salt.Length);
                for (int b = 1; b <= blocks; b++)
                {
                    sb[salt.Length] = (byte)(b >> 24);
                    sb[salt.Length + 1] = (byte)(b >> 16);
                    sb[salt.Length + 2] = (byte)(b >> 8);
                    sb[salt.Length + 3] = (byte)b;
                    byte[] u = h.ComputeHash(sb);
                    byte[] t = (byte[])u.Clone();
                    for (int i = 1; i < iterations; i++)
                    {
                        u = h.ComputeHash(u);
                        for (int k = 0; k < 32; k++) t[k] ^= u[k];
                    }
                    Buffer.BlockCopy(t, 0, all, (b - 1) * 32, 32);
                }
                byte[] result = new byte[length];
                Buffer.BlockCopy(all, 0, result, 0, length);
                return result;
            }
        }

        static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        static string TempPath(string dst)
        {
            string full = Path.GetFullPath(dst);
            return Path.Combine(Path.GetDirectoryName(full),
                "." + Path.GetFileName(full) + ".tmp-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        static void Commit(string tmp, string dst)
        {
            if (File.Exists(dst))
            {
                string bak = dst + ".old-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                try
                {
                    File.Replace(tmp, dst, bak, true);
                }
                finally { TryDelete(bak); }
                return;
            }
            File.Move(tmp, dst);
        }

        static byte[] ReadExact(FileStream fs, int n)
        {
            byte[] b = new byte[n];
            ReadExact(fs, b, 0, n);
            return b;
        }

        static void ReadExact(FileStream fs, byte[] b, int off, int n)
        {
            int got = 0;
            while (got < n)
            {
                int r = fs.Read(b, off + got, n - got);
                if (r <= 0) throw new EndOfStreamException("文件被截断");
                got += r;
            }
        }

        static void TryDelete(string path)
        {
            try { if (path.Length > 0 && File.Exists(path)) File.Delete(path); }
            catch (Exception dg) { Diag.Swallow("FileCryptoCore.cleanup", dg); }
        }
    }
}
