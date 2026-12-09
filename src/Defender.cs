using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace DouShen
{
    /// <summary>Defender 状态快照。</summary>
    public class DefenderStatus
    {
        public bool Available;
        public bool ServiceEnabled;
        public bool AntivirusEnabled;
        public bool RealTimeEnabled;
        public DateTime SignatureTime;
        public string EngineVersion = "";
        public string Note = "";
    }

    /// <summary>
    /// Windows Defender 接入：病毒、木马、蠕虫等真正的恶意程序识别交给系统自带的杀毒引擎，
    /// 本程序负责把它的状态、历史威胁和按需扫描结果接进统一界面。
    /// 这是正规安全产品的通用分工（引擎能力复用），而不是自己假装能识别病毒。
    /// </summary>
    public static class Defender
    {
        private const string ModuleDefender = "Windows Defender";

        private static string PowerShell
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    @"System32\WindowsPowerShell\v1.0\powershell.exe");
            }
        }

        private static string MpCmdRun
        {
            get
            {
                string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return Path.Combine(programFiles, @"Windows Defender\MpCmdRun.exe");
            }
        }

        private static string RunPs(string script, int timeoutMs)
        {
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), "doushen_def_" + Guid.NewGuid().ToString("N") + ".ps1");
                File.WriteAllText(tmp, script, new UTF8Encoding(true));
                ProcessStartInfo psi = new ProcessStartInfo(PowerShell,
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + tmp + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                    }
                    try { File.Delete(tmp); } catch { }
                    return output;
                }
            }
            catch (Exception ex) { return "ERR:" + ex.Message; }
        }

        public static DefenderStatus GetStatus()
        {
            DefenderStatus s = new DefenderStatus();
            string script =
                "try {\r\n" +
                "  $c = Get-MpComputerStatus -ErrorAction Stop\r\n" +
                "  'SVC=' + $c.AMServiceEnabled\r\n" +
                "  'AV=' + $c.AntivirusEnabled\r\n" +
                "  'RT=' + $c.RealTimeProtectionEnabled\r\n" +
                "  'SIG=' + $c.AntivirusSignatureLastUpdated.ToString('yyyy-MM-dd HH:mm:ss')\r\n" +
                "  'ENG=' + $c.AMEngineVersion\r\n" +
                "  'OK'\r\n" +
                "} catch { 'ERR=' + $_.Exception.Message }\r\n";

            string output = RunPs(script, 30000);
            if (output == null || output.IndexOf("OK", StringComparison.Ordinal) < 0)
            {
                s.Note = output == null ? "无法访问 Defender" : "Defender 不可用（可能装了第三方杀毒软件）";
                return s;
            }

            s.Available = true;
            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim();
                if (line.StartsWith("SVC=")) s.ServiceEnabled = line.Substring(4) == "True";
                else if (line.StartsWith("AV=")) s.AntivirusEnabled = line.Substring(3) == "True";
                else if (line.StartsWith("RT=")) s.RealTimeEnabled = line.Substring(3) == "True";
                else if (line.StartsWith("ENG=")) s.EngineVersion = line.Substring(4);
                else if (line.StartsWith("SIG="))
                    DateTime.TryParse(line.Substring(4), out s.SignatureTime);
            }

            if (!s.AntivirusEnabled)
                s.Note = "Defender 杀毒未启用（可能由第三方杀毒软件接管）";
            else if (s.SignatureTime != default(DateTime) &&
                     (DateTime.Now - s.SignatureTime).TotalDays > 7)
                s.Note = "病毒库已 " + (int)(DateTime.Now - s.SignatureTime).TotalDays + " 天没更新，建议先更新";
            return s;
        }

        /// <summary>读取 Defender 的历史威胁（含已处理的），转成统一的扫描结果。</summary>
        public static List<Finding> GetThreats()
        {
            List<Finding> list = new List<Finding>();
            DefenderStatus status = GetStatus();
            if (!status.Available || !status.AntivirusEnabled) return list;

            string script =
                "$ErrorActionPreference='SilentlyContinue'\r\n" +
                "foreach ($t in Get-MpThreat) {\r\n" +
                "  $res = if ($t.Resources) { ($t.Resources -join '|') } else { '' }\r\n" +
                "  'THREAT' + [char]9 + $t.ThreatName + [char]9 + $t.SeverityID + [char]9 + $t.IsActive + [char]9 + $res\r\n" +
                "}\r\n" +
                "foreach ($d in Get-MpThreatDetection) {\r\n" +
                "  $res = if ($d.Resources) { ($d.Resources -join '|') } else { '' }\r\n" +
                "  'DETECT' + [char]9 + $d.ThreatID + [char]9 + $d.InitialDetectionTime.ToString('yyyy-MM-dd HH:mm:ss') + [char]9 + $res\r\n" +
                "}\r\n";

            string output = RunPs(script, 45000);
            if (string.IsNullOrEmpty(output)) return list;

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = raw.Split('\t');
                if (parts.Length < 4) continue;

                if (parts[0] == "THREAT")
                {
                    string threatName = parts[1];
                    int severityId;
                    int.TryParse(parts[2], out severityId);
                    bool active = parts[3] == "True";
                    string[] resources = parts.Length > 4 ? parts[4].Split('|') : new string[0];

                    if (resources.Length == 0)
                        AddThreatFinding(list, seen, threatName, "（Defender 内部记录，无文件路径）", active, severityId);
                    foreach (string resource in resources)
                        AddThreatFinding(list, seen, threatName, resource, active, severityId);
                }
                else if (parts[0] == "DETECT")
                {
                    string threatId = parts[1];
                    string time = parts[2];
                    string[] resources = parts.Length > 3 ? parts[3].Split('|') : new string[0];
                    foreach (string resource in resources)
                        AddThreatFinding(list, seen, "Defender 威胁记录 #" + threatId + "（" + time + "）",
                                         resource, false, 4);
                }
            }
            return list;
        }

        private static void AddThreatFinding(List<Finding> list, HashSet<string> seen,
            string threatName, string resource, bool active, int severityId)
        {
            if (string.IsNullOrWhiteSpace(resource)) resource = "（Defender 内部记录，无文件路径）";
            string key = string.IsNullOrEmpty(resource) ? threatName : resource;
            if (!seen.Add(key)) return;

            Severity severity = active ? MapSeverity(severityId) : Severity.Keep;
            long size = 0;
            try { if (File.Exists(resource)) size = new FileInfo(resource).Length; } catch { }

            list.Add(new Finding
            {
                Kind = "File",
                KindLabel = "Defender 威胁",
                Name = threatName,
                Path = resource,
                Target = resource,
                Reason = active
                    ? "Windows Defender 判定为恶意程序且仍然存在"
                    : "Windows Defender 已处理的恶意程序记录（可在报告里查看，一般无需再操作）",
                Severity = severity,
                Module = ModuleDefender,
                SizeBytes = size
            });
        }

        /// <summary>Defender SeverityID：1 严重 2 高 3 中 4 低 5 极低。</summary>
        private static Severity MapSeverity(int id)
        {
            if (id <= 2) return Severity.High;
            if (id == 3) return Severity.Medium;
            return Severity.Medium;
        }

        /// <summary>
        /// 按需扫描：快速扫描（系统关键位置），或指定目录的自定义扫描。
        /// 返回 Defender 的原始输出，扫描完请重新拉取威胁列表。
        /// </summary>
        public static string RunScan(string customFolder, Action<string> progress)
        {
            try
            {
                if (!File.Exists(MpCmdRun)) return "找不到 MpCmdRun.exe";
                string args;
                if (string.IsNullOrEmpty(customFolder))
                {
                    args = "-Scan -ScanType 1";
                    progress("Defender 快速扫描中（系统关键位置，可能需要几分钟）...");
                }
                else
                {
                    args = "-Scan -ScanType 3 -File \"" + customFolder + "\"";
                    progress("Defender 扫描目录：" + customFolder);
                }

                ProcessStartInfo psi = new ProcessStartInfo(MpCmdRun, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(600000);
                    progress("Defender 扫描结束。");
                    return output;
                }
            }
            catch (Exception ex) { return "扫描失败：" + ex.Message; }
        }
    }
}
