using System;
using System.Collections.Generic;
using System.Reflection;

namespace DouShen
{
    public static class Probe
    {
        public static int Main()
        {
            AppDomain.CurrentDomain.AssemblyResolve += delegate (object s, ResolveEventArgs e)
            {
                Console.WriteLine("RESOLVE FAIL: " + e.Name);
                return null;
            };
            try
            {
                List<Finding> list = Scanner.RunHeuristics(delegate (string m) { });
                Console.WriteLine("启发式条目数: " + list.Count);
                foreach (Finding f in list)
                {
                    if ((f.Name != null && f.Name.IndexOf("Agent", StringComparison.OrdinalIgnoreCase) >= 0) ||
                        (f.Path != null && f.Path.IndexOf("UnknownAgent", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        Console.WriteLine("命中: " + f.Name + " | " + f.Severity + " | " + f.Path);
                    }
                }

                string cmd = "\"C:\\Users\\21723\\AppData\\Roaming\\UnknownAgentLab\\x7q2m9k4.exe\" /silent";
                string resolved = Scanner.ResolveTarget(cmd);
                Console.WriteLine("ResolveTarget => " + resolved);
                Console.WriteLine("IsSigned=" + Authenticode.IsSigned(resolved) +
                    " InSuspicious=" + Authenticode.InSuspiciousLocation(resolved));
                Console.WriteLine("IsProtected=" + Scanner.IsProtected(resolved) +
                    " MatchKeyword=" + Scanner.MatchKeyword(resolved));
            }
            catch (Exception ex)
            {
                Exception e = ex;
                while (e != null)
                {
                    Console.WriteLine("EX: " + e.GetType().FullName + " " + e.Message);
                    if (e is ReflectionTypeLoadException)
                    {
                        foreach (Exception le in ((ReflectionTypeLoadException)e).LoaderExceptions)
                            Console.WriteLine("  LOADER: " + le.GetType().FullName + " " + le.Message);
                    }
                    e = e.InnerException;
                }
                return 2;
            }
            return 0;
        }
    }
}
