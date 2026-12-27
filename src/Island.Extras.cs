using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Windows.Devices.Radios;

namespace Kraplia
{
    /// Функції з другого відео: пошук, дзвінки, ігровий режим, сніг, «тягнеться до курсора», Claude Code, віджети.
    partial class Island
    {
        static readonly Color Green = Color.FromArgb(255, 48, 209, 88), Red = Color.FromArgb(255, 255, 69, 58), ClaudeOrange = Color.FromArgb(255, 217, 119, 87);

        // ───────────── сповіщення від інших програм ─────────────
        void Notify(string title, string text, string sub, string kind)
        {
            bool claude = kind.StartsWith("claude");
            Activity(claude ? "claude" : "", text.Length > 0 ? text : title, sub.Length > 0 ? sub : null, -1,
                     claude ? ClaudeOrange : T.Accent, claude ? 9000 : 5000);
            if (claude && !expanded) { try { System.Media.SystemSounds.Asterisk.Play(); } catch { } }
        }

        void ConnectClaude()
        {
            string err;
            bool changed = Ipc.InstallClaudeHooks(Application.ExecutablePath, out err);
            if (err != null) Activity("claude", L.T("Не вдалося підключити Claude Code"), null, -1, Red, 4000);
            else Activity("claude", changed ? L.T("Claude Code підключено") : L.T("Claude Code уже підключено"), null, -1, ClaudeOrange, 3500);
        }

        // ───────────── ігровий режим ─────────────
        // Ігровий режим вмикається лише для справжніх ігор: зі Steam, Roblox і Minecraft.
        // Zoom, браузери, плеєри та інші повноекранні програми — не ігри.
        uint lastFgPid; bool lastFgGame; DateTime lastFgCheck;

        bool IsGameWindow()
        {
            try
            {
                var fg = Native.GetForegroundWindow();
                uint pid;
                Native.GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return false;
                // той самий процес — беремо збережену відповідь (для Java перевіряємо заголовок раз на 3 с)
                if (pid == lastFgPid && (DateTime.Now - lastFgCheck).TotalSeconds < 3) { gamePid = (int)pid; return lastFgGame; }
                lastFgPid = pid; lastFgCheck = DateTime.Now;
                lastFgGame = IsGame(Native.ProcessPath(pid), Native.WindowTitle(fg));
                gamePid = (int)pid;
                return lastFgGame;
            }
            catch { return false; }
        }

