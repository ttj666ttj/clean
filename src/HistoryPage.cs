using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>扫描记录页：本地保存的每次扫描，可打开对应报告或删除记录。</summary>
    public class HistoryPage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private Panel listHost;
        private Label lblEmpty;
        private bool dirty;
        private List<ScanRecord> records = new List<ScanRecord>();

        public HistoryPage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow() { LoadRecords(); }
        public void MarkDirty() { dirty = true; }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = Theme.Bg
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Label title = new Label
            {
                Text = "扫描记录",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            header.Controls.Add(title);
            Label sub = new Label
            {
                Text = "所有记录只存在本机，不联网、不上传；点「打开报告」可查看完整内容并转发给别人",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                AutoSize = true,
                Location = new Point(2, 42)
            };
            header.Controls.Add(sub);

            Card card = new Card { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12) };
            listHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White
            };
            card.Controls.Add(listHost);
            lblEmpty = new Label
            {
                Text = "还没有扫描记录，去首页扫一次吧。",
                Font = Theme.Regular(9.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill
            };
            card.Controls.Add(lblEmpty);

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(card, 0, 1);
        }

        private void LoadRecords()
        {
            records = HistoryStore.Load().OrderByDescending(r => r.Time).ToList();
            listHost.Controls.Clear();
            listHost.AutoScrollPosition = new Point(0, 0);

            lblEmpty.Visible = records.Count == 0;
            lblEmpty.BringToFront();

            int y = 4;
            int w = listHost.ClientSize.Width - 24;
            foreach (ScanRecord r in records)
            {
                HistoryRow row = new HistoryRow(r)
                {
                    Location = new Point(4, y),
                    Width = Math.Max(300, w)
                };
                row.OpenReport += delegate { OpenReport(r); };
                row.Delete += delegate
                {
                    if (MessageBox.Show(this, "删除这条扫描记录？（报告文件不会被删）", "确认",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    HistoryStore.Delete(r.Id);
                    LoadRecords();
                };
                listHost.Controls.Add(row);
                y += row.Height + 8;
            }
            listHost.Resize += delegate
            {
                foreach (Control c in listHost.Controls)
                    c.Width = listHost.ClientSize.Width - 24;
            };
        }

        private void OpenReport(ScanRecord r)
        {
            try
            {
                if (string.IsNullOrEmpty(r.ReportPath) || !File.Exists(r.ReportPath))
                {
                    MessageBox.Show(this, "对应的报告文件不存在（可能被手动删除了）。", "打不开",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Process.Start(r.ReportPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开失败：" + ex.Message, "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>单条历史记录行。</summary>
        private class HistoryRow : Control
        {
            private readonly ScanRecord data;
            private bool hover;
            private Rectangle linkRect, delRect;
            private bool linkHover, delHover;

            public event EventHandler OpenReport;
            public event EventHandler Delete;

            public HistoryRow(ScanRecord r)
            {
                data = r;
                Height = 86;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e)
            {
                hover = false; linkHover = delHover = false; Invalidate(); base.OnMouseLeave(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool a = linkRect.Contains(e.Location);
                bool b = delRect.Contains(e.Location);
                if (a != linkHover || b != delHover) { linkHover = a; delHover = b; Invalidate(); }
                base.OnMouseMove(e);
            }

            protected override void OnClick(EventArgs e)
            {
                MouseEventArgs me = e as MouseEventArgs;
                if (me != null)
                {
                    if (linkRect.Contains(me.Location)) { if (OpenReport != null) OpenReport(this, EventArgs.Empty); return; }
                    if (delRect.Contains(me.Location)) { if (Delete != null) Delete(this, EventArgs.Empty); return; }
                }
                if (OpenReport != null) OpenReport(this, EventArgs.Empty);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.Prepare(g);
                Rectangle r = new Rectangle(0, 2, Width - 8, Height - 4);
                Theme.Fill(g, hover ? Theme.Hover : Color.FromArgb(250, 250, 252), r, 12);
                Theme.Stroke(g, Color.FromArgb(233, 233, 238), r, 12, 1f);

                Theme.Text(g, data.Time.ToString("yyyy-MM-dd HH:mm:ss"), Theme.Medium(10f), Theme.Ink,
                    new Rectangle(18, 10, 200, 22));
                Theme.Text(g, data.Mode + (data.Mode == "指定目录" ? "：" + data.Folder : ""),
                    Theme.Regular(8.75f), Theme.Sub,
                    new Rectangle(18, 34, Width - 260, 20));
                Theme.Text(g, string.Format("共 {0} 项（清理 {1} / 可选 {2} / 保留 {3}），实际清理 {4} 项",
                    data.Total, data.HighCount, data.MediumCount, data.KeepCount, data.CleanedCount),
                    Theme.Regular(8.75f), Theme.Sub,
                    new Rectangle(18, 56, Width - 260, 20));

                Font f = Theme.Regular(8.75f);
                string link = "打开报告";
                SizeF ls = g.MeasureString(link, f);
                linkRect = new Rectangle(Width - 28 - (int)ls.Width - 10, 32, (int)ls.Width + 10, 24);
                using (SolidBrush b = new SolidBrush(Theme.Link))
                    g.DrawString(link, f, b, linkRect);

                string del = "删除";
                SizeF ds = g.MeasureString(del, f);
                delRect = new Rectangle(linkRect.Left - 12 - (int)ds.Width - 8, 32, (int)ds.Width + 8, 24);
                using (SolidBrush b = new SolidBrush(Theme.Sub))
                    g.DrawString(del, f, b, delRect);
            }
        }
    }
}
