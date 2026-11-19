using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace MiniHomerTool.UI
{
    /// <summary>Стандартные иконки Windows для кнопок сохранения и открытия.</summary>
    internal static class ShellIcons
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(string file, int index,
            IntPtr[] large, IntPtr[] small, uint count);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        // shell32.dll: 4 — открытая жёлтая папка.
        // Дискета: стандартный глиф Windows 10/11 Segoe MDL2 Assets (E74E, Save).
        public static Bitmap Floppy(int size)
        {
            return DrawGlyph("\uE74E", size, Color.FromArgb(45, 90, 160)) ?? DrawFloppy(size);
        }

        public static Bitmap OpenFolder(int size)
        {
            return FromShell(4, size) ?? DrawFolder(size);
        }

        private static Bitmap DrawGlyph(string glyph, int size, Color color)
        {
            try
            {
                using (var font = new Font("Segoe MDL2 Assets", size * 0.78f,
                           FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    var bitmap = new Bitmap(size, size);
                    using (var graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.Clear(Color.Transparent);
                        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                        using (var brush = new SolidBrush(color))
                        using (var format = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center
                        })
                        {
                            graphics.DrawString(glyph, font, brush,
                                new RectangleF(0, 0, size, size), format);
                        }
                    }

                    return bitmap;
                }
            }
            catch
            {
                return null;
            }
        }

        private static Bitmap FromShell(int index, int size)
        {
            try
            {
                string path = Path.Combine(Environment.SystemDirectory, "shell32.dll");
                var large = new IntPtr[1];
                var small = new IntPtr[1];

                try
                {
                    ExtractIconEx(path, index, large, small, 1);

                    IntPtr handle = large[0] != IntPtr.Zero ? large[0] : small[0];
                    if (handle == IntPtr.Zero)
                        return null;

                    using (var icon = Icon.FromHandle(handle))
                    using (var source = icon.ToBitmap())
                    {
                        var bitmap = new Bitmap(size, size);
                        using (var graphics = Graphics.FromImage(bitmap))
                        {
                            graphics.Clear(Color.Transparent);
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.DrawImage(source, 0, 0, size, size);
                        }

                        return bitmap;
                    }
                }
                finally
                {
                    if (large[0] != IntPtr.Zero)
                        DestroyIcon(large[0]);

                    if (small[0] != IntPtr.Zero && small[0] != large[0])
                        DestroyIcon(small[0]);
                }
            }
            catch
            {
                return null;
            }
        }

        private static Bitmap DrawFloppy(int size)
        {
            var bitmap = new Bitmap(size, size);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = size / 32f;
                graphics.ScaleTransform(scale, scale);

                using (var body = new SolidBrush(Color.FromArgb(64, 104, 168)))
                    graphics.FillRectangle(body, 4, 3, 24, 26);
                using (var metal = new SolidBrush(Color.FromArgb(214, 220, 230)))
                    graphics.FillRectangle(metal, 9, 3, 14, 10);
                using (var slot = new SolidBrush(Color.FromArgb(70, 78, 92)))
                    graphics.FillRectangle(slot, 15, 5, 3, 6);
                using (var label = new SolidBrush(Color.White))
                    graphics.FillRectangle(label, 8, 17, 16, 9);
                using (var pen = new Pen(Color.FromArgb(38, 58, 92)))
                    graphics.DrawRectangle(pen, 4, 3, 23, 25);
            }

            return bitmap;
        }

        private static Bitmap DrawFolder(int size)
        {
            var bitmap = new Bitmap(size, size);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                float scale = size / 32f;
                graphics.ScaleTransform(scale, scale);

                using (var back = new SolidBrush(Color.FromArgb(224, 176, 48)))
                    graphics.FillRectangle(back, 3, 8, 26, 18);
                using (var tab = new SolidBrush(Color.FromArgb(224, 176, 48)))
                    graphics.FillRectangle(tab, 3, 5, 12, 7);
                using (var front = new SolidBrush(Color.FromArgb(250, 206, 80)))
                    graphics.FillRectangle(front, 3, 12, 26, 14);
                using (var pen = new Pen(Color.FromArgb(170, 125, 30)))
                    graphics.DrawRectangle(pen, 3, 8, 25, 17);
            }

            return bitmap;
        }
    }
}
