using System;
using System.IO;

namespace DouShen
{
    /// <summary>
    /// 统一的数据目录：所有本程序产生的东西（隔离区、报告、日志、记录、设置、忽略名单）
    /// 都放在 exe 旁边的「豆神数据」文件夹里，方便用户整体查看、拷贝或删除。
    /// exe 所在目录不可写时（例如被放进 Program Files），回退到 C:\ProgramData\DouShenCleaner。
    /// </summary>
    public static class Paths
    {
        private static string _root;

        public static string Root
        {
            get
            {
                if (_root != null) return _root;

                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string preferred = Path.Combine(baseDir, "豆神数据");
                try
                {
                    Directory.CreateDirectory(preferred);
                    string probe = Path.Combine(preferred, ".write_test");
                    File.WriteAllText(probe, "1");
                    File.Delete(probe);
                    _root = preferred;
                }
                catch
                {
                    string fallback = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                        "DouShenCleaner");
                    Directory.CreateDirectory(fallback);
                    _root = fallback;
                }
                return _root;
            }
        }

        public static string Quarantine { get { return Ensure(Path.Combine(Root, "隔离区")); } }
        public static string Reports { get { return Ensure(Path.Combine(Root, "报告")); } }
        public static string Logs { get { return Ensure(Path.Combine(Root, "日志")); } }
        public static string Records { get { return Ensure(Path.Combine(Root, "记录")); } }

        public static string SettingsFile { get { return Path.Combine(Root, "设置.json"); } }
        public static string IgnoreFile { get { return Path.Combine(Root, "忽略名单.txt"); } }
        public static string HistoryFile { get { return Path.Combine(Records, "扫描记录.json"); } }
        public static string StatsFile { get { return Path.Combine(Root, "统计.json"); } }

        public static string Stamp()
        {
            return DateTime.Now.ToString("yyyyMMdd_HHmmss");
        }

        private static string Ensure(string path)
        {
            try { Directory.CreateDirectory(path); } catch { }
            return path;
        }

        /// <summary>把任意字符串处理成安全的文件/文件夹名。</summary>
        public static string SafeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "未命名";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace('.', '_').Trim();
            if (name.Length == 0) return "未命名";
            return name.Length > 60 ? name.Substring(0, 60) : name;
        }
    }
}
