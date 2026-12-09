using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

namespace Kraplia
{
    /// Невеликий генератор QR-кодів (байтовий режим, рівень корекції M, версії 1–10) —
    /// вистачає для адреси на зразок http://192.168.1.20:8765/abcdef.
    static class QrCode
    {
        static readonly int[] EccPerBlock = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        static readonly int[] NumBlocks = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };

        public static Bitmap Render(string text)
        {
            bool[,] m = Encode(Encoding.UTF8.GetBytes(text));
            if (m == null) return null;
            int n = m.GetLength(0);
            var b = new Bitmap(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    b.SetPixel(x, y, m[y, x] ? Color.Black : Color.White);
            return b;
        }

        static int RawModules(int ver)
        {
            int r = (16 * ver + 128) * ver + 64;
            if (ver >= 2)
            {
                int na = ver / 7 + 2;
                r -= (25 * na - 10) * na - 55;
                if (ver >= 7) r -= 36;
            }
            return r;
        }

        static int DataCodewords(int ver) { return RawModules(ver) / 8 - EccPerBlock[ver] * NumBlocks[ver]; }

        public static bool[,] Encode(byte[] data)
        {
            int ver = 1;
            for (; ver <= 10; ver++)
            {
                int bits = 4 + (ver < 10 ? 8 : 16) + data.Length * 8;
                if (bits <= DataCodewords(ver) * 8) break;
            }
            if (ver > 10) return null;

            // біти даних
            var bb = new List<bool>();
            Action<int, int> put = (val, len) => { for (int i = len - 1; i >= 0; i--) bb.Add(((val >> i) & 1) != 0); };
            put(4, 4);
            put(data.Length, ver < 10 ? 8 : 16);
            foreach (var x in data) put(x, 8);
            int cap = DataCodewords(ver) * 8;
            put(0, Math.Min(4, cap - bb.Count));
            put(0, (8 - bb.Count % 8) % 8);
            for (int pad = 0xEC; bb.Count < cap; pad ^= 0xEC ^ 0x11) put(pad, 8);
            var dat = new byte[bb.Count / 8];
            for (int i = 0; i < bb.Count; i++) if (bb[i]) dat[i >> 3] |= (byte)(1 << (7 - (i & 7)));

            byte[] all = AddEcc(dat, ver);

            int size = ver * 4 + 17;
            var mod = new bool[size, size];
            var fn = new bool[size, size];
            Action<int, int, bool> set = (x, y, dark) => { mod[y, x] = dark; fn[y, x] = true; };

            for (int i = 0; i < size; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
            foreach (var c in new[] { new[] { 3, 3 }, new[] { size - 4, 3 }, new[] { 3, size - 4 } })
                for (int dy = -4; dy <= 4; dy++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int d = Math.Max(Math.Abs(dx), Math.Abs(dy)), xx = c[0] + dx, yy = c[1] + dy;
                        if (xx >= 0 && xx < size && yy >= 0 && yy < size) set(xx, yy, d != 2 && d != 4);
                    }
            var al = AlignPos(ver, size);
            for (int i = 0; i < al.Count; i++)
                for (int j = 0; j < al.Count; j++)
                {
                    if ((i == 0 && j == 0) || (i == 0 && j == al.Count - 1) || (i == al.Count - 1 && j == 0)) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            set(al[i] + dx, al[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
            Format(set, size, 0);
            if (ver >= 7)
            {
                int rem = ver;
                for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
                int bits = ver << 12 | rem;
                for (int i = 0; i < 18; i++)
                {
                    bool bit = ((bits >> i) & 1) != 0;
                    int a = size - 11 + i % 3, b = i / 3;
                    set(a, b, bit); set(b, a, bit);
                }
            }

            // кодові слова змійкою
            int k = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool up = ((right + 1) & 2) == 0;
                        int y = up ? size - 1 - vert : vert;
                        if (!fn[y, x] && k < all.Length * 8)
                        {
                            mod[y, x] = ((all[k >> 3] >> (7 - (k & 7))) & 1) != 0;
                            k++;
                        }
                    }
            }

            // найкраща маска
            int best = 0, bestP = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                ApplyMask(mod, fn, size, mask);
                Format(set, size, mask);
                int p = Penalty(mod, size);
                if (p < bestP) { bestP = p; best = mask; }
                ApplyMask(mod, fn, size, mask);
            }
            ApplyMask(mod, fn, size, best);
            Format(set, size, best);
            return mod;
        }

        static List<int> AlignPos(int ver, int size)
        {
            var r = new List<int>();
            if (ver == 1) return r;
            int na = ver / 7 + 2;
            int step = (ver * 4 + na * 2 + 1) / (na * 2 - 2) * 2;
            r.Add(6);
            for (int pos = size - 7; r.Count < na; pos -= step) r.Insert(1, pos);
            return r;
        }

        static void Format(Action<int, int, bool> set, int size, int mask)
        {
            int data = 0 << 3 | mask;  // рівень M = 00
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            int bits = (data << 10 | rem) ^ 0x5412;
            Func<int, bool> bit = i => ((bits >> i) & 1) != 0;
            for (int i = 0; i <= 5; i++) set(8, i, bit(i));
            set(8, 7, bit(6)); set(8, 8, bit(7)); set(7, 8, bit(8));
            for (int i = 9; i < 15; i++) set(14 - i, 8, bit(i));
            for (int i = 0; i < 8; i++) set(size - 1 - i, 8, bit(i));
            for (int i = 8; i < 15; i++) set(8, size - 15 + i, bit(i));
            set(8, size - 8, true);
        }

        static void ApplyMask(bool[,] mod, bool[,] fn, int size, int mask)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (fn[y, x]) continue;
                    bool inv;
                    switch (mask)
                    {
                        case 0: inv = (x + y) % 2 == 0; break;
                        case 1: inv = y % 2 == 0; break;
                        case 2: inv = x % 3 == 0; break;
                        case 3: inv = (x + y) % 3 == 0; break;
                        case 4: inv = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: inv = x * y % 2 + x * y % 3 == 0; break;
                        case 6: inv = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: inv = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (inv) mod[y, x] = !mod[y, x];
                }
        }

        static int Penalty(bool[,] m, int size)
        {
            int p = 0, dark = 0;
            for (int y = 0; y < size; y++)
            {
                int runX = 1, runY = 1;
                for (int x = 0; x < size; x++)
                {
                    if (m[y, x]) dark++;
                    if (x > 0)
                    {
                        if (m[y, x] == m[y, x - 1]) { runX++; if (runX == 5) p += 3; else if (runX > 5) p++; } else runX = 1;
                        if (m[x, y] == m[x - 1, y]) { runY++; if (runY == 5) p += 3; else if (runY > 5) p++; } else runY = 1;
                    }
                    if (x > 0 && y > 0 && m[y, x] == m[y, x - 1] && m[y, x] == m[y - 1, x] && m[y, x] == m[y - 1, x - 1]) p += 3;
                }
            }
            int total = size * size;
            int kk = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
            return p + Math.Max(0, kk) * 10;
        }

        static byte[] AddEcc(byte[] data, int ver)
        {
            int nb = NumBlocks[ver], ecc = EccPerBlock[ver];
            int raw = RawModules(ver) / 8;
            int nShort = nb - raw % nb, shortLen = raw / nb;
            byte[] div = RsDivisor(ecc);
            var blocks = new List<byte[]>();
            for (int i = 0, k = 0; i < nb; i++)
            {
                int datLen = shortLen - ecc + (i < nShort ? 0 : 1);
                var dat = new byte[datLen];
                Array.Copy(data, k, dat, 0, datLen);
                k += datLen;
                byte[] e = RsRemainder(dat, div);
                var block = new byte[shortLen + 1];
                Array.Copy(dat, block, datLen);
                Array.Copy(e, 0, block, block.Length - ecc, ecc);
                blocks.Add(block);
            }
            var res = new List<byte>();
            for (int i = 0; i < blocks[0].Length; i++)
                for (int j = 0; j < blocks.Count; j++)
                    if (i != shortLen - ecc || j >= nShort) res.Add(blocks[j][i]);
            return res.ToArray();
        }

        static byte[] RsDivisor(int degree)
        {
            var r = new byte[degree];
            r[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    r[j] = Mul(r[j], root);
                    if (j + 1 < degree) r[j] ^= r[j + 1];
                }
                root = Mul(root, 2);
            }
            return r;
        }

        static byte[] RsRemainder(byte[] data, byte[] div)
        {
            var r = new byte[div.Length];
            foreach (byte b in data)
            {
                int f = b ^ r[0];
                Array.Copy(r, 1, r, 0, r.Length - 1);
                r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= Mul(div[i], f);
            }
            return r;
        }

        static byte Mul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }
    }
}
