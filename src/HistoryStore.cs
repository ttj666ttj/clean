using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DouShen
{
    /// <summary>一条扫描历史记录。</summary>
    public class ScanRecord
    {
        public string Id;
        public DateTime Time;
        public string Mode;           // 快速 / 全盘 / 指定目录
        public string Folder;         // 指定目录模式下的路径
        public int Total;
        public int HighCount;
        public int MediumCount;
        public int KeepCount;
        public int CleanedCount;
        public string ReportPath;
    }

    /// <summary>扫描历史：全部存在本地 JSON，不依赖服务器和账号。</summary>
    public static class HistoryStore
    {
        public static List<ScanRecord> Load()
        {
            List<ScanRecord> list = new List<ScanRecord>();
            try
            {
                if (!File.Exists(Paths.HistoryFile)) return list;
                object parsed = Json.Parse(File.ReadAllText(Paths.HistoryFile));
                List<object> arr = parsed as List<object>;
                if (arr == null) return list;

                foreach (object item in arr)
                {
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    ScanRecord r = new ScanRecord();
                    r.Id = Json.GetString(d, "Id", "");
                    DateTime.TryParse(Json.GetString(d, "Time", ""), out r.Time);
                    r.Mode = Json.GetString(d, "Mode", "快速");
                    r.Folder = Json.GetString(d, "Folder", "");
                    r.Total = Json.GetInt(d, "Total", 0);
                    r.HighCount = Json.GetInt(d, "HighCount", 0);
                    r.MediumCount = Json.GetInt(d, "MediumCount", 0);
                    r.KeepCount = Json.GetInt(d, "KeepCount", 0);
                    r.CleanedCount = Json.GetInt(d, "CleanedCount", 0);
                    r.ReportPath = Json.GetString(d, "ReportPath", "");
                    list.Add(r);
                }
            }
            catch { }
            return list;
        }

        public static void Add(ScanRecord r)
        {
            try
            {
                List<ScanRecord> list = Load();
                list.Add(r);
                Save(list);
            }
            catch { }
        }

        public static void UpdateCleaned(string id, int cleanedCount)
        {
            try
            {
                List<ScanRecord> list = Load();
                foreach (ScanRecord r in list)
                    if (r.Id == id) r.CleanedCount = cleanedCount;
                Save(list);
            }
            catch { }
        }

        public static void Delete(string id)
        {
            try
            {
                List<ScanRecord> list = Load();
                list.RemoveAll(delegate (ScanRecord r) { return r.Id == id; });
                Save(list);
            }
            catch { }
        }

        private static void Save(List<ScanRecord> list)
        {
            List<object> arr = new List<object>();
            foreach (ScanRecord r in list)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["Id"] = r.Id;
                d["Time"] = r.Time.ToString("yyyy-MM-dd HH:mm:ss");
                d["Mode"] = r.Mode;
                d["Folder"] = r.Folder;
                d["Total"] = r.Total;
                d["HighCount"] = r.HighCount;
                d["MediumCount"] = r.MediumCount;
                d["KeepCount"] = r.KeepCount;
                d["CleanedCount"] = r.CleanedCount;
                d["ReportPath"] = r.ReportPath;
                arr.Add(d);
            }
            File.WriteAllText(Paths.HistoryFile, Json.Write(arr), new UTF8Encoding(false));
        }
    }
}