        internal static bool IsGame(string path, string title)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.Replace('/', '\\').ToLowerInvariant();
            string exe = System.IO.Path.GetFileNameWithoutExtension(p);
            // Steam: усі ігри лежать у папці steamapps\common
            if (p.Contains(@"\steamapps\common\")) return true;
            // Roblox (звичайний і з Microsoft Store), але не інсталятор і не Roblox Studio
            if (exe == "robloxplayerbeta") return true;
            if (p.Contains("robloxcorporation.roblox") && exe != "robloxplayerinstaller") return true;
            // Minecraft: Bedrock / Education і Java (javaw з вікном «Minecraft…»)
            if (exe == "minecraft.windows" || exe == "minecraft.education") return true;
            if ((exe == "javaw" || exe == "java") && title != null && title.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase)) return true;
            // Службові програми ігор (краш-репортери, деінсталятори, лаунчери) — не ігри
            if (exe.StartsWith("crashreport") || exe.StartsWith("uninstall") || exe.StartsWith("unrealcefsubprocess") ||
                exe == "epicwebhelper" || exe == "gamelaunchhelper" || exe == "epicgameslauncher") return false;
            // Epic Games: стандартна папка, список ігор лаунчера і ігри на Unreal Engine (Fortnite тощо)
            if (p.Contains(@"\epic games\") && !p.Contains(@"\epic games\launcher\") && !p.Contains("epic online services")) return true;
            if (exe.EndsWith("-win64-shipping") || exe.EndsWith("-wingdk-shipping")) return true;
            foreach (var dir in EpicDirs()) if (p.StartsWith(dir)) return true;
            // Xbox / PC Game Pass: ігри ставляться в папку XboxGames
            if (p.Contains(@"\xboxgames\") || p.Contains(@"\modifiablewindowsapps\")) return true;
            return false;
        }

        // Папки ігор із лаунчера Epic (C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests\*.item), оновлюються раз на 5 хв
        static List<string> epicDirs = new List<string>();
        static DateTime epicRead = DateTime.MinValue;

        static List<string> EpicDirs()
        {
            if ((DateTime.Now - epicRead).TotalMinutes < 5) return epicDirs;
            epicRead = DateTime.Now;
            var list = new List<string>();
            try
            {
                string md = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
                if (Directory.Exists(md))
                    foreach (var f in Directory.GetFiles(md, "*.item"))
                    {
                        try
                        {
                            string loc = Json.Text(Json.Get(Json.Parse(File.ReadAllText(f)), "InstallLocation"));
                            if (loc.Length > 3) list.Add(loc.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant() + "\\");
                        }
                        catch { }
                    }
            }
            catch { }
            epicDirs = list;
            return list;
        }

        void RestartAsAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath, "--wait-pid " + Process.GetCurrentProcess().Id);
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                Process.Start(psi);
                Log.Write("restarting as administrator");
                ExitApp();
            }
            catch (Win32Exception) { } // користувач скасував запит UAC
            catch { }
        }

        // ───────────── «живий» острів тягнеться до курсора ─────────────
        void StretchLogic(float dt)
        {
            float target = 0, tw = 0, th = 0;
            if (!expanded && S.StretchToCursor && !gameMode && !alarm && shownNow)
            {
                var cp = Cursor.Position;
                float x0 = winX + OX * scale, y0 = winY + OY * scale, w = cw * scale, h = ch * scale;
                float dx = Math.Max(0, Math.Max(x0 - cp.X, cp.X - (x0 + w))), dy = Math.Max(0, Math.Max(y0 - cp.Y, cp.Y - (y0 + h)));
                float dist = (float)Math.Sqrt(dx * dx + dy * dy) / scale;
                if (dist > 0.5f && dist < 120)
                {
                    float pull = 1 - dist / 120f; pull *= pull;
                    target = Math.Max(-12, Math.Min(12, (cp.X - (x0 + w / 2)) / scale * 0.07f)) * pull;
                    tw = 22 * pull; th = 6 * pull;
                }
            }
            pullW = tw; pullH = th;
            stretchV += (300 * (target - stretchX) - 26 * stretchV) * dt; stretchX += stretchV * dt;
            if (Math.Abs(target - stretchX) < 0.05f && Math.Abs(stretchV) < 0.2f) { stretchX = target; stretchV = 0; }
        }

        // ───────────── сніг ─────────────
        bool SnowSeason
        {
            get
            {
                if (S.Snow == 1) return true;
                if (S.Snow == 2) return false;
                var d = DateTime.Now;
                return (d.Month == 12 && d.Day >= 15) || (d.Month == 1 && d.Day <= 15);
            }
        }

        void UpdateSnow(float dt)
        {
            snowing = SnowSeason && !AtBottom && !expanded && shownNow && !gameMode && !searchMode;
            if (!snowing) { if (flakes.Count > 0) flakes.Clear(); return; }
            float W = cw + (PAD + SIDE) * 2;
            while (flakes.Count < 26)
                flakes.Add(new float[] { (float)rnd.NextDouble() * W, (float)rnd.NextDouble() * SNOW_H - SNOW_H, 10 + (float)rnd.NextDouble() * 18,
                                         (float)rnd.NextDouble() * 6.28f, 1.2f + (float)rnd.NextDouble() * 1.8f });
            float left = PAD + SIDE;
            foreach (var f in flakes)
            {
                float y0 = f[1];
                f[1] += f[2] * dt;
                f[3] += dt * 1.3f;
                // сніжинка сіла на острів — шапка снігу трохи росте
                if (!NotchOn && y0 < TopGap && f[1] >= TopGap)
                {
                    float u = (f[0] + (float)Math.Sin(f[3]) * 6 - left) / cw;
                    if (u > 0.04f && u < 0.96f && rnd.NextDouble() < 0.7)
                    {
                        int i = Math.Min(cap.Length - 1, (int)(u * cap.Length));
                        cap[i] = Math.Min(1, cap[i] + 0.09f);
                        f[0] = (float)rnd.NextDouble() * W; f[1] = -6;
                        continue;
                    }
                }
                if (f[1] > SNOW_H + 4) { f[0] = (float)rnd.NextDouble() * W; f[1] = -6; }
            }
        }

        // ───────────── новорічний режим: шапка снігу зверху і гірлянда знизу ─────────────
        readonly float[] cap = new float[48];   // товщина снігу на верхньому краї острова, 0..1
        float beat;                             // «удар» музики для гірлянди
        bool Festive { get { return SnowSeason && shownNow && !gameMode; } }

        void UpdateFestive(float dt)
        {
            if (!Festive)
            {
                for (int i = 0; i < cap.Length; i++) cap[i] = Math.Max(0, cap[i] - dt * 0.5f);  // тане
                beat = 0;
                return;
            }
            // сніг потроху налипає й сам, а сусідні ділянки вирівнюються, як справжній замет
            for (int i = 0; i < cap.Length; i++) cap[i] = Math.Min(1, cap[i] + dt * 0.003f);
            for (int i = 1; i < cap.Length - 1; i++)
            {
                float avg = (cap[i - 1] + cap[i + 1]) / 2;
                cap[i] += (avg - cap[i]) * Math.Min(1, dt * 0.6f);
            }
            float pk = media.Info.Playing ? vol.Peak : 0;
            beat = Math.Max(pk, beat - dt * 2.2f);
        }

        float CapAt(float u)
        {
            float x = Clamp01(u) * (cap.Length - 1);
            int i = (int)x; float k = x - i;
            return i >= cap.Length - 1 ? cap[cap.Length - 1] : cap[i] * (1 - k) + cap[i + 1] * k;
        }

        void DrawSnowCap(Graphics g, float r)
        {
            float x0 = r * 0.55f, x1 = cw - r * 0.55f;
            if (x1 - x0 < 20) return;
            int n = 28;
            var top = new PointF[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                float taper = Clamp01(Math.Min(u, 1 - u) * 7);
                taper = taper * taper * (3 - 2 * taper);
                float h = (1.9f + 5.0f * CapAt(u) + 0.8f * (float)Math.Sin(i * 1.9 + 0.7)) * taper;
                top[i] = new PointF(x0 + (x1 - x0) * u, 2.2f - h);
            }
            using (var p = new GraphicsPath())
            {
                p.AddCurve(top, 0.5f);
                p.AddLine(x1, 2.2f, x0, 2.2f);
                p.CloseFigure();
                using (var lg = new LinearGradientBrush(new RectangleF(x0, -6, x1 - x0, 9), F(Color.FromArgb(250, 255, 255, 255)), F(Color.FromArgb(240, 214, 228, 245)), 90f))
                    g.FillPath(lg, p);
            }
            // краплі снігу, що звисають через край
            for (int i = 0; i < 5; i++)
            {
                float u = 0.13f + i * 0.185f + 0.03f * (float)Math.Sin(i * 3.1);
                float d = (1.2f + 1.6f * CapAt(u)) * (i % 2 == 0 ? 1 : 0.75f);
                float x = x0 + (x1 - x0) * u;
                br.Color = F(Color.FromArgb(235, 236, 243, 252));
                g.FillEllipse(br, x - d, 1.2f, d * 2, d * 2.2f);
            }
            // іскорки на снігу
            double t = DateTime.Now.TimeOfDay.TotalSeconds;
            for (int i = 0; i < 4; i++)
            {
                float a = (float)Math.Max(0, Math.Sin(t * 1.7 + i * 2.3));
                if (a < 0.2f) continue;
                float u = 0.2f + i * 0.2f;
                float x = x0 + (x1 - x0) * u, y = 2.2f - (1.9f + 5.0f * CapAt(u)) * 0.6f;
                br.Color = F(Color.FromArgb((int)(200 * a), 255, 255, 255));
                g.FillEllipse(br, x - 1.1f, y - 1.1f, 2.2f, 2.2f);
            }
        }

        static readonly Color[] BulbColors = { Theme.Hex("#FF3B30"), Theme.Hex("#FFD60A"), Theme.Hex("#30D158"), Theme.Hex("#0A84FF"), Theme.Hex("#FF9F0A"), Theme.Hex("#BF5AF2") };

        void DrawGarland(Graphics g, float r)
        {
            float x0 = r * 0.8f, x1 = cw - r * 0.8f, y = ch - 1.5f;
            if (x1 - x0 < 40) return;
            int loops = Math.Max(2, (int)Math.Round((x1 - x0) / 78));
            float seg = (x1 - x0) / loops, sag = 6.5f;
            double t = DateTime.Now.TimeOfDay.TotalSeconds;
            pen.Width = 1.2f; pen.Color = F(Color.FromArgb(230, 34, 92, 52));
            int bi = 0;
            for (int l = 0; l < loops; l++)
            {
                float a = x0 + l * seg;
                var p0 = new PointF(a, y); var p1 = new PointF(a + seg / 3, y + sag * 1.33f);
                var p2 = new PointF(a + seg * 2 / 3, y + sag * 1.33f); var p3 = new PointF(a + seg, y);
                g.DrawBezier(pen, p0, p1, p2, p3);
                foreach (float k in new[] { 0.22f, 0.5f, 0.78f })
                {
                    float m = 1 - k;
                    float bx = m * m * m * p0.X + 3 * m * m * k * p1.X + 3 * m * k * k * p2.X + k * k * k * p3.X;
                    float by = m * m * m * p0.Y + 3 * m * m * k * p1.Y + 3 * m * k * k * p2.Y + k * k * k * p3.Y;
                    Color c = BulbColors[bi % BulbColors.Length];
                    // без музики — повільне «перебігання» вогників; з музикою — спалахують у такт
                    float b = beat > 0.02f
                        ? Clamp01(0.25f + beat * 1.7f * (0.55f + 0.45f * (float)Math.Sin(bi * 2.1 + t * 7)))
                        : 0.45f + 0.55f * (float)Math.Max(0, Math.Sin(t * 2.4 - bi * 0.9));
                    float cy = by + 3.4f;
                    br.Color = F(Color.FromArgb((int)(80 * b), c));
                    g.FillEllipse(br, bx - 5.2f, cy - 5.2f, 10.4f, 10.4f);
                    br.Color = F(Theme.Mix(Theme.Mix(c, Color.Black, 0.55f), c, b));
                    g.FillEllipse(br, bx - 1.9f, cy - 2.4f, 3.8f, 4.8f);
                    if (b > 0.6f) { br.Color = F(Color.FromArgb((int)(170 * (b - 0.6f) / 0.4f), 255, 255, 255)); g.FillEllipse(br, bx - 0.8f, cy - 1.6f, 1.4f, 1.6f); }
                    br.Color = F(Color.FromArgb(230, 40, 60, 44));
                    g.FillRectangle(br, bx - 1.1f, by + 0.2f, 2.2f, 1.4f);
                    bi++;
                }
            }
        }

        void DrawSnow(Graphics g, int w, int h)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float W = cw + (PAD + SIDE) * 2;
            float shift = (w / scale - W) / 2;
            foreach (var f in flakes)
            {
                float x = (f[0] + shift + (float)Math.Sin(f[3]) * 6) * scale, y = f[1] * scale, r = f[4] * scale;
                // тануть ближче до низу смуги
                int a = (int)(220 * Clamp01(1 - (f[1] - SNOW_H * 0.55f) / (SNOW_H * 0.45f)));
                if (a <= 4 || y < -r) continue;
                br.Color = Color.FromArgb(a, 255, 255, 255);
                g.FillEllipse(br, x - r, y - r, r * 2, r * 2);
            }
        }

