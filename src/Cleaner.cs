using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace DouShen
{
    public class RestoreEntry
    {
        public string Kind;
        public string Name;
        public string Original;
        public string Backup;
        public string Time;
        public bool PendingReboot;
    }

    /// <summary>
    /// 清理器：默认动作是「移入隔离区」，注册表项先导出再删，保证可还原。
    /// 对删不掉的文件做强制处理：结束占用进程 → 清属性 → 夺权（takeown/icacls）→
    /// 仍被占用就先复制进隔离区，再登记重启后删除。
    /// </summary>
    public static class Cleaner
    {
        public static string QuarantineRoot { get { return Paths.Quarantine; } }

        public static string LastQuarantine
        {
            get
            {
                try
                {
                    string[] dirs = Directory.GetDirectories(QuarantineRoot);
                    if (dirs.Length == 0) return null;
                    Array.Sort(dirs);
                    return dirs[dirs.Length - 1];
                }
                catch { return null; }
            }
        }

        private static string SysExe(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\" + name);
        }

        private static string Run(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    string output = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(30000);
                    return output;
                }
            }
            catch { return ""; }
        }

        // 把一段 PowerShell 写成临时 .ps1 再执行，避免命令行引号被层层吞掉
        private static string RunScript(string script)
        {
            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), "doushen_" + Guid.NewGuid().ToString("N") + ".ps1");
                File.WriteAllText(tmp, script, new UTF8Encoding(true));
                string outp = Run(SysExe("WindowsPowerShell\\v1.0\\powershell.exe"),
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + tmp + "\"");
                try { File.Delete(tmp); } catch { }
                return outp;
            }
            catch { return ""; }
        }

        public static bool CreateRestorePoint(Action<string> log)
        {
            try
            {
                log("正在创建系统还原点...");
                Run(SysExe("WindowsPowerShell\\v1.0\\powershell.exe"),
                    "-NoProfile -ExecutionPolicy Bypass -Command \"Checkpoint-Computer -Description '豆神暴力清清理前' -RestorePointType 'MODIFY_SETTINGS'\"");
                return true;
            }
            catch { return false; }
        }

        public static List<RestoreEntry> Clean(List<Finding> items, bool restorePoint, Action<string> log, Action<int, int> progress)
        {
            List<RestoreEntry> done = new List<RestoreEntry>();
            if (items.Count == 0) return done;

            string stamp = Paths.Stamp();
            string target = Path.Combine(QuarantineRoot, stamp + "_清理" + items.Count + "项");
            Directory.CreateDirectory(target);
            string regDir = Path.Combine(target, "_注册表");
            Directory.CreateDirectory(regDir);
            string manifest = Path.Combine(target, "还原清单.tsv");

            if (restorePoint) CreateRestorePoint(log);

            // 先结束进程、停服务，避免文件被占用
            foreach (Finding f in items)
            {
                if (f.Kind == "Process")
                {
                    try { Process.GetProcessById(int.Parse(f.Target)).Kill(); log("已结束进程：" + f.Name); }
                    catch { }
                }
                else if (f.Kind == "Service" || f.Kind == "Driver")
                {
                    Run(SysExe("sc.exe"), "stop \"" + f.Target + "\"");
                }
            }

            // 启发式发现的「自启入口」清掉后，把它的程序本体一并隔离，
            // 否则入口没了、木马还在，下次还能重新注册。
            List<Finding> payloads = new List<Finding>();
            foreach (Finding f in items)
            {
                if (f.Module != "启发式分析") continue;
                if (f.Kind != "RunValue" && f.Kind != "Task" && f.Kind != "Service") continue;
                string file = Scanner.ResolveTarget(f.Detail);
                if (string.IsNullOrEmpty(file)) continue;
                if (!File.Exists(file)) continue;
                if (Scanner.IsProtected(file)) continue;
                if (!Authenticode.InSuspiciousLocation(file)) continue;
                if (payloads.Exists(delegate (Finding x) { return string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase); }))
                    continue;
                payloads.Add(new Finding
                {
                    Kind = "File",
                    KindLabel = "程序本体",
                    Name = Path.GetFileName(file),
                    Path = file,
                    Target = file,
                    Reason = "上一条自启项指向的程序本体，一并隔离",
                    Severity = f.Severity,
                    Module = f.Module,
                    SizeBytes = File.Exists(file) ? new FileInfo(file).Length : 0
                });
            }
            if (payloads.Count > 0)
            {
                log("同时隔离 " + payloads.Count + " 个关联的程序本体。");
                foreach (Finding p in payloads) items.Add(p);
            }

            int index = 0;
            foreach (Finding f in items)
            {
                index++;
                if (progress != null) progress(index, items.Count);
                try
                {
                    RestoreEntry e = new RestoreEntry
                    {
                        Kind = f.Kind,
                        Name = f.Name,
                        Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    };

                    switch (f.Kind)
                    {
                        case "Directory":
                        case "File":
                            HandleFileOrDirectory(f, target, index, regDir, e, log);
                            break;

                        case "Service":
                        case "Driver":
                            {
                                string reg = Path.Combine(regDir, "service_" + Safe(f.Target) + ".reg");
                                Run(SysExe("reg.exe"), "export \"HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + f.Target + "\" \"" + reg + "\" /y");
                                Run(SysExe("sc.exe"), "delete \"" + f.Target + "\"");
                                e.Original = "HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + f.Target;
                                e.Backup = reg;
                                log("已删除" + f.KindLabel + "：" + f.Name);
                                break;
                            }
                        case "ShellExt":
                            {
                                string reg = Path.Combine(regDir, "shell_" + Safe(f.Name) + ".reg");
                                string export = f.Target.Replace("HKEY_CLASSES_ROOT", "HKCR");
                                Run(SysExe("reg.exe"), "export \"" + export + "\" \"" + reg + "\" /y");
                                DeleteKeyTree(f.Target);
                                e.Original = f.Target;
                                e.Backup = reg;
                                log("已移除右键菜单劫持：" + f.Name);
                                break;
                            }
                        case "RunValue":
                            {
                                string[] parts = f.Target.Split('|');
                                string hive = parts[0].Substring(0, 4);
                                string key = parts[0].Substring(5);
                                string name = parts[1];
                                string reg = Path.Combine(regDir, "run_" + Safe(name) + ".reg");
                                Run(SysExe("reg.exe"), "export \"" + ToRegPath(parts[0]) + "\" \"" + reg + "\" /y");
                                using (Microsoft.Win32.RegistryKey rk =
                                    (hive == "HKCU" ? Microsoft.Win32.Registry.CurrentUser : Microsoft.Win32.Registry.LocalMachine)
                                    .OpenSubKey(key, true))
                                {
                                    if (rk != null) rk.DeleteValue(name, false);
                                }
                                e.Original = parts[0] + "\\" + name;
                                e.Backup = reg;
                                log("已删除自启动项：" + name);
                                break;
                            }
                        case "Task":
                            {
                                string xml = Path.Combine(regDir, "task_" + Safe(f.Name) + ".xml");
                                string dump = Run(SysExe("schtasks.exe"), "/query /tn \"" + f.Target + "\" /xml ONE");
                                if (!string.IsNullOrWhiteSpace(dump)) File.WriteAllText(xml, dump, Encoding.Unicode);
                                Run(SysExe("schtasks.exe"), "/delete /tn \"" + f.Target + "\" /f");
                                e.Original = f.Target;
                                e.Backup = xml;

                                // 有些推广软件把任务文件留在 Tasks 目录里但已不注册，schtasks 删不掉，直接删文件
                                string taskFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                                    @"System32\Tasks" + f.Target);
                                if (File.Exists(taskFile))
                                {
                                    try { File.Delete(taskFile); } catch { }
                                }
                                if (File.Exists(taskFile)) log("失败：计划任务仍被占用，请重启后再清一次：" + f.Name);
                                else log("已删除计划任务：" + f.Name);
                                break;
                            }
                        case "Uninstall":
                            {
                                string reg = Path.Combine(regDir, "uninstall_" + Safe(f.Name) + ".reg");
                                Run(SysExe("reg.exe"), "export \"" + ToRegPath(f.Target) + "\" \"" + reg + "\" /y");
                                DeleteKeyTree(f.Target);
                                e.Original = f.Target;
                                e.Backup = reg;
                                log("已删除卸载登记：" + f.Name);
                                break;
                            }
                        case "Process":
                            {
                                try { Process.GetProcessById(int.Parse(f.Target)).Kill(); log("已结束进程：" + f.Name); }
                                catch { }
                                e.Original = f.Path;
                                e.Backup = "";
                                break;
                            }
                    }

                    if (!string.IsNullOrEmpty(e.Original))
                    {
                        done.Add(e);
                        string[] cols = { e.Kind, e.Name, e.Original, e.Backup, e.Time, e.PendingReboot ? "1" : "0" };
                        File.AppendAllText(manifest, string.Join("\t", cols) + Environment.NewLine, Encoding.UTF8);
                    }
                }
                catch (Exception ex)
                {
                    log("失败：" + f.Name + " — " + ex.Message);
                }
            }

            WriteBatchReadme(target, items, done);
            return done;
        }

        // ---------- 文件/目录的强制隔离 ----------
        private static void HandleFileOrDirectory(Finding f, string batchDir, int index,
            string regDir, RestoreEntry e, Action<string> log)
        {
            // 应用商店（UWP）形式的推广软件：删目录会留下坏注册，必须走 Remove-AppxPackage
            if (f.Path.StartsWith(@"C:\Program Files\WindowsApps\", StringComparison.OrdinalIgnoreCase))
            {
                string script =
                    "$ErrorActionPreference='Continue'\r\n" +
                    "$path='" + f.Path.Replace("'", "''") + "'\r\n" +
                    "Get-AppxPackage | Where-Object { $_.InstallLocation -eq $path } | ForEach-Object { Remove-AppxPackage -Package $_.PackageFullName -ErrorAction Continue }\r\n" +
                    "Start-Sleep -Milliseconds 800\r\n" +
                    "if (@(Get-AppxPackage | Where-Object { $_.InstallLocation -eq $path }).Count -eq 0) { 'DOUSHEN_OK' } else { 'DOUSHEN_FAIL' }\r\n";
                string outp = RunScript(script);
                if (outp.IndexOf("DOUSHEN_OK") >= 0)
                {
                    e.Original = f.Path;
                    e.Backup = "";
                    log("已卸载应用包：" + f.Name);
                }
                else
                {
                    log("失败：应用包仍在使用（可到 设置→应用 里手动卸载）：" + f.Name);
                }
                return;
            }

            string itemName = index.ToString("00") + "_" + Paths.SafeName(f.Name);
            string dest = Path.Combine(batchDir, itemName);
            int n = 1;
            while (Directory.Exists(dest) || File.Exists(dest))
                dest = Path.Combine(batchDir, itemName + "_" + (n++));

            ForceMove(f.Path, dest, log);

            e.Original = f.Path;
            e.Backup = dest;
            e.PendingReboot = PendingMark.Contains(f.Path);
            PendingMark.Remove(f.Path);
            if (e.PendingReboot)
                log("文件被占用，已复制进隔离区，原位置将在重启后删除：" + f.Name);
            else
                log("已隔离：" + f.Name + "（" + f.SizeText + "）");
        }

        /// <summary>
        /// 强制把文件/目录移到隔离区；实在移不动就复制 + 登记重启删除。
        /// </summary>
        private static void ForceMove(string source, string dest, Action<string> log)
        {
            // 第一轮：清只读/系统/隐藏属性后直接试
            try
            {
                ResetAttributes(source);
                MoveEntry(source, dest);
                return;
            }
            catch { }

            // 第二轮：杀掉占用进程后再试
            try
            {
                KillLockingProcesses(source);
                ResetAttributes(source);
                MoveEntry(source, dest);
                return;
            }
            catch { }

            // 第三轮：夺权（takeown + icacls）后再试
            try
            {
                GrantControl(source);
                ResetAttributes(source);
                MoveEntry(source, dest);
                return;
            }
            catch { }

            // 第四轮：复制进隔离区，原位置登记重启后删除
            CopyEntry(source, dest);
            ScheduleDelete(source);
            // 记录在调用方通过 e.PendingReboot 标记——这里用路径约定传递
            PendingMark.Add(source);
        }

        private static readonly HashSet<string> PendingMark = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static void MoveEntry(string source, string dest)
        {
            if (Directory.Exists(source)) Directory.Move(source, dest);
            else File.Move(source, dest);
        }

        private static void ResetAttributes(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                    return;
                }
                if (Directory.Exists(path))
                {
                    foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    {
                        try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void KillLockingProcesses(string path)
        {
            string prefix = path.ToLowerInvariant();
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string module = p.MainModule.FileName.ToLowerInvariant();
                    if (module.Equals(prefix) || module.StartsWith(prefix.TrimEnd('\\') + "\\"))
                        p.Kill();
                }
                catch { }
                finally { p.Dispose(); }
            }
        }

        private static void GrantControl(string path)
        {
            try
            {
                Run(SysExe("takeown.exe"), "/F \"" + path + "\"" + (Directory.Exists(path) ? " /R /D Y" : ""));
                Run(SysExe("icacls.exe"), "\"" + path + "\" /grant administrators:F /T /Q");
            }
            catch { }
        }

        private static void CopyEntry(string source, string dest)
        {
            if (File.Exists(source))
            {
                File.Copy(source, dest, true);
                return;
            }
            CopyDirectory(source, dest);
        }

        private static void CopyDirectory(string source, string dest)
        {
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), true);
            }
            foreach (string dir in Directory.GetDirectories(source))
            {
                CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
            }
        }

        /// <summary>
        /// 登记重启后删除：写 PendingFileRenameOperations（成对的 路径 + 空字符串）。
        /// 目录要把里面所有文件都登记上，再登记目录本身。
        /// </summary>
        private static void ScheduleDelete(string path)
        {
            List<string> targets = new List<string>();
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                    targets.Add(file);
                foreach (string dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories))
                    targets.Add(dir);
                targets.Add(path);
            }
            else targets.Add(path);

            using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Session Manager", true))
            {
                if (rk == null) return;
                List<string> current = new List<string>();
                string[] existing = rk.GetValue("PendingFileRenameOperations") as string[];
                if (existing != null) current.AddRange(existing);
                foreach (string t in targets)
                {
                    current.Add(@"\??\" + t);
                    current.Add("");
                }
                rk.SetValue("PendingFileRenameOperations", current.ToArray(),
                    Microsoft.Win32.RegistryValueKind.MultiString);
            }
        }

        /// <summary>还原时取消对某个路径的重启删除登记。</summary>
        private static void CancelPending(string path)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Session Manager", true))
                {
                    if (rk == null) return;
                    string[] existing = rk.GetValue("PendingFileRenameOperations") as string[];
                    if (existing == null) return;

                    List<string> keep = new List<string>();
                    for (int i = 0; i < existing.Length; i++)
                    {
                        if (existing[i].IndexOf(path, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // 跳过这一对（路径 + 紧随的空串）
                            if (i + 1 < existing.Length && existing[i + 1].Length == 0) i++;
                            continue;
                        }
                        keep.Add(existing[i]);
                    }
                    rk.SetValue("PendingFileRenameOperations", keep.ToArray(),
                        Microsoft.Win32.RegistryValueKind.MultiString);
                }
            }
            catch { }
        }

        private static void WriteBatchReadme(string batchDir, List<Finding> items, List<RestoreEntry> done)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("豆神暴力清 · 隔离批次说明");
                sb.AppendLine("时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("计划处理：" + items.Count + " 项，成功：" + done.Count + " 项");
                sb.AppendLine();
                sb.AppendLine("每个文件夹以「序号_名称」命名，对应一个被隔离的项目；");
                sb.AppendLine("「_注册表」里是服务、启动项等注册表/任务备份；");
                sb.AppendLine("「还原清单.tsv」记录了所有项目的原始位置，在程序的「隔离区」页面可一键还原。");
                File.WriteAllText(Path.Combine(batchDir, "清理说明.txt"), sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        private static string Safe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "item";
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Length > 80 ? s.Substring(0, 80) : s;
        }

        private static string ToRegPath(string hivePath)
        {
            if (hivePath.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase))
                return "HKCU" + hivePath.Substring(4);
            if (hivePath.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase))
                return "HKLM" + hivePath.Substring(4);
            return hivePath;
        }

        private static void DeleteKeyTree(string path)
        {
            try
            {
                if (path.StartsWith("HKEY_CLASSES_ROOT", StringComparison.OrdinalIgnoreCase))
                {
                    string sub = path.Substring("HKEY_CLASSES_ROOT".Length).TrimStart('\\');
                    Microsoft.Win32.Registry.ClassesRoot.DeleteSubKeyTree(sub, false);
                }
                else if (path.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase))
                {
                    string sub = path.Substring(4).TrimStart('\\');
                    Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                }
                else if (path.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase))
                {
                    string sub = path.Substring(4).TrimStart('\\');
                    Microsoft.Win32.Registry.LocalMachine.DeleteSubKeyTree(sub, false);
                }
            }
            catch { }
        }

        // ---------- 还原 ----------
        public static List<RestoreEntry> LoadAll()
        {
            List<RestoreEntry> all = new List<RestoreEntry>();
            try
            {
                foreach (string dir in Directory.GetDirectories(QuarantineRoot))
                {
                    string manifest = Path.Combine(dir, "还原清单.tsv");
                    if (!File.Exists(manifest)) continue;
                    foreach (string line in File.ReadAllLines(manifest, Encoding.UTF8))
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        string[] p = line.Split('\t');
                        if (p.Length < 5) continue;
                        all.Add(new RestoreEntry
                        {
                            Kind = p[0], Name = p[1], Original = p[2], Backup = p[3],
                            Time = p[4],
                            PendingReboot = p.Length > 5 && p[5] == "1"
                        });
                    }
                }
            }
            catch { }
            return all;
        }

        public static bool Restore(RestoreEntry e, Action<string> log)
        {
            try
            {
                switch (e.Kind)
                {
                    case "Directory":
                    case "File":
                        CancelPending(e.Original);
                        if (Directory.Exists(e.Backup)) Directory.Move(e.Backup, e.Original);
                        else if (File.Exists(e.Backup)) File.Move(e.Backup, e.Original);
                        else { log("备份已不存在：" + e.Name); return false; }
                        break;
                    case "Service":
                    case "Driver":
                    case "ShellExt":
                    case "RunValue":
                    case "Uninstall":
                        if (!File.Exists(e.Backup)) { log("注册表备份丢失：" + e.Name); return false; }
                        Run(SysExe("reg.exe"), "import \"" + e.Backup + "\"");
                        break;
                    case "Task":
                        if (!File.Exists(e.Backup)) { log("任务备份丢失：" + e.Name); return false; }
                        Run(SysExe("schtasks.exe"), "/create /tn \"" + e.Original + "\" /xml \"" + e.Backup + "\" /f");
                        break;
                    default:
                        return false;
                }
                log("已还原：" + e.Name);
                return true;
            }
            catch (Exception ex)
            {
                log("还原失败：" + e.Name + " — " + ex.Message);
                return false;
            }
        }

        public static void OpenFolder(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }
    }
}
