using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>页面统一接口：切换到时刷新数据。</summary>
    public interface IPage
    {
        void OnShow();
    }

    /// <summary>
    /// 主窗口：左侧白色侧边栏导航，右侧页面容器。
    /// 所有数据本地存储，不登录、不联网、无服务器。
    /// </summary>
    public class MainForm : Form
    {
        private readonly Panel sidebar;
        private readonly Panel content;
        private readonly List<NavItem> navItems = new List<NavItem>();
        private readonly Dictionary<string, UserControl> pages = new Dictionary<string, UserControl>();
        private string currentPage = "home";

        private const int SidebarExpandedWidth = 224;
        private const int SidebarCollapsedWidth = 74;
        private bool sidebarCollapsed;
        private IconButton navToggle;
        private Label brandNameLabel, brandSubLabel, footerLabel;
        private PictureBox brandLogo;
        private readonly Timer navAnim = new Timer { Interval = 15 };
        private int navTarget;

        public MainForm(string[] args)
        {
            Text = "豆神暴力清";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1120, 820);
            MinimumSize = new Size(960, 700);
            BackColor = Theme.Bg;
            Font = Theme.Regular(9f);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // ---------- 侧边栏 ----------
            sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 224,
                BackColor = Theme.Card
            };
            sidebar.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(233, 233, 238)))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };
            // ---------- 内容区 ----------
            content = new Panel
            {
                BackColor = Theme.Bg,
                Padding = new Padding(28, 22, 28, 22)
            };
            // 手动定位，避免 Fill 面板把侧边栏盖住（Dock 顺序在不同环境下并不可靠）
            Controls.Add(content);
            BuildSidebar();
            Controls.Add(sidebar);
            LayoutContent();
            Resize += delegate { LayoutContent(); };

            BuildPages();
            ShowPage("home");

            navAnim.Tick += delegate
            {
                int cur = sidebar.Width;
                int step = Math.Max(8, Math.Abs(navTarget - cur) / 3);
                int next = cur < navTarget ? Math.Min(navTarget, cur + step) : Math.Max(navTarget, cur - step);
                if (next == cur) { navAnim.Stop(); next = navTarget; }
                sidebar.Width = next;
                LayoutContent();
                if (next == navTarget) navAnim.Stop();
            };

            if (Environment.GetEnvironmentVariable("DOUSHEN_LAYOUT") == "1")
            {
                Timer t = new Timer { Interval = 2500 };
                t.Tick += delegate
                {
                    t.Stop();
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("form=" + Bounds);
                    sb.AppendLine("sidebar=" + sidebar.Bounds);
                    sb.AppendLine("content=" + content.Bounds + " client=" + content.ClientSize);
                    foreach (KeyValuePair<string, UserControl> kv in pages)
                        sb.AppendLine(kv.Key + "=" + kv.Value.Bounds + " vis=" + kv.Value.Visible);
                    sb.AppendLine("home0=" + (pages["home"].Controls.Count > 0 ? pages["home"].Controls[0].Bounds.ToString() : "-"));
                    File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "doushen_layout.txt"), sb.ToString());
                };
                t.Start();
            }

            if (args != null && Array.IndexOf(args, "--demo") >= 0)
            {
                HomePage home = pages["home"] as HomePage;
                if (home != null) home.LoadDemo();
                if (Array.IndexOf(args, "--demo-collapsed") >= 0)
                {
                    SetCollapsed(true);
                    navAnim.Stop();
                    sidebar.Width = SidebarCollapsedWidth;
                    LayoutContent();
                }
                foreach (string a in args)
                {
                    if (a.StartsWith("--page:"))
                    {
                        string key = a.Substring(7);
                        if (pages.ContainsKey(key)) ShowPage(key);
                    }
                }
            }
        }

        private void BuildSidebar()
        {
            // 品牌区
            Panel brand = new Panel
            {
                Height = 92,
                Dock = DockStyle.Top,
                BackColor = Theme.Card
            };
            brandLogo = null;
            try
            {
                using (Icon appIcon = new Icon(Application.ExecutablePath, 40, 40))
                {
                    PictureBox pic = new PictureBox
                    {
                        Image = appIcon.ToBitmap(),
                        SizeMode = PictureBoxSizeMode.StretchImage,
                        Size = new Size(38, 38),
                        Location = new Point(22, 24),
                        BackColor = Theme.Card
                    };
                    brand.Controls.Add(pic);
                    brandLogo = pic;
                }
            }
            catch { }

            Label brandName = new Label
            {
                Text = "豆神暴力清",
                Font = Theme.Medium(11.5f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                BackColor = Theme.Card,
                Location = new Point(70, 28)
            };
            brand.Controls.Add(brandName);
            brandNameLabel = brandName;
            Label brandSub = new Label
            {
                Text = "v" + ReportBuilder.AppVersion(),
                Font = Theme.Regular(8.25f),
                ForeColor = Theme.Sub,
                AutoSize = true,
                BackColor = Theme.Card,
                Location = new Point(70, 50)
            };
            brand.Controls.Add(brandSub);
            brandSubLabel = brandSub;

            // 折叠按钮
            navToggle = new IconButton { Location = new Point(224 - 40, 30) };
            navToggle.Click += delegate { SetCollapsed(!sidebarCollapsed); };
            brand.Controls.Add(navToggle);
            brand.Resize += delegate
            {
                navToggle.Left = sidebarCollapsed ? (sidebar.Width - navToggle.Width) / 2 : sidebar.Width - navToggle.Width - 10;
                if (brandLogo != null && sidebarCollapsed) brandLogo.Left = (sidebar.Width - brandLogo.Width) / 2;
            };

            // 注意添加顺序：WinForms 从后往前布局，所以这里先塞 Fill 的 navHost，
            // 再塞顶部的 brand、底部的 footer，否则导航项会被品牌区盖住。
            Panel navHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Card,
                Padding = new Padding(10, 8, 10, 10)
            };
            sidebar.Controls.Add(navHost);

            AddNav(navHost, "home", "首页", "home", 0);
            AddNav(navHost, "history", "扫描记录", "history", 1);
            AddNav(navHost, "quarantine", "隔离区", "quarantine", 2);
            AddNav(navHost, "reports", "报告", "reports", 3);
            AddNav(navHost, "settings", "设置", "settings", 4);
            AddNav(navHost, "help", "使用说明", "help", 5);
            AddNav(navHost, "about", "个人中心", "user", 6);

            Label footer = new Label
            {
                Text = "开发者：豆神\r\n本地运行 · 无需账号",
                Font = Theme.Regular(8f),
                ForeColor = Color.FromArgb(160, 160, 165),
                Dock = DockStyle.Bottom,
                Height = 48,
                BackColor = Theme.Card,
                TextAlign = ContentAlignment.MiddleCenter
            };
            sidebar.Controls.Add(footer);
            footerLabel = footer;
            sidebar.Controls.Add(brand);
            ApplySidebarState(false);
        }

        /// <summary>内容区永远贴着侧边栏右侧铺满剩余空间。</summary>
        private void LayoutContent()
        {
            if (content == null || sidebar == null) return;
            int w = Math.Max(0, ClientSize.Width - sidebar.Width);
            content.Bounds = new Rectangle(sidebar.Width, 0, w, ClientSize.Height);
        }

        /// <summary>折叠/展开侧边栏，带宽度动画。</summary>
        public void SetCollapsed(bool value)
        {
            if (sidebarCollapsed == value) return;
            sidebarCollapsed = value;
            navToggle.Collapsed = value;
            ApplySidebarState(true);

            int target = value ? SidebarCollapsedWidth : SidebarExpandedWidth;
            navAnim.Stop();
            navTarget = target;
            navAnim.Start();
        }

        private void ApplySidebarState(bool animate)
        {
            bool compact = sidebarCollapsed;
            if (brandNameLabel != null) brandNameLabel.Visible = !compact;
            if (brandSubLabel != null) brandSubLabel.Visible = !compact;
            if (footerLabel != null) footerLabel.Visible = !compact;
            if (brandLogo != null) brandLogo.Left = compact ? (SidebarCollapsedWidth - brandLogo.Width) / 2 : 22;
            if (navToggle != null)
            {
                navToggle.Collapsed = compact;
                navToggle.Left = compact ? (SidebarCollapsedWidth - navToggle.Width) / 2 : SidebarExpandedWidth - navToggle.Width - 10;
            }
            foreach (NavItem item in navItems) item.Compact = compact;
            if (!animate) sidebar.Width = compact ? SidebarCollapsedWidth : SidebarExpandedWidth;
        }

        private void AddNav(Panel host, string key, string text, string icon, int index)
        {
            NavItem item = new NavItem(text, icon)
            {
                Location = new Point(0, 8 + index * 48),
                Width = host.ClientSize.Width - 20
            };
            item.NavClick += delegate { ShowPage(key); };
            host.Resize += delegate { item.Width = host.ClientSize.Width - 20; };
            navItems.Add(item);
            host.Controls.Add(item);
        }

        private void BuildPages()
        {
            pages["home"] = new HomePage(this);
            pages["history"] = new HistoryPage(this);
            pages["quarantine"] = new QuarantinePage(this);
            pages["reports"] = new ReportsPage(this);
            pages["settings"] = new SettingsPage(this);
            pages["help"] = new HelpPage(this);
            pages["about"] = new AboutPage(this);

            foreach (KeyValuePair<string, UserControl> kv in pages)
            {
                kv.Value.Dock = DockStyle.Fill;
                kv.Value.BackColor = Theme.Bg;
                content.Controls.Add(kv.Value);
            }
        }

        public void ShowPage(string key)
        {
            currentPage = key;
            foreach (NavItem item in navItems)
            {
                // NavItem 顺序与 key 顺序一致
            }
            string[] order = { "home", "history", "quarantine", "reports", "settings", "help", "about" };
            for (int i = 0; i < order.Length && i < navItems.Count; i++)
                navItems[i].Active = (order[i] == key);

            foreach (KeyValuePair<string, UserControl> kv in pages)
            {
                kv.Value.Visible = (kv.Key == key);
                if (kv.Key == key) kv.Value.BringToFront();
            }

            IPage page = pages[key] as IPage;
            if (page != null) page.OnShow();
        }

        /// <summary>清理或还原后，让相关页面下次打开时重新加载。</summary>
        public void NotifyDataChanged()
        {
            foreach (UserControl c in pages.Values)
            {
                IRefreshable r = c as IRefreshable;
                if (r != null) r.MarkDirty();
            }
            if (pages.ContainsKey(currentPage))
            {
                IPage p = pages[currentPage] as IPage;
                if (p != null) p.OnShow();
            }
        }
    }

    public interface IRefreshable
    {
        void MarkDirty();
    }
}