        // ───────────── бульбашка дзвінка ─────────────
        float DlBubbleW()
        {
            if (dlName == null) return 0;
            return Math.Min(320, 40 + Measure(dlName, fPill) + 10 + Measure(dlSize, fXS) + 14);
        }

        /// Наскільки бульбашка завантаження виходить за запас вікна з кожного боку.
        float DlExtra() { return dlT <= 0 ? 0 : Math.Max(0, (DlBubbleW() + 12) * PS * Clamp01(dlT) - SIDE + 6); }

        /// Бульбашка «Завантажено» ліворуч від пілюлі: значок файлу, назва й розмір.
        void DrawDlBubble(Graphics g)
        {
            float t = Clamp01(dlT);
            float full = DlBubbleW();
            float w = 34 + (full - 34) * t, x = -8 * t - w;
            alpha = t;
            var r = new RectangleF(x, 0, w, PILL_H);
            using (var path = RR(r, PILL_H / 2))
            using (var lg = new LinearGradientBrush(new RectangleF(x, -1, w, PILL_H + 2), A(T.Bg1, (int)(255 * T.Alpha)), A(T.Bg2, (int)(255 * T.Alpha)), 90f))
            {
                lg.WrapMode = WrapMode.TileFlipXY;
                g.FillPath(lg, path);
            }
            if (dlIcon != null) Img(g, dlIcon, new RectangleF(x + 6, 6, 22, 22), 6);
            else Glyph(g, "\uE896", 14, T.Accent, x + 17, PILL_H / 2);
            // зелена позначка «готово»
            Fill(g, Green, new RectangleF(x + 20, 19, 11, 11), 6);
            Glyph(g, "\uE73E", 7, Color.White, x + 25.5f, 24.5f);
            if (t > 0.55f)
            {
                var st = g.Save();
                using (var clip = RR(r, PILL_H / 2)) g.SetClip(clip, CombineMode.Intersect);
                float sw = Measure(dlSize, fXS) + 4;
                Txt(g, dlSize, fXS, T.Sub, new RectangleF(x + w - 12 - sw, 0, sw, PILL_H), 2);
                Txt(g, dlName, fPill, T.Fg, new RectangleF(x + 36, 0, w - 36 - sw - 16, PILL_H), 0);
                g.Restore(st);
            }
            alpha = 1;
        }

