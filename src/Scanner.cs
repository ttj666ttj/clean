using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace DouShen
{
    /// <summary>
    /// 扫描器：只用「命名特征 + 文件结构指纹 + 行为特征」判定，绝不靠“看起来可疑”。
    /// 所有规则都写在 Keywords.cs 里，方便社区补充。
    /// </summary>
    public static partial class Scanner
    {
        public static readonly string[] NameKeywords = new string[]
        {
            "GPU Optimization", "gpu_opt",
            "NameForge", "name_forge",
            "FolderGlance", "folder_glance",
            "FileRescue", "file_rescue", "filerescue",
            "GreenCore", "greencore",
            "LdsCClean", "ldscclean", "ludashi", "鲁大师",
            "keytaskpop", "keytask",
            "StarGatherAge", "stargatherage",
            "NuoWoPack", "nuowopack",
            "rwlrepush",
            "sys_boost", "Sys Boost",
            "hardware_common",
            "app_shell_cache",
            "dpe_worker",
            "显卡性能优化", "C盘瘦身", "百战霸主", "Total PC Cleaner"
        };

        /// <summary>命中即绝对跳过：系统组件、杀软、硬件驱动、游戏平台。</summary>
        public static readonly string[] ProtectedKeywords = new string[]
        {
            @"C:\Windows\", "WinSxS",
            "Windows Defender", "MsMpEng", "SecurityHealth", "Sense",
            "360", "Qihoo", "Huorong", "火绒", "Kingsoft", "金山", "Tencent", "腾讯",
            "QQProtect", "WeChat", "DingTalk", "钉钉", "Alipay", "支付宝",
            "NVIDIA", "Intel", "AMD", "Realtek", "Logitech", "Razer", "SteelSeries",
            "Microsoft", "Office", "Edge", "Steam", "EpicGames", "Battle.net",
            "AntiCheat", "ACE-", "EasyAntiCheat", "BattlEye", "Vanguard", "Denuvo",
            "VMware", "VirtualBox", "Docker",
            "Windows Media Player", "Windows Mail"
        };

        public static bool MatchKeyword(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string k in NameKeywords)
                if (text.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static bool IsProtected(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (path.IndexOf(@"\Windows\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (string k in ProtectedKeywords)
                if (path.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static long DirSize(string dir)
        {
            try
            {
                long total = 0;
                foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(f).Length; } catch { }
                }
                return total;
            }
            catch { return 0; }
        }

        private static void Add(List<Finding> list, Finding f)
        {
            foreach (Finding x in list)
                if (x.Kind == f.Kind && x.Path == f.Path && x.Target == f.Target) return;
            list.Add(f);
        }

        public static List<Finding> Scan(Action<string> progress)
        {
            List<Finding> result = new List<Finding>();

            // 每一段独立兜底：没有管理员权限时某个注册表/任务目录读不了，只跳过这一段，不整体崩掉
            Guard(delegate { ScanDirectories(result, progress, 1, 8); });
            Guard(delegate { ScanServices(result, progress, 2, 8); });
            Guard(delegate { ScanDrivers(result, progress, 3, 8); });
            Guard(delegate { ScanShellExtensions(result, progress, 4, 8); });
            Guard(delegate { ScanRunValues(result, progress, 5, 8); });
            Guard(delegate { ScanTasks(result, progress, 6, 8); });
            Guard(delegate { ScanUninstall(result, progress, 7, 8); });
            Guard(delegate { ScanDesktop(result, progress, 7, 8); });
            Guard(delegate { ScanProcesses(result, progress, 8, 8); });

            LastScan = new ScanInfo { Mode = "常规位置", Time = DateTime.Now, Locations = 9 };
            EnrichAll(result);
            return result;
        }

        /// <summary>跑一段扫描，权限不足或个别节点异常时静默跳过。</summary>
        public static void Guard(Action body)
        {
            try { body(); }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (IOException) { }
            catch (ArgumentException) { }
        }

        // ---------- 1. 程序目录 ----------
        private static void ScanDirectories(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查程序目录...", step, total));

            string[] roots = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            };

            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                string[] dirs;
                try { dirs = Directory.GetDirectories(root); } catch { continue; }

                foreach (string dir in dirs)
                {
                    if (IsProtected(dir)) continue;
                    string name = Path.GetFileName(dir);

                    bool hit = MatchKeyword(name);
                    if (!hit)
                    {
                        // 下载器三件套：updatecfg.ini + dpe_worker(或 pack) + update.exe
                        bool cfg = File.Exists(Path.Combine(dir, "updatecfg.ini"));
                        bool worker = File.Exists(Path.Combine(dir, "dpe_worker")) || File.Exists(Path.Combine(dir, "pack"));
                        bool upd = File.Exists(Path.Combine(dir, "update.exe"));
                        if (cfg && worker && upd) hit = true;
                    }

                    if (hit)
                    {
                        Add(result, new Finding
                        {
                            Kind = "Directory",
                            KindLabel = "程序目录",
                            Name = name,
                            Path = dir,
                            Reason = "推广软件目录（含下载器特征文件）",
                            Severity = Severity.High,
                            SizeBytes = DirSize(dir)
                        });
                        continue;
                    }

                    string[] subs;
                    try { subs = Directory.GetDirectories(dir); } catch { continue; }
                    foreach (string sub in subs)
                    {
                        if (IsProtected(sub)) continue;
                        if (MatchKeyword(Path.GetFileName(sub)))
                        {
                            Add(result, new Finding
                            {
                                Kind = "Directory",
                                KindLabel = "程序目录",
                                Name = Path.GetFileName(sub),
                                Path = sub,
                                Reason = "推广软件目录",
                                Severity = Severity.High,
                                SizeBytes = DirSize(sub)
                            });
                        }
                    }
                }
            }
        }

        // ---------- 自定义目录 ----------
        /// <summary>
        /// 扫描用户指定的目录（比如 D 盘某个下载文件夹）。只认名字特征和下载器三件套，
        /// 最多下钻 5 层、最多 20 万个条目、90 秒上限，避免在超大目录里卡死。
        /// </summary>
        public static List<Finding> ScanFolder(string root, Action<string> progress)
        {
            List<Finding> result = new List<Finding>();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return result;

            progress("检查指定目录：" + root);

            Stopwatch clock = Stopwatch.StartNew();
            int visited = 0;
            Stack<string> stack = new Stack<string>();
            stack.Push(root);
            int baseDepth = root.TrimEnd('\\').Split('\\').Length;

            while (stack.Count > 0)
            {
                if (clock.ElapsedMilliseconds > 90000 || visited > 200000)
                {
                    progress("目录太大，已扫描 " + visited + " 个条目后停止（结果可能不完整）");
                    break;
                }

                string dir = stack.Pop();
                if (IsProtected(dir)) continue;

                string[] subs = null;
                try { subs = Directory.GetDirectories(dir); } catch { continue; }
                if (visited % 500 == 0) progress("已检查 " + visited + " 个条目…");

                foreach (string sub in subs)
                {
                    visited++;
                    if (IsProtected(sub)) continue;
                    string name = Path.GetFileName(sub);

                    bool hit = MatchKeyword(name);
                    if (!hit)
                    {
                        bool cfg = File.Exists(Path.Combine(sub, "updatecfg.ini"));
                        bool worker = File.Exists(Path.Combine(sub, "dpe_worker")) || File.Exists(Path.Combine(sub, "pack"));
                        bool upd = File.Exists(Path.Combine(sub, "update.exe"));
                        hit = cfg && worker && upd;
                    }

                    if (hit)
                    {
                        Add(result, new Finding
                        {
                            Kind = "Directory",
                            KindLabel = "程序目录",
                            Name = name,
                            Path = sub,
                            Reason = "指定目录里发现的推广软件目录",
                            Severity = Severity.High,
                            SizeBytes = DirSize(sub)
                        });
                        continue;   // 命中就不再往里钻
                    }

                    // 每层再检查一下文件（快捷方式/可执行文件/下载包）
                    string[] files = null;
                    try { files = Directory.GetFiles(sub); } catch { files = new string[0]; }
                    foreach (string file in files)
                    {
                        visited++;
                        string fn = Path.GetFileName(file);
                        if (!MatchKeyword(fn)) continue;
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext != ".lnk" && ext != ".exe" && ext != ".dll" && ext != ".7z" &&
                            ext != ".zip" && ext != ".rar" && ext != ".dat" && ext != ".set") continue;

                        long size = 0;
                        try { size = new FileInfo(file).Length; } catch { }

                        Add(result, new Finding
                        {
                            Kind = "File",
                            KindLabel = "可疑文件",
                            Name = fn,
                            Path = file,
                            Reason = "文件名命中推广软件特征",
                            Severity = (ext == ".lnk" || ext == ".exe") ? Severity.High : Severity.Medium,
                            SizeBytes = size
                        });
                    }

                    int depth = sub.TrimEnd('\\').Split('\\').Length - baseDepth;
                    if (depth < 5)
                    {
                        try
                        {
                            FileAttributes attr = File.GetAttributes(sub);
                            if ((attr & FileAttributes.ReparsePoint) == 0) stack.Push(sub);
                        }
                        catch { }
                    }
                }
            }

            progress("指定目录检查完成，共看了 " + visited + " 个条目");
            LastScan = new ScanInfo { Mode = "指定目录", Folder = root, Time = DateTime.Now, Locations = 1 };
            EnrichAll(result);
            return result;
        }

        // ---------- 2. 伪装服务 ----------
        private static void ScanServices(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查系统服务...", step, total));

            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if (root == null) return;
                foreach (string name in root.GetSubKeyNames())
                {
                    using (RegistryKey k = root.OpenSubKey(name))
                    {
                        if (k == null) continue;
                        int type = 0;
                        try { type = Convert.ToInt32(k.GetValue("Type", 0)); } catch { }
                        if (type == 1 || type == 2) continue;   // 驱动交给驱动检查

                        string image = k.GetValue("ImagePath") as string;
                        if (string.IsNullOrEmpty(image)) continue;

                        if (image.IndexOf("svchost.exe", StringComparison.OrdinalIgnoreCase) >= 0 &&
                            image.IndexOf(" -k", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // 伪装成 svchost 共享服务的守护进程：真正的宿主是 Parameters\ServiceDll
                            using (RegistryKey p = k.OpenSubKey("Parameters"))
                            {
                                string dll = p == null ? null : p.GetValue("ServiceDll") as string;
                                if (!string.IsNullOrEmpty(dll))
                                {
                                    string real = dll.Replace(@"\??\", "");
                                    if (IsProtected(real)) continue;
                                    if (MatchKeyword(real) || MatchKeyword(name) ||
                                        real.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        Add(result, new Finding
                                        {
                                            Kind = "Service",
                                            KindLabel = "伪装服务",
                                            Name = name,
                                            Path = real,
                                            Target = name,
                                            Detail = image,
                                            Reason = "伪装成系统服务，是「删了又回来」的元凶",
                                            Severity = Severity.High
                                        });
                                    }
                                }
                            }
                        }
                        else if (MatchKeyword(image) && !IsProtected(image))
                        {
                            Add(result, new Finding
                            {
                                Kind = "Service",
                                KindLabel = "服务",
                                Name = name,
                                Path = image.Replace("\"", ""),
                                Target = name,
                                Reason = "推广软件注册的服务",
                                Severity = Severity.High
                            });
                        }
                    }
                }
            }
        }

        // ---------- 3. 内核驱动 ----------
        private static void ScanDrivers(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查内核驱动...", step, total));

            using (RegistryKey root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if (root == null) return;
                foreach (string name in root.GetSubKeyNames())
                {
                    using (RegistryKey k = root.OpenSubKey(name))
                    {
                        if (k == null) continue;
                        int type = 0;
                        try { type = Convert.ToInt32(k.GetValue("Type", 0)); } catch { }
                        if (type != 1) continue;

                        string image = k.GetValue("ImagePath") as string;
                        if (string.IsNullOrEmpty(image)) continue;
                        string real = image.Replace(@"\??\", "").Replace("\"", "");
                        if (IsProtected(real)) continue;

                        if (MatchKeyword(real))
                        {
                            Add(result, new Finding
                            {
                                Kind = "Driver",
                                KindLabel = "内核驱动",
                                Name = name,
                                Path = real,
                                Target = name,
                                Reason = "推广软件注册的内核驱动",
                                Severity = Severity.High
                            });
                        }
                        else if (real.IndexOf(@"\AppData\Local\Temp\", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            Add(result, new Finding
                            {
                                Kind = "Driver",
                                KindLabel = "内核驱动",
                                Name = name,
                                Path = real,
                                Target = name,
                                Reason = "从临时目录加载的驱动（监控类工具常见，可保留）",
                                Severity = Severity.Medium
                            });
                        }
                    }
                }
            }
        }

        // ---------- 4. 右键菜单劫持 ----------
        private static void ScanShellExtensions(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查右键菜单...", step, total));

            string[] roots = new string[]
            {
                @"*\shellex\ContextMenuHandlers",
                @"Directory\shellex\ContextMenuHandlers",
                @"Directory\Background\shellex\ContextMenuHandlers",
                @"Folder\shellex\ContextMenuHandlers",
                @"AllFilesystemObjects\shellex\ContextMenuHandlers"
            };

            foreach (string sub in roots)
            {
                string full = @"HKEY_CLASSES_ROOT\" + sub;
                using (RegistryKey rk = Registry.ClassesRoot.OpenSubKey(sub))
                {
                    if (rk == null) continue;
                    foreach (string handler in rk.GetSubKeyNames())
                    {
                        using (RegistryKey hk = rk.OpenSubKey(handler))
                        {
                            if (hk == null) continue;
                            string clsid = hk.GetValue("") as string;
                            if (string.IsNullOrEmpty(clsid)) continue;

                            string dll = "";
                            using (RegistryKey ck = Registry.ClassesRoot.OpenSubKey(@"CLSID\" + clsid + @"\InprocServer32"))
                                if (ck != null) dll = (ck.GetValue("") as string) ?? "";

                            if (IsProtected(dll)) continue;
                            if (MatchKeyword(dll) || MatchKeyword(handler))
                            {
                                Add(result, new Finding
                                {
                                    Kind = "ShellExt",
                                    KindLabel = "右键菜单",
                                    Name = handler,
                                    Path = full + @"\" + handler,
                                    Target = full + @"\" + handler,
                                    Detail = dll,
                                    Reason = "右键菜单被劫持，指向推广软件模块",
                                    Severity = Severity.High
                                });
                            }
                        }
                    }
                }
            }
        }

        // ---------- 5. 开机启动项 ----------
        private static void ScanRunValues(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查开机启动项...", step, total));

            string[] keys = new string[]
            {
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                @"Software\Microsoft\Windows\CurrentVersion\RunOnce",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"
            };

            foreach (RegistryKey hive in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                foreach (string key in keys)
                {
                    using (RegistryKey rk = hive.OpenSubKey(key))
                    {
                        if (rk == null) continue;
                        foreach (string valueName in rk.GetValueNames())
                        {
                            string data = rk.GetValue(valueName) as string ?? "";
                            string hiveName = (hive == Registry.CurrentUser) ? "HKCU" : "HKLM";

                            if (MatchKeyword(valueName) || MatchKeyword(data))
                            {
                                Add(result, new Finding
                                {
                                    Kind = "RunValue",
                                    KindLabel = "自启动",
                                    Name = valueName,
                                    Path = hiveName + @"\" + key,
                                    Target = hiveName + @"\" + key + "|" + valueName,
                                    Detail = data,
                                    Reason = "推广软件的开机自启",
                                    Severity = Severity.High
                                });
                            }
                            else if (data.Length > 200)
                            {
                                string guess = data.Trim('"');
                                int exe = guess.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                                if (exe > 0) guess = guess.Substring(0, exe + 4).Trim('"');
                                if (!File.Exists(guess))
                                {
                                    Add(result, new Finding
                                    {
                                        Kind = "RunValue",
                                        KindLabel = "自启动",
                                        Name = valueName,
                                        Path = hiveName + @"\" + key,
                                        Target = hiveName + @"\" + key + "|" + valueName,
                                        Detail = data,
                                        Reason = "启动项内容异常（超长且指向的程序不存在）",
                                        Severity = Severity.Medium
                                    });
                                }
                            }
                        }
                    }
                }
            }
        }

        // ---------- 6. 计划任务 ----------
        private static void ScanTasks(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查计划任务...", step, total));

            string taskDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\Tasks");
            if (!Directory.Exists(taskDir)) return;

            foreach (string file in Directory.EnumerateFiles(taskDir, "*", SearchOption.AllDirectories))
            {
                string rel;
                try
                {
                    rel = file.Substring(taskDir.Length).TrimStart('\\');
                    if (rel.StartsWith("Microsoft\\", StringComparison.OrdinalIgnoreCase)) continue;
                    string content;
                    try { content = File.ReadAllText(file); } catch { continue; }

                    if (MatchKeyword(content) || MatchKeyword(rel))
                    {
                        Add(result, new Finding
                        {
                            Kind = "Task",
                            KindLabel = "计划任务",
                            Name = Path.GetFileNameWithoutExtension(file),
                            Path = file,
                            Target = "\\" + rel,
                            Reason = "推广软件注册的定时任务",
                            Severity = Severity.High
                        });
                    }
                }
                catch { }
            }
        }

        // ---------- 7. 卸载登记项 ----------
        private static void ScanUninstall(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查已安装程序列表...", step, total));

            string[] keys = new string[]
            {
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (RegistryKey hive in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
            {
                foreach (string key in keys)
                {
                    using (RegistryKey rk = hive.OpenSubKey(key))
                    {
                        if (rk == null) continue;
                        foreach (string sub in rk.GetSubKeyNames())
                        {
                            using (RegistryKey sk = rk.OpenSubKey(sub))
                            {
                                if (sk == null) continue;
                                string display = sk.GetValue("DisplayName") as string;
                                if (string.IsNullOrEmpty(display)) continue;
                                string loc = sk.GetValue("InstallLocation") as string ?? "";

                                if (MatchKeyword(display) || MatchKeyword(loc))
                                {
                                    string hiveName = (hive == Registry.CurrentUser) ? "HKCU" : "HKLM";
                                    Add(result, new Finding
                                    {
                                        Kind = "Uninstall",
                                        KindLabel = "卸载登记",
                                        Name = display,
                                        Path = hiveName + @"\" + key + @"\" + sub,
                                        Target = hiveName + @"\" + key + @"\" + sub,
                                        Reason = "推广软件在控制面板里的登记项",
                                        Severity = Severity.High
                                    });
                                }
                            }
                        }
                    }
                }
            }
        }

        // ---------- 桌面 ----------
        private static void ScanDesktop(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查桌面...", step, total));

            string[] desktops = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            object wsh = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t != null) wsh = Activator.CreateInstance(t);
            }
            catch { }

            foreach (string desk in desktops)
            {
                if (string.IsNullOrEmpty(desk) || !Directory.Exists(desk)) continue;
                foreach (string file in Directory.EnumerateFiles(desk))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string name = Path.GetFileName(file);

                    if (ext == ".lnk" && wsh != null)
                    {
                        try
                        {
                            object sc = wsh.GetType().InvokeMember("CreateShortcut",
                                System.Reflection.BindingFlags.InvokeMethod, null, wsh, new object[] { file });
                            string target = sc.GetType().InvokeMember("TargetPath",
                                System.Reflection.BindingFlags.GetProperty, null, sc, null) as string ?? "";

                            if (MatchKeyword(name) || MatchKeyword(target))
                            {
                                bool dead = (!string.IsNullOrEmpty(target) && !File.Exists(target) && !Directory.Exists(target));
                                Add(result, new Finding
                                {
                                    Kind = "File",
                                    KindLabel = "快捷方式",
                                    Name = name,
                                    Path = file,
                                    Target = target,
                                    Reason = dead ? "空壳快捷方式（点了会重新下载）" : "推广软件的快捷方式",
                                    Severity = Severity.High
                                });
                            }
                        }
                        catch { }
                    }
                    else if (ext == ".dll")
                    {
                        // 桌面出现 DLL：几乎都是推广下载器释放的依赖库
                        bool valid = false;
                        try { valid = IsSigned(file); } catch { }
                        if (!valid)
                        {
                            Add(result, new Finding
                            {
                                Kind = "File",
                                KindLabel = "文件",
                                Name = name,
                                Path = file,
                                Reason = "桌面上未签名的 DLL（推广下载器释放的依赖库）",
                                Severity = Severity.Medium
                            });
                        }
                    }
                }
            }
        }

        private static bool IsSigned(string file)
        {
            try
            {
                System.Security.Cryptography.X509Certificates.X509Certificate cert =
                    System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(file);
                return cert != null;
            }
            catch { return false; }
        }

        // ---------- 8. 运行中的进程 ----------
        private static void ScanProcesses(List<Finding> result, Action<string> progress, int step, int total)
        {
            progress(string.Format("[{0}/{1}] 检查运行中的进程...", step, total));

            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string path = p.MainModule.FileName;
                    if (IsProtected(path)) continue;
                    if (MatchKeyword(path))
                    {
                        Add(result, new Finding
                        {
                            Kind = "Process",
                            KindLabel = "进程",
                            Name = p.ProcessName,
                            Path = path,
                            Target = p.Id.ToString(),
                            Reason = "推广软件进程正在运行",
                            Severity = Severity.High
                        });
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }

            // 桌面残留的旧 DLL（位于用户目录，非桌面）
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string pattern in new string[] { "app_shell_cache_*" })
            {
                try
                {
                    foreach (string d in Directory.GetDirectories(dir, pattern))
                    {
                        if (IsProtected(d)) continue;
                        Add(result, new Finding
                        {
                            Kind = "Directory",
                            KindLabel = "程序目录",
                            Name = Path.GetFileName(d),
                            Path = d,
                            Reason = "推广下载器释放的临时程序包",
                            Severity = Severity.High,
                            SizeBytes = DirSize(d)
                        });
                    }
                }
                catch { }
            }
        }
    }
}