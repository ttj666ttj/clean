using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace DouShen
{
    /// <summary>
    /// 内置自检：在 %TEMP% 里造一个完整的「推广软件」样本（目录 + 下载器三件套 + 自启动 + 计划任务 + 桌面空壳快捷方式），
    /// 然后跑一遍 扫描 → 清理 → 复查 → 还原，验证规则和隔离机制都真的有效。
    /// 只动自己造的东西，退出时全部还原并删除。
    /// </summary>
    internal static class SelfTest
    {
        private static readonly List<string> Lines = new List<string>();
        private static int failures;

        private static void Check(bool ok, string what, string detail = "")
        {
            Lines.Add((ok ? "[PASS] " : "[FAIL] ") + what + (string.IsNullOrEmpty(detail) ? "" : "  →  " + detail));
            if (!ok) failures++;
        }

        /// <summary>环境不满足（比如没有管理员权限）时跳过，不计失败。</summary>
        private static void Skip(string what)
        {
            Lines.Add("[SKIP] " + what);
        }

        private static string SysExe(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\" + name);
        }

        private static string RunCmd(string exe, string args)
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
                    string o = p.StandardOutput.ReadToEnd();
                    p.StandardError.ReadToEnd();
                    p.WaitForExit(20000);
                    return o;
                }
            }
            catch (Exception ex) { return "ERR:" + ex.Message; }
        }

        public static int Run()
        {
            Lines.Clear();
            failures = 0;

            Lines.Add("豆神暴力清 · 内置自检");
            Lines.Add("时间：" + DateTime.Now);
            Lines.Add("权限：管理员=" + Program.IsAdmin);
            Lines.Add(new string('-', 60));

            string sandbox = Path.GetTempPath();
            string junkDir = null;
            foreach (string candidate in new string[] { "GPU Optimization", "NameForge", "FolderGlance", "FileRescue", "GreenCore7z" })
            {
                string path = Path.Combine(sandbox, candidate);
                if (!Directory.Exists(path)) { junkDir = path; break; }
            }
            if (junkDir == null) junkDir = Path.Combine(sandbox, "GPU Optimization");
            string junkExe = Path.Combine(junkDir, "gpu_opt_ui.exe");
            const string runName = "GPU Optimization";
            const string taskName = @"\gpu_opt_updater_test";
            string lnkPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "显卡性能优化.lnk");

            object wsh = null;
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t != null) wsh = Activator.CreateInstance(t);
            }
            catch { }

            try
            {
                // ---------- 造样本 ----------
                Directory.CreateDirectory(junkDir);
                File.WriteAllText(Path.Combine(junkDir, "updatecfg.ini"), "[update]\r\nurl=http://example.com/pack.dat\r\n");
                File.WriteAllText(Path.Combine(junkDir, "dpe_worker"), "worker");
                File.WriteAllText(Path.Combine(junkDir, "update.exe"), "fake");
                File.WriteAllText(junkExe, "fake");

                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (rk != null) rk.SetValue(runName, "\"" + junkExe + "\" --silent");
                }

                if (Program.IsAdmin)
                {
                    RunCmd(SysExe("schtasks.exe"),
                        "/create /tn \"" + taskName + "\" /tr \"\\\"" + junkExe + "\\\" /update\" /sc minute /mo 60 /f");
                }
                // 没有管理员权限时任务建不出来、也读不到，相关断言降级为 SKIP，不当成失败
                bool taskCreated = Program.IsAdmin;
                int expectAtLeast = taskCreated ? 4 : 3;

                if (wsh != null)
                {
                    object sc = wsh.GetType().InvokeMember("CreateShortcut",
                        System.Reflection.BindingFlags.InvokeMethod, null, wsh, new object[] { lnkPath });
                    sc.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { junkExe });
                    sc.GetType().InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { junkDir });
                    sc.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                }

                Lines.Add("样本已就位：" + junkDir);
                Lines.Add("");
                Lines.Add("一、扫描能否认出");
                List<Finding> all = Scanner.Scan(delegate (string m) { });
                Check(all.Any(f => f.Kind == "Directory" && string.Equals(f.Path, junkDir, StringComparison.OrdinalIgnoreCase)),
                    "认出程序目录（含下载器三件套）");
                Check(all.Any(f => f.Kind == "RunValue" && f.Name == runName), "认出开机自启项");
                if (taskCreated) Check(all.Any(f => f.Kind == "Task"), "认出计划任务");
                else Skip("认出计划任务（无管理员权限，样本任务建不出来）");
                Check(all.Any(f => f.Kind == "File" && f.Path == lnkPath), "认出桌面快捷方式");

                List<Finding> planted = all.Where(f =>
                    (f.Path != null && f.Path.IndexOf(junkDir, StringComparison.OrdinalIgnoreCase) >= 0)
                    || (f.Kind == "RunValue" && f.Name == runName)
                    || (f.Kind == "Task" && f.Name.IndexOf("gpu_opt_updater_test", StringComparison.OrdinalIgnoreCase) >= 0)
                    || (f.Kind == "File" && f.Path == lnkPath)).ToList();
                Check(planted.Count >= expectAtLeast, "样本命中项数量", planted.Count + " 项");

                Lines.Add("");
                Lines.Add("二、清理能否真的清掉（全部走隔离区）");
                List<RestoreEntry> done = Cleaner.Clean(planted, false, delegate (string m) { Lines.Add("   · " + m); }, null);
                Check(!Directory.Exists(junkDir), "目录已从原位消失");
                Check(!RunValueExists(runName), "自启动项已删除");
                if (taskCreated)
                    Check(RunCmd(SysExe("schtasks.exe"), "/query /tn \"" + taskName + "\"").IndexOf("gpu_opt_updater_test", StringComparison.OrdinalIgnoreCase) < 0,
                        "计划任务已删除");
                else Skip("计划任务已删除（无管理员权限，样本任务没建）");
                Check(!File.Exists(lnkPath), "桌面快捷方式已删除");
                Check(done.Count >= expectAtLeast, "隔离记录数量", done.Count + " 条");

                Lines.Add("");
                Lines.Add("三、清理后会不会复活");
                List<Finding> again = Scanner.Scan(delegate (string m) { });
                bool revived = again.Any(f =>
                    (f.Path != null && f.Path.IndexOf(junkDir, StringComparison.OrdinalIgnoreCase) >= 0)
                    || (f.Kind == "RunValue" && f.Name == runName)
                    || (f.Kind == "Task" && f.Name.IndexOf("gpu_opt_updater_test", StringComparison.OrdinalIgnoreCase) >= 0)
                    || (f.Kind == "File" && f.Path == lnkPath));
                Check(!revived, "复查未发现样本复活");

                Lines.Add("");
                Lines.Add("四、还原能否把东西放回去");
                int ok = 0;
                foreach (RestoreEntry e in done)
                    if (Cleaner.Restore(e, delegate (string m) { Lines.Add("   · " + m); })) ok++;
                Check(Directory.Exists(junkDir), "目录已回到原位");
                Check(File.Exists(Path.Combine(junkDir, "update.exe")), "文件内容完整");
                Check(ok >= expectAtLeast, "还原成功数量", ok + " 条");
            }
            catch (Exception ex)
            {
                Lines.Add("[FAIL] 自检异常：" + ex);
                failures++;
            }
            finally
            {
                // ---------- 收拾现场 ----------
                try { if (File.Exists(lnkPath)) File.Delete(lnkPath); } catch { }
                try
                {
                    using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                    {
                        if (rk != null && rk.GetValue(runName) != null) rk.DeleteValue(runName, false);
                    }
                }
                catch { }
                RunCmd(SysExe("schtasks.exe"), "/delete /tn \"" + taskName + "\" /f");
                try { if (Directory.Exists(junkDir)) Directory.Delete(junkDir, true); } catch { }
            }

            Lines.Add(new string('-', 60));
            Lines.Add(failures == 0 ? "结论：全部通过" : ("结论：" + failures + " 项失败"));

            string report = Path.Combine(Path.GetTempPath(), "doushen_selftest.txt");
            try { File.WriteAllLines(report, Lines, Encoding.UTF8); } catch { }

            return failures == 0 ? 0 : 1;
        }

        private static bool RunValueExists(string name)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return rk != null && rk.GetValue(name) != null;
            }
            catch { return false; }
        }
    }
}