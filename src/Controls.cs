using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>iOS 风格开关：圆角胶囊 + 白色滑块，带滑动动画。</summary>
    internal class Switch : Control
    {
        private bool on;
        private float knobX;
        private readonly Timer timer;
        private float target;

        public event EventHandler Toggled;

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                target = on ? (Width - Height + 2) : 2f;
                timer.Start();
                if (Toggled != null) Toggled(this, EventArgs.Empty);
            }
        }

        public Switch(bool enabled)
        {
            on = enabled;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(51, 31);
            Cursor = Cursors.Hand;
            knobX = on ? (Width - Height + 2) : 2f;
            target = knobX;

            timer = new Timer { Interval = 15 };
            timer.Tick += delegate
            {
                float speed = Math.Max(1.2f, Math.Abs(target - knobX) * 0.25f);
                if (Math.Abs(target - knobX) <= speed)
                {
                    knobX = target;
                    timer.Stop();
                }
                else knobX += (target > knobX ? speed : -speed);
                Invalidate();
            };
        }

        protected override void OnClick(EventArgs e)
        {
            On = !on;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color track = on ? Color.FromArgb(52, 199, 89) : Color.FromArgb(229, 229, 234);
            Theme.Fill(g, track, r, Height / 2);

            int d = Height - 5;
            Rectangle knob = new Rectangle((int)knobX, 2, d, d);
            // 滑块阴影
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
                g.FillEllipse(shadow, new Rectangle(knob.X, knob.Y + 1, knob.Width, knob.Height));
            using (SolidBrush b = new SolidBrush(Color.White))
                g.FillEllipse(b, knob);
        }
    }

    /// <summary>侧边栏折叠按钮：一个圆形淡灰底 + 双箭头，点击收起/展开。</summary>
    internal class IconButton : Control
    {
        private bool hover;
        private bool collapsed;

        public bool Collapsed
        {
            get { return collapsed; }
            set { collapsed = value; Invalidate(); }
        }

        public IconButton()
        {
            Size = new Size(30, 30);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);
            if (hover)
                Theme.Fill(g, Color.FromArgb(240, 240, 244), new Rectangle(0, 0, Width - 1, Height - 1), Width / 2);

            Color fg = Color.FromArgb(140, 140, 148);
            int cx = Width / 2, cy = Height / 2;
            int d = collapsed ? 1 : -1;   // 收起时箭头朝右，展开时朝左
            using (Pen p = new Pen(fg, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLines(p, new[]
                {
                    new Point(cx - 3 * d, cy - 4), new Point(cx + 1 * d, cy), new Point(cx - 3 * d, cy + 4)
                });
                g.DrawLines(p, new[]
                {
                    new Point(cx + 2 * d, cy - 4), new Point(cx + 6 * d, cy), new Point(cx + 2 * d, cy + 4)
                });
            }
        }
    }

    /// <summary>侧边栏导航项：选中态浅蓝底 + 蓝色文字，左侧绘制简约线性图标。</summary>
    internal class NavItem : Control
    {
        public string IconKey;
        private bool active;
        private bool hover;
        private bool compact;

        /// <summary>折叠态只画居中的图标。</summary>
        public bool Compact
        {
            get { return compact; }
            set { if (compact != value) { compact = value; Invalidate(); } }
        }

        public event EventHandler NavClick;

        public bool Active
        {
            get { return active; }
            set
            {
                active = value;
                Invalidate();
            }
        }

        public NavItem(string text, string iconKey)
        {
            Text = text;
            IconKey = iconKey;
            Height = 44;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            if (NavClick != null) NavClick(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);

            Rectangle r = new Rectangle(6, 4, Width - 12, Height - 8);
            if (active) Theme.Fill(g, Color.FromArgb(232, 241, 253), r, 10);
            else if (hover) Theme.Fill(g, Theme.Hover, r, 10);

            Color fg = active ? Theme.Accent : Theme.Ink;
            if (compact)
            {
                int ix = (Width - 22) / 2;
                DrawIcon(g, IconKey, new Rectangle(ix, 10, 22, 24), fg);
                return;
            }
            DrawIcon(g, IconKey, new Rectangle(16, 10, 22, 24), fg);

            using (SolidBrush b = new SolidBrush(fg))
            using (StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center })
                g.DrawString(Text, Theme.Regular(9.5f), b, new Rectangle(46, 0, Width - 54, Height), sf);
        }

        /// <summary>用基础几何画一套统一的线性图标，不依赖外部素材。</summary>
        private static void DrawIcon(Graphics g, string key, Rectangle rect, Color color)
        {
            using (Pen pen = new Pen(color, 1.6f))
            using (SolidBrush b = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                int x = rect.X, y = rect.Y, w = rect.Width, h = rect.Height;

                switch (key)
                {
                    case "home":       // 房子
                        g.DrawLines(pen, new[]
                        {
                            new Point(x + 2, y + h/2), new Point(x + w/2, y + 2), new Point(x + w - 2, y + h/2)
                        });
                        g.DrawRectangle(pen, x + 5, y + h/2, w - 10, h/2 - 3);
                        break;
                    case "history":    // 时钟
                        g.DrawEllipse(pen, x + 2, y + 2, w - 4, h - 4);
                        g.DrawLine(pen, x + w/2, y + h/2, x + w/2, y + 5);
                        g.DrawLine(pen, x + w/2, y + h/2, x + w - 6, y + h/2);
                        break;
                    case "quarantine": // 盾牌
                        g.DrawLines(pen, new[]
                        {
                            new Point(x + w/2, y + 1), new Point(x + w - 2, y + 5),
                            new Point(x + w - 2, y + h/2),
                            new Point(x + w/2, y + h - 1), new Point(x + 2, y + h/2),
                            new Point(x + 2, y + 5), new Point(x + w/2, y + 1)
                        });
                        break;
                    case "reports":    // 文档
                        g.DrawRectangle(pen, x + 4, y + 1, w - 8, h - 2);
                        g.DrawLine(pen, x + 8, y + 7, x + w - 8, y + 7);
                        g.DrawLine(pen, x + 8, y + 12, x + w - 8, y + 12);
                        g.DrawLine(pen, x + 8, y + 17, x + w - 12, y + 17);
                        break;
                    case "settings":   // 齿轮（简化为圆 + 点）
                        g.DrawEllipse(pen, x + 4, y + 4, w - 8, h - 8);
                        g.FillEllipse(b, x + w/2 - 2, y + h/2 - 2, 4, 4);
                        for (int i = 0; i < 6; i++)
                        {
                            double a = i * Math.PI / 3;
                            int cx = x + w/2 + (int)(Math.Cos(a) * (w/2 - 1));
                            int cy = y + h/2 + (int)(Math.Sin(a) * (h/2 - 1));
                            g.FillEllipse(b, cx - 1, cy - 1, 3, 3);
                        }
                        break;
                    case "help":       // 问号气泡
                        g.DrawRectangle(pen, x + 2, y + 2, w - 4, h - 7);
                        g.DrawLine(pen, x + 7, y + h - 5, x + 11, y + h - 1);
                        Theme.Text(g, "?", Theme.Medium(9f), color,
                            new Rectangle(x, y + 1, w - 2, h - 7), StringAlignment.Center);
                        break;
                    case "user":       // 个人
                        g.DrawEllipse(pen, x + w/2 - 4, y + 3, 8, 8);
                        g.DrawArc(pen, x + 3, y + 12, w - 6, h - 10, 180, 180);
                        break;
                }
            }
        }
    }
}
