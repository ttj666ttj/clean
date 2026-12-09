using System;
using System.Collections.Generic;

namespace DouShen
{
    /// <summary>一次扫描的元信息：用的什么模式、扫了哪个目录、什么时间。</summary>
    public class ScanInfo
    {
        public string Mode = "快速扫描";
        public string Folder = "";
        public DateTime Time = DateTime.Now;
        public int Locations = 9;
        public string ScopeText = "";
    }

    /// <summary>
    /// 扫描结果的「人话解释」：来源家族、建议操作、清理影响。
    /// 规则集中在这一个文件里，加新软件时只改这里。
    /// </summary>
    public static partial class Scanner
    {
        public static ScanInfo LastScan = new ScanInfo();

        // 顺序敏感：先匹配更具体的词
        private static readonly string[,] FamilyMap = new string[,]
        {
            { "ludashi", "鲁大师（随装组件）" },
            { "鲁大师", "鲁大师（随装组件）" },
            { "ldscclean", "鲁大师（随装组件）" },
            { "sys_boost", "鲁大师（随装组件）" },
            { "hardware_common", "鲁大师（随装组件）" },
            { "gpu_opt", "显卡性能优化（推广软件）" },
            { "gpu optimization", "显卡性能优化（推广软件）" },
            { "显卡性能优化", "显卡性能优化（推广软件）" },
            { "nameforge", "NameForge（推广软件）" },
            { "folderglance", "FolderGlance（推广软件）" },
            { "filerescue", "FileRescue（推广软件）" },
            { "stargatherage", "星聚时代推广引擎" },
            { "nuowopack", "诺沃推广引擎" },
            { "keytaskpop", "弹窗推广（百战霸主等）" },
            { "keytask", "弹窗推广（百战霸主等）" },
            { "rwlrepush", "弹窗推广（百战霸主等）" },
            { "百战霸主", "弹窗推广（百战霸主等）" },
            { "greencore", "推广下载器（GreenCore）" },
            { "hwinfo", "硬件监控工具（HWiNFO）" },
            { "winring0", "硬件监控/灯效工具（WinRing0 通用驱动）" },
            { "c盘瘦身", "系统清理类推广软件" },
            { "total pc cleaner", "系统清理类推广软件" },
            { "dpe_worker", "推广下载器" },
            { "app_shell_cache", "推广下载器" }
        };

        private static string FamilyOf(string text)
        {
            if (string.IsNullOrEmpty(text)) return "来源不明的可疑项";
            for (int i = 0; i < FamilyMap.GetLength(0); i++)
            {
                if (text.IndexOf(FamilyMap[i, 0], StringComparison.OrdinalIgnoreCase) >= 0)
                    return FamilyMap[i, 1];
            }
            return "来源不明的可疑项";
        }

        private static void Enrich(Finding f)
        {
            if (string.IsNullOrEmpty(f.Module)) f.Module = "特征规则";

            // ---------- Windows Defender 的发现 ----------
            if (f.Module == "Windows Defender")
            {
                f.Group = "Windows Defender 杀毒引擎";
                if (f.Severity == Severity.High)
                {
                    f.Advice = "建议清理：Defender 已判定为恶意程序，建议立即处理并全盘复查";
                    f.Impact = "文件移入隔离区，可在「隔离区」还原；同时建议更新病毒库后再扫一次";
                    f.Selected = true;
                }
                else
                {
                    f.Advice = "建议保留：这是 Defender 已经处理过的历史记录，仅作存档";
                    f.Impact = "无影响：对应威胁已经被 Defender 清除";
                    f.Selected = false;
                }
                return;
            }

            // ---------- 启发式分析的发现 ----------
            if (f.Module == "启发式分析")
            {
                f.Group = "未知程序（启发式识别）";
                if (f.Severity == Severity.High)
                {
                    f.Advice = "建议清理：行为符合木马/流氓软件模式（无签名 + 可疑位置 + 开机自启）";
                    f.Impact = "文件移入隔离区可还原；如果这其实是你认识的软件，还原后点「忽略」即可";
                    f.Selected = true;
                }
                else
                {
                    f.Advice = "可选：确认你不认识它再清理；认识且来源正常就点「忽略」";
                    f.Impact = "清理后对应软件可能需要重新配置；隔离区可一键还原";
                    f.Selected = false;
                }
                return;
            }

            // ---------- 特征规则的发现（原逻辑） ----------
            string all = string.Join(" ", f.Name, f.Path, f.Detail, f.Reason);
            f.Group = FamilyOf(all);

            if (f.Severity == Severity.High)
            {
                f.Advice = "建议清理：这是推广软件的一部分，留着会继续弹窗，或把软件重新下载回来";
                f.Impact = "无影响：文件只是移入隔离区，需要时在「隔离区」里可以一键恢复";
                f.Selected = true;
            }
            else if (f.Severity == Severity.Keep)
            {
                f.Advice = "建议保留：这是正常软件在用的组件";
                f.Impact = "清理后对应软件可能无法正常工作";
                f.Selected = false;
            }
            else
            {
                if (f.Kind == "Driver")
                {
                    f.Advice = "建议保留：这是你装的硬件工具（监控、灯效、风扇控制）在用的驱动";
                    f.Impact = "清理后硬件监控、灯效或风扇控制可能失效；如果那些工具已经卸载，也可以清理";
                }
                else
                {
                    f.Advice = "可选：清理只会让系统更干净，不影响正常使用";
                    f.Impact = "无影响：它指向的程序已经不存在了";
                }
                f.Selected = false;
            }
        }

        /// <summary>扫描结束后统一调用：填充解释、套用忽略名单。</summary>
        public static void EnrichAll(List<Finding> list)
        {
            HashSet<string> ignored = IgnoreList.Load();
            foreach (Finding f in list)
            {
                f.Ignored = ignored.Contains(f.Key);
                if (!f.Ignored) Enrich(f);
            }
            list.RemoveAll(delegate (Finding f) { return f.Ignored; });
        }
    }
}
