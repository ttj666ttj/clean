using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DouShen
{
    /// <summary>
    /// 应用设置：本地 JSON 持久化，不连任何服务器。
    /// </summary>
    public class AppSettings
    {
        // 扫描模式：快速（系统盘关键位置，默认）/ 全盘（所有固定盘）
        public string ScanMode = "快速";
        public bool EnableHeuristics = true;       // 启发式行为分析
        public bool EnableDefender = true;         // 接入 Windows Defender 威胁结果
        public bool CreateRestorePoint = true;     // 清理前创建系统还原点
        public bool AutoSaveReport = true;         // 扫描后自动保存报告到数据目录
        public string FeedbackUrl = "https://github.com/ttj666ttj/clean/issues";
        public string LastCustomFolder = "";

        private static AppSettings _current;

        public static AppSettings Current
        {
            get
            {
                if (_current == null) _current = Load();
                return _current;
            }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(Paths.SettingsFile)) return s;
                Dictionary<string, object> d = Json.ParseObject(File.ReadAllText(Paths.SettingsFile));
                if (d == null) return s;

                s.ScanMode = Json.GetString(d, "ScanMode", s.ScanMode);
                s.EnableHeuristics = Json.GetBool(d, "EnableHeuristics", s.EnableHeuristics);
                s.EnableDefender = Json.GetBool(d, "EnableDefender", s.EnableDefender);
                s.CreateRestorePoint = Json.GetBool(d, "CreateRestorePoint", s.CreateRestorePoint);
                s.AutoSaveReport = Json.GetBool(d, "AutoSaveReport", s.AutoSaveReport);
                s.FeedbackUrl = Json.GetString(d, "FeedbackUrl", s.FeedbackUrl);
                // 旧版本可能把空地址存进了设置，空值时回退到内置默认，而不是显示空白
                if (string.IsNullOrWhiteSpace(s.FeedbackUrl)) s.FeedbackUrl = new AppSettings().FeedbackUrl;
                s.LastCustomFolder = Json.GetString(d, "LastCustomFolder", s.LastCustomFolder);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["ScanMode"] = ScanMode;
                d["EnableHeuristics"] = EnableHeuristics;
                d["EnableDefender"] = EnableDefender;
                d["CreateRestorePoint"] = CreateRestorePoint;
                d["AutoSaveReport"] = AutoSaveReport;
                d["FeedbackUrl"] = FeedbackUrl;
                d["LastCustomFolder"] = LastCustomFolder;
                File.WriteAllText(Paths.SettingsFile, Json.Write(d), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>快速模式默认扫系统盘（一般是 C:）的关键位置。</summary>
        public static string SystemDrive
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows).Substring(0, 2); }
        }
    }

    /// <summary>累计使用统计：纯本地计数，个人中心页面展示。</summary>
    public class LocalStats
    {
        public int TotalScans;
        public int TotalCleaned;
        public int TotalRestored;

        public static LocalStats Load()
        {
            LocalStats s = new LocalStats();
            try
            {
                if (!File.Exists(Paths.StatsFile)) return s;
                Dictionary<string, object> d = Json.ParseObject(File.ReadAllText(Paths.StatsFile));
                if (d != null)
                {
                    s.TotalScans = Json.GetInt(d, "TotalScans", 0);
                    s.TotalCleaned = Json.GetInt(d, "TotalCleaned", 0);
                    s.TotalRestored = Json.GetInt(d, "TotalRestored", 0);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["TotalScans"] = TotalScans;
                d["TotalCleaned"] = TotalCleaned;
                d["TotalRestored"] = TotalRestored;
                File.WriteAllText(Paths.StatsFile, Json.Write(d), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
