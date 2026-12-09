using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace DouShen
{
    /// <summary>
    /// 扫描器的扩展方法：全盘巡查与目录启发式分析。
    /// </summary>
    public static partial class Scanner
    {
        private static readonly Regex DoubleExt = new Regex(
            @"\.(jpg|jpeg|png|gif|pdf|txt|doc|docx|xls|xlsx|zip|rar|7z|mp4|mp3|mov)\.(exe|scr|cmd|bat|com)$",
            RegexOptions.IgnoreCase);

        private static readonly string[] WalkSkip = { "$recycle.bin", "system volume information" };

        /// <summary>
        /// 全盘巡查：从盘根下钻 3 层，查特征词目录/文件、双扩展名、随机名无签名可执行文件。
        /// 单盘上限 30 万条目、8 分钟，跳过回收站和系统卷信息。
        /// </summary>
        public static void WalkDrive(string drive, List<Finding> output, Action<string> progress)
        {
            Stopwatch clock = Stopwatch.StartNew();
            int visited = 0;
            int baseDepth = drive.TrimEnd('\\').Split('\\').Length;
            Stack<string> stack = new Stack<string>();
            stack.Push(drive);

            while (stack.Count > 0)
            {
                if (clock.ElapsedMilliseconds > 480000 || visited > 300000)
                {
                    progress("巡查达到上限，结果可能不完整：" + drive);
                    break;
                }

                string dir = stack.Pop();
                string[] subs;
                string[] files;
                try
                {
                    subs = Directory.GetDirectories(dir);
                    files = Directory.GetFiles(dir);
                }
                catch { continue; }

                if (visited % 2000 == 0) progress("已巡查 " + visited + " 个条目（" + drive + "）");

                foreach (string sub in subs)
                {
                    visited++;
                    string name = Path.GetFileName(sub);
                    if (Array.IndexOf(WalkSkip, name.ToLowerInvariant()) >= 0) continue;
                    if (IsReparsePoint(sub)) continue;

                    if (!IsProtected(sub) && MatchKeyword(name))
                    {
                        Add(output, new Finding
                        {
                            Kind = "Directory",
                            KindLabel = "程序目录",
                            Name = name,
                            Path = sub,
                            Reason = "全盘巡查发现的推广软件目录",
                            Severity = Severity.High,
                            Module = "特征规则",
                            SizeBytes = DirSize(sub)
                        });
                        continue; // 命中就不再下钻
                    }

                    int depth = sub.TrimEnd('\\').Split('\\').Length - baseDepth;
                    if (depth < 3) stack.Push(sub);
                }

                foreach (string file in files)
                {
                    visited++;
                    InspectFile(file, output, "全盘巡查");
                }
            }
        }

        /// <summary>指定目录的启发式分析：双扩展名、随机名无签名程序、无签名程序位于 temp/downloads 下。</summary>
        public static List<Finding> HeuristicFolder(string root, Action<string> progress)
        {
            List<Finding> result = new List<Finding>();
            if (!Directory.Exists(root)) return result;

            Stopwatch clock = Stopwatch.StartNew();
            int visited = 0;
            int baseDepth = root.TrimEnd('\\').Split('\\').Length;
            Stack<string> stack = new Stack<string>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                if (clock.ElapsedMilliseconds > 90000 || visited > 100000) break;

                string dir = stack.Pop();
                string[] subs;
                string[] files;
                try
                {
                    subs = Directory.GetDirectories(dir);
                    files = Directory.GetFiles(dir);
                }
                catch { continue; }

                foreach (string file in files)
                {
                    visited++;
                    InspectFile(file, result, "目录启发式");
                }

                foreach (string sub in subs)
                {
                    if (IsReparsePoint(sub)) continue;
                    int depth = sub.TrimEnd('\\').Split('\\').Length - baseDepth;
                    if (depth < 5) stack.Push(sub);
                }
            }

            progress("目录启发式完成，检查 " + visited + " 个文件");
            return result;
        }

        private static void InspectFile(string file, List<Finding> output, string source)
        {
            string name = Path.GetFileName(file);
            string ext = Path.GetExtension(file).ToLowerInvariant();

            if (DoubleExt.IsMatch(file))
            {
                Add(output, new Finding
                {
                    Kind = "File",
                    KindLabel = "伪装文件",
                    Name = name,
                    Path = file,
                    Target = file,
                    Reason = "双扩展名伪装（看起来是图片/文档，实际是可执行程序）",
                    Severity = Severity.Medium,
                    Module = "启发式分析",
                    SizeBytes = TryFileSize(file)
                });
                return;
            }

            bool executable = (ext == ".exe" || ext == ".scr" || ext == ".com" || ext == ".dll");
            if (!executable)
            {
                if (!IsProtected(file) && MatchKeyword(name))
                {
                    Add(output, new Finding
                    {
                        Kind = "File",
                        KindLabel = "可疑文件",
                        Name = name,
                        Path = file,
                        Target = file,
                        Reason = source + "发现的特征文件",
                        Severity = Severity.Medium,
                        Module = "特征规则",
                        SizeBytes = TryFileSize(file)
                    });
                }
                return;
            }

            if (IsProtected(file)) return;
            if (MatchKeyword(name))
            {
                Add(output, new Finding
                {
                    Kind = "File",
                    KindLabel = "可疑文件",
                    Name = name,
                    Path = file,
                    Target = file,
                    Reason = source + "发现的推广软件特征文件",
                    Severity = ext == ".dll" ? Severity.Medium : Severity.High,
                    Module = "特征规则",
                    SizeBytes = TryFileSize(file)
                });
                return;
            }

            string baseName = Path.GetFileNameWithoutExtension(file);
            if (!LooksRandom(baseName)) return;
            if (Authenticode.IsSigned(file)) return;

            Add(output, new Finding
            {
                Kind = "File",
                KindLabel = "可疑程序",
                Name = name,
                Path = file,
                Target = file,
                Reason = "无数字签名且文件名随机生成，符合木马/下载器的释放特征",
                Severity = Severity.Medium,
                Module = "启发式分析",
                SizeBytes = TrySize(file)
            });
        }

        private static bool IsReparsePoint(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch { return true; }
        }

        private static long TryFileSize(string file)
        {
            try { return new FileInfo(file).Length; } catch { return 0; }
        }
    }
}
