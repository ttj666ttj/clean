using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DouShen
{
    /// <summary>
    /// 扫描编排：按设置把「特征规则 + 启发式分析 + Windows Defender」三个引擎串起来，
    /// 统一去重并填充解释。界面和命令行都只调这一层。
    /// </summary>
    public static class Engine
    {
        public static List<Finding> RunQuick(Action<string> progress)
        {
            List<Finding> all = new List<Finding>();
            AppSettings settings = AppSettings.Current;

            // 1. 特征规则引擎（9 类固定位置）
            progress("特征引擎：检查系统关键位置...");
            Merge(all, Scanner.Scan(progress));

            // 2. 启发式引擎（行为分析，与盘符无关）
            if (settings.EnableHeuristics)
            {
                progress("启发式引擎：分析自启行为...");
                try { Merge(all, Scanner.RunHeuristics(progress)); } catch { }
            }

            // 3. Windows Defender 威胁记录
            if (settings.EnableDefender)
            {
                progress("读取 Windows Defender 威胁记录...");
                try { Merge(all, Defender.GetThreats()); } catch { }
            }

            Scanner.LastScan = new ScanInfo
            {
                Mode = "快速扫描",
                Time = DateTime.Now,
                Locations = 9,
                ScopeText = "系统盘（" + AppSettings.SystemDrive + @"）的程序目录、AppData、桌面、自启项、服务与驱动、计划任务、应用包等关键位置"
            };

            Scanner.EnrichAll(all);
            return all;
        }

        public static List<Finding> RunFull(Action<string> progress)
        {
            // 全盘 = 快速扫描的全部内容 + 所有固定盘的深度文件巡查
            List<Finding> all = RunQuick(progress);

            List<DriveInfo> drives = new List<DriveInfo>();
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                if (d.IsReady && d.DriveType == DriveType.Fixed) drives.Add(d);
            }
            progress("全盘巡查：共 " + drives.Count + " 个固定盘...");

            foreach (DriveInfo drive in drives)
            {
                progress("全盘巡查：" + drive.Name);
                Scanner.WalkDrive(drive.Name, all, progress);
            }

            Scanner.LastScan = new ScanInfo
            {
                Mode = "全盘扫描",
                Time = DateTime.Now,
                Locations = drives.Count,
                ScopeText = "全部 " + drives.Count + " 个固定盘（" +
                    string.Join("、", drives.Select(d => d.Name.TrimEnd('\\')).ToArray()) + "）的文件与启动项"
            };

            Scanner.EnrichAll(all);
            return all;
        }

        public static List<Finding> RunFolder(string folder, Action<string> progress)
        {
            AppSettings.Current.LastCustomFolder = folder;
            AppSettings.Current.Save();

            List<Finding> all = new List<Finding>();
            Merge(all, Scanner.ScanFolder(folder, progress));

            if (AppSettings.Current.EnableHeuristics)
            {
                progress("启发式：分析目录内的可执行文件...");
                try { Merge(all, Scanner.HeuristicFolder(folder, progress)); } catch { }
            }

            // Defender 对该目录做一次自定义扫描，然后读取结果
            if (AppSettings.Current.EnableDefender)
            {
                try
                {
                    Defender.RunScan(folder, progress);
                    progress("读取 Defender 结果...");
                    foreach (Finding f in Defender.GetThreats())
                    {
                        if (f.Path != null && f.Path.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0)
                            Merge(all, f);
                    }
                }
                catch { }
            }

            Scanner.LastScan = new ScanInfo
            {
                Mode = "指定目录",
                Folder = folder,
                Time = DateTime.Now,
                Locations = 1,
                ScopeText = folder
            };

            Scanner.EnrichAll(all);
            return all;
        }

        private static void Merge(List<Finding> all, List<Finding> incoming)
        {
            if (incoming == null) return;
            foreach (Finding f in incoming) Merge(all, f);
        }

        private static void Merge(List<Finding> all, Finding f)
        {
            foreach (Finding x in all)
                if (x.Key == f.Key) return;
            all.Add(f);
        }
    }
}
