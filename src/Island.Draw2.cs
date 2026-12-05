using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Windows.Devices.Radios;

namespace Kraplia
{
    partial class Island
    {
        // ───────────── «рідке скло»: блік зверху і світлий контур ─────────────
        void LiquidGloss(Graphics g, GraphicsPath path, float w, float h, float r)
        {
            var saved = g.Clip;
            g.SetClip(path, CombineMode.Intersect);
            float gh = Math.Max(10, Math.Min(h * 0.55f, 60));
            using (var lg = new LinearGradientBrush(new RectangleF(0, -1, w, gh + 2), Color.FromArgb((int)(70 * alpha), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillRectangle(lg, 0, 0, w, gh);
            g.Clip = saved; saved.Dispose();
            using (var lg = new LinearGradientBrush(new RectangleF(0, 0, w, h + 1), Color.FromArgb(150, 255, 255, 255), Color.FromArgb(30, 255, 255, 255), 90f))
            using (var p = new Pen(lg, 1.2f))
                g.DrawPath(p, path);
        }

        // ───────────── ігровий режим ─────────────
        string GameText()
        {
            string s = gameFps >= 0 ? (int)Math.Round(gameFps) + " FPS   " : "";
            s += L.T("ЦП") + " " + (int)sys.Cpu + "%";
            if (gpu.Value >= 0) s += "   " + L.T("ГП") + " " + (int)gpu.Value + "%";
            return s;
        }

        string GameRest()
        {
            string rest = L.T("ЦП") + " " + (int)sys.Cpu + "%";
            if (gpu.Value >= 0) rest += "   " + L.T("ГП") + " " + (int)gpu.Value + "%";
            return rest;
        }

        void DrawGamePill(Graphics g)
        {
            const float cy = PILL_H / 2;
            Glyph(g, "", 15, T.Accent, 22, cy);
            float x = 40;
            if (gameFps >= 0)
            {
                string f = (int)Math.Round(gameFps) + " FPS";
                Color fc = gameFps >= 55 ? Green : gameFps >= 30 ? Color.FromArgb(255, 255, 214, 10) : Red;
                Txt(g, f, fPill, fc, new RectangleF(x, 0, 90, PILL_H), 0);
                x += Measure(f, fPill) + 14;
            }
            string rest = GameRest();
            Txt(g, rest, fPill, T.Fg, new RectangleF(x, 0, cw - x - 12, PILL_H), 0);
        }

        // ───────────── значок Claude (помаранчева «зірочка») ─────────────
        void ClaudeMark(Graphics g, float cx, float cy, float r, Color c)
        {
            pen.Color = F(c); pen.Width = r * 0.32f;
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 6 + Math.PI / 12;
                float dx = (float)Math.Cos(a) * r, dy = (float)Math.Sin(a) * r;
                g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
            }
        }

        // ───────────── пошук ─────────────
        void DrawSearch(Graphics g)
        {
            var field = new RectangleF(14, 10, 472, 34);
            Fill(g, Theme.Mix(T.Bg1, T.Bg2, 0.5f), field, 12);
            pen.Width = 1.2f; pen.Color = F(A(T.Accent, 160));
            using (var p = RR(field, 12)) g.DrawPath(pen, p);
            Glyph(g, "", 14, T.Accent, 32, 27);
            if (!overlay.Visible)
            {
                if (searchQ.Length == 0) Txt(g, L.T("Програма, таймер, 2+2…"), fT, T.Sub, new RectangleF(48, 10, 400, 34), 0);
                else Txt(g, searchQ, fT, T.Fg, new RectangleF(48, 10, 400, 34), 0);
            }
            Txt(g, "Esc", fXS, T.Sub, new RectangleF(440, 10, 38, 34), 2);
            for (int i = 0; i < results.Count && i < 6; i++)
            {
                int k = i;
                var it = results[i];
                var r = new RectangleF(14, 54 + i * 40, 472, 36);
                bool sel = i == searchSel, hot = Hot("res" + i);
                if (sel) Fill(g, A(T.Accent, T.Light ? 40 : 60), r, 10);
                else if (hot) Fill(g, T.Card, r, 10);
                Fill(g, sel ? A(T.Accent, 90) : T.Card, new RectangleF(r.X + 8, r.Y + 6, 24, 24), 7);
                Glyph(g, it.Icon, 12, sel ? (T.Light ? T.Fg : Color.White) : T.Accent, r.X + 20, r.Y + 18);
                Txt(g, it.Title, fT, T.Fg, new RectangleF(r.X + 42, r.Y, 300, r.Height), 0);
                if (it.Sub != null) Txt(g, it.Sub, fXS, T.Sub, new RectangleF(r.Right - 140, r.Y, 128, r.Height), 2);
                else if (sel) Txt(g, "Enter", fXS, T.Sub, new RectangleF(r.Right - 80, r.Y, 68, r.Height), 2);
                Z(r, "res" + i, () => RunResult(k));
            }
        }

        // ───────────── музика ─────────────
        void DrawMusic(Graphics g)
        {
            var m = media.Info;
            var card = new RectangleF(16, 52, 228, 250);
            Fill(g, T.Card, card, 20);
            if (!m.HasSession)
            {
                Fill(g, A(T.Accent, 50), new RectangleF(104, 120, 52, 52), 16);
                Glyph(g, "", 22, T.Accent, 130, 146);
                Txt(g, L.T("Нічого не грає"), fB, T.Fg, new RectangleF(16, 182, 228, 22), 1);
            }
            else
            {
                if (m.Art != null) Img(g, m.Art, new RectangleF(28, 64, 64, 64), 14);
                else { Fill(g, A(T.Accent, 70), new RectangleF(28, 64, 64, 64), 14); Glyph(g, "", 24, Color.White, 60, 96); }
                Txt(g, m.Title.Length > 0 ? m.Title : L.T("Без назви"), fH, T.Fg, new RectangleF(100, 64, 136, 22), 0);
                Txt(g, m.Artist, fS, T.Sub, new RectangleF(100, 86, 136, 18), 0);
                var ic = AppIcons.Cached(m.App);
                if (ic != null) Img(g, ic, new RectangleF(100, 108, 14, 14), 3);
                Txt(g, AppName(m.App), fXS, T.Sub, new RectangleF(ic != null ? 118 : 100, 107, 118, 16), 0);

                double pos = m.Position;
                if (m.DurSec > 1)
                {
                    Bar(g, 28, 150, 204, (float)(pos / m.DurSec), T.Fg, 4);
                    Txt(g, Clock(pos), fXS, T.Sub, new RectangleF(28, 156, 80, 16), 0);
                    Txt(g, "−" + Clock(m.DurSec - pos), fXS, T.Sub, new RectangleF(152, 156, 80, 16), 2);
                    var seek = Z(new RectangleF(24, 142, 212, 14), "seek", null);
                    double dur = m.DurSec;
                    seek.Down = (x, y) => media.Seek(Clamp01((x - 28) / 204f) * dur);
                }
                float cx = 130, cy = 200;
                BtnIcon(g, "", 16, cx - 52, cy, "prev", media.Prev);
                var play = new RectangleF(cx - 19, cy - 19, 38, 38);
                Fill(g, Hot("play") ? Theme.Mix(T.Accent, Color.White, 0.15f) : T.Accent, play, 19);
                Glyph(g, m.Playing ? "" : "", 15, OnAccent, m.Playing ? cx : cx + 1, cy);
                Z(play, "play", media.Toggle);
                BtnIcon(g, "", 16, cx + 52, cy, "next", media.Next);
            }
            // гучність
            float v = Math.Max(0, lastVol); bool mute = lastMute;
            BtnIcon(g, mute ? "" : "", 14, 40, 262, "mute2", () => { vol.Muted = !vol.Muted; lastMute = vol.Muted; volQuietUntil = DateTime.Now.AddMilliseconds(400); });
            Bar(g, 62, 262, 164, mute ? 0 : v, T.Accent, 5);
            if (!mute) Fill(g, Color.White, new RectangleF(62 + 164 * v - 6, 256, 12, 12), 6);
            var vz = Z(new RectangleF(56, 250, 176, 24), "vol2", null);
            vz.Drag = (x, y) => { float nv = Clamp01((x - 62) / 164f); vol.Level = nv; lastVol = nv; volQuietUntil = DateTime.Now.AddMilliseconds(600); };
            vz.Wheel = d => { volQuietUntil = DateTime.Now.AddMilliseconds(600); ChangeVolume(d * 0.02f); };
            Txt(g, mute ? L.T("вимк.") : (int)Math.Round(v * 100) + "%", fXS, T.Sub, new RectangleF(28, 278, 204, 18), 1);

            // текст пісні: кілька рядків, поточний — по центру й акцентом
            var lr = new RectangleF(252, 52, 232, 250);
            Fill(g, T.Card, lr, 20);
            if (!m.HasSession) return;
            if (!S.Lyrics) { Txt(g, L.T("Текст пісень"), fS, T.Sub, lr, 1); return; }
            int cur = lyrics.IndexAt(m.Position);
            if (lyrics.Count == 0) { Txt(g, lyrics.Status.Length > 0 ? lyrics.Status : L.T("Текст не знайдено"), fS, T.Sub, lr, 1); return; }
            var saved = g.Clip;
            using (var cp = RR(lr, 20)) g.SetClip(cp, CombineMode.Intersect);
            float lineH = 30, mid = lr.Y + lr.Height / 2;
            for (int d = -3; d <= 3; d++)
            {
                int i = cur + d;
                if (i < 0 || i >= lyrics.Count) continue;
                string line = lyrics.Line(i);
                float y = mid + d * lineH - lineH / 2;
                float fade = 1 - Math.Abs(d) / 4.5f;
                Color c = d == 0 ? T.Accent : A(T.Fg, (int)(T.Fg.A * 0.55f * fade));
                Txt(g, line.Length == 0 ? "♪" : line, d == 0 ? fB : fS, c, new RectangleF(lr.X + 14, y, lr.Width - 28, lineH), 0);
            }
            g.Clip = saved; saved.Dispose();
        }

        // ───────────── система: справжні перемикачі ─────────────
        void DrawSysTiles(Graphics g)
        {
            string[] ic = { "", "", "", "", "", "", "", "" };
            string[] nm = { "Wi‑Fi", "Bluetooth", L.T("Темна тема"), L.T("Мікрофон"), L.T("Знімок екрана"), L.T("Запис екрана"), L.T("Калькулятор"), L.T("Заблокувати") };
            for (int i = 0; i < 8; i++)
            {
                int k = i;
                var r = new RectangleF(16 + (i % 4) * 119, 174 + (i / 4) * 64, 111, 58);
                bool hot = Hot("act" + i);
                int state = i == 0 ? wifiState : i == 1 ? btState : i == 2 ? (darkCache ? 1 : 0) : i == 3 ? (micMuted ? 0 : 1) : -1;
                bool on = state == 1;
                Color bgc = on ? (hot ? Theme.Mix(T.Accent, Color.White, 0.12f) : T.Accent) : hot ? A(T.Accent, T.Light ? 35 : 55) : T.Card;
                Fill(g, bgc, r, 16);
                Color fc = on ? OnAccent : T.Fg;
                string glyph = i == 3 && micMuted ? "" : ic[i];
                Glyph(g, glyph, 18, on ? fc : (hot ? T.Fg : T.Accent), r.X + r.Width / 2, r.Y + 21);
                Txt(g, nm[i], fXS, fc, new RectangleF(r.X, r.Y + 34, r.Width, 18), 1);
                Z(r, "act" + i, () => SysTile(k));
            }
        }

        void SysTile(int i)
        {
            switch (i)
            {
                case 0: ToggleRadio(RadioKind.WiFi); break;
                case 1: ToggleRadio(RadioKind.Bluetooth); break;
                case 2: darkCache = !darkCache; bool d = darkCache; System.Threading.ThreadPool.QueueUserWorkItem(delegate { Toggles.DarkMode = d; }); break;
                case 3: mic.Muted = !mic.Muted; micMuted = mic.Muted; break;
                case 4: QuickAction(0); break;
                case 5: QuickAction(1); break;
                case 6: QuickAction(5); break;
                case 7: QuickAction(7); break;
            }
        }

        // ───────────── вигляд, друга сторінка ─────────────
        void DrawLook2(Graphics g)
        {
            Txt(g, L.T("Ще налаштування"), fB, T.Fg, new RectangleF(18, 48, 240, 26), 0);
            Chip(g, new RectangleF(364, 48, 120, 26), "‹  " + L.T("Назад"), "back", () => { lookPage = 0; });

            float y0 = 86;
            Toggle(g, 20, y0, 226, L.T("Ігровий режим (FPS)"), S.GameMode, "g1", () =>
            {
                S.GameMode = !S.GameMode; S.Save();
                if (S.GameMode && FpsMonitor.IsAdmin) fpsMon.Start();
            });
            Toggle(g, 20, y0 + 26, 226, L.T("Віджети на робочому столі"), S.Widgets, "g2", () => { S.Widgets = !S.Widgets; S.Save(); UpdateWidgets(); BuildTrayMenu(); });
            Toggle(g, 258, y0, 226, L.T("Тягнеться до курсора"), S.StretchToCursor, "g3", () => { S.StretchToCursor = !S.StretchToCursor; S.Save(); });
            string[] snow = { L.T("Сніг: авто (грудень–січень)"), L.T("Сніг: завжди"), L.T("Сніг: вимкнено") };
            Toggle(g, 258, y0 + 26, 226, snow[Math.Max(0, Math.Min(2, S.Snow))], SnowSeason, "g4", () => { S.Snow = (S.Snow + 1) % 3; S.Save(); });

            // FPS потребує прав адміністратора
            var fr = new RectangleF(16, 150, 468, 40);
            Fill(g, T.Card, fr, 14);
            Glyph(g, "", 15, T.Accent, fr.X + 20, fr.Y + 20);
            if (FpsMonitor.IsAdmin)
                Txt(g, fpsMon.Running || fpsMon.Error == null ? L.T("FPS у пілюлі працює") : L.T("FPS: не вдалося запустити лічильник") + " (" + fpsMon.Error + ")", fS, T.Fg, new RectangleF(fr.X + 38, fr.Y, 420, fr.Height), 0);
            else
            {
                Txt(g, L.T("FPS потребує прав адміністратора"), fS, T.Fg, new RectangleF(fr.X + 38, fr.Y, 260, fr.Height), 0);
                Chip(g, new RectangleF(fr.Right - 150, fr.Y + 7, 142, 26), L.T("Перезапустити"), "admin", () => BeginInvoke(new Action(RestartAsAdmin)));
            }

            // Claude Code
            var cr = new RectangleF(16, 198, 468, 40);
            Fill(g, T.Card, cr, 14);
            ClaudeMark(g, cr.X + 20, cr.Y + 20, 8, ClaudeOrange);
            Txt(g, L.T("Сповіщення Claude Code на острові"), fS, T.Fg, new RectangleF(cr.X + 38, cr.Y, 280, cr.Height), 0);
            Chip(g, new RectangleF(cr.Right - 150, cr.Y + 7, 142, 26), L.T("Підключити"), "claude", ConnectClaude);

            // клавіші, щоб закрити Краплю
            var qr = new RectangleF(16, 246, 468, 40);
            Fill(g, T.Card, qr, 14);
            Glyph(g, "\uE765", 15, T.Accent, qr.X + 20, qr.Y + 20);
            string hk = S.QuitHotkey.Length > 0 ? Hotkeys.Display(S.QuitHotkey) : L.T("вимкнено");
            if (S.QuitHotkey.Length > 0 && !quitKeyOk) hk += "  ·  " + L.T("зайнято іншою програмою");
            Txt(g, L.T("Закрити Краплю") + ":  " + hk, fS, quitKeyOk ? T.Fg : Red, new RectangleF(qr.X + 38, qr.Y, 270, qr.Height), 0);
            Chip(g, new RectangleF(qr.Right - 150, qr.Y + 7, 142, 26), L.T("Змінити"), "quitkey", () => BeginInvoke(new Action(ChangeQuitHotkey)));
        }

        // ───────────── вкладка «ШІ»: Claude і Gemini ─────────────
        /// Чотирипроменева «іскра» (значок вкладки ШІ і Gemini-картки).
        void Sparkle(Graphics g, float cx, float cy, float r, Color c, bool gradient)
        {
            using (var p = new GraphicsPath())
            {
                float k = r * 0.12f;
                var top = new PointF(cx, cy - r); var right = new PointF(cx + r, cy); var bottom = new PointF(cx, cy + r); var left = new PointF(cx - r, cy);
                p.AddBezier(top, new PointF(cx + k, cy - k), new PointF(cx + k, cy - k), right);
                p.AddBezier(right, new PointF(cx + k, cy + k), new PointF(cx + k, cy + k), bottom);
                p.AddBezier(bottom, new PointF(cx - k, cy + k), new PointF(cx - k, cy + k), left);
                p.AddBezier(left, new PointF(cx - k, cy - k), new PointF(cx - k, cy - k), top);
                p.CloseFigure();
                if (gradient)
                    using (var lg = new LinearGradientBrush(new RectangleF(cx - r, cy - r, r * 2, r * 2), F(Theme.Hex("#4C8DFF")), F(Theme.Hex("#B36BFF")), 45f))
                        g.FillPath(lg, p);
                else { br.Color = F(c); g.FillPath(br, p); }
            }
        }

        void OpenAi(int k)
        {
            var scr = Screen.FromHandle(Handle).WorkingArea;
            int w = (int)(460 * scale);
            int top = winY + (int)((TopGap + PILL_H + 12) * scale);
            int h = Math.Min((int)(720 * scale), scr.Bottom - top - 12);
            int x = winX + Width / 2 - w / 2;
            x = Math.Max(scr.Left + 8, Math.Min(scr.Right - w - 8, x));
            if (expanded) Collapse();
            AiWindows.Open(k, new Rectangle(x, top, w, Math.Max(300, h)));
        }

        void DrawAi(Graphics g)
        {
            string[] about = { L.T("Чат із ШІ від Anthropic"), L.T("Чат із ШІ від Google") };
            for (int k = 0; k < 2; k++)
            {
                int kk = k;
                var r = new RectangleF(16 + k * 240, 52, 228, 178);
                Fill(g, T.Card, r, 20);
                float icx = r.X + 34, icy = r.Y + 36;
                if (k == 0) { Fill(g, A(ClaudeOrange, 45), new RectangleF(icx - 18, icy - 18, 36, 36), 12); ClaudeMark(g, icx, icy, 10, ClaudeOrange); }
                else { Fill(g, A(Theme.Hex("#6C7CFF"), 40), new RectangleF(icx - 18, icy - 18, 36, 36), 12); Sparkle(g, icx, icy, 12, Color.White, true); }
                Txt(g, AiWindows.Names[k], fH, T.Fg, new RectangleF(r.X + 62, r.Y + 16, 150, 24), 0);
                Txt(g, AiWindows.Hosts[k], fXS, T.Sub, new RectangleF(r.X + 62, r.Y + 38, 150, 18), 0);

                bool open = AiWindows.IsOpen(k), wait = AiWindows.IsWaiting(k);
                string st = wait ? L.T("Відкривається…") : open ? L.T("Відкрито під островом") : about[k];
                Txt(g, st, fS, open || wait ? T.Accent : T.Sub, new RectangleF(r.X + 18, r.Y + 70, 196, 40), 0);

                if (open)
                {
                    Chip(g, new RectangleF(r.X + 16, r.Y + 126, 112, 34), L.T("Показати"), "ai" + k, () => OpenAi(kk), true);
                    Chip(g, new RectangleF(r.X + 134, r.Y + 126, 78, 34), L.T("Закрити"), "aic" + k, () => AiWindows.Close(kk));
                }
                else Chip(g, new RectangleF(r.X + 16, r.Y + 126, 196, 34), L.T("Відкрити"), "ai" + k, () => OpenAi(kk), true);
            }

            var ir = new RectangleF(16, 240, 468, 52);
            Fill(g, T.Card, ir, 16);
            Glyph(g, "\uE72E", 15, T.Accent, ir.X + 24, ir.Y + 26);
            Txt(g, L.T("Увійдіть в акаунт прямо на сайті. Крапля не бачить ваших паролів."), fXS, T.Fg, new RectangleF(ir.X + 46, ir.Y + 7, 410, 20), 0);
            Txt(g, L.T("Вікно відкривається під островом, а вхід зберігається."), fXS, T.Sub, new RectangleF(ir.X + 46, ir.Y + 26, 410, 20), 0);
        }
    }
}