        void DrawCallBubble(Graphics g)
        {
            float t = Clamp01(bubbleT);
            const float BW = 86;
            float w = 34 + (BW - 34) * t, x = cw + 8 * t;
            alpha = t;
            var r = new RectangleF(x, 0, w, PILL_H);
            using (var path = RR(r, PILL_H / 2))
            using (var lg = new LinearGradientBrush(new RectangleF(x, -1, w, PILL_H + 2), A(T.Bg1, (int)(255 * T.Alpha)), A(T.Bg2, (int)(255 * T.Alpha)), 90f))
            {
                lg.WrapMode = WrapMode.TileFlipXY;
                br.Color = F(Color.FromArgb(255, 0, 0, 0));
                g.FillPath(lg, path);
            }
            Color c = micMuted ? Red : Green;
            Fill(g, c, new RectangleF(x + 5, 5, 24, 24), 12);
            Glyph(g, micMuted ? "" : "", 12, Color.White, x + 17, PILL_H / 2);
            if (t > 0.6f)
            {
                var el = DateTime.Now - micSince;
                string s = el.TotalHours >= 1 ? ((int)el.TotalHours) + ":" + el.Minutes.ToString("00") + ":" + el.Seconds.ToString("00") : el.Minutes + ":" + el.Seconds.ToString("00");
                Txt(g, s, fPill, c, new RectangleF(x + 32, 0, w - 38, PILL_H), 0);
            }
            alpha = 1;
        }

        // ───────────── пошук (Alt+Space) ─────────────
        void OpenSearch()
        {
            AppIndex.Warm();
            searchQ = ""; searchSel = 0;
            if (overlay.Visible) overlay.Hide();
            Expand();
            pinned = true; searchMode = true;
            BuildResults();
        }

        void CloseSearch()
        {
            if (!searchMode) return;
            searchMode = false;
            if (overlay.Visible) overlay.Hide();
            Collapse();
        }

