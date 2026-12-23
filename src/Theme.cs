// Делает тему MoonGram: перекрашивает палитру ночной темы Telegram Desktop и рисует ровный фон чата.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

public static class MoonTheme
{
    // Цвета, заданные вручную; остальные пересчитываются по общему правилу
    static readonly Dictionary<string, string> Fixed = new Dictionary<string, string> {
        { "windowBg", "#1d252a" }, { "windowBgOver", "#263137" }, { "windowBgRipple", "#2f3c43" },
        { "windowBgActive", "#1f9eab" }, { "windowActiveTextFg", "#5fd0da" }, { "windowSubTextFg", "#94a3aa" }, { "windowSubTextFgOver", "#a3b1b7" },
        { "titleBg", "#1d252a" }, { "titleBgActive", "#1d252a" }, { "titleFg", "#94a3aa" }, { "titleFgActive", "#e8ecef" },
        { "msgInBg", "#ffffff1c" }, { "msgOutBg", "#2fb7c44d" }, { "msgOutDateFg", "#b9d9dd" }, { "msgInDateFg", "#94a3aa" },
        { "dialogsBgActive", "#1b6670" }, { "dialogsUnreadBg", "#1f8e9a" }, { "dialogsDateFg", "#94a3aa" }, { "dialogsTextFg", "#a3b1b7" },
        { "msgServiceBg", "#0d1417a0" }, { "historyComposeAreaBg", "#222b30" }, { "topBarBg", "#222b30" }, { "historyToDownBg", "#2b363c" },
        { "sideBarBg", "#171d21" }, { "historyLinkOutFg", "#7fdde6" }, { "menuBg", "#1d252a" }, { "lightButtonBg", "#1d252a" }, { "activeButtonBg", "#1c808b" }, { "activeButtonBgOver", "#218b97" }, { "activeButtonBgRipple", "#2a9ba7" },
    };

    static double[] ToHsl(int r, int g, int b)
    {
        double x = r / 255.0, y = g / 255.0, z = b / 255.0, max = Math.Max(x, Math.Max(y, z)), min = Math.Min(x, Math.Min(y, z)), l = (max + min) / 2, d = max - min;
        if (d == 0) return new[] { 0, 0, l };
        double s = d / (1 - Math.Abs(2 * l - 1)), h = max == x ? (y - z) / d % 6 : max == y ? (z - x) / d + 2 : (x - y) / d + 4;
        return new[] { (h * 60 + 360) % 360, s, l };
    }

    static string FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2, r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
        return string.Format("#{0:x2}{1:x2}{2:x2}", (int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
    }

    static string Recolor(string key, string hex)
    {
        if (Fixed.ContainsKey(key)) return Fixed[key];
        if (Regex.IsMatch(key, "Peer\\d|^mediaview")) return hex; // цвета имён и просмотр фото не трогаем
        int v = int.Parse(hex.Substring(1, 6), NumberStyles.HexNumber);
        double[] p = ToHsl(v >> 16, v >> 8 & 255, v & 255);
        string alpha = hex.Substring(7);
        if (p[1] > 0.25 && p[0] > 140 && p[0] < 200) return FromHsl(186, Math.Min(p[1], 0.66), p[2]) + alpha;       // зелёный -> бирюзовый, спокойнее
        if (p[1] <= 0.25 && p[2] > 0.08 && p[2] < 0.36) return FromHsl(203, 0.18, p[2] * 0.8) + alpha;                  // тёмные поверхности
        return hex;
    }

    public static string Palette(string source)
    {
        return Regex.Replace(source, @"(?m)^(\w+):\s*(#[0-9a-fA-F]{6,8});.*$", m => m.Groups[1].Value + ": " + Recolor(m.Groups[1].Value, m.Groups[2].Value) + ";");
    }

    // Мягкое свечение сверху. Лёгкий шум в один оттенок прячет ступеньки градиента.
    public static byte[] Background(int w, int h)
    {
        var rnd = new Random(7);
        double[] a = { 31, 42, 48 }, b = { 20, 25, 29 }, g = { 8, 46, 52 };
        using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
        {
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            var row = new byte[d.Stride];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    double dx = (x - w / 2.0) / (w * 0.65), dy = (double)y / h, t = Math.Min(1, Math.Sqrt(dx * dx + dy * dy) / 0.9);
                    t = t * t * (3 - 2 * t);
                    // два размытых бирюзовых пятна: на их фоне видно, что сообщения полупрозрачные
                    double gx = (x - w * 0.78) / (w * 0.42), gy = (y - h * 0.22) / (h * 0.60), hx = (x - w * 0.15) / (w * 0.45), hy = (y - h * 0.88) / (h * 0.55);
                    double glow = Math.Exp(-3 * (gx * gx + gy * gy)) + 0.7 * Math.Exp(-3 * (hx * hx + hy * hy));
                    double n = rnd.NextDouble();
                    for (int c = 0; c < 3; c++) row[x * 3 + 2 - c] = (byte)Math.Min(255, Math.Floor(a[c] + (b[c] - a[c]) * t + g[c] * glow + n));
                }
                Marshal.Copy(row, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), d.Stride);
            }
            bmp.UnlockBits(d);
            using (var m = new MemoryStream()) { bmp.Save(m, ImageFormat.Png); return m.ToArray(); }
        }
    }
}
