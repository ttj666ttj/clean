using System;

namespace DouShen
{
    public enum Severity
    {
        High = 0,    // 建议清理：推广软件本体或其复活机制
        Medium = 1,  // 可选：残留项或来源正常但位置敏感的东西
        Keep = 2     // 建议保留：正常软件的组件
    }

    /// <summary>
    /// 一条扫描结果。Kind 决定清理与还原方式。
    /// </summary>
    public class Finding
    {
        public string Kind;         // 内部类型：Directory / File / Service / Driver / RunValue / Task / Uninstall / Process / ShellExt
        public string KindLabel;    // 显示用中文类型
        public string Name;         // 名称
        public string Path;         // 路径或注册表位置
        public string Target;       // 服务名 / 任务名 / 进程 ID
        public string Detail;       // 附加信息（如加载的 DLL、启动项数据）
        public string Reason;       // 为什么判定为推广软件
        public Severity Severity;
        public long SizeBytes;
        public bool Selected;

        // 2.0 新增：让非技术用户也能看懂的解释
        public string Group;        // 来源：谁带来的（如「鲁大师组件」「星聚时代推广引擎」）
        public string Advice;       // 建议操作（如「建议清理」「建议保留」）
        public string Impact;       // 清理后的影响（如「无影响」「可能导致 XX 软件失效」）
        public bool Ignored;        // 是否在忽略名单里

        // 3.0 新增：是哪个引擎发现的
        public string Module;       // 特征规则 / 启发式分析 / Windows Defender

        public string Key
        {
            get { return Kind + "|" + Path + "|" + Target; }
        }

        public string SizeText
        {
            get
            {
                if (SizeBytes <= 0) return "-";
                if (SizeBytes < 1024) return SizeBytes + " B";
                if (SizeBytes < 1024L * 1024) return (SizeBytes / 1024.0).ToString("0.0") + " KB";
                if (SizeBytes < 1024L * 1024 * 1024) return (SizeBytes / 1024.0 / 1024.0).ToString("0.0") + " MB";
                return (SizeBytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " GB";
            }
        }

        public string SeverityLabel
        {
            get
            {
                if (Severity == Severity.High) return "建议清理";
                if (Severity == Severity.Keep) return "建议保留";
                return "可选";
            }
        }

        /// <summary>这个位置能不能用资源管理器打开（注册表之类的不行）。</summary>
        public bool HasFolderLocation
        {
            get
            {
                if (string.IsNullOrEmpty(Path)) return false;
                if (Path.IndexOf("HKLM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Path.IndexOf("HKCU", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Path.IndexOf("HKEY_", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                return Path.IndexOf(':') >= 0 || Path.StartsWith("\\");
            }
        }
    }
}
