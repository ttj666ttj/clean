using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DouShen
{
    /// <summary>
    /// 启动动画：无边框圆角白卡，图标 + 产品名 + 细进度条 + 开发者署名，
    /// 淡入淡出，总时长约 1.8 秒。
    /// </summary>
    public class SplashForm : Form
    {
        private readonly Timer timer = new Timer { Interval = 15 };
        private int ticks;
        private float barX = -120f;
        private bool closing;

        public SplashForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(520, 330);
            BackColor = Color.White;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            try
            {
                Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, Width, Height, 28, 28));
            }
            catch { }

            timer.Tick += delegate
            {
                ticks++;
                barX += 9f;
                if (barX > Width + 40) barX = -120f;
                Invalidate();

                if (!closing)
                {
                    if (ticks < 8) Opacity = ticks / 8f;
                    if (ticks > 110)
                    {
                        closing = true;
                    }
                }
                else
                {
                    Opacity = Math.Max(0, 1 - (ticks - 110) / 12f);
                    if (ticks > 122)
                    {
                        timer.Stop();
                        DialogResult = DialogResult.OK;
                        Close();
                    }
                }
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Opacity = 0;
            timer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Prepare(g);

            // 发丝描边
            Theme.Stroke(g, Color.FromArgb(233, 233, 238), new Rectangle(0, 0, Width - 1, Height - 1), 28, 1f);

            // 图标
            try
            {
                using (Icon appIcon = new Icon(Application.ExecutablePath, 96, 96))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawIcon(appIcon, new Rectangle(Width / 2 - 44, 46, 88, 88));
                }
            }
            catch { }

            // 产品名
            Theme.Text(g, "豆神暴力清", Theme.Thin(24f), Theme.Ink,
                new Rectangle(0, 148, Width, 40), StringAlignment.Center);

            // 副标题
            Theme.Text(g, "干净 · 安全 · 可还原", Theme.Regular(10f), Theme.Sub,
                new Rectangle(0, 192, Width, 24), StringAlignment.Center);

            // 细进度条（滑动高光）
            Rectangle track = new Rectangle(Width / 2 - 110, 236, 220, 4);
            Theme.Fill(g, Color.FromArgb(235, 235, 240), track, 2);
            using (LinearGradientBrush brush = new LinearGradientBrush(
                new Rectangle((int)barX, track.Y, 120, track.Height),
                Color.FromArgb(0, 0, 113, 227), Theme.Accent, LinearGradientMode.Horizontal))
            {
                g.FillRectangle(brush, new RectangleF(barX, track.Y, 120, track.Height));
            }

            // 开发者
            Theme.Text(g, "开发者：豆神", Theme.Regular(8.75f), Color.FromArgb(160, 160, 165),
                new Rectangle(0, 272, Width, 22), StringAlignment.Center);
        }

        [System.Runtime.InteropServices.DllImport("Gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int cx, int cy);
    }
}
