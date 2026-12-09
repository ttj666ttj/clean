using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>设置页：扫描偏好、引擎开关、数据目录、反馈地址与忽略名单管理，全部本地保存。</summary>
    public class SettingsPage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private CButton segQuick, segFull;
        private Switch swHeuristic, swDefender, swRestore, swReport;
        private Field txtFeedback;
        private ListBox ignoreBox;
        private Label lblDataPath;

        public SettingsPage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
            LoadValues();
        }

        public void OnShow() { LoadIgnore(); }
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

            int y = 0;
            int width = 760;

            // 标题
            Label title = new Label
            {
                Text = "设置",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            scroll.Controls.Add(title);
            y = 46;

            // ---------- 卡片 1：扫描偏好 ----------
            Card card1 = new Card
            {
                Radius = 16,
                Location = new Point(0, y),
                Size = new Size(width, 268)
            };
            scroll.Controls.Add(card1);

            Label c1Title = new Label
            {
                Text = "扫描偏好",
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            card1.Controls.Add(c1Title);

            Label modeLabel = new Label
            {
                Text = "默认扫描模式",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                Location = new Point(22, 52),
                AutoSize = true
            };
            card1.Controls.Add(modeLabel);

            segQuick = new CButton("快速扫描", Theme.Medium(9.5f))
            {
                Size = new Size(108, 36),
                Location = new Point(22, 78)
            };
            segQuick.Click += delegate { SetMode("快速"); };
            card1.Controls.Add(segQuick);

            segFull = new CButton("全盘扫描", Theme.Medium(9.5f))
            {
                Size = new Size(108, 36),
                Location = new Point(136, 78)
            };
            segFull.Click += delegate { SetMode("全盘"); };
            card1.Controls.Add(segFull);

            Label modeHint = new Label
            {
                Text = "快速：系统盘关键位置，几十秒完成；全盘：所有固定盘，耗时较长，建议定期做一次",
                Font = Theme.Regular(8.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Location = new Point(22, 120),
                AutoSize = true
            };
            card1.Controls.Add(modeHint);

            swHeuristic = AddSwitchRow(card1, 146, "启发式行为分析",
                "不靠名字，按行为识别未知的自启木马和流氓软件");
            swDefender = AddSwitchRow(card1, 186, "接入 Windows Defender",
                "把系统杀毒引擎的病毒/木马结果接进来");
            swRestore = AddSwitchRow(card1, 226, "清理前创建系统还原点",
                "多一道保险，占用少量磁盘空间");

            y += 284;

            // ---------- 卡片 2：报告与数据 ----------
            Card card2 = new Card
            {
                Radius = 16,
                Location = new Point(0, y),
                Size = new Size(width, 276)
            };
            scroll.Controls.Add(card2);

            Label c2Title = new Label
            {
                Text = "报告、数据与反馈",
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            card2.Controls.Add(c2Title);

            swReport = AddSwitchRow(card2, 46, "扫描后自动保存报告",
                "报告写入数据目录的「报告」文件夹");

            Label dataLabel = new Label
            {
                Text = "数据目录（隔离区、报告、记录都在这里）",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                Location = new Point(22, 96),
                AutoSize = true
            };
            card2.Controls.Add(dataLabel);

            lblDataPath = new Label
            {
                Text = Paths.Root,
                Font = Theme.Regular(8.75f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 118),
                Size = new Size(560, 20)
            };
            card2.Controls.Add(lblDataPath);

            CButton btnOpenData = new CButton("打开数据目录", Theme.Medium(9f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(120, 34),
                Location = new Point(22, 146)
            };
            btnOpenData.Click += delegate { Cleaner.OpenFolder(Paths.Root); };
            card2.Controls.Add(btnOpenData);

            Label fbLabel = new Label
            {
                Text = "反馈地址（GitHub 项目地址，留空则不显示）",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                Location = new Point(22, 196),
                AutoSize = true
            };
            card2.Controls.Add(fbLabel);

            txtFeedback = new Field("https://github.com/你的账号/豆神暴力清/issues")
            {
                Location = new Point(22, 220),
                Size = new Size(560, 36)
            };
            txtFeedback.TextChanged += delegate { SaveAll(); };
            card2.Controls.Add(txtFeedback);

            y += 292;

            // ---------- 卡片 3：忽略名单 ----------
            Card card3 = new Card
            {
                Radius = 16,
                Location = new Point(0, y),
                Size = new Size(width, 260)
            };
            scroll.Controls.Add(card3);

            Label c3Title = new Label
            {
                Text = "忽略名单",
                Font = Theme.Medium(11f),
                ForeColor = Theme.Ink,
                Location = new Point(22, 18),
                AutoSize = true
            };
            card3.Controls.Add(c3Title);

            ignoreBox = new ListBox
            {
                Location = new Point(22, 50),
                Size = new Size(560, 150),
                Font = Theme.Regular(8.75f),
                BorderStyle = BorderStyle.FixedSingle
            };
            card3.Controls.Add(ignoreBox);

            CButton btnRemove = new CButton("取消忽略", Theme.Medium(9f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(110, 34),
                Location = new Point(22, 208)
            };
            btnRemove.Click += delegate
            {
                if (ignoreBox.SelectedItem == null) return;
                IgnoreList.Remove(ignoreBox.SelectedItem.ToString());
                LoadIgnore();
            };
            card3.Controls.Add(btnRemove);
        }

        private Switch AddSwitchRow(Card card, int top, string title, string hint)
        {
            Label lbl = new Label
            {
                Text = title,
                Font = Theme.Regular(9.25f),
                ForeColor = Theme.Ink,
                Location = new Point(22, top),
                AutoSize = true
            };
            card.Controls.Add(lbl);
            Label h = new Label
            {
                Text = hint,
                Font = Theme.Regular(8.25f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Location = new Point(22, top + 20),
                AutoSize = true
            };
            card.Controls.Add(h);

            Switch sw = new Switch(false)
            {
                Location = new Point(card.Width - 84, top + 4)
            };
            sw.Toggled += delegate { SaveAll(); };
            card.Controls.Add(sw);
            return sw;
        }

        private void SetMode(string mode)
        {
            AppSettings.Current.ScanMode = mode;
            SaveAll();
            ApplyModeStyle();
        }

        private void ApplyModeStyle()
        {
            bool quick = AppSettings.Current.ScanMode == "快速";
            segQuick.Kind = quick ? CButton.Style.Filled : CButton.Style.Bordered;
            segFull.Kind = quick ? CButton.Style.Bordered : CButton.Style.Filled;
        }

        private void LoadValues()
        {
            AppSettings s = AppSettings.Current;
            ApplyModeStyle();
            swHeuristic.On = s.EnableHeuristics;
            swDefender.On = s.EnableDefender;
            swRestore.On = s.CreateRestorePoint;
            swReport.On = s.AutoSaveReport;
            txtFeedback.Text = s.FeedbackUrl;
            LoadIgnore();
        }

        private void LoadIgnore()
        {
            if (ignoreBox == null) return;
            ignoreBox.Items.Clear();
            foreach (string line in IgnoreList.LoadLines())
                ignoreBox.Items.Add(line);
        }

        private void SaveAll()
        {
            AppSettings s = AppSettings.Current;
            s.EnableHeuristics = swHeuristic.On;
            s.EnableDefender = swDefender.On;
            s.CreateRestorePoint = swRestore.On;
            s.AutoSaveReport = swReport.On;
            s.FeedbackUrl = txtFeedback == null ? s.FeedbackUrl : txtFeedback.Text.Trim();
            s.Save();
        }
    }
}
