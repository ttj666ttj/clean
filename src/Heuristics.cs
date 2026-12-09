using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DouShen
{
    /// <summary>
    /// 启发式分析：不依赖具体软件名字，而是看「行为」——
    /// 一个没有签名的程序，躲在临时目录/AppData 里，还通过注册表、计划任务、服务、启动文件夹
    /// 实现开机自启，这就是流氓软件和木马的通用行为模式。
    /// 另外识别双扩展名伪装、IFEO 劫持、Winlogon 劫持等常见手法。
    /// </summary>
    public static partial class Scanner
    {
        private const string ModuleHeuristic = "启发式分析";

        public static List<Finding> RunHeuristics(Action<string> progress)
        {
            List<Finding> result = new List<Finding>();

            progress("启发式：收集所有开机自启入口...");
            List<PersistenceEntry> entries = new List<PersistenceEntry>();
            CollectRunKeys(entries);
            CollectStartupFolder(entries);
            CollectTasks(entries);
            CollectServicesHeuristic(entries);
            CollectWinlogon(entries);
            CollectIfeo(entries);

            Dbg("共收集 " + entries.Count + " 个自启入口");
            progress("启发式：分析 " + entries.Count + " 个自启入口...");
            foreach (PersistenceEntry entry in entries)
            {
                Dbg("入口: " + entry.Name + "  命令: " + entry.Command);
                AnalyzePersistence(result, entry);
            }

            progress("启发式：检查伪装文件...");
            CollectDoubleExtension(result);

            Dbg("启发式输出 " + result.Count + " 条");
            return result;
        }

        internal static void Dbg(string text)
        {
            try
            {
                if (Environment.GetEnvironmentVariable("DOUSHEN_DEBUG") != "1") return;
                string file = System.IO.Path.Combine(Paths.Logs, "debug_heuristic.txt");
                System.IO.File.AppendAllText(file, text + Environment.NewLine, new System.Text.UTF8Encoding(false));
            }
            catch { }
        }

        // ---------- 数据结构 ----------
        private class PersistenceEntry
        {
            public string Kind;        // 与 Finding.Kind 保持一致，便于去重
            public string KindLabel;
            public string Name;
            public string RegPath;    // Finding.Path
            public string Target;     // Finding.Target
            public string Command;    // 原始命令行
            public string EntryPoint; // 中文描述：从哪里发现的
        }

        // ---------- 1. Run / RunOnce 注册表 ----------
        private static void CollectRunKeys(List<PersistenceEntry> entries)
        {
            string[] keys =
            {
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"
            };

            foreach (RegistryKey hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (string key in keys)
                {
                    using (RegistryKey rk = hive.OpenSubKey(key))
                    {
                        if (rk == null) continue;
                        string hiveName = (hive == Registry.CurrentUser) ? "HKCU" : "HKLM";
                        foreach (string valueName in rk.GetValueNames())
                        {
                            string data = rk.GetValue(valueName) as string;
                            if (string.IsNullOrWhiteSpace(data)) continue;
                            entries.Add(new PersistenceEntry
                            {
                                Kind = "RunValue",
                                KindLabel = "自启动",
                                Name = valueName,
                                RegPath = hiveName + @"\" + key,
                                Target = hiveName + @"\" + key + "|" + valueName,
                                Command = data,
                                EntryPoint = "注册表开机启动项"
                            });
                        }
                    }
                }
            }
        }

        // ---------- 2. 启动文件夹 ----------
        private static void CollectStartupFolder(List<PersistenceEntry> entries)
        {
            string[] folders =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)
            };

            object wsh = CreateWsh();

            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string command = null;
                    string name = Path.GetFileName(file);

                    if (ext == ".lnk" && wsh != null)
                    {
                        command = ResolveShortcut(wsh, file);
                    }
                    else if (ext == ".exe" || ext == ".bat" || ext == ".cmd" || ext == ".scr" || ext == ".com")
                    {
                        command = file;
                    }
                    if (string.IsNullOrEmpty(command)) continue;

                    entries.Add(new PersistenceEntry
                    {
                        Kind = "RunValue",
                        KindLabel = "启动文件夹",
                        Name = name,
                        RegPath = folder,
                        Target = folder + "|" + name,
                        Command = command,
                        EntryPoint = "启动文件夹"
                    });
                }
            }
        }

        // ---------- 3. 计划任务 ----------
        private static void CollectTasks(List<PersistenceEntry> entries)
        {
            string taskDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\Tasks");
            if (!Directory.Exists(taskDir)) return;

            foreach (string file in Directory.EnumerateFiles(taskDir, "*", SearchOption.AllDirectories))
            {
                string rel;
                try
                {
                    rel = file.Substring(taskDir.Length).TrimStart('\\');
                    if (rel.StartsWith("Microsoft\\", StringComparison.OrdinalIgnoreCase)) continue;

                    string content = File.ReadAllText(file);
                    Match m = Regex.Match(content, @"<Command>(.*?)</Command>", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    string command = m.Groups[1].Value;
                    Match arg = Regex.Match(content, @"<Arguments>(.*?)</Arguments>", RegexOptions.IgnoreCase);
                    if (arg.Success) command += " " + arg.Groups[1].Value;

                    entries.Add(new PersistenceEntry
                    {
                        Kind = "Task",
                        KindLabel = "计划任务",
                        Name = Path.GetFileNameWithoutExtension(file),
                        RegPath = file,
                        Target = "\\" + rel,
                        Command = command,
                        EntryPoint = "计划任务"
                    });
                }
                catch { }
            }
        }

        // ---------- 4. 服务（含 svchost 宿主） ----------
        private static void CollectServicesHeuristic(List<PersistenceEntry> entries)
        {
            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if (root == null) return;
                foreach (string name in root.GetSubKeyNames())
                {
                    using (RegistryKey k = root.OpenSubKey(name))
                    {
                        if (k == null) continue;
                        int type;
                        try { type = Convert.ToInt32(k.GetValue("Type", 0)); } catch { continue; }

                        string image = k.GetValue("ImagePath") as string;
                        if (string.IsNullOrWhiteSpace(image)) continue;

                        if (type == 1)
                        {
                            // 内核驱动：只关注从临时目录加载且无签名的
                            string real = image.Replace(@"\??\", "").Replace("\"", "");
                            if (real.IndexOf(@"\Temp\", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            entries.Add(new PersistenceEntry
                            {
                                Kind = "Driver",
                                KindLabel = "内核驱动",
                                Name = name,
                                RegPath = real,
                                Target = name,
                                Command = real,
                                EntryPoint = "内核驱动"
                            });
                            continue;
                        }

                        string command = image;
                        if (image.IndexOf("svchost.exe", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            image.IndexOf(" -k", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            using (RegistryKey p = k.OpenSubKey("Parameters"))
                            {
                                string dll = p == null ? null : p.GetValue("ServiceDll") as string;
                                if (string.IsNullOrEmpty(dll)) continue;
                                command = dll.Replace(@"\??\", "");
                            }
                        }

                        entries.Add(new PersistenceEntry
                        {
                            Kind = "Service",
                            KindLabel = "服务",
                            Name = name,
                            RegPath = command.Replace("\"", ""),
                            Target = name,
                            Command = command,
                            EntryPoint = "系统服务"
                        });
                    }
                }
            }
        }

        // ---------- 5. Winlogon 劫持 ----------
        private static void CollectWinlogon(List<PersistenceEntry> entries)
        {
            using (RegistryKey rk = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon"))
            {
                if (rk == null) return;

                string shell = rk.GetValue("Shell") as string;
                if (!string.IsNullOrWhiteSpace(shell) &&
                    !string.Equals(shell.Trim(), "explorer.exe", StringComparison.OrdinalIgnoreCase))
                {
                    entries.Add(new PersistenceEntry
                    {
                        Kind = "RunValue", KindLabel = "登录配置", Name = "Shell",
                        RegPath = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon",
                        Target = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon|Shell",
                        Command = shell, EntryPoint = "Winlogon 登录外壳"
                    });
                }

                string userinit = rk.GetValue("Userinit") as string;
                if (!string.IsNullOrWhiteSpace(userinit))
                {
                    string first = userinit.Split(',')[0].Trim();
                    if (!first.EndsWith("userinit.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entries.Add(new PersistenceEntry
                        {
                            Kind = "RunValue", KindLabel = "登录配置", Name = "Userinit",
                            RegPath = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon",
                            Target = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon|Userinit",
                            Command = userinit, EntryPoint = "Winlogon 初始化程序"
                        });
                    }
                }
            }
        }

        // ---------- 6. IFEO 映像劫持 ----------
        private static void CollectIfeo(List<PersistenceEntry> entries)
        {
            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options"))
            {
                if (root == null) return;
                int count = 0;
                foreach (string sub in root.GetSubKeyNames())
                {
                    if (count++ > 500) break;
                    if (!sub.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        !sub.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;

                    using (RegistryKey k = root.OpenSubKey(sub))
                    {
                        string debugger = k == null ? null : k.GetValue("Debugger") as string;
                        if (string.IsNullOrWhiteSpace(debugger)) continue;

                        entries.Add(new PersistenceEntry
                        {
                            Kind = "RunValue", KindLabel = "映像劫持", Name = sub,
                            RegPath = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + sub,
                            Target = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + sub + "|Debugger",
                            Command = debugger, EntryPoint = "IFEO 映像劫持（运行 " + sub + " 前先启动它）"
                        });
                    }
                }
            }
        }

        // ---------- 分析单个自启入口 ----------
        private static void AnalyzePersistence(List<Finding> result, PersistenceEntry entry)
        {
            try
            {
                string targetFile = ResolveTarget(entry.Command);
                if (string.IsNullOrEmpty(targetFile)) { Dbg("  跳过：解析不到目标文件"); return; }
                if (IsProtected(targetFile)) { Dbg("  跳过：受保护路径 " + targetFile); return; }
                if (MatchKeyword(targetFile) || MatchKeyword(entry.Name)) { Dbg("  跳过：特征引擎负责"); return; } // 特征引擎负责，避免重复

                bool signed = Authenticode.IsSigned(targetFile);
                bool suspiciousLocation = Authenticode.InSuspiciousLocation(targetFile);
                bool random = LooksRandom(Path.GetFileNameWithoutExtension(targetFile));
                Dbg("  判定: signed=" + signed + " suspicious=" + suspiciousLocation + " random=" + random);

                Severity severity;
                string reason;

                if (!signed && suspiciousLocation)
                {
                    severity = Severity.High;
                    reason = "没有数字签名的程序通过" + entry.EntryPoint + "实现开机自启，且位于临时/用户目录，是木马和流氓软件的典型行为";
                }
                else if (!signed && random)
                {
                    severity = Severity.High;
                    reason = "无签名、文件名随机生成，且通过" + entry.EntryPoint + "开机自启";
                }
                else
                {
                    // 有签名的自启项（浏览器、网盘、输入法、更新器等）和 Program Files 里
                    // 的未签名程序不作为可疑项报告，避免把正常软件混进结果里让人无从判断。
                    Dbg("  跳过：正常软件特征");
                    return;
                }

                Add(result, new Finding
                {
                    Kind = entry.Kind,
                    KindLabel = entry.KindLabel,
                    Name = entry.Name,
                    Path = entry.RegPath,
                    Target = entry.Target,
                    Detail = entry.Command,
                    Reason = reason,
                    Severity = severity,
                    Module = ModuleHeuristic,
                    SizeBytes = File.Exists(targetFile) ? TrySize(targetFile) : 0
                });
            }
            catch { }
        }

        // ---------- 双扩展名伪装 ----------
        private static void CollectDoubleExtension(List<Finding> result)
        {
            List<string> folders = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            };

            Regex pattern = new Regex(
                @"\.(jpg|jpeg|png|gif|pdf|txt|doc|docx|xls|xlsx|zip|rar|7z|mp4|mp3|mov)\.(exe|scr|cmd|bat|com)$",
                RegexOptions.IgnoreCase);

            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                string[] files;
                try { files = Directory.GetFiles(folder); } catch { continue; }
                foreach (string file in files)
                {
                    if (!pattern.IsMatch(file)) continue;
                    Add(result, new Finding
                    {
                        Kind = "File",
                        KindLabel = "伪装文件",
                        Name = Path.GetFileName(file),
                        Path = file,
                        Target = file,
                        Reason = "双扩展名伪装（看起来是图片/文档，实际是可执行程序），病毒常用手法",
                        Severity = Severity.Medium,
                        Module = ModuleHeuristic,
                        SizeBytes = TrySize(file)
                    });
                }
            }
        }

        // ---------- 命令行解析 ----------
        /// <summary>从一段命令行里解析出真正要运行的文件路径。</summary>
        public static string ResolveTarget(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            string cmd = command.Trim();

            string direct = FirstToken(cmd);
            string resolved = ExpandExisting(direct);
            if (resolved != null)
            {
                // 系统自带的“搬运工”程序：真正的目标在参数里
                string lower = resolved.ToLowerInvariant();
                if (lower.EndsWith("rundll32.exe") || lower.EndsWith("regsvr32.exe") ||
                    lower.EndsWith("cmd.exe") || lower.EndsWith("powershell.exe") ||
                    lower.EndsWith("pwsh.exe") || lower.EndsWith("wscript.exe") ||
                    lower.EndsWith("cscript.exe") || lower.EndsWith("mshta.exe"))
                {
                    string inside = FindFileArgument(cmd);
                    if (inside != null) return inside;
                }
                return resolved;
            }

            // 整体路径不存在时，在参数里找一个真实存在的文件
            return FindFileArgument(cmd);
        }

        private static string FirstToken(string cmd)
        {
            if (cmd.StartsWith("\""))
            {
                int end = cmd.IndexOf('"', 1);
                if (end > 0) return cmd.Substring(1, end - 1);
            }
            int space = cmd.IndexOfAny(new[] { ' ', '\t' });
            return space > 0 ? cmd.Substring(0, space) : cmd;
        }

        private static string ExpandExisting(string path)
        {
            path = Environment.ExpandEnvironmentVariables(path).Trim();
            if (File.Exists(path)) return path;
            string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string sysWow = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);
            string name = Path.GetFileName(path);
            foreach (string dir in new[] { sysDir, sysWow })
            {
                string candidate = Path.Combine(dir, name);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        private static string FindFileArgument(string cmd)
        {
            MatchCollection matches = Regex.Matches(cmd,
                @"[A-Za-z]:\\[^""<>|?*]+?\.(?:dll|exe|js|vbs|hta|bat|cmd|ps1|scr|com)",
                RegexOptions.IgnoreCase);
            foreach (Match m in matches)
            {
                string candidate = m.Value.Trim();
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        /// <summary>随机文件名特征：长、含数字、元音极少。</summary>
        private static bool LooksRandom(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 7) return false;
            int digits = 0, vowels = 0;
            foreach (char c in name)
            {
                if (char.IsDigit(c)) digits++;
                if ("aeiouAEIOU".IndexOf(c) >= 0) vowels++;
            }
            return digits >= 2 && vowels <= 2;
        }

        private static long TrySize(string file)
        {
            try { return new FileInfo(file).Length; } catch { return 0; }
        }

        // ---------- WScript.Shell 快捷方式 ----------
        private static object CreateWsh()
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                return t == null ? null : Activator.CreateInstance(t);
            }
            catch { return null; }
        }

        private static string ResolveShortcut(object wsh, string lnk)
        {
            try
            {
                object sc = wsh.GetType().InvokeMember("CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod, null, wsh, new object[] { lnk });
                return sc.GetType().InvokeMember("TargetPath",
                    System.Reflection.BindingFlags.GetProperty, null, sc, null) as string;
            }
            catch { return null; }
        }
    }
}
