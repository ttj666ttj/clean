using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>报告页：管理数据目录里的所有扫描报告，可打开、删除或打开报告文件夹。</summary>
    public class ReportsPage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private Panel listHost;
        private Label lblEmpty;

        public ReportsPage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow() { LoadReports(); }
        public void MarkDirty() { }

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
                Text = "报告",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            header.Controls.Add(title);
            Label sub = new Label
            {
                Text = "每次扫描的完整报告都存在这里，可直接发给别人协助判断；也可以打开报告文件夹整体拷贝",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                AutoSize = true,
                Location = new Point(2, 42)
            };
            header.Controls.Add(sub);

            CButton btnOpenFolder = new CButton("打开报告文件夹", Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Size = new Size(150, 36),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(header.Width - 150, 4)
            };
            btnOpenFolder.Click += delegate { Cleaner.OpenFolder(Paths.Reports); };
            header.Controls.Add(btnOpenFolder);
            header.Resize += delegate { btnOpenFolder.Left = header.Width - btnOpenFolder.Width; };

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
                Text = "还没有报告。开启「扫描后自动保存报告」（设置里，默认开启）后，每次扫描都会生成一份。",
                Font = Theme.Regular(9.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill
            };
            card.Controls.Add(lblEmpty);

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(card, 0, 1);
        }

        private void LoadReports()
        {
            listHost.Controls.Clear();
            FileInfo[] files;
            try
            {
                files = new DirectoryInfo(Paths.Reports).GetFiles("*.txt")
                    .OrderByDescending(f => f.LastWriteTime).ToArray();
            }
            catch { files = new FileInfo[0]; }

            lblEmpty.Visible = files.Length == 0;
            lblEmpty.BringToFront();

            int y = 4;
            foreach (FileInfo file in files)
            {
                ReportRow row = new ReportRow(file)
                {
                    Location = new Point(4, y),
                    Width = listHost.ClientSize.Width - 24
                };
                row.Open += delegate
                {
                    try { Process.Start(file.FullName); }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "打开失败：" + ex.Message, "错误",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                row.Delete += delegate
                {
                    if (MessageBox.Show(this, "删除报告「" + file.Name + "」？", "确认",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    try { file.Delete(); } catch { }
                    LoadReports();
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

        private class ReportRow : Control
        {
            private readonly FileInfo file;
            private bool hover;
            private Rectangle linkRect, delRect;

            public event EventHandler Open;
            public event EventHandler Delete;

            public ReportRow(FileInfo f)
            {
                file = f;
                Height = 68;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
                         ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnClick(EventArgs e)
            {
                MouseEventArgs me = e as MouseEventArgs;
                if (me != null)
                {
                    if (linkRect.Contains(me.Location)) { if (Open != null) Open(this, EventArgs.Empty); return; }
                    if (delRect.Contains(me.Location)) { if (Delete != null) Delete(this, EventArgs.Empty); return; }
                }
                if (Open != null) Open(this, EventArgs.Empty);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                Theme.Prepare(g);
                Rectangle r = new Rectangle(0, 2, Width - 8, Height - 4);
                Theme.Fill(g, hover ? Theme.Hover : Color.FromArgb(250, 250, 252), r, 12);
                Theme.Stroke(g, Color.FromArgb(233, 233, 238), r, 12, 1f);

                Theme.Text(g, file.Name, Theme.Medium(10f), Theme.Ink,
                    new Rectangle(18, 8, Width - 240, 22));
                Theme.Text(g, file.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss") + "    " +
                    (file.Length / 1024.0).ToString("0.0") + " KB",
                    Theme.Regular(8.75f), Theme.Sub,
                    new Rectangle(18, 36, Width - 240, 20));

                Font f = Theme.Regular(8.75f);
                string open = "打开";
                SizeF os = g.MeasureString(open, f);
                linkRect = new Rectangle(Width - 28 - (int)os.Width - 8, 24, (int)os.Width + 8, 24);
                using (SolidBrush b = new SolidBrush(Theme.Link))
                    g.DrawString(open, f, b, linkRect);

                string del = "删除";
                SizeF ds = g.MeasureString(del, f);
                delRect = new Rectangle(linkRect.Left - 10 - (int)ds.Width - 8, 24, (int)ds.Width + 8, 24);
                using (SolidBrush b = new SolidBrush(Theme.Sub))
                    g.DrawString(del, f, b, delRect);
            }
        }
    }
}
