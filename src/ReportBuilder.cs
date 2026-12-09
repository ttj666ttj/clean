using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DouShen
{
    /// <summary>
    /// 报告生成：统一的文本报告（含机器环境、扫描范围、每条发现的完整解释），
    /// 方便用户导出后发给别人协助判断，也是扫描记录页和 CLI 的共用出口。
    /// </summary>
    public static class ReportBuilder
    {
        public static string Build(List<Finding> findings, ScanInfo info)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("豆神暴力清 · 扫描报告");
            sb.AppendLine("============================================================");
            sb.AppendLine("扫描时间：" + info.Time.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("扫描模式：" + info.Mode);
            sb.AppendLine("扫描范围：" + (string.IsNullOrEmpty(info.ScopeText) ? "系统关键位置" : info.ScopeText));
            if (info.Mode == "指定目录") sb.AppendLine("指定目录：" + info.Folder);
            sb.AppendLine();
            sb.AppendLine("计算机名：" + Environment.MachineName);
            sb.AppendLine("系统版本：" + OsVersion());
            sb.AppendLine("管理员权限：" + Program.IsAdmin);
            sb.AppendLine("当前用户：" + Environment.UserName);
            sb.AppendLine("数据目录：" + Paths.Root);
            sb.AppendLine("============================================================");

            int high = findings.Count(f => f.Severity == Severity.High);
            int mid = findings.Count(f => f.Severity == Severity.Medium);
            int keep = findings.Count(f => f.Severity == Severity.Keep);
            sb.AppendLine("结果汇总：共 " + findings.Count + " 项（建议清理 " + high + " / 可选 " + mid + " / 建议保留 " + keep + "）");
            sb.AppendLine();

            if (findings.Count == 0)
            {
                sb.AppendLine("本次扫描没有发现问题。");
                sb.AppendLine("说明：这只代表本工具的三个引擎（特征/启发式/Defender）没有识别到威胁，");
                sb.AppendLine("不代表绝对无毒；保持系统和病毒库更新、不运行来源不明的程序仍然重要。");
            }

            int i = 0;
            foreach (Finding f in findings.OrderBy(x => x.Severity))
            {
                i++;
                sb.AppendLine("------------------------------------------------------------");
                sb.AppendLine(i + ". [" + f.SeverityLabel + "] " + f.KindLabel + "  " + f.Name);
                sb.AppendLine("   检测引擎：" + (f.Module ?? "特征规则"));
                sb.AppendLine("   来源归属：" + f.Group);
                sb.AppendLine("   位置：" + f.Path);
                if (!string.IsNullOrEmpty(f.Detail)) sb.AppendLine("   命令/附加信息：" + f.Detail);
                sb.AppendLine("   为什么扫到：" + f.Reason);
                sb.AppendLine("   建议：" + f.Advice);
                sb.AppendLine("   清理影响：" + f.Impact);
                sb.AppendLine();
            }

            sb.AppendLine("============================================================");
            sb.AppendLine("如需协助判断：把本文件完整发给对方，并附上「个人中心」里复制的诊断信息。");
            return sb.ToString();
        }

        /// <summary>保存到数据目录的报告文件夹，返回文件路径。</summary>
        public static string SaveToDataFolder(List<Finding> findings, ScanInfo info)
        {
            string file = Path.Combine(Paths.Reports, "扫描报告_" + info.Time.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllText(file, Build(findings, info), new UTF8Encoding(false));
            return file;
        }

        public static string OsVersion()
        {
            try
            {
                string name = Environment.OSVersion.VersionString;
                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (rk != null)
                    {
                        string product = rk.GetValue("ProductName") as string;
                        string display = rk.GetValue("DisplayVersion") as string;
                        if (!string.IsNullOrEmpty(product))
                            return product + (string.IsNullOrEmpty(display) ? "" : " " + display) +
                                   "（内部版本 " + Environment.OSVersion.Version + "）";
                    }
                }
                return name;
            }
            catch { return Environment.OSVersion.VersionString; }
        }

        /// <summary>诊断信息：个人中心一键复制，反馈时附带。</summary>
        public static string Diagnostics()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("豆神暴力清 · 诊断信息");
            sb.AppendLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("应用版本：" + AppVersion());
            sb.AppendLine("系统：" + OsVersion());
            sb.AppendLine("计算机：" + Environment.MachineName);
            sb.AppendLine("64位系统：" + Environment.Is64BitOperatingSystem + "  管理员：" + Program.IsAdmin);
            sb.AppendLine("数据目录：" + Paths.Root);
            try
            {
                DefenderStatus ds = Defender.GetStatus();
                sb.AppendLine("Defender：可用=" + ds.Available + " 杀毒启用=" + ds.AntivirusEnabled +
                              " 实时保护=" + ds.RealTimeEnabled + " 病毒库时间=" + ds.SignatureTime.ToString("yyyy-MM-dd"));
                if (!string.IsNullOrEmpty(ds.Note)) sb.AppendLine("Defender 备注：" + ds.Note);
            }
            catch (Exception ex) { sb.AppendLine("Defender 状态读取失败：" + ex.Message); }
            sb.AppendLine("固定盘：" + string.Join("、",
                DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                    .Select(d => d.Name).ToArray()));
            return sb.ToString();
        }

        public static string AppVersion()
        {
            try
            {
                Version v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
            catch { return "3.2.0"; }
        }
    }
}


