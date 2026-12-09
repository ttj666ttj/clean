using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>统一的视觉规范：克制的灰阶 + 一个主色，圆角与留白都按 4 的倍数走。</summary>
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(245, 245, 247);
        public static readonly Color Card = Color.White;
        public static readonly Color Ink = Color.FromArgb(29, 29, 31);
        public static readonly Color Sub = Color.FromArgb(110, 110, 115);
        public static readonly Color Hair = Color.FromArgb(210, 210, 215);
        public static readonly Color Accent = Color.FromArgb(0, 113, 227);
        public static readonly Color Danger = Color.FromArgb(255, 59, 48);
        public static readonly Color Tint = Color.FromArgb(232, 232, 237);
        public static readonly Color Hover = Color.FromArgb(242, 242, 247);
        public static readonly Color TagHighBg = Color.FromArgb(255, 235, 234);
        public static readonly Color TagHighFg = Color.FromArgb(215, 0, 21);
        public static readonly Color TagMidBg = Color.FromArgb(242, 242, 247);
        public static readonly Color TagMidFg = Color.FromArgb(110, 110, 115);
        public static readonly Color TagWarnBg = Color.FromArgb(255, 244, 229);
        public static readonly Color TagWarnFg = Color.FromArgb(178, 80, 0);
        public static readonly Color Link = Color.FromArgb(0, 113, 227);

        private static string Pick(params string[] families)
        {
            foreach (string f in families)
            {
                try
                {
                    using (Font test = new Font(f, 10f))
                        if (string.Equals(test.FontFamily.Name, f, StringComparison.OrdinalIgnoreCase)) return f;
                }
                catch { }
            }
            return "Segoe UI";
        }

        private static readonly string UiFamily = Pick("Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI");
        private static readonly string LightFamily = Pick("Microsoft YaHei UI Light", "Microsoft YaHei Light", "Microsoft YaHei UI", "Segoe UI Light");

        public static Font Regular(float pt) { return new Font(UiFamily, pt, FontStyle.Regular, GraphicsUnit.Point); }
        public static Font Medium(float pt) { return new Font(UiFamily, pt, FontStyle.Bold, GraphicsUnit.Point); }
        public static Font Thin(float pt) { return new Font(LightFamily, pt, FontStyle.Regular, GraphicsUnit.Point); }

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0) { p.AddRectangle(r); return p; }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Color color, Rectangle r, int radius)
        {
            using (GraphicsPath p = Rounded(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, Color color, Rectangle r, int radius, float width)
        {
            Rectangle rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (GraphicsPath p = Rounded(rr, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Text(Graphics g, string text, Font font, Color color, Rectangle rect,
                                StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center)
        {
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                using (SolidBrush b = new SolidBrush(color))
                    g.DrawString(text, font, b, rect, sf);
            }
        }
    }

    /// <summary>文本输入框：圆角描边 + 无边框内部输入区，聚焦时描边变主色。</summary>
    internal class Field : Control
    {
        private readonly TextBox box;
        private bool focused;
        private string hint = "";

        public new event EventHandler TextChanged;

        public override string Text
        {
            get { return box.Text; }
            set { box.Text = value; }
        }

        public Field(string placeholder)
        {
            Height = 36;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Card;

            box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = Theme.Regular(9f),
                ForeColor = Theme.Ink,
                BackColor = Theme.Card,
                Location = new Point(12, 9)
            };
            if (!string.IsNullOrEmpty(placeholder)) hint = placeholder;
            box.TextChanged += delegate
            {
                SyncBox();
                if (TextChanged != null) TextChanged(this, EventArgs.Empty);
            };
            box.GotFocus += delegate { focused = true; SyncBox(); Invalidate(); };
            box.LostFocus += delegate { focused = false; SyncBox(); Invalidate(); };
            Controls.Add(box);
            SyncBox();

            Resize += delegate { box.Width = Width - 24; };
            Click += delegate { focused = true; SyncBox(); box.Focus(); Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            Theme.Fill(g, Theme.Card, new Rectangle(0, 0, Width, Height), 9);
            Theme.Stroke(g, focused ? Theme.Accent : Color.FromArgb(221, 221, 226),
                new Rectangle(0, 0, Width, Height), 9, focused ? 1.6f : 1f);

            if (box.Text.Length == 0 && !string.IsNullOrEmpty(hint))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(170, 170, 178)))
                    g.DrawString(hint, Theme.Regular(9f), b, new PointF(13, 9));
            }
        }

        public void FocusBox() { box.Focus(); }

        /// <summary>为空且未聚焦时把内部输入框藏起来，让占位提示能画出来。</summary>
        private void SyncBox()
        {
            bool show = focused || box.Text.Length > 0 || string.IsNullOrEmpty(hint);
            if (box.Visible != show) box.Visible = show;
        }
    }

    /// <summary>胶囊按钮：实心 / 描边 / 纯文字三种形态，带悬停与按下反馈。</summary>
    internal class CButton : Control
    {
        public enum Style { Filled, Bordered, Plain }

        private Style style = Style.Filled;
        private Color fill = Theme.Accent;
        private bool hover, pressed;

        public Style Kind { get { return style; } set { style = value; Invalidate(); } }
        public Color FillColor { get { return fill; } set { fill = value; Invalidate(); } }

        public CButton(string text, Font font)
        {
            Text = text;
            Font = font;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = 38;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            Rectangle r = new Rectangle(0, 0, Width, Height);
            int radius = Height / 2;

            if (style == Style.Filled)
            {
                Color c = Enabled ? (pressed ? Darken(fill, 0.12) : (hover ? Darken(fill, 0.06) : fill))
                                  : Color.FromArgb(232, 232, 237);
                Theme.Fill(g, c, r, radius);
                Theme.Text(g, Text, Font, Enabled ? Color.White : Color.FromArgb(174, 174, 178), r,
                           StringAlignment.Center);
            }
            else if (style == Style.Bordered)
            {
                if (hover && Enabled) Theme.Fill(g, Theme.Hover, r, radius);
                else Theme.Fill(g, Color.White, r, radius);
                Theme.Stroke(g, Enabled ? Theme.Hair : Color.FromArgb(232, 232, 237), r, radius, 1f);
                Theme.Text(g, Text, Font, Enabled ? Theme.Ink : Color.FromArgb(174, 174, 178), r, StringAlignment.Center);
            }
            else
            {
                if (hover && Enabled) Theme.Fill(g, Color.FromArgb(30, 0, 113, 227), r, radius);
                Theme.Text(g, Text, Font, Enabled ? (pressed ? Darken(Theme.Accent, 0.15) : Theme.Accent)
                                                  : Color.FromArgb(174, 174, 178), r, StringAlignment.Center);
            }
        }

        private static Color Darken(Color c, double amount)
        {
            return Color.FromArgb(c.A,
                (int)(c.R * (1 - amount)), (int)(c.G * (1 - amount)), (int)(c.B * (1 - amount)));
        }
    }

    /// <summary>白色圆角卡片，带发丝级描边。</summary>
    internal class Card : Panel
    {
        public int Radius = 16;

        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Color.Transparent;
            Padding = new Padding(0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Prepare(e.Graphics);
            Rectangle r = new Rectangle(0, 0, Width, Height);
            Theme.Fill(e.Graphics, Theme.Card, r, Radius);
            Theme.Stroke(e.Graphics, Color.FromArgb(233, 233, 238), r, Radius, 1f);
        }
    }

    /// <summary>小号胶囊标签，例如状态、等级。</summary>
    internal class Pill : Control
    {
        public Color FillColor = Theme.Tint;
        public Color TextColor = Theme.Sub;
        public int Radius = 10;

        public Pill(string text, Font font)
        {
            Text = text;
            Font = font;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.Prepare(e.Graphics);
            Theme.Fill(e.Graphics, FillColor, new Rectangle(0, 0, Width, Height), Radius);
            Theme.Text(e.Graphics, Text, Font, TextColor, new Rectangle(0, 0, Width, Height), StringAlignment.Center);
        }
    }

    /// <summary>一条扫描结果：勾选框、名称、来源、建议标签、理由、路径、打开位置链接。</summary>
    internal class ResultRow : Control
    {
        public Finding Data;

        private bool hover;
        private bool check;
        private bool linkHover;
        private Rectangle linkRect;

        public event EventHandler CheckedChanged;
        public event EventHandler LinkOpen;
        public event EventHandler RowActivated;

        public bool Checked
        {
            get { return check; }
            set
            {
                if (check != value)
                {
                    check = value;
                    if (Data != null) Data.Selected = value;
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public ResultRow(Finding f)
        {
            Data = f;
            check = f.Selected;
            Height = 108;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; linkHover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = Data.HasFolderLocation && linkRect.Contains(e.Location);
            if (over != linkHover) { linkHover = over; Invalidate(); }
            Cursor = over ? Cursors.Hand : Cursors.Hand;
            base.OnMouseMove(e);
        }

        protected override void OnClick(EventArgs e)
        {
            MouseEventArgs me = e as MouseEventArgs;
            if (me != null && Data.HasFolderLocation && linkRect.Contains(me.Location))
            {
                if (LinkOpen != null) LinkOpen(this, EventArgs.Empty);
            }
            else
            {
                Checked = !Checked;
                if (RowActivated != null) RowActivated(this, EventArgs.Empty);
            }
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);

            Rectangle row = new Rectangle(6, 3, Width - 12, Height - 6);
            if (hover) Theme.Fill(g, Theme.Hover, row, 10);

            // 勾选框
            Rectangle box = new Rectangle(20, 16, 18, 18);
            if (check)
            {
                Theme.Fill(g, Theme.Accent, box, 5);
                using (Pen p = new Pen(Color.White, 2f))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                    g.DrawLines(p, new Point[]
                    {
                        new Point(box.X + 4, box.Y + 9),
                        new Point(box.X + 7, box.Y + 12),
                        new Point(box.X + 14, box.Y + 5)
                    });
                }
            }
            else
            {
                Theme.Stroke(g, Color.FromArgb(199, 199, 204), box, 5, 1.4f);
            }

            // 名称
            Font nameFont = Theme.Medium(10.5f);
            SizeF nameSize = g.MeasureString(Data.Name, nameFont);
            Rectangle nameRect = new Rectangle(52, 8, (int)nameSize.Width + 8, 24);
            Theme.Text(g, Data.Name, nameFont, Theme.Ink, nameRect);

            // 来源小标签（紧跟名称）
            string group = Data.Group ?? "";
            Font groupFont = Theme.Regular(8f);
            SizeF groupSize = g.MeasureString(group, groupFont);
            int groupX = 52 + (int)nameSize.Width + 10;
            Rectangle groupRect = new Rectangle(groupX, 11, (int)groupSize.Width + 14, 18);
            Theme.Fill(g, Theme.Tint, groupRect, 9);
            Theme.Text(g, group, groupFont, Theme.Sub, groupRect, StringAlignment.Center);

            // 建议标签（右侧）
            string tag = Data.SeverityLabel;
            Font tagFont = Theme.Regular(8.25f);
            SizeF tagSize = g.MeasureString(tag, tagFont);
            int tagW = (int)tagSize.Width + 16;
            Rectangle tagRect = new Rectangle(Width - 24 - tagW, 10, tagW, 20);
            Color tagBg, tagFg;
            if (Data.Severity == Severity.High) { tagBg = Theme.TagHighBg; tagFg = Theme.TagHighFg; }
            else if (Data.Severity == Severity.Medium) { tagBg = Theme.TagWarnBg; tagFg = Theme.TagWarnFg; }
            else { tagBg = Theme.TagMidBg; tagFg = Theme.TagMidFg; }
            Theme.Fill(g, tagBg, tagRect, 10);
            Theme.Text(g, tag, tagFont, tagFg, tagRect, StringAlignment.Center);

            // 体积（标签下方右侧）
            if (Data.SizeBytes > 0)
                Theme.Text(g, Data.SizeText, Theme.Regular(8.5f), Theme.Sub,
                           new Rectangle(Width - 130, 34, 106, 20), StringAlignment.Far);

            // 理由
            Theme.Text(g, Data.KindLabel + " · " + (Data.Reason ?? ""), Theme.Regular(9f), Theme.Sub,
                       new Rectangle(52, 38, Width - 90, 20));

            // 路径
            Theme.Text(g, Data.Path ?? "", Theme.Regular(8.25f), Color.FromArgb(168, 168, 173),
                       new Rectangle(52, 60, Width - 180, 20));

            // 打开位置链接
            if (Data.HasFolderLocation)
            {
                string link = "打开位置";
                Font linkFont = Theme.Regular(8.75f);
                SizeF linkSize = g.MeasureString(link, linkFont);
                int lw = (int)linkSize.Width + 6;
                linkRect = new Rectangle(Width - 24 - lw, 82, lw, 20);
                using (SolidBrush b = new SolidBrush(Theme.Link))
                    g.DrawString(link, linkFont, b, linkRect);
                using (Pen p = new Pen(Theme.Link, linkHover ? 1.1f : 0.8f))
                    g.DrawLine(p, linkRect.X, linkRect.Bottom - 3, linkRect.Right - 4, linkRect.Bottom - 3);
            }
        }
    }
}