        void BuildResults()
        {
            results.Clear();
            string q = (searchQ ?? "").Trim();
            string ql = q.ToLowerInvariant();
            if (q.Length == 0)
            {
                results.Add(new SearchItem { Icon = "", Title = L.T("Таймер на 5 хвилин"), Run = () => TimerPreset(5) });
                results.Add(new SearchItem { Icon = "", Title = L.T("Секундомір"), Run = () => { swMode = true; if (!swRun) TimerStartPause(); } });
                results.Add(new SearchItem { Icon = "", Title = L.T("Калькулятор"), Sub = "2+2*2", Run = () => StartApp("calc.exe") });
                results.Add(new SearchItem { Icon = "", Title = L.T("Параметри Windows"), Run = () => StartApp("ms-settings:") });
                searchSel = 0;
                return;
            }
            double v;
            if (Calc.TryEval(q, out v))
            {
                string res = Math.Abs(v - Math.Round(v)) < 1e-9 && Math.Abs(v) < 1e15 ? ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture) : v.ToString("0.########", L.Culture);
                results.Add(new SearchItem { Icon = "", Title = "= " + res, Sub = L.T("Enter — скопіювати"), Run = () => { try { ignoreClip = true; Clipboard.SetText(res); } catch { ignoreClip = false; } Activity("", L.T("Скопійовано"), res, -1, T.Accent, 1500); } });
            }
            // таймер: «таймер», «5 хв», «timer 10», «25 min»…
            var m = Regex.Match(ql, @"(\d{1,3})\s*(хв|мин|min|m\b|minute|minut|minuten|minuto|хвилин)?");
            bool timerWord = Has(ql, "таймер", "timer", "minuteur", "temporizador", "minutnik", L.T("таймер"));
            bool minWord = m.Success && m.Groups[2].Success && m.Groups[2].Value.Length > 0;
            if (timerWord || minWord)
            {
                int n = m.Success ? int.Parse(m.Groups[1].Value) : 5;
                if (n < 1) n = 1;
                results.Add(new SearchItem { Icon = "", Title = string.Format(L.T("Таймер на {0} хв"), n), Run = () => TimerPreset(n) });
            }
            if (Has(ql, "секунд", "stopw", "chrono", "stoppuhr", "cronóm", "cronom", "stoper", L.T("секундомір").ToLowerInvariant()))
                results.Add(new SearchItem { Icon = "", Title = L.T("Секундомір"), Run = () => { swMode = true; if (!swRun) TimerStartPause(); } });
            if (Has(ql, "будильник", "alarm", "réveil", "wecker", "alarma", "budzik"))
                results.Add(new SearchItem { Icon = "", Title = L.T("Будильник"), Sub = L.T("Годинник Windows"), Run = () => StartApp("ms-clock:") });
            if (Has(ql, "перекла", "перевод", "translat", "tradu", "übersetz", "tłumacz"))
                results.Add(new SearchItem { Icon = "\uE8C1", Title = L.T("Перекладач"), Sub = L.T("Працює без інтернету"), Run = OpenTranslator });
            // теми
            for (int i = 0; i < Theme.Presets.Length; i++)
            {
                int k = i;
                string tn = L.T(Theme.Presets[i].Name);
                if (ql.Length >= 2 && tn.ToLowerInvariant().StartsWith(ql))
                    results.Add(new SearchItem { Icon = "", Title = L.T("Тема: ") + tn, Run = () => { S.Theme = k; ApplyTheme(); } });
            }
            // програми з меню «Пуск»
            foreach (var kv in AppIndex.Find(q, 6 - Math.Min(5, results.Count)))
            {
                string path = kv.Value;
                results.Add(new SearchItem { Icon = "", Title = kv.Key, Sub = L.T("Програма"), Run = () => StartApp(path) });
            }
            string url = "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
            results.Add(new SearchItem { Icon = "", Title = string.Format(L.T("Знайти «{0}» в інтернеті"), q), Run = () => StartApp(url) });
            searchSel = 0;
        }

        static bool Has(string q, params string[] words)
        {
            foreach (var w in words) if (w.Length > 0 && (q.Contains(w) || (q.Length >= 3 && w.StartsWith(q)))) return true;
            return false;
        }

        void StartApp(string target)
        {
            ThreadPool.QueueUserWorkItem(delegate { try { Process.Start(target); } catch { } });
        }

        void RunResult(int i)
        {
            if (i < 0 || i >= results.Count) return;
            var r = results[i];
            CloseSearch();
            try { r.Run(); } catch { }
        }

        // ───────────── Wi‑Fi, Bluetooth, темна тема, мікрофон ─────────────
        void RefreshToggles()
        {
            darkCache = Toggles.DarkMode;
            micMuted = mic.Muted;
            ThreadPool.QueueUserWorkItem(delegate
            {
                int w = Toggles.RadioState(RadioKind.WiFi), b = Toggles.RadioState(RadioKind.Bluetooth);
                try { BeginInvoke(new Action(() => { wifiState = w; btState = b; })); } catch { }
            });
        }

