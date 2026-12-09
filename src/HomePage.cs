using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>首页：扫描、结果解释、清理操作的主工作台。</summary>
    public class HomePage : UserControl, IPage, IRefreshable
    {
        private readonly MainForm shell;
        private List<Finding> findings = new List<Finding>();
        private readonly List<ResultRow> rows = new List<ResultRow>();

        private Panel listHost;
        private Label lblCount, lblEmpty, lblScopeText;
        private LinkLabel lblScopeOpen;
        private TextBox logBox;
        private Pill status;
        private CButton btnQuick, btnFull, btnFolder, btnClean, btnAll, btnIgnore, btnQuar;
        private Label dName, dGroup, dKind, dReason, dAdvice, dImpact;
        private bool busy;
        private bool dirty;
        private string currentScanId;

        public HomePage(MainForm shell)
        {
            this.shell = shell;
            BuildUi();
        }

        public void OnShow()
        {
            if (dirty) { dirty = false; }
            if (!Program.IsAdmin)
            {
                Log("当前没有管理员权限，只能扫描，无法清理。请右键「以管理员身份运行」。");
                SetStatus("只读模式");
            }
        }

        public void MarkDirty() { dirty = true; }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.Bg;
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 84f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 196f));
            Controls.Add(root);

            // ---------- 标题 ----------
            Panel header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Label lblTitle = new Label
            {
                Text = "首页",
                Font = Theme.Thin(21f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(0, 0)
            };
            header.Controls.Add(lblTitle);
            Label lblSub = new Label
            {
                Text = "三引擎协作：特征规则 + 启发式行为分析 + Windows Defender，清理内容全部可还原",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                AutoSize = true,
                Location = new Point(2, 42)
            };
            header.Controls.Add(lblSub);

            status = new Pill("就绪", Theme.Regular(8.5f))
            {
                Size = new Size(92, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(header.Width - 92, 6)
            };
            header.Controls.Add(status);
            header.Resize += delegate { status.Left = header.Width - status.Width; };

            // ---------- 工具栏 ----------
            Panel tools = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };

            btnQuick = NewButton("快速扫描", 0, 104);
            btnQuick.Click += delegate { RunScan("quick"); };
            tools.Controls.Add(btnQuick);

            btnFull = NewButton("全盘扫描", 112, 104);
            btnFull.Click += delegate { RunScan("full"); };
            tools.Controls.Add(btnFull);

            btnFolder = NewBordered("指定文件夹", 224, 112);
            btnFolder.Click += delegate { RunScan("folder"); };
            tools.Controls.Add(btnFolder);

            btnClean = NewDanger("清理选中", 344, 100);
            btnClean.Enabled = false;
            btnClean.Click += delegate { StartClean(); };
            tools.Controls.Add(btnClean);

            btnAll = NewPlain("全选", 452, 48);
            btnAll.Click += ToggleAll;
            tools.Controls.Add(btnAll);

            btnIgnore = NewPlain("忽略选中", 508, 80);
            btnIgnore.Click += IgnoreSelected;
            tools.Controls.Add(btnIgnore);

            btnQuar = NewPlain("打开隔离区", 596, 92);
            btnQuar.Click += delegate { Cleaner.OpenFolder(Cleaner.LastQuarantine ?? Cleaner.QuarantineRoot); };
            tools.Controls.Add(btnQuar);

            // ---------- 范围条 ----------
            Card scopeCard = new Card { Dock = DockStyle.Fill, Radius = 12 };
            scopeCard.Padding = new Padding(18, 0, 18, 0);
            lblScopeText = new Label
            {
                Text = "还没有扫描。快速扫描默认检查系统盘（" + AppSettings.SystemDrive +
                       @"）的关键位置；全盘扫描检查所有固定盘；也可以指定任意文件夹。",
                Font = Theme.Regular(8.75f),
                ForeColor = Theme.Sub,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            scopeCard.Controls.Add(lblScopeText);

            lblScopeOpen = new LinkLabel
            {
                Text = "打开",
                Font = Theme.Regular(8.75f),
                BackColor = Color.White,
                Visible = false,
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.MiddleCenter
            };
            lblScopeOpen.LinkColor = Theme.Link;
            lblScopeOpen.LinkBehavior = LinkBehavior.HoverUnderline;
            lblScopeOpen.LinkClicked += delegate
            {
                string p = Scanner.LastScan.Folder;
                if (Directory.Exists(p)) Cleaner.OpenFolder(p);
            };
            scopeCard.Controls.Add(lblScopeOpen);

            // ---------- 结果卡片 ----------
            Card results = new Card();
            results.Dock = DockStyle.Fill;
            results.Padding = new Padding(0, 52, 0, 6);
            results.Paint += delegate (object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Color.FromArgb(238, 238, 242)))
                    e.Graphics.DrawLine(p, 0, 51, results.Width, 51);
            };

            Label resTitle = new Label
            {
                Text = "扫描结果",
                Font = Theme.Medium(10.5f),
                ForeColor = Theme.Ink,
                AutoSize = true,
                Location = new Point(24, 16)
            };
            results.Controls.Add(resTitle);

            lblCount = new Label
            {
                Text = "尚未扫描",
                Font = Theme.Regular(9f),
                ForeColor = Theme.Sub,
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(results.Width - 300, 16),
                Size = new Size(276, 20)
            };
            results.Controls.Add(lblCount);

            listHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = new Padding(0, 4, 0, 4)
            };
            listHost.Resize += delegate { LayoutRows(); };
            results.Controls.Add(listHost);

            lblEmpty = new Label
            {
                Text = "点「快速扫描」，看看这台电脑被塞了些什么",
                Font = Theme.Regular(9.5f),
                ForeColor = Color.FromArgb(160, 160, 165),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(640, 44)
            };
            listHost.Controls.Add(lblEmpty);
            listHost.Resize += delegate
            {
                lblEmpty.Left = (listHost.ClientSize.Width - lblEmpty.Width) / 2;
                lblEmpty.Top = 60;
            };

            // ---------- 详情 / 日志 ----------
            Panel bottomWrap = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Bg,
                Padding = new Padding(0, 12, 0, 0)
            };
            Card bottomCard = new Card { Dock = DockStyle.Fill, Radius = 14 };
            bottomWrap.Controls.Add(bottomCard);

            TabControl tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = Theme.Regular(9f),
                Padding = new Point(14, 6)
            };
            TabPage tabDetail = new TabPage("详情") { BackColor = Color.White, Padding = new Padding(16, 10, 16, 8) };
            TabPage tabLog = new TabPage("日志") { BackColor = Color.White, Padding = new Padding(4) };

            TableLayoutPanel detail = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                BackColor = Color.White
            };
            detail.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84f));
            detail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 6; i++) detail.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6));

            dName = DetailRow(detail, 0, "名称");
            dGroup = DetailRow(detail, 1, "来源");
            dKind = DetailRow(detail, 2, "类型");
            dReason = DetailRow(detail, 3, "为什么扫到");
            dAdvice = DetailRow(detail, 4, "建议");
            dImpact = DetailRow(detail, 5, "清理影响");
            tabDetail.Controls.Add(detail);

            logBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Theme.Sub,
                Font = Theme.Regular(8.5f),
                Dock = DockStyle.Fill,
                Margin = new Padding(10)
            };
            tabLog.Controls.Add(logBox);

            tabs.TabPages.Add(tabDetail);
            tabs.TabPages.Add(tabLog);
            bottomCard.Controls.Add(tabs);

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(tools, 0, 1);
            root.Controls.Add(scopeCard, 0, 2);
            root.Controls.Add(results, 0, 3);
            root.Controls.Add(bottomWrap, 0, 4);
        }

        private static Label DetailRow(TableLayoutPanel panel, int row, string caption)
        {
            Label cap = new Label
            {
                Text = caption,
                Font = Theme.Regular(8.75f),
                ForeColor = Theme.Sub,
                Dock = DockStyle.Fill
            };
            Label val = new Label
            {
                Text = "—",
                Font = Theme.Regular(8.75f),
                ForeColor = Theme.Ink,
                Dock = DockStyle.Fill,
                MaximumSize = new Size(0, 42)
            };
            panel.Controls.Add(cap, 0, row);
            panel.Controls.Add(val, 1, row);
            return val;
        }

        private CButton NewButton(string text, int x, int w)
        {
            return new CButton(text, Theme.Medium(9.5f)) { Location = new Point(x, 6), Size = new Size(w, 38) };
        }

        private CButton NewBordered(string text, int x, int w)
        {
            CButton b = new CButton(text, Theme.Medium(9.5f))
            {
                Kind = CButton.Style.Bordered,
                Location = new Point(x, 6),
                Size = new Size(w, 38)
            };
            return b;
        }

        private CButton NewDanger(string text, int x, int w)
        {
            return new CButton(text, Theme.Medium(9.5f))
            {
                FillColor = Theme.Danger,
                Location = new Point(x, 6),
                Size = new Size(w, 38)
            };
        }

        private CButton NewPlain(string text, int x, int w)
        {
            return new CButton(text, Theme.Regular(9f))
            {
                Kind = CButton.Style.Plain,
                Location = new Point(x, 6),
                Size = new Size(w, 38)
            };
        }

        private void SetStatus(string text)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(SetStatus), text); return; }
            status.Text = text;
            status.Invalidate();
        }

        private void Log(string text)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), text); return; }
            logBox.AppendText("· " + text + Environment.NewLine);
        }

        private void LayoutRows()
        {
            int w = listHost.ClientSize.Width - 8;
            if (w < 200) w = 200;
            int y = 4;
            foreach (ResultRow r in rows)
            {
                r.Location = new Point(2, y);
                r.Width = w;
                y += r.Height;
            }
        }

        private void UpdateScope()
        {
            ScanInfo info = Scanner.LastScan;
            string baseText = "本次扫描：" + info.Mode + "（" +
                (string.IsNullOrEmpty(info.ScopeText) ? "系统关键位置" : info.ScopeText) + "）";
            lblScopeText.Text = baseText + "    时间：" + info.Time.ToString("yyyy-MM-dd HH:mm:ss");
            lblScopeOpen.Visible = (info.Mode == "指定目录");
        }

        // ---------- 扫描 ----------
        private void RunScan(string mode)
        {
            if (busy) return;
            string folder = null;

            if (mode == "folder")
            {
                using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                {
                    dlg.Description = "选一个要检查的文件夹，只读扫描，不会改动任何东西";
                    dlg.ShowNewFolderButton = false;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    folder = dlg.SelectedPath;
                }
            }

            busy = true;
            SetButtons(false);
            findings.Clear();
            rows.Clear();
            listHost.Controls.Clear();
            logBox.Clear();
            lblCount.Text = "正在扫描…";
            SetStatus("扫描中");
            Log("开始" + (mode == "quick" ? "快速" : mode == "full" ? "全盘" : "目录") + "扫描，扫描阶段只读，不修改任何内容。");

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<Finding> result = null;
                string error = null;
                try
                {
                    if (mode == "quick") result = Engine.RunQuick(SetStatusMessage);
                    else if (mode == "full") result = Engine.RunFull(SetStatusMessage);
                    else result = Engine.RunFolder(folder, SetStatusMessage);
                }
                catch (Exception ex) { error = ex.Message; }

                BeginInvoke(new Action(delegate
                {
                    busy = false;
                    SetButtons(true);

                    if (error != null)
                    {
                        Log("扫描出错：" + error);
                        SetStatus("出错");
                        lblCount.Text = "扫描失败";
                        MessageBox.Show(this, "扫描过程中出错：\r\n" + error, "出错了",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    findings = result;
                    FillList();
                    UpdateScope();
                    PersistScan();
                }));
            });
        }

        private void SetStatusMessage(string m)
        {
            SetStatus("扫描中");
            Log(m);
        }

        private void SetButtons(bool enabled)
        {
            btnQuick.Enabled = enabled;
            btnFull.Enabled = enabled;
            btnFolder.Enabled = enabled;
        }

        private void PersistScan()
        {
            try
            {
                ScanInfo info = Scanner.LastScan;
                currentScanId = info.Time.ToString("yyyyMMdd_HHmmss");

                string reportPath = "";
                if (AppSettings.Current.AutoSaveReport)
                    reportPath = ReportBuilder.SaveToDataFolder(findings, info);

                ScanRecord record = new ScanRecord
                {
                    Id = currentScanId,
                    Time = info.Time,
                    Mode = info.Mode,
                    Folder = info.Folder,
                    Total = findings.Count,
                    HighCount = findings.Count(f => f.Severity == Severity.High),
                    MediumCount = findings.Count(f => f.Severity == Severity.Medium),
                    KeepCount = findings.Count(f => f.Severity == Severity.Keep),
                    ReportPath = reportPath
                };
                HistoryStore.Add(record);

                LocalStats stats = LocalStats.Load();
                stats.TotalScans++;
                stats.Save();

                if (AppSettings.Current.AutoSaveReport)
                    Log("报告已自动保存：" + reportPath);
            }
            catch (Exception ex) { Log("记录保存失败：" + ex.Message); }
        }

        private void FillList()
        {
            listHost.SuspendLayout();
            listHost.Controls.Clear();
            rows.Clear();

            foreach (Finding f in findings.OrderBy(x => x.Severity))
            {
                ResultRow row = new ResultRow(f);
                row.Checked = f.Selected;
                row.CheckedChanged += delegate { UpdateSummary(); };
                row.LinkOpen += delegate { OpenLocation(f); };
                row.RowActivated += delegate { ShowDetail(f); };
                rows.Add(row);
                listHost.Controls.Add(row);
            }
            LayoutRows();
            listHost.ResumeLayout();
            listHost.AutoScrollPosition = new Point(0, 0);

            if (findings.Count == 0)
            {
                lblEmpty.Text = "没扫到问题：三个引擎都没有识别到威胁。\r\n（不代表绝对无毒，报告里有完整说明）";
                lblEmpty.Visible = true;
                lblEmpty.BringToFront();
                SetStatus("干净");
            }
            else
            {
                lblEmpty.Visible = false;
                int high = findings.Count(x => x.Severity == Severity.High);
                Log("扫描完成：建议清理 " + high + " 项，可选/保留 " +
                    (findings.Count - high) + " 项。");
                SetStatus("已完成");
                ShowDetail(findings.OrderBy(x => x.Severity).First());
            }
            UpdateSummary();
        }

        private void ShowDetail(Finding f)
        {
            if (f == null) return;
            dName.Text = f.Name;
            dGroup.Text = f.Group;
            dKind.Text = f.KindLabel + "（" + (f.Module ?? "特征规则") + "）";
            dReason.Text = f.Reason;
            dAdvice.Text = f.Advice;
            dImpact.Text = f.Impact;
        }

        private void OpenLocation(Finding f)
        {
            try
            {
                string p = f.Path;
                if (File.Exists(p) || Directory.Exists(p))
                    Process.Start("explorer.exe", "/select,\"" + p + "\"");
                else
                    MessageBox.Show(this, "这个位置已经不存在了（可能已经被清理）。", "打不开",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch { }
        }

        private void UpdateSummary()
        {
            long total = 0;
            int sel = 0;
            foreach (Finding f in findings)
            {
                total += f.SizeBytes;
                if (f.Selected) sel++;
            }
            if (findings.Count == 0)
            {
                lblCount.Text = "尚未扫描";
                btnClean.Enabled = false;
                return;
            }
            lblCount.Text = string.Format("共 {0} 项 · {1} · 已选 {2} 项",
                findings.Count, SizeText(total), sel);
            btnClean.Enabled = sel > 0 && Program.IsAdmin;
        }

        private static string SizeText(long bytes)
        {
            if (bytes <= 0) return "0 MB";
            double mb = bytes / 1024.0 / 1024.0;
            return mb >= 1024 ? (mb / 1024).ToString("0.00") + " GB" : mb.ToString("0.0") + " MB";
        }

        private void ToggleAll(object sender, EventArgs e)
        {
            bool anyOff = rows.Any(r => !r.Checked);
            foreach (ResultRow r in rows) r.Checked = anyOff;
        }

        /// <summary>演示数据：只用于截图和介绍，不代表真实扫描结果。</summary>
        public void LoadDemo()
        {
            findings = new List<Finding>
            {
                new Finding { Kind="Service", KindLabel="伪装服务", Name="FileRescueGuaurdService",
                    Path=@"C:\Program Files (x86)\FileRescue\rescue.dll", Target="x", Module="特征规则",
                    Reason="伪装成系统服务，是「删了又回来」的元凶", Severity=Severity.High },
                new Finding { Kind="RunValue", KindLabel="自启动", Name="SysUpdateAgent",
                    Path=@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run",
                    Target=@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run|SysUpdateAgent",
                    Detail=@"C:\Users\demo\AppData\Roaming\UnknownAgentLab\x7q2m9k4.exe /silent",
                    Module="启发式分析",
                    Reason="没有数字签名的程序通过注册表开机启动项实现开机自启，且位于临时/用户目录，是木马和流氓软件的典型行为",
                    Severity=Severity.High },
                new Finding { Kind="Directory", KindLabel="程序目录", Name="GPU Optimization",
                    Path=@"C:\Program Files (x86)\GPU Optimization", Module="特征规则",
                    Reason="推广软件目录（含下载器特征文件）", Severity=Severity.High, SizeBytes=6291456 },
                new Finding { Kind="Task", KindLabel="计划任务", Name="keytaskpop_bzbz0807",
                    Path=@"C:\windows\System32\Tasks\keytaskpop_bzbz0807", Target=@"\keytaskpop_bzbz0807",
                    Module="特征规则", Reason="推广软件注册的定时任务", Severity=Severity.High },
                new Finding { Kind="File", KindLabel="快捷方式", Name="显卡性能优化.lnk",
                    Path=@"C:\Users\Public\Desktop\显卡性能优化.lnk", Module="特征规则",
                    Reason="空壳快捷方式（点了会重新下载）", Severity=Severity.High },
                new Finding { Kind="Driver", KindLabel="内核驱动", Name="HWiNFO_214",
                    Path=@"C:\Users\demo\AppData\Local\Temp\HWiNFO_x64_214.sys", Target="HWiNFO_214",
                    Module="特征规则", Reason="从临时目录加载的驱动（监控类工具常见，可保留）",
                    Severity=Severity.Medium },
                new Finding { Kind="File", KindLabel="Defender 威胁", Name="Adware:Win32/Tnega",
                    Path=@"C:\Program Files (x86)\Sys Boost\update\~3445.cab", Module="Windows Defender",
                    Reason="Windows Defender 已处理的恶意程序记录（可在报告里查看，一般无需再操作）",
                    Severity=Severity.Keep }
            };
            Scanner.EnrichAll(findings);
            Scanner.LastScan = new ScanInfo
            {
                Mode = "快速扫描",
                Time = DateTime.Now,
                Locations = 9,
                ScopeText = "系统盘（" + AppSettings.SystemDrive + @"）的程序目录、AppData、桌面、自启项、服务与驱动、计划任务、应用包等关键位置"
            };
            FillList();
            UpdateScope();
            Log("演示模式：以上为示例数据，不代表真实扫描结果。");
        }

        // ---------- 忽略 ----------
        private void IgnoreSelected(object sender, EventArgs e)
        {
            List<Finding> picked = findings.Where(f => f.Selected).ToList();
            if (picked.Count == 0)
            {
                MessageBox.Show(this, "先勾选要忽略的项。忽略后扫描不再提示，可在设置里取消。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            foreach (Finding f in picked)
            {
                IgnoreList.Add(f.Key);
                findings.Remove(f);
            }
            Log("已忽略 " + picked.Count + " 项。");
            FillList();
        }

        // ---------- 清理 ----------
        private void StartClean()
        {
            if (busy || !Program.IsAdmin) return;
            List<Finding> selected = findings.Where(f => f.Selected).ToList();
            if (selected.Count == 0) return;

            string msg = string.Format("即将处理 {0} 项（约 {1}）。\r\n所有内容移入隔离区，随时可以还原。\r\n\r\n是否继续？",
                selected.Count, SizeText(selected.Sum(x => x.SizeBytes)));
            int kept = selected.Count(x => x.Severity != Severity.High);
            if (kept > 0)
                msg = string.Format("选中的里有 {0} 项不是「建议清理」——那多半是正常软件的组件，\r\n清了可能让对应软件失效，详情看底部「详情」页。\r\n\r\n{1}", kept, msg);

            if (MessageBox.Show(this, msg, "确认清理", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning) != DialogResult.Yes) return;

            busy = true;
            SetButtons(false);
            btnClean.Enabled = false;
            SetStatus("清理中");

            ThreadPool.QueueUserWorkItem(delegate
            {
                List<RestoreEntry> done = Cleaner.Clean(selected,
                    AppSettings.Current.CreateRestorePoint,
                    delegate (string m) { Log(m); }, null);

                BeginInvoke(new Action(delegate
                {
                    busy = false;
                    SetButtons(true);
                    Log("清理完成：成功 " + done.Count + " 项。");
                    SetStatus("已清理");

                    LocalStats stats = LocalStats.Load();
                    stats.TotalCleaned += done.Count;
                    stats.Save();
                    if (currentScanId != null)
                        HistoryStore.UpdateCleaned(currentScanId, done.Count);

                    shell.NotifyDataChanged();

                    DialogResult r = MessageBox.Show(this,
                        "已处理 " + done.Count + " 项，全部可以还原。\r\n建议重启电脑，然后再扫一遍确认没有复活。\r\n\r\n是否打开隔离区？",
                        "完成", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                    if (r == DialogResult.Yes)
                        Cleaner.OpenFolder(Cleaner.LastQuarantine);
                }));
            });
        }
    }
}

