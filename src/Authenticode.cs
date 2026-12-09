using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;

namespace DouShen
{
    /// <summary>数字签名工具：判断文件有没有 Authenticode 签名、签名者是谁。</summary>
    public static class Authenticode
    {
        public static bool IsSigned(string file)
        {
            try
            {
                if (!File.Exists(file)) return false;
                X509Certificate2 cert = LoadCertificate(file);
                return cert != null;
            }
            catch { return false; }
        }

        public static string Signer(string file)
        {
            try
            {
                X509Certificate2 cert = LoadCertificate(file);
                if (cert == null) return "";
                return cert.Subject;
            }
            catch { return ""; }
        }

        /// <summary>返回签名者的公司简称（CN 部分）。</summary>
        public static string SignerName(string file)
        {
            string subject = Signer(file);
            if (string.IsNullOrEmpty(subject)) return "";
            foreach (string part in subject.Split(','))
            {
                string p = part.Trim();
                if (p.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
                    return p.Substring(3);
            }
            return subject;
        }

        private static X509Certificate2 LoadCertificate(string file)
        {
            try
            {
                X509Certificate2 cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
                return cert;
            }
            catch { return null; }
        }

        /// <summary>路径是否属于高风险目录（临时目录、用户 AppData、公共目录、下载目录）。</summary>
        public static bool InSuspiciousLocation(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.ToLowerInvariant();

            if (p.IndexOf(@"\appdata\local\temp\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\windows\temp\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\appdata\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\users\public\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\programdata\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\downloads\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (p.IndexOf(@"\desktop\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
