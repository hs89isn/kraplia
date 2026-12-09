using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    partial class Island
    {
        Font fPill, fPillTime, fTiny, fXS, fS, fT, fB, fH, fClock, fBig, fTemp, fTemp2, fNote;
        bool autoCache = Settings.Autostart;
        FontFamily iconFam;
        StringFormat sfL, sfC, sfR, sfWrap;
        readonly SolidBrush br = new SolidBrush(Color.White);
        readonly Pen pen = new Pen(Color.White);
        readonly Dictionary<string, GraphicsPath> glyphCache = new Dictionary<string, GraphicsPath>();
        float alpha = 1;
        bool interactive;
        DateTime nextBlink = DateTime.Now.AddSeconds(3);

        static readonly string[] TabNames = { "Головна", "Погода", "Буфер обміну", "Нотатки", "Таймер", "Система", "Вигляд", "Музика", "ШІ", "Полиця" };
        static readonly string[] TabIcons = { "", null, "", "", "", "", "", "" , null, "" };
        static readonly int[] TabOrder = { 0, 7, 8, 9, 1, 2, 3, 4, 5, 6 };   // «Музика» і «ШІ» одразу після «Головної»

        void InitDraw()
        {
            const GraphicsUnit px = GraphicsUnit.Pixel;
            fPill = new Font("Segoe UI Semibold", 13f, px);
            fPillTime = new Font("Segoe UI Semibold", 14.5f, px);
            fTiny = new Font("Segoe UI", 7.5f, px);
            fNote = new Font("Segoe UI", 14f, px);
            fXS = new Font("Segoe UI", 11f, px);
            fS = new Font("Segoe UI", 12f, px);
            fT = new Font("Segoe UI", 13f, px);
            fB = new Font("Segoe UI Semibold", 13.5f, px);
            fH = new Font("Segoe UI Semibold", 15f, px);
            fClock = new Font("Segoe UI Light", 42f, px);
            fBig = new Font("Segoe UI Light", 32f, px);
            fTemp = new Font("Segoe UI Light", 46f, px);
            fTemp2 = new Font("Segoe UI Light", 30f, px);
            try { iconFam = new FontFamily("Segoe Fluent Icons"); }
            catch { try { iconFam = new FontFamily("Segoe MDL2 Assets"); } catch { iconFam = FontFamily.GenericSansSerif; } }
            sfL = MakeSf(StringAlignment.Near); sfC = MakeSf(StringAlignment.Center); sfR = MakeSf(StringAlignment.Far);
            sfWrap = new StringFormat(); sfWrap.Trimming = StringTrimming.EllipsisWord;
            pen.StartCap = pen.EndCap = LineCap.Round;
        }

        static StringFormat MakeSf(StringAlignment a)
        {
            var sf = new StringFormat(StringFormatFlags.NoWrap);
            sf.Alignment = a; sf.LineAlignment = StringAlignment.Center; sf.Trimming = StringTrimming.EllipsisCharacter;
            return sf;
        }

        // ───────────── допоміжні функції малювання ─────────────
        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        Color F(Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * alpha))), c.R, c.G, c.B); }
        static Color A(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        public static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2);
            if (rad <= 0.1f) { p.AddRectangle(r); return p; }
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        GraphicsPath Shape(float w, float h, float r)
        {
            if (!S.Notch) return RR(new RectangleF(0, 0, w, h), r);
            var p = new GraphicsPath();
            float d = r * 2;
            p.AddLine(0, 0, w, 0);
            p.AddArc(w - d, h - d, d, d, 0, 90);
            p.AddArc(0, h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        void Fill(Graphics g, Color c, RectangleF r, float rad)
        {
            br.Color = F(c);
            if (rad <= 0) g.FillRectangle(br, r);
            else using (var p = RR(r, rad)) g.FillPath(br, p);
        }

        void Txt(Graphics g, string s, Font f, Color c, RectangleF r, int align)
        {
            if (string.IsNullOrEmpty(s)) return;
            br.Color = F(c);
            g.DrawString(s, f, br, r, align == 0 ? sfL : align == 1 ? sfC : sfR);
        }

        void Glyph(Graphics g, string gl, float size, Color c, float cx, float cy)
        {
            string key = gl + "|" + size;
            GraphicsPath p;
            if (!glyphCache.TryGetValue(key, out p))
            {
                p = new GraphicsPath();
                p.AddString(gl, iconFam, 0, size, PointF.Empty, StringFormat.GenericTypographic);
                var b = p.GetBounds();
                using (var m = new Matrix()) { m.Translate(-(b.X + b.Width / 2), -(b.Y + b.Height / 2)); p.Transform(m); }
                glyphCache[key] = p;
            }
            br.Color = F(c);
            g.TranslateTransform(cx, cy);
            g.FillPath(br, p);
            g.TranslateTransform(-cx, -cy);
        }

        void Line(Graphics g, Color c, float w, float x1, float y1, float x2, float y2)
        {
            pen.Color = F(c); pen.Width = w;
            g.DrawLine(pen, x1, y1, x2, y2);
        }

        void Bar(Graphics g, float x, float cy, float w, float v, Color c, float h = 5)
        {
            Fill(g, A(T.Fg, T.Light ? 30 : 45), new RectangleF(x, cy - h / 2, w, h), h / 2);
            if (v > 0) Fill(g, c, new RectangleF(x, cy - h / 2, Math.Max(h, w * Clamp01(v)), h), h / 2);
        }

        void Ring(Graphics g, float cx, float cy, float r, float w, float v, Color c)
        {
            pen.Width = w; pen.Color = F(A(T.Fg, T.Light ? 28 : 40));
            g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            v = Clamp01(v);
            if (v > 0.002f) { pen.Color = F(c); g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, -90, Math.Max(1, 360 * v)); }
        }

        void Img(Graphics g, Image img, RectangleF r, float rad)
        {
            var saved = g.Clip;
            using (var p = RR(r, rad)) g.SetClip(p, CombineMode.Intersect);
            if (alpha >= 0.99f) g.DrawImage(img, r);
            else
            {
                using (var ia = new ImageAttributes())
                {
                    var cm = new ColorMatrix(); cm.Matrix33 = alpha;
                    ia.SetColorMatrix(cm);
                    g.DrawImage(img, new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                }
            }
            g.Clip = saved;
            saved.Dispose();
        }

        Zone Z(RectangleF r, string id, Action click)
        {
            if (!interactive) return new Zone();
            var z = new Zone { R = new RectangleF(r.X, r.Y + zoneDY, r.Width, r.Height), Id = id, Click = click };
            zones.Add(z);
            return z;
        }

        bool Hot(string id) { return hoverId == id; }

        void Chip(Graphics g, RectangleF r, string text, string id, Action click, bool on = false)
        {
            Color bgc = on ? A(T.Accent, Hot(id) ? 90 : 60) : Hot(id) ? A(T.Fg, T.Light ? 26 : 40) : T.Card;
            Fill(g, bgc, r, Math.Min(12, r.Height / 2));
            Txt(g, text, fS, on ? (T.Light ? T.Fg : Color.White) : T.Fg, r, 1);
            Z(r, id, click);
        }

        void Toggle(Graphics g, float x, float y, float w, string text, bool on, string id, Action click)
        {
            var row = new RectangleF(x, y, w, 24);
            if (Hot(id)) Fill(g, T.Card, new RectangleF(x - 4, y, w + 4, 24), 8);
            var sw = new RectangleF(x + 2, y + 4, 30, 16);
            Fill(g, on ? T.Accent : A(T.Fg, T.Light ? 40 : 55), sw, 8);
            float kx = on ? sw.Right - 14 : sw.X + 2;
            Fill(g, Color.White, new RectangleF(kx, sw.Y + 2, 12, 12), 6);
            Txt(g, text, fS, T.Fg, new RectangleF(x + 40, y, w - 40, 24), 0);
            Z(row, id, click);
        }

        /// Колір тексту/іконки поверх акцентного кольору: темний для світлих акцентів (неон, м'ята).
        Color OnAccent { get { return Theme.IsLight(T.Accent) ? Color.FromArgb(20, 20, 24) : Color.White; } }

        string TimeStr() { return DateTime.Now.ToString(S.Seconds ? "HH:mm:ss" : "HH:mm"); }
        static string Deg(double t) { return ((int)Math.Round(t)).ToString().Replace("-", "−") + "°"; }

        // ───────────── вся «крапля» ─────────────
        void DrawIsland(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float p = Clamp01((ch - PILL_H) / ((expanded ? ExpH : EXP_H) - PILL_H));
            float r = S.Notch ? Lerp(16, 28, p) : Math.Min(ch / 2, Lerp(PILL_H / 2, 30, p));
            alpha = 1;

            // м'яка тінь
            for (int i = 1; i <= 5; i++)
            {
                using (var sp = RR(new RectangleF(-i, -i * 0.4f + (S.Notch ? -r : 0), cw + i * 2, ch + i * 1.8f + (S.Notch ? r : 0)), r + i))
                {
                    br.Color = Color.FromArgb((T.Light ? 16 : 22) - i * 3, 0, 0, 0);
                    g.FillPath(br, sp);
                }
            }

            int bgA = (int)(255 * S.Opacity / 100f * T.Alpha);
            using (var path = Shape(cw, ch, r))
            {
                using (var lg = new LinearGradientBrush(new RectangleF(0, -1, cw, ch + 2), A(T.Bg1, bgA), A(T.Bg2, bgA), 90f))
                    g.FillPath(lg, path);

                if (T.Liquid) LiquidGloss(g, path, cw, ch, r);
                else if (T.Glow != Color.Empty)
                {
                    pen.Width = 1.3f; pen.Color = A(T.Glow, 170);
                    g.DrawPath(pen, path);
                }
                else if (T.Light || bgA < 250)
                {
                    pen.Width = 1f; pen.Color = T.Light ? Color.FromArgb(28, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255);
                    g.DrawPath(pen, path);
                }

                g.SetClip(path, CombineMode.Replace);
                float ca = Clamp01(1 - p * 2.6f);
                if (ca > 0.01f) { alpha = ca; DrawPill(g); }
                float ea = Clamp01((p - 0.5f) / 0.5f);
                if (ea > 0.01f) { alpha = ea; interactive = ea > 0.95f; DrawExpanded(g); }
                interactive = false;
                alpha = 1;
                g.ResetClip();
            }
            if (Festive)
            {
                DrawGarland(g, r);
                if (!S.Notch) DrawSnowCap(g, r);
            }
        }

        // ───────────── згорнутий стан ─────────────
        float PillTargetWidth()
        {
            if (gameMode)
            {
                float gw = 40 + GameRestWidth() + 14;
                if (gameFps >= 0) gw += Measure(Math.Round(gameFps) + " FPS", fPill) + 14;
                return Math.Max(180, gw);
            }
            if (alarm) return 250;
            if (ActActive)
            {
                float w = (actArt != null ? 38 : 42) + Measure(actText, fPill) + 18;
                if (actBar >= 0) w += 74;
                if (actSub != null) w += Measure(actSub, fXS) + 12;
                return Math.Max(170, Math.Min(460, w));
            }
            var m = media.Info;
            if (m.HasSession && m.Playing)
            {
                string line = PillLyric(m);
                if (line != null) return Math.Max(230, Math.Min(470, Measure(line, fPill) + 96));
                return 230;
            }
            float iw = 16 + (S.Eyes ? 32 : 0) + Measure(TimeStr(), fPillTime) + 16;
            if (tmRun || swRun) iw += Measure(TimerPillText(), fPill) + 30;
            if (S.WeatherInPill && weather.Data != null) iw += Measure(Deg(weather.Data.Temp), fPill) + 34;
            return Math.Max(S.Eyes ? 140 : 110, iw);
        }

        string PillLyric(MediaInfo m)
        {
            if (!S.Lyrics || !S.LyricsInPill) return null;
            var l = lyrics.LineAt(m.Position);
            return l;
        }

        string TimerPillText() { return swRun ? Clock(SwElapsed) : Clock(TimerRemaining); }

        void DrawPill(Graphics g)
        {
            const float cy = PILL_H / 2;
            var m = media.Info;
            if (alarm)
            {
                float pulse = (float)(0.5 + 0.5 * Math.Sin(DateTime.Now.TimeOfDay.TotalSeconds * 7));
                Fill(g, A(T.Accent, (int)(40 + 50 * pulse)), new RectangleF(6, 5, 24, 24), 12);
                Glyph(g, "", 13, T.Accent, 18, cy);
                Txt(g, L.T("Час вийшов!"), fPill, T.Fg, new RectangleF(38, 0, cw - 110, PILL_H), 0);
                Txt(g, L.T("закрити"), fXS, T.Sub, new RectangleF(cw - 82, 0, 66, PILL_H), 2);
                return;
            }
            if (gameMode) { DrawGamePill(g); return; }
            if (ActActive)
            {
                float x;
                if (actArt != null) { Img(g, actArt, new RectangleF(6, 6, 22, 22), 7); x = 36; }
                else if (actIcon == "claude") { ClaudeMark(g, 21, cy, 8, ClaudeOrange); x = 38; }
                else { Glyph(g, actIcon, 15, actColor, 22, cy); x = 40; }
                float right = cw - 16;
                if (actBar >= 0) { Bar(g, right - 64, cy, 64, actBar, actColor); right -= 74; }
                if (actSub != null)
                {
                    float sw = Measure(actSub, fXS) + 6;
                    Txt(g, actSub, fXS, T.Sub, new RectangleF(right - sw, 0, sw, PILL_H), 2);
                    right -= sw + 6;
                }
                Txt(g, actText, fPill, T.Fg, new RectangleF(x, 0, right - x, PILL_H), 0);
                return;
            }
            if (m.HasSession && m.Playing)
            {
                var appIc = AppIcons.Cached(m.App);
                if (m.Art != null)
                {
                    Img(g, m.Art, new RectangleF(6, 6, 22, 22), 7);
                    if (appIc != null) { Fill(g, T.Bg1, new RectangleF(19, 19, 13, 13), 4); Img(g, appIc, new RectangleF(20, 20, 11, 11), 2); }
                }
                else if (appIc != null) Img(g, appIc, new RectangleF(6, 6, 22, 22), 5);
                else { Fill(g, A(T.Accent, 60), new RectangleF(6, 6, 22, 22), 7); Glyph(g, "", 12, T.Accent, 17, cy); }
                Eq(g, cw - 30, cy);
                string line = PillLyric(m);
                Txt(g, line ?? TimeStr(), line != null ? fPill : fPillTime, T.Fg, new RectangleF(36, 0, cw - 76, PILL_H), 1);
                return;
            }
            // звичайний стан
            float xl = 16;
            if (S.Eyes) { Eyes(g, xl, cy); xl += 32; }
            float tw = Measure(TimeStr(), fPillTime);
            Txt(g, TimeStr(), fPillTime, T.Fg, new RectangleF(xl - 2, 0, tw + 10, PILL_H), 0);
            float xr = cw - 16;
            var wd = weather.Data;
            if (S.WeatherInPill && wd != null)
            {
                string ts = Deg(wd.Temp);
                float w2 = Measure(ts, fPill);
                Txt(g, ts, fPill, T.Fg, new RectangleF(xr - w2 - 6, 0, w2 + 6, PILL_H), 2);
                DrawWx(g, wd.Code, wd.IsDay, xr - w2 - 27, cy - 10, 20);
                xr -= w2 + 34;
            }
            if (tmRun || swRun)
            {
                string s = TimerPillText();
                float w3 = Measure(s, fPill);
                Txt(g, s, fPill, T.Accent, new RectangleF(xr - w3 - 6, 0, w3 + 6, PILL_H), 2);
                float v = swRun ? (float)(SwElapsed % 60 / 60) : (float)(TimerRemaining / Math.Max(1, tmTotal));
                Ring(g, xr - w3 - 16, cy, 6.5f, 2.6f, v, T.Accent);
            }
        }

        void Eq(Graphics g, float x, float cy)
        {
            double t = DateTime.Now.TimeOfDay.TotalSeconds;
            for (int i = 0; i < 4; i++)
            {
                float h = 4 + 13 * (float)(0.5 + 0.5 * Math.Sin(t * (7.1 + i * 1.9) + i * 1.7)) * (float)(0.6 + 0.4 * Math.Sin(t * 2.3 + i));
                Fill(g, T.Accent, new RectangleF(x + i * 5, cy - h / 2, 3, h), 1.5f);
            }
        }

        /// Персонаж «Очі»: стежить за курсором і кліпає.
        void Eyes(Graphics g, float x, float cy)
        {
            var now = DateTime.Now;
            bool blink = false;
            if (now > nextBlink.AddMilliseconds(150)) nextBlink = now.AddMilliseconds(2500 + rnd.Next(4000));
            else if (now > nextBlink) blink = true;
            var cp = Cursor.Position;
            for (int i = 0; i < 2; i++)
            {
                float ex = x + 6 + i * 13, ey = cy;
                float sx = winX + (OX + ex) * scale, sy = winY + (TopGap + ey) * scale;
                float dx = cp.X - sx, dy = cp.Y - sy;
                float len = (float)Math.Sqrt(dx * dx + dy * dy);
                float k = len < 1 ? 0 : Math.Min(1, len / 120f) / len;
                float h = blink ? 2 : 13;
                Fill(g, Color.White, new RectangleF(ex - 5, ey - h / 2, 10, h), 5);
                if (!blink)
                {
                    br.Color = F(Color.FromArgb(20, 20, 24));
                    g.FillEllipse(br, ex - 2.6f + dx * k * 2.2f, ey - 2.6f + dy * k * 3.6f, 5.2f, 5.2f);
                }
                if (T.Light) { pen.Width = 1; pen.Color = F(Color.FromArgb(60, 0, 0, 0)); using (var pp = RR(new RectangleF(ex - 5, ey - h / 2, 10, h), 5)) g.DrawPath(pen, pp); }
            }
        }

        // ───────────── розгорнутий стан ─────────────
        void DrawExpanded(Graphics g)
        {
            if (searchMode) { DrawSearch(g); return; }
            for (int j = 0; j < TabOrder.Length; j++)
            {
                int i = TabOrder[j], k = i;
                var r = new RectangleF(12 + j * 34, 10, 32, 32);
                bool sel = tab == i, hot = Hot("tab" + i);
                if (sel) Fill(g, A(T.Accent, T.Light ? 45 : 60), r, 11);
                else if (hot) Fill(g, T.Card, r, 11);
                Color ic = sel ? (T.Light ? T.Accent : Color.White) : hot ? T.Fg : T.Sub;
                if (i == 1) DrawWx(g, 2, true, r.X + 7, r.Y + 6, 20, true, ic);
                else if (i == 8) Sparkle(g, r.X + 16, r.Y + 16, 8, ic, false);
                else Glyph(g, TabIcons[i], 16, ic, r.X + 16, r.Y + 16);
                Z(r, "tab" + i, () => SetTab(k));
            }
            float tx = 12 + TabOrder.Length * 34 + 6;
            Txt(g, L.T(TabNames[tab]), fB, T.Fg, new RectangleF(tx, 10, (tab == 0 || tab == 6 ? EXP_W - 92 : EXP_W - 52) - tx, 32), 0);
            if (tab == 0)
            {
                var er = new RectangleF(EXP_W - 90, 10, 36, 32);
                if (homeEdit || Hot("hedit")) Fill(g, homeEdit ? A(T.Accent, 60) : T.Card, er, 11);
                Glyph(g, "\uE70F", 14, homeEdit ? T.Accent : T.Sub, er.X + 18, er.Y + 16);
                Z(er, "hedit", () => { homeEdit = !homeEdit; });
            }
            if (tab == 6)
            {
                var gr = new RectangleF(EXP_W - 90, 10, 36, 32);
                if (Hot("allset")) Fill(g, T.Card, gr, 11);
                Glyph(g, "", 14, T.Sub, gr.X + 18, gr.Y + 16);
                Z(gr, "allset", () => OpenSettingsWindow(1));
            }
            var pr = new RectangleF(EXP_W - 50, 10, 36, 32);
            if (pinned || Hot("pin")) Fill(g, pinned ? A(T.Accent, 60) : T.Card, pr, 11);
            Glyph(g, pinned ? "" : "", 15, pinned ? T.Accent : T.Sub, pr.X + 18, pr.Y + 16);
            Z(pr, "pin", () => { pinned = !pinned; });

            switch (tab)
            {
                case 0: DrawHome(g); break;
                case 1: DrawWeather(g); break;
                case 2: DrawClips(g); break;
                case 3: DrawNotes(g); break;
                case 4: DrawTimer(g); break;
                case 5: DrawSystem(g); break;
                case 6: if (lookPage == 1) DrawLook2(g); else DrawLook(g); break;
                case 7: DrawMusic(g); break;
                case 8: DrawAi(g); break;
                case 9: DrawShelf(g); break;
            }
        }

        void DrawHome(Graphics g)
        {
            if (homeEdit) { DrawHomeEdit(g); return; }
            var blocks = HomeBlocks();
            if (blocks.Count == 0)
            {
                Txt(g, L.T("Головна порожня. Натисніть олівець угорі, щоб додати блоки."), fS, T.Sub, new RectangleF(16, 52, 468, 60), 1);
                return;
            }
            float y = 52;
            foreach (int b in blocks)
            {
                var st = g.Save();
                float dy = y - HomeBaseY[b];
                g.TranslateTransform(0, dy);
                zoneDY = dy;
                switch (b)
                {
                    case 0: DrawHomePlayer(g); break;
                    case 1: DrawHomeApps(g); break;
                    case 2: DrawHomeShots(g); break;
                    case 3: DrawHomeVolume(g); break;
                    case 4: DrawHomeStats(g); break;
                }
                g.Restore(st);
                zoneDY = 0;
                y += HomeBlockH[b] + 10;
            }
        }

        void DrawHomePlayer(Graphics g)
        {
            var m = media.Info;
            var card = new RectangleF(16, 52, 300, 166);
            Fill(g, T.Card, card, 20);
            if (!m.HasSession)
            {
                Fill(g, A(T.Accent, 50), new RectangleF(140, 78, 52, 52), 16);
                Glyph(g, "", 22, T.Accent, 166, 104);
                Txt(g, L.T("Нічого не грає"), fB, T.Fg, new RectangleF(16, 140, 300, 22), 1);
                Txt(g, "Spotify, YouTube, AIMP, Apple Music…", fXS, T.Sub, new RectangleF(16, 162, 300, 18), 1);
            }
            else
            {
                if (m.Art != null) Img(g, m.Art, new RectangleF(28, 64, 64, 64), 14);
                else { Fill(g, A(T.Accent, 70), new RectangleF(28, 64, 64, 64), 14); Glyph(g, "", 24, Color.White, 60, 96); }
                Txt(g, m.Title.Length > 0 ? m.Title : L.T("Без назви"), fH, T.Fg, new RectangleF(104, 64, 202, 22), 0);
                Txt(g, m.Artist, fS, T.Sub, new RectangleF(104, 87, 202, 18), 0);
                var hic = AppIcons.Cached(m.App);
                if (hic != null) Img(g, hic, new RectangleF(104, 108, 14, 14), 3);
                Txt(g, AppName(m.App), fXS, A(T.Sub, T.Sub.A * 3 / 4), new RectangleF(hic != null ? 122 : 104, 107, 184, 16), 0);

                double pos = m.Position;
                string cur = S.Lyrics ? lyrics.LineAt(pos) : null;
                if (cur != null) Txt(g, cur, fB, T.Accent, new RectangleF(28, 134, 276, 20), 0);
                else if (S.Lyrics && lyrics.Status.Length > 0) Txt(g, lyrics.Status, fXS, T.Sub, new RectangleF(28, 134, 276, 20), 0);

                if (m.DurSec > 1)
                {
                    Bar(g, 28, 164, 276, (float)(pos / m.DurSec), T.Fg, 4);
                    Txt(g, Clock(pos), fXS, T.Sub, new RectangleF(28, 168, 80, 16), 0);
                    Txt(g, "−" + Clock(m.DurSec - pos), fXS, T.Sub, new RectangleF(224, 168, 80, 16), 2);
                    var seek = Z(new RectangleF(24, 156, 284, 14), "seek", null);
                    double dur = m.DurSec;
                    seek.Down = (x, y) => media.Seek(Clamp01((x - 28) / 276f) * dur);
                }

                float cx = 166, cy = 200;
                BtnIcon(g, "", 16, cx - 48, cy, "prev", media.Prev);
                var play = new RectangleF(cx - 17, cy - 17, 34, 34);
                Fill(g, Hot("play") ? Theme.Mix(T.Accent, Color.White, 0.15f) : T.Accent, play, 17);
                Glyph(g, m.Playing ? "" : "", 14, OnAccent, m.Playing ? cx : cx + 1, cy);
                Z(play, "play", media.Toggle);
                BtnIcon(g, "", 16, cx + 48, cy, "next", media.Next);
            }

            // годинник і дата
            Txt(g, DateTime.Now.ToString("HH:mm"), fClock, T.Fg, new RectangleF(322, 46, 166, 52), 0);
            Txt(g, WeatherService.Cap(DateTime.Now.ToString("dddd, d MMMM", L.Culture)), fS, T.Sub, new RectangleF(328, 98, 160, 18), 0);

            // погода
            var wc = new RectangleF(328, 124, 156, 94);
            Fill(g, Hot("wx") ? A(T.Fg, T.Light ? 22 : 34) : T.Card, wc, 20);
            Z(wc, "wx", () => SetTab(1));
            var wd = weather.Data;
            if (wd != null)
            {
                DrawWx(g, wd.Code, wd.IsDay, 340, 134, 40);
                Txt(g, Deg(wd.Temp), fTemp2, T.Fg, new RectangleF(384, 128, 96, 46), 0);
                Txt(g, WeatherService.Describe(wd.Code), fXS, T.Fg, new RectangleF(340, 178, 136, 16), 0);
                Txt(g, wd.City, fXS, T.Sub, new RectangleF(340, 194, 136, 16), 0);
            }
            else Txt(g, weather.Error ?? L.T("Погода…"), fS, T.Sub, wc, 1);
        }

        void DrawHomeVolume(Graphics g)
        {
            // гучність
            var vc = new RectangleF(16, 228, 468, 34);
            Fill(g, T.Card, vc, 17);
            float v = Math.Max(0, lastVol); bool mute = lastMute;
            string vi = mute ? "" : v < 0.01 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : "";
            BtnIcon(g, vi, 15, 36, 245, "mute", () => { vol.Muted = !vol.Muted; lastMute = vol.Muted; volQuietUntil = DateTime.Now.AddMilliseconds(400); });
            Bar(g, 60, 245, 364, mute ? 0 : v, T.Accent, 6);
            if (!mute)
            {
                var knob = new RectangleF(60 + 364 * v - 7, 238, 14, 14);
                Fill(g, Color.White, knob, 7);
                if (T.Light) { pen.Width = 1; pen.Color = F(Color.FromArgb(45, 0, 0, 0)); g.DrawEllipse(pen, knob); }
            }
            Txt(g, mute ? L.T("вимк.") : (int)Math.Round(v * 100) + "%", fS, T.Sub, new RectangleF(428, 228, 46, 34), 2);
            var vz = Z(new RectangleF(54, 230, 376, 30), "vol", null);
            vz.Drag = (x, y) => { float nv = Clamp01((x - 60) / 364f); vol.Level = nv; lastVol = nv; volQuietUntil = DateTime.Now.AddMilliseconds(600); };
            vz.Wheel = d => { volQuietUntil = DateTime.Now.AddMilliseconds(600); ChangeVolume(d * 0.02f); };
        }

        void DrawHomeStats(Graphics g)
        {
            // показники
            var ps = SystemInformation.PowerStatus;
            bool bat = ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            StatChip(g, 0, L.T("ЦП"), (int)sys.Cpu + "%", sys.Cpu / 100f);
            StatChip(g, 1, L.T("ОЗП"), (int)sys.Ram + "%", sys.Ram / 100f);
            if (bat) StatChip(g, 2, ps.PowerLineStatus == PowerLineStatus.Online ? L.T("Заряд") : L.T("Батарея"), (int)Math.Round(ps.BatteryLifePercent * 100) + "%", ps.BatteryLifePercent);
            else StatChip(g, 2, L.T("Живл."), L.T("мережа"), -1);
            StatChip(g, 3, L.T("Мова"), lastLang ?? "—", -1);
        }

        void StatChip(Graphics g, int i, string label, string value, float v)
        {
            var r = new RectangleF(16 + i * 119, 270, 111, 32);
            Fill(g, T.Card, r, 12);
            Txt(g, label, fXS, T.Sub, new RectangleF(r.X + 10, r.Y, 60, r.Height - 2), 0);
            Txt(g, value, fB, T.Fg, new RectangleF(r.X + 40, r.Y, r.Width - 50, r.Height - 2), 2);
            if (v >= 0)
            {
                Color c = v > 0.85f ? Theme.Hex("#FF453A") : T.Accent;
                Fill(g, c, new RectangleF(r.X + 10, r.Bottom - 4, Math.Max(3, (r.Width - 20) * Clamp01(v)), 2), 1);
            }
        }

        void BtnIcon(Graphics g, string gl, float size, float cx, float cy, string id, Action click)
        {
            var r = new RectangleF(cx - 16, cy - 16, 32, 32);
            if (Hot(id)) Fill(g, A(T.Fg, T.Light ? 20 : 32), r, 16);
            Glyph(g, gl, size, T.Fg, cx, cy);
            Z(r, id, click);
        }

        static string AppName(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return "";
            string a = aumid.ToLowerInvariant();
            if (a.Contains("spotify")) return "Spotify";
            if (a.Contains("chrome")) return "Google Chrome";
            if (a.Contains("msedge")) return "Microsoft Edge";
            if (a.Contains("firefox")) return "Firefox";
            if (a.Contains("opera")) return "Opera";
            if (a.Contains("zunemusic") || a.Contains("media player")) return L.T("Медіапрогравач");
            if (a.Contains("aimp")) return "AIMP";
            if (a.Contains("winamp")) return "Winamp";
            if (a.Contains("applemusic") || a.Contains("apple")) return "Apple Music";
            if (a.Contains("telegram")) return "Telegram";
            if (a.Contains("yandex")) return L.T("Яндекс Музика");
            string n = aumid;
            int bang = n.IndexOf('!');
            if (bang > 0)
            {
                // UWP/пакет: «Publisher.Name_hash!App» → «Name»
                n = n.Substring(0, bang);
                int us = n.IndexOf('_'); if (us > 0) n = n.Substring(0, us);
                int dot = n.LastIndexOf('.'); if (dot >= 0 && dot < n.Length - 1) n = n.Substring(dot + 1);
            }
            int ex = n.LastIndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (ex > 0) n = n.Substring(0, ex);
            int sl = n.LastIndexOfAny(new[] { '\\', '/' }); if (sl >= 0) n = n.Substring(sl + 1);
            return n.Length > 0 ? char.ToUpper(n[0]) + n.Substring(1) : n;
        }

        // ───────────── погода ─────────────
        void DrawWeather(Graphics g)
        {
            var wd = weather.Data;
            if (wd == null)
            {
                Txt(g, weather.Error ?? L.T("Завантажую погоду…"), fT, T.Sub, new RectangleF(16, 120, 468, 30), 1);
                Chip(g, new RectangleF(200, 160, 100, 28), L.T("Оновити"), "wxr", () => weather.Refresh(S));
                return;
            }
            DrawWx(g, wd.Code, wd.IsDay, 22, 56, 64);
            Txt(g, Deg(wd.Temp), fTemp, T.Fg, new RectangleF(94, 46, 170, 60), 0);
            Txt(g, WeatherService.Describe(wd.Code), fT, T.Fg, new RectangleF(98, 104, 180, 20), 0);
            Txt(g, wd.City, fH, T.Fg, new RectangleF(250, 54, 234, 22), 2);
            Txt(g, L.T("Відчувається як ") + Deg(wd.Feels), fS, T.Sub, new RectangleF(250, 78, 234, 18), 2);
            var rr = new RectangleF(384, 98, 100, 22);
            Txt(g, L.T("Оновити"), fXS, Hot("wxr") ? T.Accent : T.Sub, new RectangleF(rr.X, rr.Y, rr.Width - 18, rr.Height), 2);
            Glyph(g, "", 10, Hot("wxr") ? T.Accent : T.Sub, rr.Right - 6, rr.Y + 11);
            Z(rr, "wxr", () => weather.Refresh(S));

            // плитки
            Tile(g, 0, L.T("Вітер"), wd.Wind.ToString("0.#", L.Culture) + L.T(" м/с"), WeatherService.WindName(wd.WindDir));
            Compass(g, 16 + 0 * 119 + 92, 172, 13, wd.WindDir);
            Tile(g, 1, L.T("Вологість"), (int)Math.Round(wd.Humidity) + "%", wd.Humidity > 75 ? L.T("волого") : wd.Humidity < 35 ? L.T("сухо") : L.T("комфортно"));
            Bar(g, 16 + 1 * 119 + 12, 194, 87, (float)wd.Humidity / 100f, Theme.Hex("#64D2FF"), 3);
            Tile(g, 2, L.T("Тиск"), ((int)Math.Round(L.MmHg ? wd.Pressure : wd.Pressure / 0.750062)).ToString(), L.T("мм рт. ст."));
            Tile(g, 3, L.T("Схід сонця"), wd.Sunrise, L.T("захід ") + wd.Sunset);

            // по годинах
            var hc = new RectangleF(16, 212, 284, 90);
            Fill(g, T.Card, hc, 16);
            for (int i = 0; i < Math.Min(5, wd.Hours.Count); i++)
            {
                var h = wd.Hours[i];
                float x = 18 + i * 56;
                Txt(g, h.Time, fXS, T.Sub, new RectangleF(x, 216, 56, 16), 1);
                DrawWx(g, h.Code, h.Day, x + 15, 236, 26);
                Txt(g, Deg(h.Temp), fB, T.Fg, new RectangleF(x, 268, 56, 22), 1);
            }
            // по днях
            var dc = new RectangleF(308, 212, 176, 90);
            Fill(g, T.Card, dc, 16);
            for (int i = 0; i < Math.Min(3, wd.Days.Count); i++)
            {
                var d = wd.Days[i];
                float y = 218 + i * 27;
                Txt(g, d.Name, fS, T.Fg, new RectangleF(318, y, 74, 24), 0);
                DrawWx(g, d.Code, true, 392, y + 3, 18);
                Txt(g, Deg(d.Max) + " / " + Deg(d.Min), fS, T.Sub, new RectangleF(410, y, 66, 24), 2);
            }
        }

        void Tile(Graphics g, int i, string title, string value, string sub)
        {
            var r = new RectangleF(16 + i * 119, 132, 111, 72);
            Fill(g, T.Card, r, 16);
            Txt(g, title, fXS, T.Sub, new RectangleF(r.X + 12, r.Y + 6, 95, 18), 0);
            Txt(g, value, fH, T.Fg, new RectangleF(r.X + 12, r.Y + 24, 95, 22), 0);
            Txt(g, sub, fXS, T.Sub, new RectangleF(r.X + 12, r.Y + 46, 95, 18), 0);
        }

        void Compass(Graphics g, float cx, float cy, float r, double fromDeg)
        {
            pen.Width = 1.2f; pen.Color = F(A(T.Fg, 70));
            g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            Txt(g, L.T("Пн"), fTiny, T.Sub, new RectangleF(cx - 10, cy - r - 1, 20, 9), 1);
            // стрілка показує, куди дме вітер
            double a = (fromDeg + 180) * Math.PI / 180;
            float dx = (float)Math.Sin(a), dy = (float)-Math.Cos(a);
            var tip = new PointF(cx + dx * (r - 3), cy + dy * (r - 3));
            var tail = new PointF(cx - dx * (r - 5), cy - dy * (r - 5));
            Line(g, T.Accent, 2f, tail.X, tail.Y, tip.X, tip.Y);
            var l = new PointF(tip.X - dx * 6 - dy * 4, tip.Y - dy * 6 + dx * 4);
            var rr = new PointF(tip.X - dx * 6 + dy * 4, tip.Y - dy * 6 - dx * 4);
            br.Color = F(T.Accent);
            g.FillPolygon(br, new[] { tip, l, rr });
        }

        /// Малює іконку погоди векторно (без файлів-картинок).
        void DrawWx(Graphics g, int code, bool day, float x, float y, float s, bool mono = false, Color monoColor = default(Color))
        {
            int kind = code == 0 ? 0 : code <= 2 ? 1 : code == 3 ? 2 : (code == 45 || code == 48) ? 3 :
                       (code >= 71 && code <= 77) || code == 85 || code == 86 ? 5 : code >= 95 ? 6 : 4;
            Color sun = mono ? monoColor : Theme.Hex("#FFD60A");
            Color moon = mono ? monoColor : Theme.Hex("#E6E6F0");
            Color cloud = mono ? monoColor : T.Light ? Theme.Hex("#A9B0BC") : Theme.Hex("#EEF1F7");
            Color rain = mono ? monoColor : Theme.Hex("#64D2FF");
            if (kind == 0) { if (day) Sun(g, x + s / 2, y + s / 2, s * 0.40f, sun); else Moon(g, x + s / 2, y + s / 2, s * 0.34f, moon); return; }
            if (kind == 1)
            {
                if (day) Sun(g, x + s * 0.62f, y + s * 0.36f, s * 0.28f, sun); else Moon(g, x + s * 0.64f, y + s * 0.34f, s * 0.24f, moon);
                Cloud(g, x + s * 0.04f, y + s * 0.34f, s * 0.78f, cloud, mono);
                return;
            }
            float cyo = kind == 2 ? 0.22f : 0.10f;
            Cloud(g, x + s * 0.08f, y + s * cyo, s * 0.84f, cloud, mono);
            if (kind == 3) { for (int i = 0; i < 2; i++) Line(g, cloud, s * 0.07f, x + s * (0.18f + i * 0.08f), y + s * (0.78f + i * 0.13f), x + s * (0.86f - i * 0.04f), y + s * (0.78f + i * 0.13f)); }
            if (kind == 4) { for (int i = 0; i < 3; i++) { float rx = x + s * (0.30f + i * 0.2f); Line(g, rain, s * 0.07f, rx, y + s * 0.68f, rx - s * 0.08f, y + s * 0.92f); } }
            if (kind == 5) { br.Color = F(mono ? monoColor : Color.White); for (int i = 0; i < 3; i++) { float rx = x + s * (0.28f + i * 0.2f); g.FillEllipse(br, rx - s * 0.05f, y + s * (0.74f + (i % 2) * 0.1f), s * 0.11f, s * 0.11f); } }
            if (kind == 6)
            {
                br.Color = F(sun);
                g.FillPolygon(br, new[] { new PointF(x + s * 0.52f, y + s * 0.58f), new PointF(x + s * 0.36f, y + s * 0.82f), new PointF(x + s * 0.5f, y + s * 0.82f), new PointF(x + s * 0.42f, y + s * 1.0f), new PointF(x + s * 0.66f, y + s * 0.74f), new PointF(x + s * 0.52f, y + s * 0.74f), new PointF(x + s * 0.6f, y + s * 0.58f) });
            }
        }

        void Sun(Graphics g, float cx, float cy, float r, Color c)
        {
            br.Color = F(c);
            g.FillEllipse(br, cx - r * 0.55f, cy - r * 0.55f, r * 1.1f, r * 1.1f);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                Line(g, c, Math.Max(1.2f, r * 0.14f), cx + (float)Math.Cos(a) * r * 0.78f, cy + (float)Math.Sin(a) * r * 0.78f, cx + (float)Math.Cos(a) * r * 1.0f, cy + (float)Math.Sin(a) * r * 1.0f);
            }
        }

        void Moon(Graphics g, float cx, float cy, float r, Color c)
        {
            using (var a = new GraphicsPath())
            using (var b = new GraphicsPath())
            {
                a.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                b.AddEllipse(cx - r * 0.35f, cy - r * 1.25f, r * 2, r * 2);
                using (var reg = new Region(a))
                {
                    reg.Exclude(b);
                    br.Color = F(c);
                    g.FillRegion(br, reg);
                }
            }
        }

        void Cloud(Graphics g, float x, float y, float w, Color c, bool mono)
        {
            float h = w * 0.62f;
            using (var p = new GraphicsPath(FillMode.Winding))
            {
                p.AddEllipse(x, y + h * 0.38f, w * 0.44f, h * 0.58f);
                p.AddEllipse(x + w * 0.2f, y + h * 0.02f, w * 0.52f, h * 0.82f);
                p.AddEllipse(x + w * 0.52f, y + h * 0.28f, w * 0.48f, h * 0.68f);
                using (var rp = RR(new RectangleF(x + w * 0.16f, y + h * 0.5f, w * 0.68f, h * 0.46f), 2)) p.AddPath(rp, false);
                br.Color = F(c);
                g.FillPath(br, p);
            }
        }

        // ───────────── буфер обміну ─────────────
        void DrawClips(Graphics g)
        {
            Txt(g, clips.Count == 0 ? L.T("Порожньо") : L.T("Записів: ") + clips.Count, fS, T.Sub, new RectangleF(18, 48, 200, 26), 0);
            if (clips.Count == 0)
            {
                Glyph(g, "", 34, A(T.Sub, 120), 250, 160);
                Txt(g, L.T("Скопіюйте текст — він з'явиться тут"), fT, T.Sub, new RectangleF(16, 196, 468, 22), 1);
                Txt(g, L.T("Клік — скопіювати знову · правий клік — видалити"), fXS, A(T.Sub, 110), new RectangleF(16, 218, 468, 18), 1);
                return;
            }
            Chip(g, new RectangleF(398, 50, 86, 24), L.T("Очистити"), "clr", () => { clips.Clear(); clipScroll = 0; });
            clipScroll = Math.Max(0, Math.Min(Math.Max(0, clips.Count - 5), clipScroll));
            for (int i = 0; i < 5 && clipScroll + i < clips.Count; i++)
            {
                int idx = clipScroll + i;
                var c = clips[idx];
                var r = new RectangleF(16, 82 + i * 44, 462, 40);
                string id = "clip" + idx;
                bool hot = Hot(id) || Hot("del" + idx);
                Fill(g, hot ? A(T.Accent, T.Light ? 30 : 45) : T.Card, r, 13);
                Txt(g, Short(c.Text, 120), fT, T.Fg, new RectangleF(30, r.Y, 350, 40), 0);
                if (hot)
                {
                    var dr = new RectangleF(r.Right - 38, r.Y + 6, 28, 28);
                    Txt(g, L.T("копіювати"), fXS, T.Sub, new RectangleF(r.Right - 120, r.Y, 78, 40), 2);
                    if (Hot("del" + idx)) Fill(g, A(Theme.Hex("#FF453A"), 70), dr, 14);
                    Glyph(g, "", 11, T.Fg, dr.X + 14, dr.Y + 14);
                    Clip cc = c;
                    Z(r, id, () => { CopyBack(cc); Activity("", L.T("Скопійовано знову"), null, -1, T.Accent, 1000); });
                    Z(dr, "del" + idx, () => clips.Remove(cc));
                }
                else
                {
                    Txt(g, Ago(c.At), fXS, T.Sub, new RectangleF(r.Right - 96, r.Y, 84, 40), 2);
                    Clip cc = c;
                    Z(r, id, () => { CopyBack(cc); Activity("", L.T("Скопійовано знову"), null, -1, T.Accent, 1000); });
                }
            }
            if (clips.Count > 5)
            {
                float trackH = 216, th = trackH * 5 / clips.Count;
                float ty = 82 + (trackH - th) * clipScroll / Math.Max(1, clips.Count - 5);
                Fill(g, A(T.Fg, 60), new RectangleF(482, ty, 3, th), 1.5f);
            }
        }

        static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalSeconds < 60) return L.T("щойно");
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + L.T(" хв");
            if (d.TotalHours < 24) return (int)d.TotalHours + L.T(" год");
            return t.ToString("dd.MM");
        }

        // ───────────── нотатки ─────────────
        void DrawNotes(Graphics g)
        {
            Txt(g, L.T("Зберігаються автоматично"), fS, T.Sub, new RectangleF(18, 48, 300, 26), 0);
            Chip(g, new RectangleF(398, 50, 86, 24), L.T("Копіювати"), "ncopy", () =>
            {
                if (notes.Length == 0) return;
                try { ignoreClip = true; Clipboard.SetText(notes); } catch { ignoreClip = false; }
            });
            var card = new RectangleF(16, 82, 468, 220);
            Fill(g, Theme.Mix(T.Bg1, T.Light ? Color.Black : Color.White, T.Light ? 0.05f : 0.09f), card, 16);
            if (!overlay.Visible)
            {
                if (notes.Length == 0) Txt(g, L.T("Напишіть тут що завгодно…"), fT, T.Sub, new RectangleF(28, 92, 440, 22), 0);
                else { br.Color = F(T.Fg); g.DrawString(notes, fNote, br, new RectangleF(28, 93, 446, 198), sfWrap); }
            }
        }

        // ───────────── таймер ─────────────
        void DrawTimer(Graphics g)
        {
            float cx = 104, cy = 178, r = 72;
            double show = swMode ? SwElapsed : TimerRemaining;
            float v = swMode ? (float)(SwElapsed % 60 / 60) : (float)(TimerRemaining / Math.Max(1, tmTotal));
            Ring(g, cx, cy, r, 9, v, T.Accent);
            Txt(g, Clock(show), fBig, T.Fg, new RectangleF(cx - 80, cy - 26, 160, 44), 1);
            string st = swMode ? (swRun ? L.T("секундомір") : swAcc > 0 ? L.T("на паузі") : L.T("секундомір")) : (tmRun ? L.T("до кінця") : tmLeft < tmTotal ? L.T("на паузі") : L.T("таймер"));
            Txt(g, st, fXS, T.Sub, new RectangleF(cx - 60, cy + 16, 120, 18), 1);

            // перемикач режимів
            var seg = new RectangleF(204, 52, 280, 30);
            Fill(g, T.Card, seg, 15);
            var s1 = new RectangleF(206, 54, 137, 26); var s2 = new RectangleF(345, 54, 137, 26);
            Fill(g, A(T.Accent, 70), swMode ? s2 : s1, 13);
            Txt(g, L.T("Таймер"), fS, T.Fg, s1, 1); Txt(g, L.T("Секундомір"), fS, T.Fg, s2, 1);
            Z(s1, "m1", () => swMode = false); Z(s2, "m2", () => swMode = true);

            if (!swMode)
            {
                int[] pr = { 1, 3, 5, 10, 15, 25, 30, 45, 60 };
                for (int i = 0; i < 9; i++)
                {
                    int mins = pr[i];
                    var rr = new RectangleF(204 + (i % 3) * 95, 92 + (i / 3) * 36, 89, 30);
                    Chip(g, rr, mins + L.T(" хв"), "p" + i, () => TimerPreset(mins), tmRun && Math.Abs(tmTotal - mins * 60) < 1);
                }
                Chip(g, new RectangleF(204, 202, 89, 30), L.T("+1 хв"), "a1", () => TimerAdd(60));
                Chip(g, new RectangleF(299, 202, 89, 30), L.T("+5 хв"), "a5", () => TimerAdd(300));
                Chip(g, new RectangleF(394, 202, 90, 30), L.T("−1 хв"), "a-1", () => TimerAdd(-Math.Min(60, (int)TimerRemaining - 1)));
            }
            else
            {
                Txt(g, L.T("Секундомір працює і тоді,"), fS, T.Sub, new RectangleF(204, 110, 280, 20), 0);
                Txt(g, L.T("коли острів згорнуто — час видно"), fS, T.Sub, new RectangleF(204, 130, 280, 20), 0);
                Txt(g, L.T("прямо в пілюлі."), fS, T.Sub, new RectangleF(204, 150, 280, 20), 0);
                Txt(g, Clock(SwElapsed, true), fH, T.Fg, new RectangleF(204, 186, 280, 26), 0);
            }

            bool running = swMode ? swRun : tmRun;
            var b1 = new RectangleF(204, 254, 136, 44);
            Fill(g, Hot("go") ? Theme.Mix(T.Accent, Color.White, 0.15f) : T.Accent, b1, 16);
            Txt(g, running ? L.T("Пауза") : L.T("Старт"), fB, OnAccent, b1, 1);
            Z(b1, "go", TimerStartPause);
            Chip(g, new RectangleF(348, 254, 136, 44), L.T("Скинути"), "rs", TimerReset);
        }

        // ───────────── система ─────────────
        void DrawSystem(Graphics g)
        {
            var ps = SystemInformation.PowerStatus;
            bool bat = ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            double diskUsed = diskTotal > 0 ? 1 - diskFree / diskTotal : 0;
            SysRing(g, 0, sys.Cpu / 100f, (int)sys.Cpu + "%", L.T("Процесор"));
            SysRing(g, 1, sys.Ram / 100f, (int)sys.Ram + "%", sys.RamUsedGb.ToString("0.0") + L.T(" з ") + sys.RamTotalGb.ToString("0") + L.T(" ГБ"));
            SysRing(g, 2, (float)diskUsed, (int)(diskUsed * 100) + "%", L.T("Диск: ") + diskFree.ToString("0") + L.T(" ГБ вільно"));
            if (bat) SysRing(g, 3, ps.BatteryLifePercent, (int)Math.Round(ps.BatteryLifePercent * 100) + "%", ps.PowerLineStatus == PowerLineStatus.Online ? L.T("Заряджається") : L.T("Батарея"));
            else SysRing(g, 3, ownMem / (100f * 1048576), (ownMem / 1048576) + "", L.T("Крапля, МБ ОЗП"));

            var up = TimeSpan.FromMilliseconds(Native.GetTickCount64());
            string upS = up.TotalDays >= 1 ? (int)up.TotalDays + L.T(" д ") + up.Hours + L.T(" год") : up.Hours + L.T(" год ") + up.Minutes + L.T(" хв");
            string info = "↓ " + SysInfo.Speed(sys.NetDown) + "    ↑ " + SysInfo.Speed(sys.NetUp) + L.T("    ·    Працює ") + upS;
            if (bat) info += L.T("    ·    Крапля ") + (ownMem / 1048576) + L.T(" МБ");
            Txt(g, info, fXS, T.Sub, new RectangleF(16, 146, 468, 20), 1);

            DrawSysTiles(g);
        }

        void SysRing(Graphics g, int i, float v, string value, string label)
        {
            float cx = 16 + 58.5f + i * 117, cy = 88;
            Color c = v > 0.85f ? Theme.Hex("#FF453A") : T.Accent;
            Ring(g, cx, cy, 28, 6, v, c);
            Txt(g, value, fB, T.Fg, new RectangleF(cx - 30, cy - 12, 60, 24), 1);
            Txt(g, label, fXS, T.Sub, new RectangleF(cx - 58, 122, 116, 18), 1);
        }

        void QuickAction(int i)
        {
            pinned = false;
            Collapse();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Thread.Sleep(350);
                try
                {
                    switch (i)
                    {
                        case 0: BeginInvoke(new Action(() => OpenSnip(false))); break;
                        case 1: Native.PressKeys(0x5B, 0x10, 0x52); break; // Win+Shift+R — запис у «Ножицях» Windows 11
                        case 2: Process.Start("ms-availablenetworks:"); break;
                        case 3: Process.Start("ms-settings:bluetooth"); break;
                        case 4: Process.Start("sndvol.exe"); break;
                        case 5: Process.Start("calc.exe"); break;
                        case 6: Process.Start("taskmgr.exe"); break;
                        case 7: Native.LockWorkStation(); break;
                    }
                }
                catch { }
            });
        }

        // ───────────── вигляд ─────────────
        void DrawLook(Graphics g)
        {
            string hoverName = null;
            int n = Theme.Presets.Length;
            for (int i = 0; i <= n; i++)
            {
                int k = i == n ? -1 : i;
                Theme th = k >= 0 ? Theme.Presets[k] : Theme.Custom(Color.FromArgb(S.CustomBg), Color.FromArgb(S.CustomAccent));
                float cx = 33 + i * 43, cy = 94;
                var r = new RectangleF(cx - 17, cy - 17, 34, 34);
                bool sel = S.Theme == k, hot = Hot("th" + i);
                if (hot) hoverName = L.T(th.Name);
                if (sel || hot) { pen.Width = 2; pen.Color = F(sel ? T.Accent : A(T.Fg, 90)); g.DrawEllipse(pen, cx - 20, cy - 20, 40, 40); }
                using (var lg = new LinearGradientBrush(r, F(th.Bg1), F(th.Bg2), 90f)) g.FillEllipse(lg, r);
                if (th.Light || Theme.IsLight(th.Bg1)) { pen.Width = 1; pen.Color = F(Color.FromArgb(50, 0, 0, 0)); g.DrawEllipse(pen, r); }
                else { pen.Width = 1; pen.Color = F(Color.FromArgb(50, 255, 255, 255)); g.DrawEllipse(pen, r); }
                br.Color = F(th.Accent);
                g.FillEllipse(br, cx - 5, cy - 5, 10, 10);
                if (k < 0) Glyph(g, "", 9, th.Light ? Color.Black : Color.White, cx + 10, cy + 10);
                Z(new RectangleF(cx - 22, cy - 22, 44, 44), "th" + i, () => { S.Theme = k; ApplyTheme(); });
            }
            Txt(g, L.T("Тема: ") + (hoverName ?? L.T(T.Name)), fB, T.Fg, new RectangleF(18, 48, 240, 24), 0);
            Chip(g, new RectangleF(364, 48, 120, 26), L.T("Ще") + "  ›", "more", () => { lookPage = 1; editingCity = false; });

            Chip(g, new RectangleF(16, 124, 96, 28), L.T("Свій фон"), "cbg", () => BeginInvoke(new Action(() => PickColor(true))));
            Chip(g, new RectangleF(118, 124, 110, 28), L.T("Свій акцент"), "cac", () => BeginInvoke(new Action(() => PickColor(false))));
            Chip(g, new RectangleF(234, 124, 124, 28), L.T("Прозорість ") + (100 - S.Opacity) + "%", "op", () =>
            {
                S.Opacity = S.Opacity <= 70 ? 100 : S.Opacity - 10; S.Save();
            });
            string[] sizes = { "88%", "100%", "115%" };
            Chip(g, new RectangleF(364, 124, 120, 28), L.T("Масштаб ") + sizes[S.SizeMode], "sz", () =>
            {
                S.SizeMode = (S.SizeMode + 1) % 3; S.Save(); UpdateScale(); if (overlay.Visible) overlay.Hide();
            });

            float y0 = 162;
            Toggle(g, 20, y0, 226, L.T("Секунди на годиннику"), S.Seconds, "t1", () => { S.Seconds = !S.Seconds; S.Save(); });
            Toggle(g, 20, y0 + 26, 226, L.T("Персонаж «Очі»"), S.Eyes, "t2", () => { S.Eyes = !S.Eyes; S.Save(); });
            Toggle(g, 20, y0 + 52, 226, L.T("Погода в пілюлі"), S.WeatherInPill, "t3", () => { S.WeatherInPill = !S.WeatherInPill; S.Save(); });
            Toggle(g, 20, y0 + 78, 226, L.T("Форма «виріз» (як MacBook)"), S.Notch, "t4", () => { S.Notch = !S.Notch; S.Save(); });
            Toggle(g, 258, y0, 226, L.T("Текст пісень"), S.Lyrics, "t5", () => { S.Lyrics = !S.Lyrics; S.Save(); if (S.Lyrics) lyrics.Load(media.Info); });
            Toggle(g, 258, y0 + 26, 226, L.T("Рядок пісні в пілюлі"), S.LyricsInPill, "t6", () => { S.LyricsInPill = !S.LyricsInPill; S.Save(); });
            Toggle(g, 258, y0 + 52, 226, L.T("Ховати в іграх і фільмах"), S.HideFullscreen, "t7", () => { S.HideFullscreen = !S.HideFullscreen; S.Save(); });
            Toggle(g, 258, y0 + 78, 226, L.T("Відкривати кліком"), S.ClickToOpen, "t8", () => { S.ClickToOpen = !S.ClickToOpen; S.Save(); });

            // мова інтерфейсу: клік — наступна мова
            var lc = new RectangleF(192, 270, 150, 26);
            Fill(g, Hot("lang") ? A(T.Fg, T.Light ? 26 : 40) : T.Card, lc, 13);
            Glyph(g, "", 12, T.Accent, lc.X + 16, lc.Y + 13);
            Txt(g, L.Names[L.Cur], fS, T.Fg, new RectangleF(lc.X + 28, lc.Y, lc.Width - 34, lc.Height), 0);
            Z(lc, "lang", () => SetLanguage((L.Cur + 1) % L.Codes.Length));

            var cf = new RectangleF(16, 270, 168, 26);
            Fill(g, Theme.Mix(T.Bg1, T.Light ? Color.Black : Color.White, T.Light ? 0.05f : 0.09f), cf, 8);
            if (!(editingCity && overlay.Visible))
            {
                Glyph(g, "", 11, T.Sub, cf.X + 13, cf.Y + 13);
                Txt(g, cityStatus ?? S.City, fT, cityStatus != null ? T.Sub : T.Fg, new RectangleF(cf.X + 24, cf.Y, cf.Width - 46, cf.Height), 0);
                Glyph(g, "", 11, T.Sub, cf.Right - 14, cf.Y + 13);
                Z(cf, "city", () => { editingCity = true; cityStatus = null; });
            }
            Toggle(g, 350, 271, 134, L.T("Автозапуск"), autoCache, "t9", () => { Settings.Autostart = !autoCache; autoCache = Settings.Autostart; BuildTrayMenu(); });
        }
    }
}
