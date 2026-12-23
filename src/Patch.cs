// Меняет у AyuGram.exe значки и имя. Работу самой программы не меняет.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class MoonPatch
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr BeginUpdateResource(string file, bool deleteAll);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] data, int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "UpdateResourceW")] static extern bool UpdateNamed(IntPtr h, IntPtr type, string name, ushort lang, byte[] data, int size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool EndUpdateResource(IntPtr h, bool discard);
    const ushort Lang = 1033;

    static void Check(bool ok) { if (!ok) throw new Win32Exception(); }

    // Блок VS_VERSIONINFO: длина, длина значения, тип, ключ, выравнивание, значение, вложенные блоки
    static byte[] Block(string key, byte[] value, int valueLength, bool text, params byte[][] children)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write((ushort)0); w.Write((ushort)valueLength); w.Write((ushort)(text ? 1 : 0));
        w.Write(Encoding.Unicode.GetBytes(key + "\0"));
        Pad(w); w.Write(value);
        foreach (byte[] c in children) { Pad(w); w.Write(c); }
        m.Position = 0; w.Write((ushort)m.Length);
        return m.ToArray();
    }
    static void Pad(BinaryWriter w) { while (w.BaseStream.Position % 4 != 0) w.Write((byte)0); }
    static byte[] Text(string key, string value) { return Block(key, Encoding.Unicode.GetBytes(value + "\0"), value.Length + 1, true); }

    static byte[] Version(int a, int b, int c, string based, string copyright)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m);
        uint hi = (uint)(a << 16 | b), lo = (uint)(c << 16);
        foreach (uint v in new uint[] { 0xFEEF04BD, 0x10000, hi, lo, hi, lo, 0x3F, 0, 0x40004, 1, 0, 0, 0 }) w.Write(v);
        string ver = a + "." + b + "." + c + ".0";
        byte[] table = Block("040904b0", new byte[0], 0, true,
            Text("CompanyName", "Radolyn Labs"), Text("FileDescription", "MoonGram"), Text("FileVersion", ver),
            Text("LegalCopyright", copyright), Text("ProductName", "MoonGram"), Text("ProductVersion", ver), Text("Comments", based));
        return Block("VS_VERSION_INFO", m.ToArray(), 52, false,
            Block("StringFileInfo", new byte[0], 0, true, table),
            Block("VarFileInfo", new byte[0], 0, true, Block("Translation", new byte[] { 9, 4, 0xB0, 4 }, 4, false)));
    }

    public static void Apply(string exe, string ico, string copyright)
    {
        var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe);
        byte[] f = File.ReadAllBytes(ico);
        int count = BitConverter.ToUInt16(f, 4);
        var group = new MemoryStream(); var w = new BinaryWriter(group);
        w.Write(f, 0, 6);
        IntPtr h = BeginUpdateResource(exe, false);
        Check(h != IntPtr.Zero);
        try
        {
            for (int i = 0; i < count; i++)
            {
                int e = 6 + 16 * i, size = BitConverter.ToInt32(f, e + 8);
                var image = new byte[size];
                Array.Copy(f, BitConverter.ToInt32(f, e + 12), image, 0, size);
                Check(UpdateResource(h, (IntPtr)3, (IntPtr)(i + 1), Lang, image, size));
                w.Write(f, e, 12); w.Write((ushort)(i + 1));
            }
            Check(UpdateNamed(h, (IntPtr)14, "IDI_ICON1", Lang, group.ToArray(), (int)group.Length));
            byte[] v = Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, "Modified " + DateTime.Now.ToString("yyyy-MM-dd") + ": name, icon and theme. Based on AyuGram Desktop, GPLv3.", copyright);
            Check(UpdateResource(h, (IntPtr)16, (IntPtr)1, Lang, v, v.Length));
        }
        catch { EndUpdateResource(h, true); throw; }
        Check(EndUpdateResource(h, false));
    }

    // Картинки, зашитые внутрь программы, лежат как есть: перед каждой её длина. Новая не должна быть длиннее старой.
    static bool Embedded(byte[] exe, int length, string sha256, byte[] image)
    {
        if (image.Length > length) throw new ArgumentException("Новая картинка больше старой: " + image.Length + " > " + length);
        byte a = (byte)(length >> 24), b = (byte)(length >> 16), c = (byte)(length >> 8), d = (byte)length;
        using (var sha = System.Security.Cryptography.SHA256.Create())
            for (int i = 0; i + 4 + length <= exe.Length; i++)
            {
                if (exe[i + 3] != d || exe[i + 2] != c || exe[i + 1] != b || exe[i] != a) continue;
                if (BitConverter.ToString(sha.ComputeHash(exe, i + 4, length)).Replace("-", "").ToLowerInvariant() != sha256) continue;
                for (int k = 0; k < length; k++) exe[i + 4 + k] = 32; // пробелы в хвосте не мешают ни SVG, ни картинкам
                Array.Copy(image, 0, exe, i + 4, image.Length);
                return true;
            }
        return false;
    }

    static byte[] Png(System.Drawing.Image big, int size)
    {
        using (var b = new System.Drawing.Bitmap(size, size))
        using (var m = new MemoryStream())
        {
            using (var g = System.Drawing.Graphics.FromImage(b))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(big, 0, 0, size, size);
            }
            b.Save(m, System.Drawing.Imaging.ImageFormat.Png);
            return m.ToArray();
        }
    }

    // Значок окна, панели задач и трея. Возвращает число заменённых картинок (ожидаются 3).
    public static int WindowIcon(string exe, string ico, int icoLength, string icoSha, int pngLength, string pngSha, string svg, int svgLength, string svgSha)
    {
        byte[] f = File.ReadAllBytes(ico), all = File.ReadAllBytes(exe);
        int last = 6 + 16 * (BitConverter.ToUInt16(f, 4) - 1);
        using (var big = System.Drawing.Image.FromStream(new MemoryStream(f, BitConverter.ToInt32(f, last + 12), BitConverter.ToInt32(f, last + 8))))
        {
            int[] sizes = { 16, 20, 24, 32, 48, 64, 128 };
            var body = new MemoryStream(); var head = new MemoryStream(); var w = new BinaryWriter(head);
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)sizes.Length);
            foreach (int s in sizes)
            {
                byte[] p = Png(big, s);
                w.Write((byte)s); w.Write((byte)s); w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)32);
                w.Write(p.Length); w.Write(6 + 16 * sizes.Length + (int)body.Length);
                body.Write(p, 0, p.Length);
            }
            body.WriteTo(head);
            byte[] room = Encoding.ASCII.GetBytes(Room.PadRight(300)); // место под новое имя, см. Rename
            head.Write(room, 0, room.Length);
            int side = 256; byte[] image = Png(big, side);
            while (image.Length > pngLength) image = Png(big, side -= 16);
            int done = (Embedded(all, icoLength, icoSha, head.ToArray()) ? 1 : 0) + (Embedded(all, pngLength, pngSha, image) ? 1 : 0)
                + (Embedded(all, svgLength, svgSha, File.ReadAllBytes(svg)) ? 1 : 0);
            if (done > 0) File.WriteAllBytes(exe, all);
            return done;
        }
    }

    static int Find(byte[] b, byte[] what, int from, int to)
    {
        for (int i = from; i <= to - what.Length; i++)
        {
            int k = 0;
            while (k < what.Length && b[i + k] == what[k]) k++;
            if (k == what.Length) return i;
        }
        return -1;
    }

    const string Room = "MOONGRAM-NAMES";

    // Имя в окне и в трее. Новый текст длиннее старого, поэтому он лежит в свободном хвосте значка,
    // а в каждом месте переписываются длина и адрес текста. Возвращает число мест (ожидаются 21).
    public static int Rename(string exe)
    {
        byte[] b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        // первая секция — код, вторая — константы, третья — данные
        int codeVa = BitConverter.ToInt32(b, table + 12), codeLen = BitConverter.ToInt32(b, table + 16), codeRaw = BitConverter.ToInt32(b, table + 20);
        int dataVa = BitConverter.ToInt32(b, table + 52), dataLen = BitConverter.ToInt32(b, table + 56), dataRaw = BitConverter.ToInt32(b, table + 60);
        int varVa = BitConverter.ToInt32(b, table + 92), varLen = BitConverter.ToInt32(b, table + 96), varRaw = BitConverter.ToInt32(b, table + 100);
        int free = Find(b, Encoding.ASCII.GetBytes(Room), dataRaw, dataRaw + dataLen);
        if (free < 0) return 0;
        free += free % 2;
        int done = 0;
        foreach (string old in new[] { "AyuGram", "AyuGram Desktop", "AyuGram Desktop v%1" })
        {
            string name = old.Replace("AyuGram", "MoonGram");
            byte[] wide = Encoding.Unicode.GetBytes(name + "\0"), narrow = Encoding.ASCII.GetBytes((name + "\0").PadRight(24));
            int wideAt = free, narrowAt = free + wide.Length;
            wide.CopyTo(b, wideAt); narrow.CopyTo(b, narrowAt);
            free = narrowAt + narrow.Length;

            // готовые строки Qt: счётчик -1, длина, запас, расстояние до текста (24), сам текст
            var head = new MemoryStream(); var w = new BinaryWriter(head);
            w.Write(-1); w.Write(old.Length); w.Write(0L); w.Write(24L); w.Write(Encoding.Unicode.GetBytes(old + "\0"));
            int h = Find(b, head.ToArray(), varRaw, varRaw + varLen);
            if (h >= 0)
            {
                BitConverter.GetBytes(name.Length).CopyTo(b, h + 4);
                BitConverter.GetBytes((long)(wideAt - dataRaw + dataVa) - (h - varRaw + varVa)).CopyTo(b, h + 16);
                done++;
            }

            int at = Find(b, Encoding.ASCII.GetBytes("\0" + old + "\0"), dataRaw, dataRaw + dataLen);
            if (at < 0) continue;
            int rva = at + 1 - dataRaw + dataVa, target = narrowAt - dataRaw + dataVa;
            for (int p = codeRaw + 16; p < codeRaw + codeLen - 16; p++)
            {
                if (BitConverter.ToInt32(b, p) + (p - codeRaw + codeVa) + 4 != rva || b[p - 3] != 0x48 || b[p - 2] != 0x8D) continue;
                int size = 0; // где записана длина: перед адресом или сразу после него
                if (b[p - 1] == 0x15 && b[p - 9] == 0x41 && b[p - 8] == 0xB8) size = p - 7;
                else if (b[p - 1] == 0x0D && b[p - 8] == 0xBA) size = p - 7;
                else if (b[p - 1] == 0x15 && b[p + 4] == 0x41 && b[p + 5] == 0xB8) size = p + 6;
                else if (b[p - 1] == 0x0D && b[p + 4] == 0xBA) size = p + 5;
                if (size != 0 && BitConverter.ToInt32(b, size) == old.Length) BitConverter.GetBytes(name.Length).CopyTo(b, size);
                else if (!old.EndsWith("%1")) continue; // строка версии идёт без длины, до нулевого символа
                BitConverter.GetBytes(target - (p - codeRaw + codeVa) - 4).CopyTo(b, p);
                done++;
            }
        }
        if (done > 0) File.WriteAllBytes(exe, b);
        return done;
    }

    // Надписи интерфейса. Английские лежат одним куском текста и таблицей смещений: длина куска сохраняется,
    // лишнее место занимают пробелы. Упоминания авторов, их чата и лицензии остаются как есть.
    // Возвращает число изменённых мест (ожидаются 22).
    public static int Texts(string exe)
    {
        byte[] b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        int codeVa = BitConverter.ToInt32(b, table + 12), codeLen = BitConverter.ToInt32(b, table + 16), codeRaw = BitConverter.ToInt32(b, table + 20);
        int dataVa = BitConverter.ToInt32(b, table + 52), dataLen = BitConverter.ToInt32(b, table + 56), dataRaw = BitConverter.ToInt32(b, table + 60);
        int varLen = BitConverter.ToInt32(b, table + 96), varRaw = BitConverter.ToInt32(b, table + 100);
        int done = 0;

        // 1. таблица языка: ищем пять соседних строк известной длины
        int mark = Find(b, Encoding.Unicode.GetBytes("AyuGram PreferencesDocumentationGeneralAppearanceChats"), dataRaw, dataRaw + dataLen);
        int[] sizes = { 19, 13, 7, 10, 5 };
        int row = -1;
        for (int i = varRaw; mark > 0 && i < varRaw + varLen - 24 && row < 0; i += 4)
        {
            int k = 0;
            while (k < 5 && BitConverter.ToInt32(b, i + 4 * k + 4) - BitConverter.ToInt32(b, i + 4 * k) == sizes[k]) k++;
            if (k == 5) row = i;
        }
        if (row > 0)
        {
            int blob = mark - 2 * BitConverter.ToInt32(b, row), from = row, to = row;
            string all = "";
            while (BitConverter.ToInt32(b, to + 4) >= BitConverter.ToInt32(b, to)) to += 4;
            int start = BitConverter.ToInt32(b, from), end = BitConverter.ToInt32(b, to);
            var offsets = new int[(to - from) / 4 + 1];
            var texts = new string[offsets.Length - 1];
            int grown = 0, spare = -1, changed = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                int x = BitConverter.ToInt32(b, from + 4 * i), y = BitConverter.ToInt32(b, from + 4 * i + 4);
                string old = Encoding.Unicode.GetString(b, blob + 2 * x, 2 * (y - x)), now = old;
                bool authors = old.Contains("Radolyn") || old.Contains("exteraGram") || old.Contains("official sources");
                if (!authors) now = old.Replace("AyuGram Desktop", "MoonGram").Replace("AyuGram", "MoonGram");
                if (now != old) changed++;
                if (old.StartsWith("Plugins are not supported by")) spare = i;
                grown += now.Length - old.Length;
                texts[i] = now;
            }
            if (grown <= 0 && spare >= 0)
            {
                texts[spare] += new string(' ', -grown);
                int at = start;
                for (int i = 0; i < texts.Length; i++) { offsets[i] = at; at += texts[i].Length; }
                offsets[texts.Length] = at;
                all = string.Concat(texts);
                if (at == end)
                {
                    Encoding.Unicode.GetBytes(all).CopyTo(b, blob + 2 * start);
                    for (int i = 0; i < offsets.Length; i++) BitConverter.GetBytes(offsets[i]).CopyTo(b, from + 4 * i);
                    done += changed;
                }
            }
        }

        // 2. окно после сбоя
        foreach (string old in new[] { "Could not start AyuGram Desktop!", "Last time AyuGram Desktop was not closed", "Last time AyuGram Desktop crashed", "VERSION OF AYUGRAM DESKTOP", "AyuGram Crash Report" })
            done += Wide(b, old, old.Replace("AyuGram Desktop", "MoonGram").Replace("AYUGRAM DESKTOP", "MOONGRAM").Replace("AyuGram", "MoonGram"), varRaw, varRaw + varLen);

        // 3. переводы: из папки modules\lang, а не с сайта AyuGram
        for (int i = 0; i < 2; i++)
            done += Wide(b, "https://cdn.jsdelivr.net/gh/AyuGram/Languages@l10n_main/values/langs/%1/Shared.json", "file:modules/lang/%1.json", varRaw, varRaw + varLen);

        // 4. ярлыки: программа красит значок своего закреплённого ярлыка, а не ярлыка AyuGram
        string pins = "/Microsoft/Internet Explorer/Quick Launch/User Pinned/TaskBar/";
        foreach (string old in new[] { pins + "AyuGram Desktop.lnk", pins + "AyuGram.lnk", "\\AyuGram.lnk", "This message is not supported by this version of AyuGram Desktop. Please update the application." })
        {
            int at = Find(b, Encoding.ASCII.GetBytes("\0" + old + "\0"), dataRaw, dataRaw + dataLen) + 1;
            if (at == 0 || b[at + old.Length + 1] != 0) continue;
            int rva = at - dataRaw + dataVa;
            Encoding.ASCII.GetBytes(old.Replace("AyuGram", "MoonGram")).CopyTo(b, at);
            for (int p = codeRaw + 16; p < codeRaw + codeLen - 16; p++)
                if (b[p - 2] == 0x8D && b[p - 1] == 0x15 && b[p - 9] == 0x41 && b[p - 8] == 0xB8 && BitConverter.ToInt32(b, p - 7) == old.Length
                    && BitConverter.ToInt32(b, p) + (p - codeRaw + codeVa) + 4 == rva) BitConverter.GetBytes(old.Length + 1).CopyTo(b, p - 7);
            done++;
        }
        if (done > 0) File.WriteAllBytes(exe, b);
        return done;
    }

    // Готовая строка Qt: перед текстом 24 байта заголовка, длина — в байтах 4..7
    static int Wide(byte[] b, string old, string now, int from, int to)
    {
        int at = Find(b, Encoding.Unicode.GetBytes(old), from, to);
        if (at < 0) return 0;
        int head = at;
        while (BitConverter.ToInt16(b, head - 2) != 0) head -= 2;
        int size = BitConverter.ToInt32(b, head - 20);
        if (BitConverter.ToInt32(b, head - 24) != -1 || BitConverter.ToInt64(b, head - 8) != 24 || size < old.Length || size > 400) return 0;
        string text = Encoding.Unicode.GetString(b, head, 2 * size).Replace(old, now);
        if (text.Length > size && BitConverter.ToInt32(b, head + 2 * size) != 0) return 0;
        byte[] raw = Encoding.Unicode.GetBytes((text + "\0").PadRight(size + 1, '\0'));
        raw.CopyTo(b, head);
        BitConverter.GetBytes(text.Length).CopyTo(b, head - 20);
        return 1;
    }

    // Страница настроек: имя с версией вверху и раздел Links внизу. Возвращает 2, если удалось и то и другое.
    public static int Page(string exe)
    {
        byte[] b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        int codeVa = BitConverter.ToInt32(b, table + 12), codeLen = BitConverter.ToInt32(b, table + 16), codeRaw = BitConverter.ToInt32(b, table + 20);
        int dataVa = BitConverter.ToInt32(b, table + 52), dataLen = BitConverter.ToInt32(b, table + 56), dataRaw = BitConverter.ToInt32(b, table + 60);
        int funcLen = BitConverter.ToInt32(b, table + 136), funcRaw = BitConverter.ToInt32(b, table + 140); // четвёртая секция — список функций
        const string old = "AyuGram Desktop v";
        int done = 0;
        int title = Find(b, Encoding.ASCII.GetBytes("\0" + old + "\0\0"), dataRaw, dataRaw + dataLen) + 1;
        int link = Find(b, Encoding.ASCII.GetBytes("\0@ayugram\0"), dataRaw, dataRaw + dataLen) + 1;
        for (int p = codeRaw + 16; p < codeRaw + codeLen - 16; p++)
        {
            if (b[p - 3] != 0x48 || b[p - 2] != 0x8D) continue;
            int va = p - codeRaw + codeVa, to = BitConverter.ToInt32(b, p) + va + 4 - dataVa + dataRaw;
            if (title > 0 && to == title && b[p - 8] == 0xBA && BitConverter.ToInt32(b, p - 7) == old.Length)
            {
                byte[] now = Encoding.ASCII.GetBytes("MoonGram Desktop v");
                now.CopyTo(b, title);
                BitConverter.GetBytes(now.Length).CopyTo(b, p - 7);
                title = 0;
                done++;
            }
            else if (link > 0 && to == link)
            {
                // функция, которая строит раздел, вызывается последней, прямым переходом; она сразу возвращается
                for (int i = funcRaw; i < funcRaw + funcLen; i += 12)
                {
                    int start = BitConverter.ToInt32(b, i), end = BitConverter.ToInt32(b, i + 4);
                    if (va < start || va >= end) continue;
                    int jumps = 0;
                    for (int q = codeRaw + 1; q < codeRaw + codeLen - 4; q++)
                        if ((b[q - 1] == 0xE9 || b[q - 1] == 0xE8) && BitConverter.ToInt32(b, q) + (q - codeRaw + codeVa) + 4 == start) jumps += b[q - 1] == 0xE9 ? 1 : 100;
                    if (jumps == 1) { b[start - codeVa + codeRaw] = 0xC3; done++; }
                    break;
                }
                link = 0;
            }
        }
        if (done > 0) File.WriteAllBytes(exe, b);
        return done;
    }

    static bool Same(byte[] b, int at, params int[] want)
    {
        for (int i = 0; i < want.Length; i++) if (want[i] >= 0 && b[at + i] != want[i]) return false;
        return true;
    }

    // Нижняя строка меню «Version … – About»: убирает тире и ссылку About, ссылка на версию остаётся.
    public static bool HideAbout(string exe)
    {
        byte[] b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        int codeLen = BitConverter.ToInt32(b, table + 16), codeRaw = BitConverter.ToInt32(b, table + 20), found = -1;
        for (int p = codeRaw + 64; p < codeRaw + codeLen - 512; p++)
        {
            // три вызова подряд добавляют к тексту пробел, тире и пробел
            if (b[p] != 0xBA || !Same(b, p, 0xBA, 0x13, 0x20, 0, 0, 0x48, 0x8B, 0xCF, 0xE8, -1, -1, -1, -1, 0x41, 0x0F, 0xB7, 0xD5, 0x48, 0x8B, 0xCF, 0xE8)) continue;
            if (b[p - 5] != 0xE8 || found >= 0) return false;
            found = p;
        }
        if (found < 0) return false;
        int join = found + 0x58, link = found + 0x172;
        // mov rdx,rax; mov rcx,rdi; call «дописать About»; дальше mov r8,rsi; mov rdx,rax
        if (!Same(b, join - 6, 0x48, 0x8B, 0xD0, 0x48, 0x8B, 0xCF, 0xE8, -1, -1, -1, -1, 0x90, 0x4C, 0x8B, 0xC6, 0x48, 0x8B, 0xD0)) return false;
        // mov edx,2; lea r8,[...]; mov rcx,rdi; call «назначить ссылку 2»
        if (!Same(b, link - 13, 0xBA, 2, 0, 0, 0, 0x4C, 0x8D, 0x44, 0x24, 0x78, 0x48, 0x8B, 0xCF, 0xE8)) return false;
        foreach (int at in new[] { found - 5, found + 8, found + 20, link }) for (int i = 0; i < 5; i++) b[at + i] = 0x90;
        new byte[] { 0x48, 0x8B, 0xC7, 0x66, 0x90 }.CopyTo(b, join); // mov rax,rdi: результатом остаётся строка с версией
        File.WriteAllBytes(exe, b);
        return true;
    }

    // Имя и версия внизу меню становятся просто текстом: за ними не остаётся ссылки, нажать не на что.
    public static bool PlainFooter(string exe)
    {
        byte[] b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
        int codeLen = BitConverter.ToInt32(b, table + 16), codeRaw = BitConverter.ToInt32(b, table + 20), found = -1;
        for (int p = codeRaw + 512; p < codeRaw + codeLen - 512; p++)
        {
            if (b[p] != 0xBA || !Same(b, p, 0xBA, 0x13, 0x20, 0, 0, 0x48, 0x8B, 0xCF, -1, -1, -1, -1, -1, 0x41, 0x0F, 0xB7, 0xD5, 0x48, 0x8B, 0xCF)) continue;
            if (found >= 0) return false;
            found = p;
        }
        if (found < 0) return false;
        int name = found - 0x11E, make = found - 0x10B, version = found - 0x1A, link = found + 0x114;
        // nop; mov r9,rdi (адрес сайта); mov r8,rax; lea rdx; lea rcx; call «текст с адресом»
        if (!Same(b, name, 0x90, 0x4C, 0x8B, 0xCF, 0x4C, 0x8B, 0xC0, 0x48, 0x8D, 0x54, 0x24, 0x58, 0x48, 0x8D, 0x0D, -1, -1, -1, -1, 0xE8)) return false;
        // mov r9d,1; ...; call «текст со ссылкой номер 1»
        if (!Same(b, version - 23, 0x41, 0xB9, 1, 0, 0, 0, 0x4C, 0x8B, 0xC0) || b[version] != 0xE8) return false;
        // mov edx,1; lea r8,[...]; mov rcx,rdi; call «назначить ссылку 1»
        if (!Same(b, link - 13, 0xBA, 1, 0, 0, 0, 0x4C, 0x8D, 0x44, 0x24, 0x78, 0x48, 0x8B, 0xCF, 0xE8)) return false;
        // имя собирается так же, как версия: со ссылкой номер 1, которую никто не назначает
        new byte[] { 0x6A, 0x01, 0x41, 0x59 }.CopyTo(b, name); // push 1; pop r9
        BitConverter.GetBytes(BitConverter.ToInt32(b, version + 1) + version - make).CopyTo(b, make + 1);
        for (int i = 0; i < 5; i++) b[link + i] = 0x90;
        File.WriteAllBytes(exe, b);
        return true;
    }

    static byte[] Hex(string s)
    {
        s = s.Replace(" ", "");
        var r = new byte[s.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(s.Substring(2 * i, 2), 16);
        return r;
    }

    // Месяц и имя слева в верхней полоске окна. Адреса только для AyuGram 7.2.9, перед заменой всё сверяется.
    // Код лежит на месте отключённого раздела Links, картинка — на месте неиспользуемой logo_256.png.
    public static bool Header(string exe, string png)
    {
        const int Links = 0x3299430, LinksJump = 0x3299E41, Paint = 0x4405E40, Close = 0x4405EC1;
        const int Destroy = 0x5DEAD50, Load = 0x5DDE980, Draw = 0x5DED980, Memory = 0xF1BD400;
        const int Picture = 123021569, PictureSize = 9976;
        Func<int, int> at = rva => rva - 0x1000 + 0x400;
        byte[] b = File.ReadAllBytes(exe), image = File.ReadAllBytes(png);
        byte[] start = Hex("8BC4 48895810 48897018 48897820 55 4156 4157 488DA868FEFFFF 4881EC80020000 0F2970D8");
        for (int i = 0; i < start.Length; i++) if (b[at(Links) + 1 + i] != start[i]) return false;
        if (b[at(LinksJump)] != 0xE9 || BitConverter.ToInt32(b, at(LinksJump) + 1) + LinksJump + 5 != Links) return false;
        if (b[at(Close)] != 0xE8 || BitConverter.ToInt32(b, at(Close) + 1) + Close + 5 != Destroy) return false;
        if (!Same(b, at(Paint), 0x48, 0x89, 0x5C, 0x24, 0x20, 0x55, 0x56, 0x57, 0x48, 0x83, 0xEC, 0x20, 0x48, 0x8B, 0xF2, 0x48, 0x8B, 0xF9)) return false;
        if (!Same(b, at(Load), 0x48) && !Same(b, at(Load), 0x40)) return false;
        if (!Same(b, at(Draw), 0x48, 0x89, 0x5C, 0x24, 0x10, 0x48, 0x89, 0x74, 0x24, 0x18, 0x48, 0x89, 0x7C, 0x24, 0x20, 0x55, 0x41, 0x56)) return false;
        if (!Same(b, Picture - 4, 0, 0, 0x26, 0xF8, 0x89, 0x50, 0x4E, 0x47) || image.Length > PictureSize) return false;

        var code = new List<byte>();
        const int text = Links + 0x200, table = Links + 0x280;
        Action<string> put = s => code.AddRange(Hex(s));
        Action<string, int> far = (s, target) => { put(s); code.AddRange(BitConverter.GetBytes(target - (Links + code.Count + 4))); };
        code.Add(0x48); code.AddRange(start);                  // начало прежней функции: сохраняет регистры
        put("488BD9");                                        // rbx = QPainter
        far("4C8D35", Memory);                                // r14 = память: признак и QImage
        put("41833E00 7520 41C70601000000");                  // картинка загружается один раз
        far("488D05", text); put("4889442430 498D4E08 488D542430 4533C0"); far("E8", Load);
        code[0x26 + 3 + 7 + 5] = (byte)(code.Count - (0x26 + 3 + 7 + 6));
        put("488B4728 448B7820 442B7818 41FFC7");             // r15d = высота полоски
        far("488D35", table);                                 // строка картинки по высоте
        put("443B3E 7D06 4883C610 EBF5");
        put("418BC7 2B460C D1F8 F20F2AC0 F20F2A4E04 F20F2A5608 F20F2A5E0C 0F57E4");
        put("F20F11642440 F20F11442448 F20F11542450 F20F115C2458"); // куда
        put("F20F11642460 F20F114C2468 F20F11542470 F20F115C2478"); // откуда
        put("488BCB 488D542440 4D8D4608 4C8D4C2460 C744242000000000"); far("E8", Draw);
        put("488BCB"); far("E8", Destroy);
        put("4C8D9C2480020000 498B5B28 498B7330 498B7B38 410F2873F0 498BE3 415F 415E 5D C3");
        if (code.Count > text - Links) return false;
        code.CopyTo(b, at(Links));

        const string path = ":/gui/art/logo_256.png";
        var data = new MemoryStream(); var w = new BinaryWriter(data);
        w.Write(-1); w.Write(path.Length); w.Write(0L); w.Write(24L); w.Write(Encoding.Unicode.GetBytes(path + "\0"));
        data.ToArray().CopyTo(b, at(text));
        data = new MemoryStream(); w = new BinaryWriter(data);
        int[] rows = { 48, 220, 36, 165, 30, 137, 24, 110 };
        for (int i = 0, y = 0; i < rows.Length; y += rows[i], i += 2) { w.Write(i == rows.Length - 2 ? int.MinValue : rows[i]); w.Write(y); w.Write(rows[i + 1]); w.Write(rows[i]); }
        data.ToArray().CopyTo(b, at(table));

        b[at(LinksJump)] = 0xC3; // раздел Links по-прежнему не строится
        BitConverter.GetBytes(Links - Close - 5).CopyTo(b, at(Close) + 1);
        for (int i = 0; i < PictureSize; i++) b[Picture + i] = i < image.Length ? image[i] : (byte)32;
        File.WriteAllBytes(exe, b);
        return true;
    }

    // Делает тему MoonGram встроенной ночной темой и включает её с первого запуска.
    // Файл темы кладётся в ресурсы программы, а запись night.tdesktop-theme указывает на него.
    // Вызывать последним: другие правки ресурсов могут сдвинуть файл. Адреса только для AyuGram 7.2.9.
    public static bool BuiltInTheme(string exe, string theme)
    {
        const int Node = 123740432, Data = 122675584, DataRva = Data + 0x1200, Old = 52220, Dark = 0x2AB7D0D;
        int dark = Dark - 0x1000 + 0x400;
        byte[] b = File.ReadAllBytes(exe), file = File.ReadAllBytes(theme);
        if (!Same(b, Node + 4, 0, 0) || !Same(b, Node + 10, 0, 0, Old >> 8, Old & 255)) return false;
        if (!Same(b, Data + Old, 0, 0, 0x23, 0x1D, 0x50, 0x4B, 3, 4)) return false;
        if (!Same(b, dark - 4, 0x39, 0x5C, 0x24, 0x68, 0x0F, 0x94, 0xC0, 0x88, 0x07)) return false;

        var data = new byte[file.Length + 20]; // метка, длина, архив темы
        byte[] mark = Encoding.ASCII.GetBytes("MOONGRAM-THEME-1");
        mark.CopyTo(data, 0);
        for (int i = 0; i < 4; i++) data[16 + i] = (byte)(file.Length >> (24 - 8 * i));
        file.CopyTo(data, 20);
        IntPtr h = BeginUpdateResource(exe, false);
        Check(h != IntPtr.Zero);
        bool ok = UpdateNamed(h, (IntPtr)10, "MOONTHEME", 0, data, data.Length);
        if (!ok) { EndUpdateResource(h, true); return false; }
        Check(EndUpdateResource(h, false));

        b = File.ReadAllBytes(exe);
        int pe = BitConverter.ToInt32(b, 60), table = pe + 24 + BitConverter.ToUInt16(b, pe + 20), rva = 0;
        for (int i = 0; i < BitConverter.ToUInt16(b, pe + 6); i++)
        {
            int s = table + 40 * i, va = BitConverter.ToInt32(b, s + 12), size = BitConverter.ToInt32(b, s + 16), raw = BitConverter.ToInt32(b, s + 20);
            if (Encoding.ASCII.GetString(b, s, 5) != ".rsrc") continue;
            int at = Find(b, mark, raw, raw + size);
            if (at > 0) rva = at - raw + va + 16;
        }
        if (rva == 0) return false;
        int offset = rva - DataRva;
        for (int i = 0; i < 4; i++) b[Node + 10 + i] = (byte)(offset >> (24 - 8 * i));
        b[dark] = 0xB0; b[dark + 1] = 1; b[dark + 2] = 0x90; // «Windows в тёмном режиме» — всегда да
        File.WriteAllBytes(exe, b);
        return true;
    }

    // У часов всегда цветной кружок с месяцем, а не белый самолётик: функция «тёмная ли панель задач» отвечает «неизвестно».
    // Настройка одноцветного значка при этом сама пропадает. Адрес только для AyuGram 7.2.9.
    public static bool ColorTray(string exe)
    {
        const int at = 0x2ABE860 - 0x1000 + 0x400;
        byte[] b = File.ReadAllBytes(exe), old = Hex("48895C2408 57 4883EC40 488BF9 8B157DD36B0C"), now = Hex("C6410100 488BC1 C3");
        for (int i = 0; i < old.Length; i++) if (b[at + i] != old[i]) return false;
        now.CopyTo(b, at);
        File.WriteAllBytes(exe, b);
        return true;
    }

    // Начальные настройки: без значков Premium у имён, похожих каналов и стикера-приветствия.
    // Действует, пока нет файла ayu_settings.json; потом всё можно включить обратно в настройках. Адреса только для AyuGram 7.2.9.
    public static bool QuietDefaults(string exe)
    {
        int[] at = { 0x4D3804, 0x4D2DE4, 0x4D392D };
        string[] old = { "C687100C000000", "4488B780020000", "C687600D000000" }, now = { "C687100C000001", "C6878002000001", "C687600D000001" };
        byte[] b = File.ReadAllBytes(exe);
        for (int i = 0; i < at.Length; i++)
        {
            byte[] was = Hex(old[i]);
            for (int k = 0; k < was.Length; k++) if (b[at[i] - 0xC00 + k] != was[k]) return false;
        }
        for (int i = 0; i < at.Length; i++) Hex(now[i]).CopyTo(b, at[i] - 0xC00);
        File.WriteAllBytes(exe, b);
        return true;
    }
}