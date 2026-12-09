// 开发用自检程序：不碰真实系统，只在一个临时目录里验证「扫描 → 清理 → 还原」整条链路。
// 编译： csc /target:exe /main:TestHarness /out:obj\TestHarness.exe src\*.cs tools\TestHarness.cs
using System;
using System.Collections.Generic;
using System.IO;
using DouShen;

internal static class TestHarness
{
    private static int fail = 0;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  [PASS] " : "  [FAIL] ") + what);
        if (!ok) fail++;
    }

    private static int Main()
    {
        Console.WriteLine("JunkCleaner 引擎自检");
        Console.WriteLine("----------------------------------------");

        string sandbox = Path.Combine(Path.GetTempPath(), "jc_selftest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        string junk = Path.Combine(sandbox, "NameForge");
        Directory.CreateDirectory(junk);
        File.WriteAllText(Path.Combine(junk, "updatecfg.ini"), "x");
        File.WriteAllText(Path.Combine(junk, "dpe_worker"), "x");
        File.WriteAllText(Path.Combine(junk, "update.exe"), "x");

        // 1. 指纹识别
        bool byName = Scanner.MatchKeyword("NameForge");
        Check(byName, "按名称命中关键词");
        Check(Scanner.IsProtected(@"C:\Program Files\NVIDIA Corporation"), "白名单跳过 NVIDIA 驱动目录");
        Check(Scanner.IsProtected(@"C:\Windows\System32\foo.exe"), "白名单拦下 Windows 目录");

        // 2. 清理（移入隔离区）
        List<Finding> items = new List<Finding>
        {
            new Finding { Kind = "Directory", KindLabel = "程序目录", Name = "NameForge",
                          Path = junk, Reason = "selftest", Severity = Severity.High,
                          SizeBytes = Scanner.DirSize(junk) }
        };

        List<RestoreEntry> done = null;
        try
        {
            done = Cleaner.Clean(items, false, delegate (string m) { Console.WriteLine("     " + m); },
                                 delegate (int i, int n) { });
        }
        catch (Exception ex) { Console.WriteLine("     异常: " + ex.Message); }

        Check(done != null && done.Count == 1, "清理生成 1 条还原记录");
        Check(!Directory.Exists(junk), "原目录已移走");
        Check(done != null && done.Count == 1 && Directory.Exists(done[0].Backup), "隔离区里存在备份");

        // 3. 还原
        bool restored = false;
        if (done != null && done.Count == 1)
            restored = Cleaner.Restore(done[0], delegate (string m) { Console.WriteLine("     " + m); });
        Check(restored && Directory.Exists(junk), "还原后目录回到原位");
        Check(File.Exists(Path.Combine(junk, "update.exe")), "还原后文件内容完整");
        Check(Cleaner.LoadAll().Count >= 1, "还原清单可读取");

        try { Directory.Delete(sandbox, true); } catch { }

        Console.WriteLine("----------------------------------------");
        Console.WriteLine(fail == 0 ? "全部通过" : (fail + " 项失败"));
        return fail == 0 ? 0 : 1;
    }
}