        void ToggleRadio(RadioKind kind)
        {
            int cur = kind == RadioKind.WiFi ? wifiState : btState;
            if (cur < 0) { StartApp(kind == RadioKind.WiFi ? "ms-availablenetworks:" : "ms-settings:bluetooth"); return; }
            bool on = cur == 0;
            if (kind == RadioKind.WiFi) wifiState = on ? 1 : 0; else btState = on ? 1 : 0;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Toggles.SetRadio(kind, on);
                Thread.Sleep(600);
                RefreshTogglesAsync();
            });
        }

        void RefreshTogglesAsync() { try { BeginInvoke(new Action(RefreshToggles)); } catch { } }

        // ───────────── віджети на робочому столі ─────────────
        /// Малює віджет (0 — навантаження, 1 — годинник і погода) розміром w×h логічних пікселів.
        public void PaintWidget(Graphics g, int kind, float w, float h)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            alpha = 1;
            using (var path = RR(new RectangleF(0, 0, w, h), 22))
            {
                using (var lg = new LinearGradientBrush(new RectangleF(0, -1, w, h + 2), A(T.Bg1, (int)(235 * T.Alpha)), A(T.Bg2, (int)(235 * T.Alpha)), 90f))
                    g.FillPath(lg, path);
                pen.Width = 1; pen.Color = T.Light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255);
                g.DrawPath(pen, path);
            }
            if (kind == 0)
            {
                Txt(g, L.T("НАВАНТАЖЕННЯ"), fXS, T.Sub, new RectangleF(16, 10, w - 32, 20), 0);
                // графік
                var gr = new RectangleF(16, 34, w - 32, 50);
                Graph(g, gr, cpuHist, T.Accent);
                if (gpu.Value >= 0) Graph(g, gr, gpuHist, Green);
                float y = 92;
                Row(g, y, L.T("Процесор"), (int)sys.Cpu + "%", sys.Cpu / 100f, T.Accent, w);
                if (gpu.Value >= 0) Row(g, y + 26, L.T("Відеокарта"), (int)gpu.Value + "%", gpu.Value / 100f, Green, w);
                Row(g, y + 52, L.T("Пам'ять"), sys.RamUsedGb.ToString("0.0") + " / " + sys.RamTotalGb.ToString("0") + L.T(" ГБ"), sys.Ram / 100f, Color.FromArgb(255, 191, 90, 242), w);
            }
            else if (kind > 1) PaintWidget2(g, kind, w, h);
            else
            {
                Txt(g, DateTime.Now.ToString("HH:mm"), fClock, T.Fg, new RectangleF(14, 6, w - 28, 54), 0);
                Txt(g, WeatherService.Cap(DateTime.Now.ToString("dddd, d MMMM", L.Culture)), fS, T.Sub, new RectangleF(18, 58, w - 36, 18), 0);
                var wd = weather.Data;
                if (wd != null)
                {
                    DrawWx(g, wd.Code, wd.IsDay, 16, 86, 40);
                    Txt(g, Deg(wd.Temp), fTemp2, T.Fg, new RectangleF(60, 80, 90, 46), 0);
                    Txt(g, WeatherService.Describe(wd.Code), fXS, T.Fg, new RectangleF(140, 88, w - 150, 16), 0);
                    Txt(g, wd.City, fXS, T.Sub, new RectangleF(140, 106, w - 150, 16), 0);
                    if (wd.Days.Count > 0)
                        Txt(g, Deg(wd.Days[0].Max) + " / " + Deg(wd.Days[0].Min), fXS, T.Sub, new RectangleF(18, 132, w - 36, 16), 0);
                }
            }
        }

        /// Знімки нових станів для README і перевірки (режим --shots).
        /// Вигадані дані для знімків у README.
        void PanelDemo()
        {
            bool uk = L.Cur == 0;
            screen.SetDemo(DateTime.Now, uk ? new[] { "Браузер", "Редактор коду", "Месенджер", "Музика" } : new[] { "Browser", "Code editor", "Messenger", "Music" },
                           new double[] { 7300, 5200, 1900, 900 }, new double[] { 14800, 18200, 9700, 12400, 16100, 7600 });
            todos = new List<Todo>
            {
                new Todo { Kind = 'T', Text = uk ? "Купити хліб" : "Buy bread", When = DateTime.Now.Date.AddHours(23.5) },
                new Todo { Kind = 'T', Text = uk ? "Доробити презентацію" : "Finish the slides" },
                new Todo { Kind = 'T', Text = uk ? "Полити квіти" : "Water the plants", Done = true }
            };
            sens.GpuTemp = 48; sens.GpuPower = 62; sens.GpuFan = 30; sens.VramUsed = 3.4f; sens.VramTotal = 12; sens.GpuName = "Demo GPU"; sens.Ping = 14;
            sens.DiskRead = 2400000; sens.DiskWrite = 610000; gpu.Value = 27; wifiState = 1; btState = 0; Brightness.Value = 0.6f;
            speed.Ping = 14; speed.Down = 95; speed.Up = 115; speed.History.AddRange(new[] { 82f, 90f, 71f, 95f });
        }

        void ShotsExtra(string dir)
        {
            // вкладка «Вигляд», друга сторінка
            lookPage = 1; Shot(Path.Combine(dir, "look2.png"), true, 6); lookPage = 0;
            // пошук
            searchMode = true; searchQ = L.Cur == 0 ? "таймер 10" : "timer 10"; BuildResults();
            Shot(Path.Combine(dir, "search.png"), true, 0);
            searchQ = "(12+8)*3"; BuildResults(); Shot(Path.Combine(dir, "search-calc.png"), true, 0);
            searchMode = false;
            // ігровий режим
            gameMode = true; gameFps = 143; gpu.Value = 85; sys.Cpu = 38; sys.Ram = 62;
            Shot(Path.Combine(dir, "game.png"), false, 0);
            gameMode = false;
            // дзвінок
            micApp = "Telegram"; micSince = DateTime.Now.AddSeconds(-4); bubbleT = 1;
            ShotWide(Path.Combine(dir, "call.png"), false);
            micApp = null; bubbleT = 0;
            // Claude Code
            Notify("Claude Code", L.T("Claude потребує вашої уваги"), "kraplia", "claude");
            Shot(Path.Combine(dir, "claude.png"), false, 0);
            actUntil = DateTime.MinValue;
            // налаштування «Головної»
            homeEdit = true; Shot(Path.Combine(dir, "home-edit.png"), true, 0); homeEdit = false;
            // сніг
            int snowSave = S.Snow; S.Snow = 1; shownNow = true;
            cw = PillTargetWidth(); ch = PILL;
            for (int i = 0; i < cap.Length; i++) cap[i] = 0.55f + 0.3f * (float)Math.Sin(i * 0.45);
            for (int i = 0; i < 160; i++) UpdateSnow(0.03f);
            ShotWide(Path.Combine(dir, "snow.png"), true);
            S.Snow = snowSave; flakes.Clear();
            for (int i = 0; i < cap.Length; i++) cap[i] = 0;
            // полиця й телефон
            shelfLoaded = true; shelf.Clear();
            bool uk = L.Cur == 0;
            shelf.AddRange(new[] { @"C:\Demo\" + (uk ? "Звіт за грудень" : "December report") + ".pdf", @"C:\Demo\IMG_2048.jpg",
                                   @"C:\Demo\" + (uk ? "Презентація" : "Slides") + ".pptx", @"C:\Demo\" + (uk ? "Нотатки" : "Notes") + ".txt" });
            shelfDemo = new[] { "1.2 " + L.T("МБ") + " · " + L.T("Завантажено"), "3.4 " + L.T("МБ") + " · " + L.T("З телефона"), "8.9 " + L.T("МБ"), "2 " + L.T("КБ") };
            phone = new PhoneLink { Running = true, Clients = 1 };
            phoneQr = QrCode.Render("http://192.168.1.20:8765/kraplia-demo");
            Shot(Path.Combine(dir, "shelf.png"), true, SHELF_TAB);
            phone = null; phoneQr = null; shelfDemo = null; shelf.Clear();
            // бульбашка завантаження: звичайний режим, музика й гра
            dlName = (uk ? "Звіт за грудень" : "December report") + ".pdf"; dlSize = "1.2 " + L.T("МБ");
            dlIcon = ExtIcon("x.pdf"); dlUntil = DateTime.Now.AddMinutes(5); dlT = 1;
            ShotWide(Path.Combine(dir, "download.png"), false);
            gameMode = true; gameFps = 143; gpu.Value = 85; sys.Cpu = 38; sys.Ram = 62;
            ShotWide(Path.Combine(dir, "download-game.png"), false);
            gameMode = false;
            dlName = null; dlIcon = null; dlT = 0; dlUntil = DateTime.MinValue;
            // чат за ключем
            int viewSave = S.AiView; S.AiView = 0;
            expanded = true; tab = 8; cw = EXP_W; ch = ExpH;
            var cr = ChatRect;
            using (var f = new AiChatForm())
            {
                var sz = new Size((int)(cr.Width * scale), (int)(cr.Height * scale));
                f.Demo(uk ? "Як швидко зробити скріншот у Windows?" : "How do I take a quick screenshot on Windows?",
                       uk ? "Є кілька способів:\n\n- **Win + Shift + S** — виділити область, знімок піде в буфер обміну.\n- **PrtScn** — весь екран.\n- У Краплі: **Ctrl + Alt + S**, і можна одразу малювати.\n\nЩоб зберегти файл, вставте знімок у Paint і натисніть `Ctrl + S`."
                          : "There are a few ways:\n\n- **Win + Shift + S** selects an area and copies it to the clipboard.\n- **PrtScn** takes the whole screen.\n- In Kraplia: **Ctrl + Alt + S**, and you can draw on it right away.\n\nTo save a file, paste it into Paint and press `Ctrl + S`.");
                shotChat = f.Snapshot(sz, scale, T);
                Shot(Path.Combine(dir, "ai-chat.png"), true, 8);
                shotChat.Dispose();
                f.ShowSettingsDemo();
                shotChat = f.Snapshot(sz, scale, T);
                Shot(Path.Combine(dir, "ai-key.png"), true, 8);
                shotChat.Dispose(); shotChat = null;
            }
            S.AiView = viewSave;
            // вікно налаштувань
            using (var sf = new SettingsForm(BuildSettings, PillPreview, () => T.Accent, () => { }, 0))
            {
                sf.RenderTo(Path.Combine(dir, "settings.png"), 0, new Size(900, 680));
                sf.RenderTo(Path.Combine(dir, "settings-ai.png"), 8, new Size(900, 680));
                sf.RenderTo(Path.Combine(dir, "settings-keys.png"), 7, new Size(900, 680));
            }
            using (var sf = new SettingsForm(BuildSettings, PillPreview, () => T.Accent, () => { }, 0))
            {
                string[] nm = { "look", "idle", "glow", "cursor" };
                for (int i = 0; i < 4; i++) sf.RenderTo(Path.Combine(dir, "settings-" + nm[i] + ".png"), i + 1, new Size(900, 680));
                sf.RenderTo(Path.Combine(dir, "settings-game.png"), 11, new Size(900, 680));
            }
            ShotsIdle(dir);
            // віджети
            for (int i = 0; i < cpuHist.Length; i++)
            {
                cpuHist[i] = (float)(30 + 18 * Math.Sin(i * 0.35) + 8 * Math.Sin(i * 1.3));
                gpuHist[i] = (float)(55 + 25 * Math.Sin(i * 0.22 + 1) + 6 * Math.Sin(i * 1.7));
            }
            histPos = 0; gpu.Value = 64;
            ShotWidget(Path.Combine(dir, "widget-load.png"), 0, 230, 176);
            ShotWidget(Path.Combine(dir, "widget-clock.png"), 1, 230, 156);
        }

        /// Аркуш: персонажі, підсвітка, курсори.
        void ShotsIdle(string dir)
        {
            int es = S.EyeStyle, gm = S.GlowMode, gs = S.GlowStyle, gc = S.GlowColor, l = S.SlotL; bool eo = S.Eyes, demo = mediaOff;
            mediaOff = true; S.SlotL = SL_EYES; expanded = false; interactive = false; actUntil = DateTime.MinValue; nextBlink = DateTime.Now.AddMinutes(5);
            using (var bmp = new Bitmap(1080, 640))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(255, 70, 80, 100));
                for (int i = 0; i < 24; i++)
                {
                    bool eye = i < 12;
                    if (eye) { S.EyeStyle = i; S.GlowMode = 0; } else { S.EyeStyle = 0; S.GlowMode = 2; S.GlowStyle = (i - 12) % GlowStyles.Length; S.GlowColor = 2 + i % 4; }
                    var st = g.Save();
                    cw = PillTargetWidth(); ch = PILL;
                    g.TranslateTransform(20 + i % 3 * 355, 20 + i / 3 * 68);
                    zones.Clear(); DrawIsland(g); g.Restore(st);
                }
                var pal = new[] { "#FFFFFF", "#101014", "#FFD60A", "#F2FCFF", "#D6FFEE" };
                for (int i = 0; i < 5; i++) for (int q = 0; q < 3; q++)
                    using (var c = CursorPacks.Draw(48, q, Theme.Hex(pal[i]), Theme.Mix(Theme.Hex(pal[i]), Color.Gray, 0.3f), i == 1 ? Color.White : Color.Black)) g.DrawImage(c, 20 + (i * 3 + q) * 60, 575);
                bmp.Save(Path.Combine(dir, "idle-sheet.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            S.EyeStyle = es; S.GlowMode = gm; S.GlowStyle = gs; S.GlowColor = gc; S.SlotL = l; S.Eyes = eo; mediaOff = demo;
            using (var bmp = new Bitmap(1000, 660))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(255, 70, 80, 100));
                var y = new float[] { 10, 10, 10, 10 };
                for (int k = 0; k < WNames.Length; k++)
                {
                    var st = g.Save(); g.TranslateTransform(10 + k % 4 * 245, y[k % 4]);
                    PaintWidget(g, k, 230, WHeights[k]); g.Restore(st); y[k % 4] += WHeights[k] + 12;
                }
                bmp.Save(Path.Combine(dir, "widgets-sheet.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        bool mediaOff;   // лише для знімків: наче музика не грає

        void ShotWide(string path, bool snow)
        {
            expanded = false;
            cw = PillTargetWidth(); ch = PILL;
            float ex = DlExtra();
            float W = cw + (PAD + SIDE + ex) * 2;
            int w = (int)Math.Ceiling(W * scale), h = (int)Math.Ceiling((snow ? SNOW_H : ch + TopGap + PAD) * scale);
            using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                using (var lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(255, 58, 96, 150), Color.FromArgb(255, 150, 110, 160), 20f))
                    g.FillRectangle(lg, 0, 0, w, h);
                if (snow) DrawSnow(g, w, h);
                g.TranslateTransform((PAD + SIDE + ex) * scale, TopGap * scale);
                g.ScaleTransform(scale, scale);
                zones.Clear();
                DrawIsland(g);
                if (bubbleT > 0.02f) InPill(g, DrawCallBubble);
                if (dlT > 0.02f) InPill(g, DrawDlBubble);
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void ShotWidget(string path, int kind, int w, int h)
        {
            using (var bmp = new Bitmap(w + 40, h + 40, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                using (var lg = new LinearGradientBrush(new Rectangle(0, 0, w + 40, h + 40), Color.FromArgb(255, 58, 96, 150), Color.FromArgb(255, 150, 110, 160), 20f))
                    g.FillRectangle(lg, 0, 0, w + 40, h + 40);
                g.TranslateTransform(20, 20);
                PaintWidget(g, kind, w, h);
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void Row(Graphics g, float y, string label, string value, float v, Color c, float w)
        {
            Txt(g, label, fS, T.Fg, new RectangleF(16, y, 110, 18), 0);
            Txt(g, value, fB, T.Fg, new RectangleF(w - 136, y, 120, 18), 2);
            Bar(g, 16, y + 21, w - 32, v, c, 4);
        }

        void Graph(Graphics g, RectangleF r, float[] hist, Color c)
        {
            int n = hist.Length;
            var pts = new PointF[n];
            for (int i = 0; i < n; i++)
            {
                float v = hist[(histPos + i) % n] / 100f;
                pts[i] = new PointF(r.X + r.Width * i / (n - 1), r.Bottom - r.Height * Clamp01(v));
            }
            using (var p = new Pen(c, 1.8f)) { p.LineJoin = LineJoin.Round; g.DrawLines(p, pts); }
        }
    }
}
