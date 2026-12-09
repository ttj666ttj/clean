using System;
using System.Drawing;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>使用说明页：操作步骤、注意事项、反馈方式与免责声明。</summary>
    public class HelpPage : UserControl, IPage
    {
        private readonly MainForm shell;

        public HelpPage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow() { }

        private void BuildUi()
        {
            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.Bg
            };
            Controls.Add(scroll);

            Label title = new Label
            {
                Text = "使用说明",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            scroll.Controls.Add(title);

            int y = 46;
            int width = 760;

            y = AddCard(scroll, "一、怎么用", width, y, new[]
            {
                "1. 双击「豆神暴力清.exe」，弹出 UAC 点「是」——清理服务和系统目录必须管理员权限。",
                "2. 首页点「快速扫描」：检查系统盘的程序目录、AppData、桌面、自启项、服务驱动、计划任务等位置。",
                "3. 点任意一条结果，底部「详情」页解释它是什么、谁带来的、建议删不删、删了有什么影响。",
                "4. 红色「建议清理」默认勾好，确认后点「清理选中」；不认识的橙色项先别勾，确认来源再说。",
                "5. 清理后重启电脑，再扫一遍确认没有复活；万一误删，到「隔离区」勾选还原。"
            });

            y = AddCard(scroll, "二、注意事项", width, y, new[]
            {
                "· 本程序不是杀毒软件的替代品：病毒木马识别由 Windows Defender 引擎完成，请保持病毒库更新。",
                "· 首次运行若出现 SmartScreen 蓝窗，是因为程序没有付费购买数字签名，点「更多信息 → 仍要运行」。",
                "· 清理默认只「隔离」不直删，所有内容可还原；注册表项会先导出备份再删除。",
                "· 遇到删不掉、被占用的文件，程序会登记「重启后删除」，重启即生效。",
                "· 不要在压缩包里直接运行，先解压；整个「豆神数据」文件夹可以随时整体拷贝或备份。",
                "· 建议保留「清理前创建还原点」开关，多一道系统级保险。"
            });

            y = AddCard(scroll, "三、反馈方式", width, y, new[]
            {
                "1. 让朋友帮忙看：到「报告」页打开最新报告，把 .txt 文件发出去；",
                "2. 再到「个人中心」点「复制诊断信息」，一起发出，对方能看到系统环境和 Defender 状态；",
                "3. 项目地址固定显示在「设置」页，个人中心点「提交反馈」即可打开。"
            });

            y = AddCard(scroll, "四、免责声明", width, y, new[]
            {
                "本程序按 MIT 许可证提供，作者不对任何直接或间接损失承担责任。",
                "程序只做用户明确授权的扫描与隔离操作，不收集任何数据，不联网，不包含后台服务。",
                "请在理解操作含义的前提下使用，重要数据请先自行备份。"
            });
        }

        private int AddCard(Panel host, string cardTitle, int width, int y, string[] lines)
        {
            int height = 56 + lines.Length * 24 + 16;
            Card card = new Card
            {
                Radius = 16,
                Location = new Point(0, y),
                Size = new Size(width, height)
            };
            host.Controls.Add(card);

            Label t = new Label
            {
                Text = cardTitle,
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            card.Controls.Add(t);

            int lineY = 52;
            foreach (string line in lines)
            {
                Label l = new Label
                {
                    Text = line,
                    Font = Theme.Regular(9f),
                    ForeColor = Theme.Sub,
                    Location = new Point(22, lineY),
                    Size = new Size(width - 44, 22),
                    AutoSize = false
                };
                card.Controls.Add(l);
                lineY += 24;
            }

            return y + height + 16;
        }
    }
}
