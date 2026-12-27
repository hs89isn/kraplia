using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────── рядок спокою: три місця, очі-персонажі, підсвітка, місце на екрані ─────────────
    partial class Island
    {
        // ───────── місце на екрані ─────────
        static readonly string[] PosNames = { "Вгорі по центру", "Вгорі ліворуч", "Вгорі праворуч", "Внизу по центру", "Внизу ліворуч", "Внизу праворуч" };
        int PosNow { get { int p = gameMode && S.GamePos > 0 ? S.GamePos - 1 : S.Position; return p < 0 || p > 5 ? 0 : p; } }
        bool AtBottom { get { return PosNow >= 3; } }
        bool NotchOn { get { return S.Notch && !AtBottom; } }
        float oy = 10;                       // де верх острова у вікні
        float OY { get { return oy; } }

        /// Куди поставити вікно w×h, щоб острів опинився у вибраному місці.
        void Place(int w, int h)
        {
            var scr = gameMode ? Screen.PrimaryScreen.Bounds : Screen.PrimaryScreen.WorkingArea;
            var full = Screen.PrimaryScreen.Bounds;
            int col = PosNow % 3;
            float side = (w - cw * scale) / 2, gap = 12 * scale;
            float x = full.Left + (full.Width - w) / 2;
            if (col == 1) x = scr.Left + gap - side + (dlT > 0.02f ? (DlBubbleW() + 12) * PS * Clamp01(dlT) * scale : 0);
            else if (col == 2) x = scr.Right - gap - w + side - (bubbleT > 0.02f ? 98 * PS * Clamp01(bubbleT) * scale : 0);
            winX = (int)x;
            winY = AtBottom ? scr.Bottom - h : full.Top;
        }

        // ───────── що показувати ─────────
        const int SL_EYEWX = 0, SL_EYES = 1, SL_WX = 2, SL_CLOCK = 3, SL_CLOCKS = 4, SL_DATE = 5, SL_CPU = 6, SL_RAM = 7, SL_GPU = 8, SL_NET = 9,
                  SL_PING = 10, SL_BAT = 11, SL_TASKS = 12, SL_SCREEN = 13, SL_WATER = 14, SL_ROT = 15, SL_TEXT = 16, SL_NONE = 17;
        static readonly string[] SlotNames = { "Очі й погода", "Очі", "Погода", "Годинник", "Годинник із секундами", "Дата", "Процесор", "Пам'ять", "Відеокарта",
            "Мережа", "Пінг", "Батарея", "Завдання", "Екранний час", "Вода", "По черзі", "Свій напис", "Порожньо" };
        static readonly int[] Rotation = { SL_DATE, SL_WX, SL_CPU, SL_RAM, SL_NET };
        static readonly int[] RotateSecs = { 3, 6, 10, 15 };

        int RealSlot(int it)
        {
            if (it != SL_ROT) return it;
            int sec = RotateSecs[Math.Max(0, Math.Min(3, S.RotateEvery))];
            return Rotation[(int)(DateTime.Now.TimeOfDay.TotalSeconds / sec) % Rotation.Length];
        }

        bool SlotUses(int it)
        {
            foreach (int s in new[] { S.SlotL, S.SlotC, S.SlotR })
                if (s == it || (s == SL_ROT && Array.IndexOf(Rotation, it) >= 0)) return true;
            return false;
        }

        bool EyesShown { get { return SlotUses(SL_EYES) || (SlotUses(SL_EYEWX) && S.Eyes); } }

        /// Напис для місця; null — це місце малюється інакше або порожнє.
        string SlotText(int it, out string glyph, out Color c)
        {
            glyph = null; c = T.Fg;
            switch (it)
            {
                case SL_CLOCK: return TimeStr();
                case SL_CLOCKS: return DateTime.Now.ToString("HH:mm:ss");
                case SL_DATE: c = T.Sub; glyph = "\uE787"; return WeatherService.Cap(DateTime.Now.ToString("ddd, d MMM", L.Culture)).TrimEnd('.');
                case SL_CPU: c = Green; glyph = "\uE950"; return (int)sys.Cpu + "%";
                case SL_RAM: c = Blue; glyph = "\uE964"; return (int)sys.Ram + "%";
                case SL_GPU: c = Purple; glyph = "\uE7F4"; return gpu.Value >= 0 ? (int)gpu.Value + "%" : "—";
                case SL_NET: c = Color.FromArgb(255, 100, 210, 255); glyph = "\uE74B"; return SysInfo.Speed(sys.NetDown);
                case SL_PING: c = sens.Ping > 120 ? Orange : Green; glyph = "\uE701"; return sens.Ping >= 0 ? sens.Ping + " " + L.T("мс") : "—";
                case SL_BAT:
                    var ps = SystemInformation.PowerStatus;
                    c = ps.BatteryLifePercent < 0.2f ? Red : Green; glyph = "\uE83F";
                    return ps.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery ? L.T("мережа") : (int)Math.Round(ps.BatteryLifePercent * 100) + "%";
                case SL_TASKS: int n = 0; foreach (var t in Todos) if (!t.Done && t.Kind == 'T') n++; c = Orange; glyph = "\uE73A"; return n + "";
                case SL_SCREEN: c = Purple; glyph = "\uE823"; return Dur(screen.Total(DateTime.Now));
                case SL_WATER: c = Blue; glyph = "\uEB42"; return Water + " " + L.T("мл");
                case SL_TEXT: return S.SlotOwn;
            }
            return null;
        }

        Font SlotFont(int it) { return it == SL_CLOCK || it == SL_CLOCKS ? fPillTime : it == SL_DATE ? fXS : fS; }

        float SlotWidth(int raw)
        {
            int it = RealSlot(raw);
            if (it == SL_NONE) return 0;
            if (it <= SL_WX)
            {
                float w = it == SL_EYES || (it == SL_EYEWX && S.Eyes) ? 28 : 0;
                if ((it == SL_WX || (it == SL_EYEWX && S.WeatherInPill)) && weather.Data != null) w += (w > 0 ? 6 : 0) + 20 + Measure(Deg(weather.Data.Temp), fS);
                return w;
            }
            string gl; Color c;
            string s = SlotText(it, out gl, out c);
            return string.IsNullOrEmpty(s) ? 0 : Math.Min(150, Measure(s, SlotFont(it)) + 2) + (gl != null && S.SlotIcons ? 17 : 0);
        }

        /// align: 0 — від x управо, 1 — по центру x, 2 — від x уліво.
        void DrawSlot(Graphics g, int raw, float x, int align)
        {
            const float cy = PILL_H / 2;
            int it = RealSlot(raw);
            float w = SlotWidth(raw);
            if (w <= 0) return;
            if (align == 1) x -= w / 2; else if (align == 2) x -= w;
            if (it <= SL_WX)
            {
                if (it == SL_EYES || (it == SL_EYEWX && S.Eyes)) { Eyes(g, x, cy); x += 34; }
                var wd = weather.Data;
                if ((it == SL_WX || (it == SL_EYEWX && S.WeatherInPill)) && wd != null)
                {
                    DrawWx(g, wd.Code, wd.IsDay, x, cy - 9, 18);
                    Txt(g, Deg(wd.Temp), fS, T.Fg, new RectangleF(x + 19, 0, 40, PILL_H), 0);
                }
                return;
            }
            string gl; Color c;
            string s = SlotText(it, out gl, out c);
            if (!S.SlotColor && it != SL_DATE) c = T.Fg;
            if (gl != null && S.SlotIcons) { Glyph(g, gl, 12, c, x + 7, cy); x += 17; w -= 17; }
            Txt(g, s, SlotFont(it), c, new RectangleF(x, 0, w + 6, PILL_H), 0);
        }

        // ───────── очі-персонажі ─────────
        class EyeLook
        {
            public string Name; public int Shape, Pupil, Top; public bool Cheeks; public Color White, Dark, TopC;
            public EyeLook(string name, int shape, int pupil, int top, bool cheeks, string white, string dark, string topc)
            { Name = name; Shape = shape; Pupil = pupil; Top = top; Cheeks = cheeks; White = Theme.Hex(white); Dark = Theme.Hex(dark); TopC = Theme.Hex(topc); }
        }

        static readonly EyeLook[] EyeLooks =
        {
            new EyeLook("Класика", 0, 0, 0, false, "#FFFFFF", "#141418", "#FFFFFF"),
            new EyeLook("Кіт", 1, 1, 1, false, "#FFD84D", "#141418", "#B9A2FF"),
            new EyeLook("Зайчик", 1, 0, 2, true, "#E8F6FF", "#2B4A6B", "#FFB3CF"),
            new EyeLook("Жабка", 1, 1, 0, true, "#B9F27C", "#1E3A12", "#7BD84A"),
            new EyeLook("Робот", 2, 2, 3, false, "#7FE3FF", "#0B3A4A", "#7FE3FF"),
            new EyeLook("Сплюх", 3, 0, 4, false, "#C9D4FF", "#2A2F55", "#FFE08A"),
            new EyeLook("Лисичка", 1, 0, 1, true, "#FFF1E0", "#4A2408", "#FF8A3C"),
            new EyeLook("Чортик", 0, 1, 5, false, "#FF6A5C", "#2A0505", "#FF453A"),
            new EyeLook("Янгол", 0, 0, 6, true, "#FFFFFF", "#3D6FB5", "#FFE08A"),
            new EyeLook("Закоханий", 1, 3, 0, true, "#FFFFFF", "#FF375F", "#FF375F"),
            new EyeLook("Зірка", 1, 4, 0, false, "#2B2B52", "#FFE266", "#FFE266"),
            new EyeLook("Король", 0, 0, 7, false, "#FFFFFF", "#141418", "#FFD04D")
        };
        static readonly string[] EyeShapes = { "Овальні", "Круглі", "Квадратні", "Сонні" };
        static readonly string[] EyePupils = { "Крапка", "Котяча", "Піксель", "Серце", "Зірка" };
        static readonly string[] EyeTops = { "Нічого", "Вушка", "Довгі вуха", "Антени", "Сон", "Ріжки", "Німб", "Корона" };

        EyeLook CurEyes
        {
            get
            {
                if (S.EyeStyle >= 0 && S.EyeStyle < EyeLooks.Length) return EyeLooks[S.EyeStyle];
                return new EyeLook("Свої", S.EyeShape, S.EyePupil, S.EyeTop, S.EyeCheeks, "#FFFFFF", "#000000", "#FFFFFF")
                { White = Color.FromArgb(S.EyeWhite), Dark = Color.FromArgb(S.EyeColor), TopC = Color.FromArgb(S.EyeTopColor) };
            }
        }

        void Poly(Graphics g, Color c, params float[] xy)
        {
            var p = new PointF[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            br.Color = F(c); g.FillPolygon(br, p);
        }

        /// Персонаж: стежить за курсором і кліпає. Ширина 26, вушка й корони — над очима.
        void Eyes(Graphics g, float x, float cy)
        {
            var e = CurEyes;
            var now = DateTime.Now;
            bool blink = false;
            if (now > nextBlink.AddMilliseconds(150)) nextBlink = now.AddMilliseconds(2500 + rnd.Next(4000));
            else if (now > nextBlink) blink = true;
            var cp = Cursor.Position;
            float mid = x + 12.5f, down = e.Top == 0 ? 0 : 2;
            float ew = e.Shape == 0 ? 10 : 11, eh = e.Shape == 0 ? 13 : e.Shape == 3 ? 6.5f : 11;
            float top = cy + down - eh / 2;
            for (int i = 0; i < 2; i++)
            {
                float ex = x + 6 + i * 13, ey = cy + down;
                int d = i == 0 ? -1 : 1;
                if (e.Top == 1) Poly(g, e.TopC, ex + d * 5.4f, top + 4, ex + d * 4.4f, top - 5, ex - d * 2, top + 1);
                else if (e.Top == 2) Fill(g, e.TopC, new RectangleF(ex - 2 + d, top - 7, 4, 10), 2);
                else if (e.Top == 3) { Line(g, e.TopC, 1.2f, ex, top + 1, ex + d * 2, top - 4); Fill(g, e.TopC, new RectangleF(ex + d * 2 - 1.6f, top - 6, 3.2f, 3.2f), 1.6f); }
                else if (e.Top == 5) Poly(g, e.TopC, ex + d * 1, top + 2, ex + d * 6, top - 5, ex + d * 5, top + 4);
                float sx = winX + (OX + ex * PS) * scale, sy = winY + (OY + ey * PS) * scale;
                float dx = cp.X - sx, dy = cp.Y - sy;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                float k = len < 1 ? 0 : Math.Min(1, len / 120f) / len;
                float h = blink ? 2 : eh;
                var er = new RectangleF(ex - ew / 2, ey - h / 2, ew, h);
                Fill(g, e.White, er, e.Shape == 2 ? 2.5f : 6);
                if (!blink)
                {
                    float px = ex + dx * k * 2.2f, py = ey + dy * k * (e.Shape == 0 ? 3.6f : e.Shape == 3 ? 0.8f : 2.4f);
                    if (e.Pupil == 1) Fill(g, e.Dark, new RectangleF(px - 1.2f, py - 4, 2.4f, 8), 1.2f);
                    else if (e.Pupil == 2) Fill(g, e.Dark, new RectangleF(px - 2.2f, py - 2.2f, 4.4f, 4.4f), 0.6f);
                    else if (e.Pupil == 3)
                    {
                        Fill(g, e.Dark, new RectangleF(px - 3.2f, py - 2.8f, 3.6f, 3.6f), 1.8f); Fill(g, e.Dark, new RectangleF(px - 0.4f, py - 2.8f, 3.6f, 3.6f), 1.8f);
                        Poly(g, e.Dark, px - 3.1f, py - 0.2f, px + 3.1f, py - 0.2f, px, py + 3.4f);
                    }
                    else if (e.Pupil == 4)
                    {
                        var st = new float[20];
                        for (int q = 0; q < 10; q++) { double a = -Math.PI / 2 + q * Math.PI / 5; float r = q % 2 == 0 ? 4 : 1.7f; st[q * 2] = px + (float)Math.Cos(a) * r; st[q * 2 + 1] = py + (float)Math.Sin(a) * r; }
                        Poly(g, e.Dark, st);
                    }
                    else { float pr = e.Shape == 3 ? 2 : 2.6f; Fill(g, e.Dark, new RectangleF(px - pr, py - pr, pr * 2, pr * 2), pr); }
                }
                if (T.Light) { pen.Width = 1; pen.Color = F(Color.FromArgb(60, 0, 0, 0)); using (var pp = RR(er, e.Shape == 2 ? 2.5f : 6)) g.DrawPath(pen, pp); }
                if (e.Cheeks) Fill(g, Color.FromArgb(190, 255, 130, 160), new RectangleF(ex + d * 4 - 2, ey + eh / 2 - 0.5f, 4, 2.4f), 1.2f);
            }
            if (e.Top == 4) { Txt(g, "z", fTiny, e.TopC, new RectangleF(x + 19, 3, 10, 10), 0); Txt(g, "z", fXS, e.TopC, new RectangleF(x + 23, -2, 12, 13), 0); }
            else if (e.Top == 6) { pen.Width = 1.5f; pen.Color = F(e.TopC); g.DrawEllipse(pen, mid - 7, top - 5.5f, 14, 3.6f); }
            else if (e.Top == 7) Poly(g, e.TopC, mid - 6, top - 0.5f, mid - 7, top - 6, mid - 3, top - 3.4f, mid, top - 7, mid + 3, top - 3.4f, mid + 7, top - 6, mid + 6, top - 0.5f);
        }

        // ───────── підсвітка навколо острова ─────────
        static readonly string[] GlowStyles = { "Дихання", "Веселка", "Комета", "Дві комети", "Хвилі", "Рівне світло", "Серцебиття", "Іскри", "Неон", "Переливи" };
        static readonly string[] GlowColors = { "Колір теми", "Обкладинка пісні", "Неон", "Вогонь", "Океан", "Аврора", "Білий", "Свій колір" };
        static readonly Color[][] GlowPal =
        {
            null, null,
            new[] { Theme.Hex("#00F0FF"), Theme.Hex("#FF2BD6"), Theme.Hex("#7A5CFF") },
            new[] { Theme.Hex("#FF3B1F"), Theme.Hex("#FF9F0A"), Theme.Hex("#FFD60A") },
            new[] { Theme.Hex("#0A84FF"), Theme.Hex("#40C8E0"), Theme.Hex("#5E5CE6") },
            new[] { Theme.Hex("#30D158"), Theme.Hex("#40C8E0"), Theme.Hex("#BF5AF2") },
            new[] { Color.White }, null
        };
        float glowBeat; Image glowArt; Color glowArtC;

        bool GlowOn { get { return S.GlowMode > 0 && !gameMode && (S.GlowMode == 2 || (media.Info.HasSession && media.Info.Playing)); } }

        Color[] GlowPalette()
        {
            if (S.GlowColor == 7) return new[] { Color.FromArgb(S.GlowOwn) };
            if (S.GlowColor == 1 && media.Info.HasSession && media.Info.Art != null)
            {
                if (glowArt != media.Info.Art) { glowArt = media.Info.Art; try { glowArtC = ArtColor(glowArt); } catch { glowArtC = T.Accent; } }
                return new[] { glowArtC, Theme.Mix(glowArtC, Color.White, 0.35f) };
            }
            return (S.GlowColor > 1 && S.GlowColor < GlowPal.Length ? GlowPal[S.GlowColor] : null) ?? new[] { T.Accent };
        }

        /// Найяскравіший колір обкладинки.
        static Color ArtColor(Image art)
        {
            using (var b = new Bitmap(art, 12, 12))
            {
                double r = 0, gr = 0, bl = 0, n = 0.001;
                for (int y = 0; y < 12; y++) for (int x = 0; x < 12; x++)
                { var c = b.GetPixel(x, y); double w = 0.02 + c.GetSaturation() * c.GetBrightness(); r += c.R * w; gr += c.G * w; bl += c.B * w; n += w; }
                var m = Color.FromArgb((int)(r / n), (int)(gr / n), (int)(bl / n));
                int max = Math.Max(1, (int)Math.Max(m.R, Math.Max(m.G, m.B)));
                return Color.FromArgb(255, m.R * 255 / max, m.G * 255 / max, m.B * 255 / max);
            }
        }

        static Color Cyc(Color[] p, double t)
        {
            if (p.Length == 1) return p[0];
            t = (t - Math.Floor(t)) * p.Length;
            int i = (int)t % p.Length;
            return Theme.Mix(p[i], p[(i + 1) % p.Length], (float)(t - Math.Floor(t)));
        }

        static Color Hue(double h)
        {
            h = (h - Math.Floor(h)) * 6; int i = (int)h; int f = (int)(255 * (h - i));
            return i == 0 ? Color.FromArgb(255, f, 0) : i == 1 ? Color.FromArgb(255 - f, 255, 0) : i == 2 ? Color.FromArgb(0, 255, f) : i == 3 ? Color.FromArgb(0, 255 - f, 255) : i == 4 ? Color.FromArgb(f, 0, 255) : Color.FromArgb(255, 0, 255 - f);
        }

        /// Контур острова, відсунутий назовні на d. У «вирізу» верх відкритий: там край екрана.
        PointF[] GlowLine(float r, float d)
        {
            using (var p = NotchOn ? new GraphicsPath() : RR(new RectangleF(-d, -d, cw + d * 2, ch + d * 2), r + d))
            {
                if (NotchOn)
                {
                    float q = (r + d) * 2;
                    p.AddLine(cw + d, 0, cw + d, ch - r);
                    p.AddArc(cw + d - q, ch + d - q, q, q, 0, 90);
                    p.AddArc(-d, ch + d - q, q, q, 90, 90);
                    p.AddLine(-d, ch - r, -d, 0);
                }
                p.Flatten(null, 0.2f);
                return p.PathPoints;
            }
        }

        static readonly float[] GlowOff = { 0, 1.5f, 3f, 4.5f, 6f, 7.5f };
        static readonly int[] GlowA = { 230, 120, 74, 42, 21, 9 };

        /// Світло складене з тонких ліній, що віддаляються від острова й гаснуть.
        void DrawGlow(Graphics g, float r)
        {
            double t = DateTime.Now.TimeOfDay.TotalSeconds * (S.GlowSpeed == 0 ? 0.5 : S.GlowSpeed == 2 ? 1.9 : 1);
            var pal = GlowPalette();
            float power = S.GlowPower == 0 ? 0.5f : S.GlowPower == 2 ? 1.4f : 0.95f;
            if (S.GlowBeat)
            {
                glowBeat = Math.Max(media.Info.Playing && !shotMode ? vol.Peak : 0, glowBeat - 0.06f);
                power *= 0.45f + 0.9f * glowBeat;
            }
            int st = S.GlowStyle;
            bool even = st == 0 || st == 5 || st == 6 || st == 8, open = NotchOn;
            using (var p = new Pen(Color.White, 1.8f))
            {
                p.LineJoin = LineJoin.Round;
                double ea = 1;
                if (st == 0) ea = 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(t * 2));
                else if (st == 6) { double b = t % 1.2; ea = 0.2 + 0.8 * Math.Max(Math.Exp(-Math.Pow((b - 0.12) * 14, 2)), 0.75 * Math.Exp(-Math.Pow((b - 0.38) * 12, 2))); }
                else if (st == 8) ea = Math.Sin(t * 1.3) > 0.97 ? 0.45 : 1.2;
                for (int ring = GlowOff.Length - 1; ring >= 0; ring--)
                {
                    var pts = GlowLine(r, GlowOff[ring]);
                    if (even)
                    {
                        p.Color = A(Cyc(pal, t * 0.08), (int)(GlowA[ring] * ea * power));
                        if (open) g.DrawLines(p, pts); else g.DrawPolygon(p, pts);
                        continue;
                    }
                    int n = open ? pts.Length - 1 : pts.Length; float total = 0;
                    for (int i = 0; i < n; i++) total += Dist(pts[i], pts[(i + 1) % pts.Length]);
                    float step = Math.Max(5, total / 140), walked = 0;
                    for (int i = 0; i < n; i++)
                    {
                        var a0 = pts[i]; var b0 = pts[(i + 1) % pts.Length];
                        float len = Dist(a0, b0);
                        if (len < 0.01f) continue;
                        int parts = Math.Max(1, (int)Math.Round(len / step));
                        for (int k = 0; k < parts; k++)
                        {
                            double s = (walked + len * (k + 0.5f) / parts) / total, a = 1;
                            Color c = pal[0];
                            if (st == 1) c = Hue(s - t * 0.15);
                            else if (st == 9) c = Cyc(pal.Length > 1 ? pal : new[] { pal[0], Theme.Mix(pal[0], Color.White, 0.7f) }, s * 2 - t * 0.2);
                            else if (st == 2 || st == 3)
                            {
                                double m = st == 2 ? 1 : 2, d = t * 0.25 - s * m; d -= Math.Floor(d);
                                a = d < 0.5 ? Math.Pow(1 - d / 0.5, 2) * Math.Min(1, d / 0.05) : 0; c = Cyc(pal, t * 0.1);
                            }
                            else if (st == 4) { a = 0.12 + 0.88 * Math.Pow(0.5 + 0.5 * Math.Sin(2 * Math.PI * (3 * s - t * 0.6)), 2); c = Cyc(pal, s); }
                            else if (st == 7)
                            {
                                double u = s * 34; int cell = (int)u; double f = u - cell - 0.5;
                                a = Math.Pow(Math.Max(0, Math.Sin(cell * 12.9898 + t * (2 + cell % 3))), 6) * Math.Exp(-f * f * 14); c = Cyc(pal, cell * 0.37);
                            }
                            if (a * GlowA[ring] < 3) continue;
                            float u0 = k / (float)parts, u1 = (k + 1) / (float)parts;
                            p.Color = A(c, (int)(GlowA[ring] * a * power));
                            g.DrawLine(p, a0.X + (b0.X - a0.X) * u0, a0.Y + (b0.Y - a0.Y) * u0, a0.X + (b0.X - a0.X) * u1, a0.Y + (b0.Y - a0.Y) * u1);
                        }
                        walked += len;
                    }
                }
            }
        }

        static float Dist(PointF a, PointF b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        // ───────── розділи налаштувань ─────────
        static readonly string[] CurSizes = { "Звичайний", "Великий", "Дуже великий", "Величезний" };

        void PickOwn(int now, Action<int> set)
        {
            BeginInvoke(new Action(() =>
            {
                dialogOpen = true;
                try
                {
                    using (var cd = new ColorDialog { FullOpen = true, Color = Color.FromArgb(now) })
                        if (FrontDialog.Show(cd) == DialogResult.OK) { set(cd.Color.ToArgb()); S.Save(); }
                }
                finally { dialogOpen = false; leaveStart = DateTime.MinValue; }
            }));
        }

        void ApplyCursor() { if (!shotMode) CursorPacks.Apply(S.CursorPack, S.CursorSize, S.CursorFile, Color.FromArgb(S.CursorOwn)); }

        SSection IdleSection()
        {
            var s = new SSection(L.T("Рядок спокою"), "\uE916");
            s.Choice(L.T("Ліворуч"), L.T("Що показує згорнутий острів, коли нічого не відбувається"), () => Opt(SlotNames), () => S.SlotL, i => { S.SlotL = i; S.Save(); });
            s.Choice(L.T("По центру"), null, () => Opt(SlotNames), () => S.SlotC, i => { S.SlotC = i; S.Save(); });
            s.Choice(L.T("Праворуч"), null, () => Opt(SlotNames), () => S.SlotR, i => { S.SlotR = i; S.Save(); });
            s.Field(L.T("Свій напис"), L.T("Для місця «Свій напис»"), () => S.SlotOwn, v => { S.SlotOwn = (v ?? "").Trim(); S.Save(); }, L.T("Наприклад, ім'я"));
            s.Choice(L.T("Ширина"), null, () => Opt("Вузький", "Звичайний", "Широкий"), () => S.BarWidth, i => { S.BarWidth = i; S.Save(); });
            s.Toggle(L.T("Значки біля чисел"), null, () => S.SlotIcons, v => { S.SlotIcons = v; S.Save(); });
            s.Toggle(L.T("Кольорові числа"), null, () => S.SlotColor, v => { S.SlotColor = v; S.Save(); });
            s.Choice(L.T("«По черзі» змінюється кожні"), null, () => new[] { "3 " + L.T("с"), "6 " + L.T("с"), "10 " + L.T("с"), "15 " + L.T("с") }, () => S.RotateEvery, i => { S.RotateEvery = i; S.Save(); });
            s.Choice(L.T("Персонаж очей"), L.T("«Свої» — складіть очі самі рядками нижче"), () =>
            {
                var n = new string[EyeLooks.Length + 1];
                for (int i = 0; i < EyeLooks.Length; i++) n[i] = L.T(EyeLooks[i].Name);
                n[EyeLooks.Length] = L.T("Свої"); return n;
            }, () => S.EyeStyle < 0 ? EyeLooks.Length : S.EyeStyle, i => { S.EyeStyle = i >= EyeLooks.Length ? -1 : i; S.Save(); });
            s.Choice(L.T("Свої очі: форма"), null, () => Opt(EyeShapes), () => S.EyeShape, i => { S.EyeShape = i; S.EyeStyle = -1; S.Save(); });
            s.Choice(L.T("Свої очі: зіниця"), null, () => Opt(EyePupils), () => S.EyePupil, i => { S.EyePupil = i; S.EyeStyle = -1; S.Save(); });
            s.Choice(L.T("Свої очі: зверху"), null, () => Opt(EyeTops), () => S.EyeTop, i => { S.EyeTop = i; S.EyeStyle = -1; S.Save(); });
            s.Toggle(L.T("Свої очі: щічки"), null, () => S.EyeCheeks, v => { S.EyeCheeks = v; S.EyeStyle = -1; S.Save(); });
            s.Button(L.T("Свої очі: колір ока"), null, L.T("Вибрати колір"), () => PickOwn(S.EyeWhite, c => { S.EyeWhite = c; S.EyeStyle = -1; }));
            s.Button(L.T("Свої очі: колір зіниці"), null, L.T("Вибрати колір"), () => PickOwn(S.EyeColor, c => { S.EyeColor = c; S.EyeStyle = -1; }));
            s.Button(L.T("Свої очі: колір вушок"), null, L.T("Вибрати колір"), () => PickOwn(S.EyeTopColor, c => { S.EyeTopColor = c; S.EyeStyle = -1; }));
            return s;
        }

        SSection GlowSection()
        {
            var s = new SSection(L.T("Підсвітка"), "\uE793");
            s.Choice(L.T("Світло навколо острова"), L.T("В іграх підсвітка вимикається, щоб не забирати кадри"), () => Opt("Вимкнено", "Коли грає музика", "Завжди"), () => S.GlowMode, i => { S.GlowMode = i; S.Save(); });
            s.Choice(L.T("Стиль"), null, () => Opt(GlowStyles), () => S.GlowStyle, i => { S.GlowStyle = i; if (S.GlowMode == 0) S.GlowMode = 2; S.Save(); });
            s.Choice(L.T("Кольори"), null, () => Opt(GlowColors), () => S.GlowColor, i => { S.GlowColor = i; S.Save(); });
            s.Button(L.T("Свій колір"), null, L.T("Вибрати колір"), () => PickOwn(S.GlowOwn, c => { S.GlowOwn = c; S.GlowColor = 7; }));
            s.Toggle(L.T("Пульсує в такт музиці"), null, () => S.GlowBeat, v => { S.GlowBeat = v; S.Save(); });
            s.Choice(L.T("Швидкість"), null, () => Opt("Повільно", "Звичайно", "Швидко"), () => S.GlowSpeed, i => { S.GlowSpeed = i; S.Save(); });
            s.Choice(L.T("Яскравість"), null, () => Opt("Слабка", "Звичайна", "Сильна"), () => S.GlowPower, i => { S.GlowPower = i; S.Save(); });
            return s;
        }

        SSection CursorSection()
        {
            var s = new SSection(L.T("Курсор"), "\uE8B0");
            s.Choice(L.T("Вигляд курсора"), L.T("Діє, поки працює Крапля. Коли її закрити, повернеться звичайний курсор Windows."), () => Opt(CursorPacks.Names), () => S.CursorPack, i =>
            {
                if (i == CursorPacks.OWN_FILE && !File.Exists(S.CursorFile)) { PickCursorFile(); return; }
                S.CursorPack = i; S.Save(); ApplyCursor();
            });
            s.Choice(L.T("Розмір"), null, () => Opt(CurSizes), () => S.CursorSize, i => { S.CursorSize = i; S.Save(); ApplyCursor(); });
            s.Button(L.T("Свій колір"), null, L.T("Вибрати колір"), () => PickOwn(S.CursorOwn, c => { S.CursorOwn = c; S.CursorPack = CursorPacks.OWN_COLOR; ApplyCursor(); }));
            s.Button(L.T("Своя картинка"), L.T("PNG з прозорим тлом. Вістря — лівий верхній кут картинки."), L.T("Вибрати файл"), PickCursorFile);
            s.Button(L.T("Повернути курсор Windows"), null, L.T("Повернути"), () => { S.CursorPack = 0; S.Save(); ApplyCursor(); });
            return s;
        }

        void PickCursorFile()
        {
            BeginInvoke(new Action(() =>
            {
                dialogOpen = true;
                try
                {
                    using (var d = new OpenFileDialog { Filter = L.T("Картинки") + "|*.png;*.jpg;*.bmp;*.gif;*.ico" })
                        if (FrontDialog.Show(d) == DialogResult.OK) { S.CursorFile = d.FileName; S.CursorPack = CursorPacks.OWN_FILE; S.Save(); ApplyCursor(); }
                }
                finally { dialogOpen = false; leaveStart = DateTime.MinValue; }
            }));
        }
    }

    /// Набори курсорів, намальовані кодом. Реєстр Windows не змінюється: SPI_SETCURSORS повертає все, як було.
    static class CursorPacks
    {
        [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public bool fIcon; public int x, y; public IntPtr mask, color; }
        [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr h, uint id);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        public const int OWN_COLOR = 9, OWN_FILE = 10;
        public static readonly string[] Names = { "Як у Windows", "Біла стрілка", "Чорна стрілка", "Неон", "Вогонь", "Лід", "Золото", "М'ята", "Фіолет", "Свій колір", "Своя картинка" };
        static readonly string[][] Pal =
        {
            null, new[] { "#FFFFFF", "#E6E9F0", "#30343C" }, new[] { "#2A2A30", "#101014", "#FFFFFF" }, new[] { "#12122A", "#2A0F3A", "#00F0FF" }, new[] { "#FFD60A", "#FF3B1F", "#5A1200" },
            new[] { "#F2FCFF", "#6CC8FF", "#0B4A7A" }, new[] { "#FFF0B0", "#E0A100", "#5C3D00" }, new[] { "#D6FFEE", "#3DDC97", "#0C4A32" }, new[] { "#E9D5FF", "#8B5CF6", "#2E1065" }
        };
        static bool changed;

        public static void Restore() { if (changed) { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); changed = false; } }

        public static void Apply(int pack, int size, string file, Color own)
        {
            Restore();
            if (pack <= 0 || pack >= Names.Length) return;
            int px = new[] { 32, 48, 64, 96 }[Math.Max(0, Math.Min(3, size))];
            try
            {
                if (pack == OWN_FILE)
                {
                    if (!File.Exists(file)) return;
                    using (var src = Image.FromFile(file))
                    using (var b = new Bitmap(px, px))
                    {
                        float k = px / (float)Math.Max(src.Width, src.Height);
                        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, src.Width * k, src.Height * k); }
                        Set(b, 0, 0, 32512);
                    }
                    return;
                }
                Color a, c, o;
                if (pack == OWN_COLOR) { a = Theme.Mix(own, Color.White, 0.35f); c = own; o = Theme.IsLight(own) ? Color.FromArgb(255, 25, 25, 30) : Color.White; }
                else { a = Theme.Hex(Pal[pack][0]); c = Theme.Hex(Pal[pack][1]); o = Theme.Hex(Pal[pack][2]); }
                float s = px / 32f;
                using (var b = Draw(px, 0, a, c, o)) Set(b, (int)(3 * s), (int)(2 * s), 32512);
                using (var b = Draw(px, 1, a, c, o)) Set(b, (int)(12 * s), (int)(2 * s), 32649);
                using (var b = Draw(px, 2, a, c, o)) Set(b, (int)(16 * s), (int)(16 * s), 32513);
            }
            catch (Exception e) { Log.Write("cursor: " + e.Message); Restore(); }
        }

        /// 0 стрілка, 1 рука, 2 текст; креслення 32×32.
        public static Bitmap Draw(int px, int kind, Color a, Color c, Color o)
        {
            var b = new Bitmap(px, px);
            using (var g = Graphics.FromImage(b))
            using (var p = new GraphicsPath(FillMode.Winding))
            using (var lg = new LinearGradientBrush(new RectangleF(0, 0, 32, 32), a, c, 60f))
            using (var pen = new Pen(o, kind == 2 ? 2f : 3f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(px / 32f, px / 32f);
                pen.LineJoin = LineJoin.Round;
                if (kind == 0) p.AddPolygon(new[] { new PointF(3, 2), new PointF(23, 14.5f), new PointF(14, 16.5f), new PointF(9, 25) });
                else if (kind == 1)
                {
                    foreach (var r in new[] { new RectangleF(10, 2, 5, 18), new RectangleF(14.5f, 10, 4.6f, 10), new RectangleF(18.6f, 11, 4.4f, 10), new RectangleF(22.4f, 12.5f, 4, 10), new RectangleF(10, 15, 16.4f, 13) })
                        using (var q = Island.RR(r, 2.4f)) p.AddPath(q, false);
                    p.AddPolygon(new[] { new PointF(5.5f, 15.5f), new PointF(8, 15), new PointF(12, 19), new PointF(13, 26), new PointF(10, 24) });
                }
                else foreach (var r in new[] { new RectangleF(15, 5, 2, 22), new RectangleF(11.5f, 4, 9, 2), new RectangleF(11.5f, 26, 9, 2) }) p.AddRectangle(r);
                g.DrawPath(pen, p);
                g.FillPath(lg, p);
            }
            return b;
        }

        static void Set(Bitmap b, int hx, int hy, uint id)
        {
            IntPtr icon = b.GetHicon(); ICONINFO i;
            if (!GetIconInfo(icon, out i)) { DestroyIcon(icon); return; }
            i.fIcon = false; i.x = hx; i.y = hy;
            IntPtr cur = CreateIconIndirect(ref i);
            DeleteObject(i.mask); DeleteObject(i.color); DestroyIcon(icon);
            if (cur != IntPtr.Zero && SetSystemCursor(cur, id)) changed = true;   // далі курсором володіє Windows
        }
    }
}
