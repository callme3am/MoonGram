using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

// Рисует варианты значка MoonGram на поле 256x256.
public class MoonIcon
{
    static PointF P(double x, double y) { return new PointF((float)x, (float)y); }

    // Месяц как у программы Moon: большой круг минус малый, концы вверху и справа.
    static GraphicsPath Crescent()
    {
        // оба круга проходят точно через кончики: центры лежат на серединном перпендикуляре
        PointF a = P(123, 24), b = P(225, 168);
        double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy), half = len / 2;
        double mx = (a.X + b.X) / 2, my = (a.Y + b.Y) / 2, nx = dy / len, ny = -dx / len;
        double ox = mx - 64 * nx, oy = my - 64 * ny, or = Math.Sqrt(half * half + 64 * 64);
        double ix = mx + 4 * nx, iy = my + 4 * ny, ir = Math.Sqrt(half * half + 16);
        double o1 = Deg(a, ox, oy), o2 = Deg(b, ox, oy), i1 = Deg(a, ix, iy), i2 = Deg(b, ix, iy);
        var path = new GraphicsPath();
        path.AddArc((float)(ox - or), (float)(oy - or), (float)(2 * or), (float)(2 * or), (float)o2, (float)Turn(o1 - o2));
        path.AddArc((float)(ix - ir), (float)(iy - ir), (float)(2 * ir), (float)(2 * ir), (float)i1, (float)-Turn(i1 - i2));
        path.CloseFigure();
        return path;
    }

    static double Deg(PointF p, double x, double y) { return Math.Atan2(p.Y - y, p.X - x) * 180 / Math.PI; }
    static double Turn(double d) { while (d < 0) d += 360; while (d >= 360) d -= 360; return d; }

    static void Move(GraphicsPath path, double scale, double dx, double dy)
    {
        using (var m = new Matrix((float)scale, 0, 0, (float)scale, (float)dx, (float)dy)) path.Transform(m);
    }

    static void Disc(Graphics g)
    {
        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 256, 257), Color.FromArgb(84, 205, 216), Color.FromArgb(18, 112, 130), 90f))
            g.FillEllipse(brush, 4, 4, 248, 248);
    }

    static void Plane(Graphics g, double x, double y, double size, Color light, Color fold)
    {
        Func<double, double, PointF> q = (u, v) => P(x + u * size, y + v * size);
        using (var a = new SolidBrush(light)) using (var b = new SolidBrush(fold))
        {
            g.FillPolygon(a, new[] { q(1, 0), q(0, 0.42), q(0.30, 0.55) });
            g.FillPolygon(b, new[] { q(1, 0), q(0.30, 0.55), q(0.36, 0.92), q(0.52, 0.71) });
            g.FillPolygon(a, new[] { q(1, 0), q(0.42, 0.63), q(0.80, 0.91) });
        }
    }

    public static Bitmap Draw(int kind, int size)
    {
        int big = Math.Max(size * 4, 512);
        using (var canvas = new Bitmap(big, big))
        {
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(big / 256f, big / 256f);
                using (var moon = Crescent())
                {
                    if (kind == 1)
                    {
                        Disc(g);
                        Move(moon, 0.68, 46, 38);
                        g.FillPath(Brushes.White, moon);
                    }
                    else if (kind == 2)
                    {
                        Disc(g);
                        Move(moon, 0.70, 36, 42);
                        g.FillPath(Brushes.White, moon);
                        Plane(g, 118, 58, 84, Color.White, Color.FromArgb(178, 224, 230));
                    }
                    else
                    {
                        Move(moon, 1.06, -6, -4);
                        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 256, 257), Color.FromArgb(120, 224, 233), Color.FromArgb(22, 120, 138), 60f))
                            g.FillPath(brush, moon);
                        Plane(g, 124, 40, 118, Color.White, Color.FromArgb(178, 224, 230));
                    }
                }
            }
            var result = new Bitmap(size, size);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(canvas, new Rectangle(0, 0, size, size), 0, 0, big, big, GraphicsUnit.Pixel);
            }
            return result;
        }
    }

    public static void Sheet(string file)
    {
        using (var sheet = new Bitmap(900, 400))
        using (var g = Graphics.FromImage(sheet))
        using (var font = new Font("Segoe UI", 22))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            g.Clear(Color.FromArgb(32, 34, 37));
            for (int k = 1; k <= 3; k++)
            {
                int x = (k - 1) * 300;
                using (var a = Draw(k, 220)) g.DrawImage(a, x + 40, 20, 220, 220);
                using (var a = Draw(k, 48)) g.DrawImage(a, x + 70, 262, 48, 48);
                using (var a = Draw(k, 32)) g.DrawImage(a, x + 140, 270, 32, 32);
                using (var a = Draw(k, 16)) g.DrawImage(a, x + 194, 278, 16, 16);
                g.DrawString(k.ToString(), font, Brushes.White, x + 138, 335);
            }
            sheet.Save(file);
        }
    }

    // Файл .ico: мелкие размеры обычными картинками, 256 в формате PNG
    public static void Save(int kind, string file)
    {
        int[] sizes = { 16, 20, 24, 32, 48, 64, 128, 256 };
        var head = new MemoryStream(); var body = new MemoryStream();
        var w = new BinaryWriter(head);
        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
        foreach (int s in sizes)
        {
            var m = new MemoryStream();
            using (var b = Draw(kind, s))
            {
                if (s == 256) b.Save(m, System.Drawing.Imaging.ImageFormat.Png);
                else
                {
                    var p = new BinaryWriter(m);
                    p.Write(40); p.Write(s); p.Write(s * 2); p.Write((ushort)1); p.Write((ushort)32); p.Write(0); p.Write(s * s * 4);
                    p.Write(0L); p.Write(0L);
                    for (int y = s - 1; y >= 0; y--) for (int x = 0; x < s; x++) p.Write(b.GetPixel(x, y).ToArgb());
                    p.Write(new byte[(s + 31) / 32 * 4 * s]);
                }
            }
            w.Write((byte)s); w.Write((byte)s); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32);
            w.Write((int)m.Length); w.Write(6 + 16 * sizes.Length + (int)body.Length);
            m.WriteTo(body);
        }
        body.WriteTo(head);
        File.WriteAllBytes(file, head.ToArray());
    }

    // Полоска для верха окна: месяц как у Moon и надпись. Одна под другой лежат версии для масштаба 200, 150, 125 и 100 %.
    public static void Header(string file)
    {
        double[] scales = { 2, 1.5, 1.25, 1 };
        int y = 0;
        using (var sheet = new Bitmap(220, 138))
        {
            using (var g = Graphics.FromImage(sheet))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                foreach (double k in scales)
                {
                    int side = (int)Math.Round(16 * k);
                    using (var moon = HeaderMoon(side)) g.DrawImage(moon, (int)Math.Round(9 * k), y + (int)Math.Round(4 * k), side, side);
                    using (var font = new Font("Segoe UI Semibold", (float)(12.5 * k), FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var brush = new SolidBrush(Color.FromArgb(150, 184, 192)))
                    using (var format = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                        g.DrawString("MoonGram", font, brush, new RectangleF((float)(31 * k), y, (float)(79 * k), (float)(24 * k)), format);
                    y += (int)Math.Round(24 * k);
                }
            }
            sheet.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    static Bitmap HeaderMoon(int size)
    {
        int big = size * 8;
        using (var canvas = new Bitmap(big, big))
        {
            using (var g = Graphics.FromImage(canvas))
            using (var moon = Crescent())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(big / 256f, big / 256f);
                Move(moon, 1.1, -8, -12);
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 256, 257), Color.FromArgb(196, 236, 242), Color.FromArgb(38, 124, 142), 55f)) g.FillPath(brush, moon);
                using (var pen = new Pen(Color.FromArgb(150, 160, 232, 238), 7)) g.DrawPath(pen, moon);
            }
            var result = new Bitmap(size, size);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(canvas, new Rectangle(0, 0, size, size), 0, 0, big, big, GraphicsUnit.Pixel);
            }
            return result;
        }
    }
}