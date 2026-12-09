using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>隔离区页：查看所有被隔离的项目，勾选还原，或打开隔离文件夹。</summary>
    public class QuarantinePage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private Panel listHost;
        private Label lblEmpty, lblCount;
        private TextBox logBox;
        private readonly List<QRow> rows = new List<QRow>();
        private List<RestoreEntry> entries = new List<RestoreEntry>();

        public QuarantinePage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow() { LoadEntries(); }
        public void MarkDirty() { }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Bg
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 120f));
            Controls.Add(root);

            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Label title = new Label
            {
                Text = "隔离区",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            header.Controls.Add(title);
            Label sub = new Label
            {
                Text = "清理不是直接删除：文件和注册表备份都在这里，确认误删可一键还原",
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
            listHost.Resize += LayoutRows;
            card.Controls.Add(listHost);
            lblEmpty = new Label
            {
                Text = "隔离区是空的，这台电脑还没有被清理过。",
                Font = Theme.Regular(9.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill
            };
            card.Controls.Add(lblEmpty);
            lblCount = new Label
            {
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                TextAlign = ContentAlignment.MiddleRight,
                Dock = DockStyle.Top,
                Height = 24
            };
            card.Controls.Add(lblCount);

            // 底部操作
            Panel footer = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(0, 12, 0, 0) };
            Card footerCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(18) };
            footer.Controls.Add(footerCard);

            CButton btnRestore = new CButton("还原选中", Theme.Medium(9.5f))
            {
                Size = new Size(112, 38),
                Location = new Point(0, 8)
            };
            btnRestore.Click += DoRestore;
            footerCard.Controls.Add(btnRestore);

            CButton btnOpen = new CButton("打开隔离文件夹", Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(140, 38),
                Location = new Point(122, 8)
            };
            btnOpen.Click += delegate { Cleaner.OpenFolder(Cleaner.QuarantineRoot); };
            footerCard.Controls.Add(btnOpen);

            CButton btnAll = new CButton("全选", Theme.Regular(9f))
            {
                Kind = CButton.Style.Plain,
                Size = new Size(56, 38),
                Location = new Point(272, 8)
            };
            btnAll.Click += delegate
            {
                bool anyOff = rows.Any(r => !r.Checked);
                foreach (QRow r in rows) r.Checked = anyOff;
            };
            footerCard.Controls.Add(btnAll);

            logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Theme.Sub,
                Font = Theme.Regular(8.5f),
                Location = new Point(0, 52),
                Size = new Size(footerCard.Width - 36, 48)
            };
            logBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            footerCard.Controls.Add(logBox);

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(card, 0, 1);
            root.Controls.Add(footer, 0, 2);
        }

        private void LayoutRows(object sender, EventArgs e)
        {
            int w = listHost.ClientSize.Width - 12;
            int y = 36;
            foreach (QRow r in rows)
            {
                r.Location = new Point(2, y);
                r.Width = Math.Max(300, w);
                y += r.Height + 6;
            }
        }

        private void LoadEntries()
        {
            entries = Cleaner.LoadAll().OrderByDescending(e => e.Time).ToList();
            listHost.Controls.Clear();
            rows.Clear();

            lblEmpty.Visible = entries.Count == 0;
            lblEmpty.BringToFront();
            lblCount.Text = entries.Count == 0 ? "" : ("共 " + entries.Count + " 条隔离记录");

            foreach (RestoreEntry e in entries)
            {
                QRow row = new QRow(e);
                rows.Add(row);
                listHost.Controls.Add(row);
            }
            LayoutRows(null, EventArgs.Empty);

            logBox.Text = entries.Count == 0
                ? ""
                : "勾选后点「还原选中」，文件和注册表会回到原位置，还原后建议重启电脑。";
        }

        private void DoRestore(object sender, EventArgs e)
        {
            List<RestoreEntry> sel = rows.Where(r => r.Checked).Select(r => r.Data).ToList();
            if (sel.Count == 0)
            {
                MessageBox.Show(this, "没有勾选任何项目。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "确认还原 " + sel.Count + " 项？", "还原",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            int ok = 0;
            foreach (RestoreEntry item in sel)
            {
                if (Cleaner.Restore(item, delegate (string m) { logBox.AppendText("· " + m + "\r\n"); }))
                    ok++;
            }

            LocalStats stats = LocalStats.Load();
            stats.TotalRestored += ok;
            stats.Save();
            shell.NotifyDataChanged();

            MessageBox.Show(this, "成功还原 " + ok + " 项，建议重启电脑。", "完成",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            LoadEntries();
        }

        /// <summary>隔离条目行。</summary>
        private class QRow : Control
        {
            public RestoreEntry Data;
            private bool check = true;
            private bool hover;

            public bool Checked
            {
                get { return check; }
                set { if (check != value) { check = value; Invalidate(); } }
            }

            public QRow(RestoreEntry e)
            {
                Data = e;
                Height = 64;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.Prepare(g);

                Rectangle r = new Rectangle(0, 2, Width - 8, Height - 4);
                Theme.Fill(g, hover ? Theme.Hover : Color.FromArgb(250, 250, 252), r, 10);
                Theme.Stroke(g, Color.FromArgb(233, 233, 238), r, 10, 1f);

                Rectangle box = new Rectangle(18, (Height - 18) / 2, 18, 18);
                if (check)
                {
                    Theme.Fill(g, Theme.Accent, box, 5);
                    using (Pen p = new Pen(Color.White, 2f))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawLines(p, new[]
                        {
                            new Point(box.X + 4, box.Y + 9),
                            new Point(box.X + 7, box.Y + 12),
                            new Point(box.X + 14, box.Y + 5)
                        });
                    }
                }
                else Theme.Stroke(g, Color.FromArgb(199, 199, 204), box, 5, 1.4f);

                Theme.Text(g, Data.Name + (Data.PendingReboot ? "（重启后完成删除）" : ""),
                    Theme.Medium(10f), Theme.Ink,
                    new Rectangle(48, 6, Width - 200, 22));
                Theme.Text(g, Data.Time, Theme.Regular(8.5f), Theme.Sub,
                    new Rectangle(Width - 170, 8, 150, 20), StringAlignment.Far);
                Theme.Text(g, Data.Original, Theme.Regular(8.5f), Theme.Sub,
                    new Rectangle(48, 34, Width - 90, 22));
            }
        }
    }
}
