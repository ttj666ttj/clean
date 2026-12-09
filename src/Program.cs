using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace DouShen
{
    internal static class Program
    {
        public static bool IsAdmin
        {
            get
            {
                try
                {
                    using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    {
                        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                    }
                }
                catch { return false; }
            }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            // 无界面自检：造样本 → 扫描 → 清理 → 复查 → 还原，报告写入数据目录的日志文件夹
            if (args != null && Array.IndexOf(args, "--selftest") >= 0)
            {
                Environment.Exit(SelfTest.Run());
                return;
            }

            // 无界面扫描：快速扫描（或加目录参数扫指定目录），报告写入数据目录，同时在 TEMP 留一份方便脚本核对
            if (args != null && Array.IndexOf(args, "--scan") >= 0)
            {
                try
                {
                    int idx = Array.IndexOf(args, "--scan");
                    string folder = (idx + 1 < args.Length && !args[idx + 1].StartsWith("-")) ? args[idx + 1] : null;

                    List<Finding> list = folder != null
                        ? Engine.RunFolder(folder, delegate (string m) { })
                        : Engine.RunQuick(delegate (string m) { });

                    string report = ReportBuilder.Build(list, Scanner.LastScan);
                    string file = Path.Combine(Paths.Reports, "命令行扫描_" + Paths.Stamp() + ".txt");
                    try { File.WriteAllText(file, report, new UTF8Encoding(false)); } catch { }
                    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "doushen_scan.txt"), report, Encoding.UTF8); } catch { }
                    Console.Out.WriteLine(report);
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    string msg = ex.GetType().FullName + " :: " + ex.Message;
                    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "doushen_scan_err.txt"), msg + "\r\n" + ex.StackTrace); } catch { }
                    Environment.Exit(2);
                }
                return;
            }

            // 无界面清理：清掉全部「建议清理」项，日志写入数据目录
            if (args != null && Array.IndexOf(args, "--clean-high") >= 0)
            {
                List<Finding> found = Engine.RunQuick(delegate (string m) { });
                List<Finding> high = found.FindAll(delegate (Finding f) { return f.Severity == Severity.High; });
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("豆神暴力清 · 清理日志");
                sb.AppendLine("时间：" + DateTime.Now + "   管理员：" + IsAdmin);
                sb.AppendLine("待处理：" + high.Count + " 项");
                sb.AppendLine(new string('-', 60));
                List<RestoreEntry> done = Cleaner.Clean(high, false,
                    delegate (string m) { sb.AppendLine(m); }, null);
                sb.AppendLine(new string('-', 60));
                sb.AppendLine("完成：" + done.Count + " 项");
                string log = Path.Combine(Paths.Logs, "命令行清理_" + Paths.Stamp() + ".txt");
                try { File.WriteAllText(log, sb.ToString(), new UTF8Encoding(false)); } catch { }
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "doushen_clean.txt"), sb.ToString(), Encoding.UTF8); } catch { }
                Environment.Exit(0);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e)
            {
                try
                {
                    File.WriteAllText(Path.Combine(Path.GetTempPath(), "doushen_error.txt"), e.Exception.ToString());
                }
                catch { }
                MessageBox.Show("程序出错：\r\n" + e.Exception.Message + "\r\n\r\n请带上「个人中心」的诊断信息反馈。",
                    "豆神暴力清", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            // 启动动画
            using (SplashForm splash = new SplashForm())
            {
                splash.ShowDialog();
            }

            try
            {
                Application.Run(new MainForm(args));
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "doushen_error.txt"), ex.ToString()); } catch { }
                MessageBox.Show("程序启动失败：\r\n" + ex.Message, "豆神暴力清", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
