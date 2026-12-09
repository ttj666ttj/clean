using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DouShen
{
    /// <summary>
    /// 忽略名单：用户明确说「不要再提示这个」的项，存在数据目录的「忽略名单.txt」。
    /// 每行一条 Finding.Key，取消忽略就删掉对应行。
    /// </summary>
    public static class IgnoreList
    {
        public static HashSet<string> Load()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(Paths.IgnoreFile)) return set;
                foreach (string line in File.ReadAllLines(Paths.IgnoreFile, Encoding.UTF8))
                    if (!string.IsNullOrWhiteSpace(line)) set.Add(line.Trim());
            }
            catch { }
            return set;
        }

        public static List<string> LoadLines()
        {
            List<string> lines = new List<string>();
            try
            {
                if (!File.Exists(Paths.IgnoreFile)) return lines;
                foreach (string line in File.ReadAllLines(Paths.IgnoreFile, Encoding.UTF8))
                    if (!string.IsNullOrWhiteSpace(line)) lines.Add(line.Trim());
            }
            catch { }
            return lines;
        }

        public static void Add(string key)
        {
            try
            {
                HashSet<string> set = Load();
                if (set.Add(key)) File.AppendAllText(Paths.IgnoreFile, key + Environment.NewLine, new UTF8Encoding(false));
            }
            catch { }
        }

        public static void Remove(string key)
        {
            try
            {
                List<string> keep = new List<string>();
                if (File.Exists(Paths.IgnoreFile))
                    foreach (string line in File.ReadAllLines(Paths.IgnoreFile, Encoding.UTF8))
                        if (!string.Equals(line.Trim(), key, StringComparison.Ordinal)) keep.Add(line);
                File.WriteAllLines(Paths.IgnoreFile, keep, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
