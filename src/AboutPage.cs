using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>个人中心：产品信息、本地使用统计、诊断信息、数据目录与反馈入口。</summary>
    public class AboutPage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private Label lblStats, lblQuarSize;
        private CButton btnFeedback;

        public AboutPage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow() { RefreshStats(); }
        public void MarkDirty() { }

        private void BuildUi()
        {
            Panel scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Theme.Bg
            };
            Controls.Add(scroll);

            // 顶部品牌卡
            Card hero = new Card
            {
                Radius = 20,
                Location = new Point(0, 0),
                Size = new Size(760, 150)
            };
            scroll.Controls.Add(hero);

            try
            {
                using (Icon appIcon = new Icon(Application.ExecutablePath, 72, 72))
                {
                    PictureBox pic = new PictureBox
                    {
                        Image = appIcon.ToBitmap(),
                        SizeMode = PictureBoxSizeMode.StretchImage,
                        Size = new Size(70, 70),
                        Location = new Point(34, 40),
                        BackColor = Color.White
                    };
                    hero.Controls.Add(pic);
                }
            }
            catch { }

            Label name = new Label
            {
                Text = "豆神暴力清",
                Font = Theme.Medium(16f),
                ForeColor = Theme.Ink,
                Location = new Point(128, 38),
                AutoSize = true
            };
            hero.Controls.Add(name);
            Label ver = new Label
            {
                Text = "版本 " + ReportBuilder.AppVersion() + "    开发者：豆神",
                Font = Theme.Regular(9.5f),
                ForeColor = Theme.Sub,
                Location = new Point(130, 72),
                AutoSize = true
            };
            hero.Controls.Add(ver);
            Label slogan = new Label
            {
                Text = "本地运行 · 不联网 · 不收集数据 · 所有操作可还原",
                Font = Theme.Regular(8.75f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Location = new Point(130, 100),
                AutoSize = true
            };
            hero.Controls.Add(slogan);

            // 统计卡
            Card statsCard = new Card
            {
                Radius = 16,
                Location = new Point(0, 166),
                Size = new Size(760, 150)
            };
            scroll.Controls.Add(statsCard);
            Label statsTitle = new Label
            {
                Text = "本机使用统计",
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            statsCard.Controls.Add(statsTitle);

            lblStats = new Label
            {
                Font = Theme.Regular(9.5f),
                ForeColor = Theme.Sub,
                Location = new Point(22, 52),
                Size = new Size(716, 48)
            };
            statsCard.Controls.Add(lblStats);
            lblQuarSize = new Label
            {
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                Location = new Point(22, 100),
                Size = new Size(716, 24)
            };
            statsCard.Controls.Add(lblQuarSize);

            // 工具卡
            Card toolCard = new Card
            {
                Radius = 16,
                Location = new Point(0, 332),
                Size = new Size(760, 190)
            };
            scroll.Controls.Add(toolCard);
            Label toolTitle = new Label
            {
                Text = "工具与反馈",
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            toolCard.Controls.Add(toolTitle);

            CButton btnCopy = new CButton("复制诊断信息", Theme.Medium(9.5f))
            {
                Size = new Size(130, 38),
                Location = new Point(22, 54)
            };
            btnCopy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(ReportBuilder.Diagnostics());
                    MessageBox.Show(this, "诊断信息已复制，粘贴到反馈内容里即可。", "完成",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "复制失败：" + ex.Message, "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            toolCard.Controls.Add(btnCopy);

            CButton btnData = new CButton("打开数据目录", Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(130, 38),
                Location = new Point(162, 54)
            };
            btnData.Click += delegate { Cleaner.OpenFolder(Paths.Root); };
            toolCard.Controls.Add(btnData);

            CButton btnQuar = new CButton("打开隔离区", Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(120, 38),
                Location = new Point(302, 54)
            };
            btnQuar.Click += delegate { Cleaner.OpenFolder(Cleaner.QuarantineRoot); };
            toolCard.Controls.Add(btnQuar);

            btnFeedback = new CButton("提交反馈", Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(110, 38),
                Location = new Point(432, 54)
            };
            btnFeedback.Click += delegate
            {
                string url = AppSettings.Current.FeedbackUrl;
                if (string.IsNullOrWhiteSpace(url))
                {
                    MessageBox.Show(this, "还没有设置反馈地址，到「设置」里填写项目地址。", "提示",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { Process.Start(url); }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "打不开链接：" + ex.Message, "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            toolCard.Controls.Add(btnFeedback);

            Label license = new Label
            {
                Text = "MIT 许可证：源码可自由使用和修改，发布时请保留版权声明。",
                Font = Theme.Regular(8.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Location = new Point(22, 118),
                AutoSize = true
            };
            toolCard.Controls.Add(license);
            Label dataPath = new Label
            {
                Text = "数据目录：" + Paths.Root,
                Font = Theme.Regular(8.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Location = new Point(22, 144),
                Size = new Size(716, 20)
            };
            toolCard.Controls.Add(dataPath);
        }

        private void RefreshStats()
        {
            LocalStats s = LocalStats.Load();
            lblStats.Text = "累计扫描 " + s.TotalScans + " 次    累计清理 " + s.TotalCleaned +
                            " 项    累计还原 " + s.TotalRestored + " 项";
            try
            {
                long size = Scanner.DirSize(Cleaner.QuarantineRoot);
                double mb = size / 1024.0 / 1024.0;
                string text = mb >= 1024 ? (mb / 1024).ToString("0.00") + " GB" : mb.ToString("0.0") + " MB";
                lblQuarSize.Text = "隔离区当前占用：" + text;
            }
            catch { lblQuarSize.Text = ""; }
        }
    }
}
