using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;

namespace DouShen
{
    /// <summary>
    /// 应用内置图标资源。图标 PNG 作为托管资源嵌入 exe，
    /// 不依赖 Win32 图标提取（new Icon(exe, w, h) 在非标准尺寸下会抛异常），
    /// 按需高质量缩放并缓存，全程带透明通道。
    /// </summary>
    public static class AppArt
    {
        private const string ResourceName = "DouShen.icon.png";
        private static Bitmap master;
        private static readonly Dictionary<int, Bitmap> cache = new Dictionary<int, Bitmap>();

        private static Bitmap Master()
        {
            if (master != null) return master;
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream s = asm.GetManifestResourceStream(ResourceName))
            {
                if (s == null) throw new InvalidOperationException("找不到内置图标资源 " + ResourceName);
                master = new Bitmap(s);
            }
            return master;
        }

        /// <summary>返回指定边长的方形图标位图，调用方不要 Dispose（全局缓存复用）。</summary>
        public static Bitmap Logo(int size)
        {
            if (size <= 0) throw new ArgumentOutOfRangeException("size");
            Bitmap bm;
            if (cache.TryGetValue(size, out bm)) return bm;

            bm = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bm))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.DrawImage(Master(), 0, 0, size, size);
            }
            cache[size] = bm;
            return bm;
        }
    }
}
