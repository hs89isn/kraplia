using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────────────────────── широка панель: рядок вкладок і нові вкладки ─────────────────────────────
    partial class Island
    {
        const int TAB_STATS = 10, TAB_CTRL = 11, TAB_APPS = 12, TAB_SCREEN = 13, TAB_TASKS = 14, TAB_CONV = 15, TAB_SPEED = 16, TAB_TR = 18;

        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")] static extern IntPtr SendCue(IntPtr h, int msg, IntPtr w, string l);

        // ───────── старі вкладки намальовані під 500 px: показуємо їх збільшеними ─────────
        const float DK = EXP_W / 700f, OLD = 1.12f, OLD_X = 30, OLD_Y = 52 - 52 * OLD;
        float zs = 1, zox, zoy;   // масштаб і зсув зон кліку

        void Scaled(Graphics g, float s, float ox, float oy, Action<Graphics> draw)
        {
            var st = g.Save();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);
            float s0 = zs, x0 = zox, y0 = zoy;
            zox = x0 + ox * s0; zoy = y0 + oy * s0; zs = s0 * s;
            try { draw(g); }
            finally { zs = s0; zox = x0; zoy = y0; g.Restore(st); }
        }

        void Old(Graphics g, Action<Graphics> draw) { Scaled(g, OLD, OLD_X, OLD_Y, draw); }

        /// Згорнутий острів і бульбашки: ті самі креслення, лише більші.
        void InPill(Graphics g, Action<Graphics> draw)
        {
            float c = cw;
            var st = g.Save();
            g.ScaleTransform(PS, PS);
            cw = c / PS;
            try { draw(g); }
            finally { cw = c; g.Restore(st); }
        }

        void DrawTabRow(Graphics g)
        {
            float x = 12;
            for (int j = 0; j < TabOrder.Length; j++)
            {
                int i = TabOrder[j];
                bool sel = tab == i, hot = Hot("tab" + i);
                string name = L.T(TabNames[i]);
                float w = sel ? Math.Min(134, 38 + Measure(name, fB) + 12) : 28;
                var r = new RectangleF(x, 11, w, 30);
                Color on = T.Light ? Color.FromArgb(24, 24, 28) : Color.White, onText = T.Light ? Color.White : Color.FromArgb(18, 18, 20);
                if (sel) Fill(g, on, r, 15); else if (hot) Fill(g, T.Card, r, 15);
                Color ic = sel ? onText : hot ? T.Fg : T.Sub;
                float cx = r.X + (sel ? 19 : 14), cy = r.Y + 15;
                if (i == 1) DrawWx(g, 2, true, cx - 9, cy - 10, 18, true, ic);
                else if (i == 8) Sparkle(g, cx, cy, 7.5f, ic, false);
                else Glyph(g, TabIcons[i], 15, ic, cx, cy);
                if (sel) Txt(g, name, fB, onText, new RectangleF(r.X + 32, r.Y - 1, w - 38, 30), 0);
                Z(r, "tab" + i, () => SetTab(i));
                x += w + (sel ? 4 : 0);
            }
            if (tab == 0) TopBtn(g, 2, "\uE70F", homeEdit, "hedit", () => { homeEdit = !homeEdit; });
            TopBtn(g, 1, "\uE713", false, "allset", () => OpenSettingsWindow(tab == 6 ? 1 : 0));
            TopBtn(g, 0, pinned ? "\uE841" : "\uE718", pinned, "pin", () => { pinned = !pinned; });
        }

        void TopBtn(Graphics g, int n, string glyph, bool on, string id, Action click)
        {
            var r = new RectangleF(700 - 44 - n * 33, 11, 30, 30);
            if (on || Hot(id)) Fill(g, on ? A(T.Accent, 60) : T.Card, r, 15);
            Glyph(g, glyph, 14, on ? T.Accent : T.Sub, r.X + 15, r.Y + 15);
            Z(r, id, click);
        }

        void Card(Graphics g, RectangleF r) { Fill(g, T.Card, r, 16); }
        void Cap(Graphics g, string s, float x, float y, float w) { Txt(g, s.ToUpper(L.Culture), fXS, T.Sub, new RectangleF(x, y, w, 18), 0); }

        void Slider(Graphics g, RectangleF r, string glyph, float v, Color c, string id, Action<float> set)
        {
            Fill(g, Theme.Mix(T.Bg1, c, 0.12f), r, 12);
            if (v > 0) Fill(g, Theme.Mix(T.Bg1, c, T.Light ? 0.55f : 0.42f), new RectangleF(r.X, r.Y, Math.Max(24, r.Width * Clamp01(v)), r.Height), 12);
            Glyph(g, glyph, 15, c, r.X + 20, r.Y + r.Height / 2);
            Txt(g, v < 0 ? "—" : (int)Math.Round(v * 100) + "%", fB, T.Fg, new RectangleF(r.Right - 60, r.Y, 48, r.Height), 2);
            var z = Z(r, id, null);
            if (v >= 0) z.Drag = (x, y) => set(Clamp01((x - r.X) / r.Width));
        }

        // ───────────── головна: медіа на всю ширину ─────────────
        void DrawHomeMedia(Graphics g)
        {
            var m = media.Info;
            Fill(g, T.Card, new RectangleF(16, 52, 588, 86), 16);
            var art = new RectangleF(26, 62, 66, 66);
            if (m.HasSession && m.Art != null) Img(g, m.Art, art, 13);
            else
            {
                Fill(g, A(T.Accent, 55), art, 13);
                var ic = m.HasSession ? AppIcons.Cached(m.App) : null;
                if (ic != null) Img(g, ic, new RectangleF(art.X + 17, art.Y + 17, 32, 32), 8); else Glyph(g, "\uE8D6", 21, T.Accent, art.X + 33, art.Y + 33);
            }
            string clock = DateTime.Now.ToString("HH:mm") + (weather.Data != null ? "  ·  " + Deg(weather.Data.Temp) : "");
            float cwid = Measure(clock, fS) + 8;
            Txt(g, clock, fS, Hot("wx") ? T.Accent : T.Sub, new RectangleF(592 - cwid, 60, cwid, 18), 2);
            Z(new RectangleF(592 - cwid, 58, cwid, 22), "wx", () => SetTab(1));
            float tw = 592 - cwid - 112;
            if (!m.HasSession)
            {
                Txt(g, L.T("Нічого не грає"), fB, T.Fg, new RectangleF(104, 76, tw, 20), 0);
                Txt(g, "Spotify, YouTube, AIMP, Apple Music…", fXS, T.Sub, new RectangleF(104, 96, 340, 18), 0);
                return;
            }
            Txt(g, m.Title.Length > 0 ? m.Title : L.T("Без назви"), fB, T.Fg, new RectangleF(104, 59, tw, 20), 0);
            double pos = m.Position;
            string cur = S.Lyrics ? lyrics.LineAt(pos) : null;
            Txt(g, cur ?? (m.Artist.Length > 0 ? m.Artist : AppName(m.App)), fXS, cur != null ? T.Accent : T.Sub, new RectangleF(104, 78, 380, 16), 0);
            BtnIcon(g, "\uE892", 12, 118, 116, "prev", media.Prev);
            BtnIcon(g, m.Playing ? "\uE769" : "\uE768", 14, 148, 116, "play", media.Toggle);
            BtnIcon(g, "\uE893", 12, 178, 116, "next", media.Next);
            if (m.DurSec > 1)
            {
                double dur = m.DurSec;
                Txt(g, Clock(pos), fXS, T.Sub, new RectangleF(200, 107, 46, 18), 2);
                Bar(g, 254, 116, 286, (float)(pos / dur), T.Accent, 3);
                Z(new RectangleF(250, 108, 294, 16), "seek", null).Down = (x, y) => media.Seek(Clamp01((x - 254) / 286f) * dur);
                Txt(g, "−" + Clock(dur - pos), fXS, T.Sub, new RectangleF(544, 107, 52, 18), 0);
            }
        }

        // ───────────── показники ─────────────
        readonly Sensors sens = new Sensors();
        static readonly Color Purple = Color.FromArgb(255, 191, 90, 242), Blue = Color.FromArgb(255, 10, 132, 255), Orange = Color.FromArgb(255, 255, 159, 10);

        void StatCard(Graphics g, int n, string title, string right, string value, string sub, Color c, float bar, float[] hist)
        {
            var r = new RectangleF(16 + (n % 4) * 169, 54 + (n / 4) * 92, 161, 84);
            Card(g, r);
            Txt(g, title, fXS, T.Sub, new RectangleF(r.X + 12, r.Y + 7, 90, 18), 0);
            if (right != null) Txt(g, right, fXS, T.Sub, new RectangleF(r.X + 60, r.Y + 7, r.Width - 72, 18), 2);
            using (var f = new Font("Segoe UI Semibold", 21, GraphicsUnit.Pixel)) Txt(g, value, f, c, new RectangleF(r.X + 10, r.Y + 24, r.Width - 20, 30), 0);
            if (hist != null)
            {
                var pts = new PointF[hist.Length];
                for (int i = 0; i < pts.Length; i++)
                    pts[i] = new PointF(r.X + 12 + (r.Width - 24) * i / (pts.Length - 1), r.Bottom - 10 - 16 * Clamp01(hist[(histPos + i) % hist.Length] / 100f));
                pen.Width = 1.6f; pen.Color = F(c); g.DrawLines(pen, pts);
            }
            else if (bar >= 0) Bar(g, r.X + 12, r.Bottom - 16, r.Width - 24, bar, c, 4);
            else if (sub != null) Txt(g, sub, fXS, T.Sub, new RectangleF(r.X + 12, r.Y + 57, r.Width - 24, 18), 0);
        }

        void DrawStats(Graphics g)
        {
            var ps = SystemInformation.PowerStatus;
            bool bat = ps.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            const string no = "—";
            StatCard(g, 0, L.T("ЦП"), null, (int)sys.Cpu + "%", null, Green, -1, cpuHist);
            StatCard(g, 1, L.T("ГП"), sens.GpuTemp >= 0 ? (int)sens.GpuTemp + "°C" : null, gpu.Value >= 0 ? (int)gpu.Value + "%" : no, null, Purple, -1, gpuHist);
            StatCard(g, 2, L.T("ОЗП"), sys.RamUsedGb.ToString("0.0", L.Culture) + " / " + sys.RamTotalGb.ToString("0") + " " + L.T("ГБ"), (int)sys.Ram + "%", null, Blue, sys.Ram / 100f, null);
            StatCard(g, 3, L.T("Відеопам'ять"), sens.VramTotal > 0 ? "/ " + sens.VramTotal.ToString("0") : null, sens.VramUsed >= 0 ? sens.VramUsed.ToString("0.0", L.Culture) + " " + L.T("ГБ") : no, null, Orange, sens.VramTotal > 0 ? sens.VramUsed / sens.VramTotal : 0, null);
            StatCard(g, 4, L.T("Пінг"), sens.Loss + "% " + L.T("втрат"), sens.Ping >= 0 ? sens.Ping + " " + L.T("мс") : no, "1.1.1.1", sens.Ping > 120 ? Orange : Green, -1, null);
            StatCard(g, 5, L.T("Мережа"), null, SysInfo.Speed(sys.NetDown), "↑ " + SysInfo.Speed(sys.NetUp), T.Fg, -1, null);
            StatCard(g, 6, L.T("Живлення"), null, bat ? (int)Math.Round(ps.BatteryLifePercent * 100) + "%" : WeatherService.Cap(L.T("мережа")), bat ? (ps.PowerLineStatus == PowerLineStatus.Online ? L.T("Заряджання") : L.T("Від батареї")) : L.T("без батареї"), Green, -1, null);
            StatCard(g, 7, L.T("Диск"), diskTotal > 0 ? L.T("вільно") + " " + diskFree.ToString("0") + " " + L.T("ГБ") : null, sens.DiskRead >= 0 ? SysInfo.Speed(sens.DiskRead) : no, sens.DiskWrite >= 0 ? L.T("запис") + " " + SysInfo.Speed(sens.DiskWrite) : null, Blue, -1, null);
            StatCard(g, 8, "FPS", null, gameFps >= 0 ? (int)Math.Round(gameFps) + "" : no, gameFps >= 0 ? L.T("У грі") : L.T("Гру не запущено"), T.Fg, -1, null);
            StatCard(g, 9, L.T("Відеокарта"), sens.GpuFan >= 0 ? L.T("кулер") + " " + (int)sens.GpuFan + "%" : null, sens.GpuPower >= 0 ? (int)sens.GpuPower + " " + L.T("Вт") : no, sens.GpuName, Purple, -1, null);
            StatCard(g, 10, L.T("Працює"), null, Up(Environment.TickCount & int.MaxValue), L.T("без вимкнення"), T.Fg, -1, null);
            StatCard(g, 11, L.T("Крапля"), null, (ownMem / 1048576) + " " + L.T("МБ"), L.T("пам'яті"), T.Accent, -1, null);
            VolumeRow(g, new RectangleF(16, 336, 456, 40), "svol");
            Chip(g, new RectangleF(480, 336, 100, 40), micMuted ? L.T("Увімк. мікрофон") : L.T("Вимк. мікрофон"), "smic", () => { micMuted = FlipMic(); }, micMuted);
            Chip(g, new RectangleF(588, 336, 96, 40), L.T("Ігровий режим"), "sgame", () => { S.GameMode = !S.GameMode; S.Save(); }, S.GameMode);
            Txt(g, S.GameMode ? L.T("У грі острів покаже FPS і навантаження") : L.T("Ігровий режим вимкнено"), fXS, T.Sub, new RectangleF(20, 382, 600, 18), 0);
        }

        static string Up(int ms)
        {
            int m = ms / 60000;
            return m >= 60 ? (m / 60) + " " + L.T("год") + " " + (m % 60) + " " + L.T("хв ") : m + " " + L.T("хв ");
        }

        void VolumeRow(Graphics g, RectangleF r, string id)
        {
            Slider(g, r, lastMute ? "\uE74F" : "\uE767", lastMute ? 0 : Math.Max(0, lastVol), Blue, id, v => { vol.Level = v; if (vol.Muted) { vol.Muted = false; lastMute = false; } lastVol = v; volQuietUntil = DateTime.Now.AddMilliseconds(600); });
        }

        // ───────────── керування ─────────────
        void DrawControls(Graphics g)
        {
            string[] ic = { "\uE701", "\uE702", "\uE7FC", "\uE771", "\uE708", micMuted ? "\uF781" : "\uE720" };
            string[] nm = { "Wi‑Fi", "Bluetooth", L.T("Ігровий режим"), L.T("Віджети"), L.T("Темна тема"), micMuted ? L.T("Мікрофон вимк.") : L.T("Мікрофон") };
            bool[] on = { wifiState == 1, btState == 1, S.GameMode, S.Widgets, darkCache, !micMuted };
            Color[] col = { Blue, Blue, Green, Orange, Purple, Green };
            Action[] act = { () => SysTile(0), () => SysTile(1), () => { S.GameMode = !S.GameMode; S.Save(); }, () => { S.Widgets = !S.Widgets; S.Save(); UpdateWidgets(); BuildTrayMenu(); }, () => SysTile(2), () => SysTile(3) };
            for (int i = 0; i < 6; i++)
            {
                var r = new RectangleF(16 + i * 112, 54, 104, 92);
                Fill(g, on[i] ? Theme.Mix(T.Bg1, col[i], Hot("ct" + i) ? 0.36f : 0.26f) : Hot("ct" + i) ? A(T.Fg, T.Light ? 26 : 40) : T.Card, r, 16);
                Fill(g, on[i] ? col[i] : A(T.Fg, T.Light ? 30 : 40), new RectangleF(r.X + 32, r.Y + 14, 40, 40), 20);
                Glyph(g, ic[i], 17, on[i] ? Color.White : T.Sub, r.X + 52, r.Y + 34);
                Txt(g, nm[i], fS, T.Fg, new RectangleF(r.X + 3, r.Y + 62, r.Width - 6, 20), 1);
                Z(r, "ct" + i, act[i]);
            }
            Card(g, new RectangleF(16, 158, 330, 240));
            Cap(g, L.T("Звук"), 30, 168, 200);
            VolumeRow(g, new RectangleF(28, 192, 306, 46), "cvol");
            Chip(g, new RectangleF(28, 248, 149, 40), lastMute ? L.T("Увімкнути звук") : L.T("Вимкнути звук"), "cmute", () => { vol.Muted = !vol.Muted; lastMute = vol.Muted; volQuietUntil = DateTime.Now.AddMilliseconds(400); }, lastMute);
            Chip(g, new RectangleF(185, 248, 149, 40), L.T("Мікшер"), "cmix", () => QuickAction(4));
            Chip(g, new RectangleF(28, 298, 149, 40), L.T("Пристрої звуку"), "cdev", () => { Collapse(); try { Process.Start("ms-settings:sound"); } catch { } });
            Chip(g, new RectangleF(185, 298, 149, 40), L.T("Запис екрана"), "crec", () => QuickAction(1));
            Chip(g, new RectangleF(28, 348, 306, 40), L.T("Диспетчер завдань"), "ctask", () => QuickAction(6));

            Card(g, new RectangleF(354, 158, 330, 240));
            Cap(g, L.T("Екран"), 368, 168, 200);
            Slider(g, new RectangleF(366, 192, 306, 46), "\uE706", Brightness.Value, Orange, "cbri", v => Brightness.Set(v));
            if (Brightness.Value < 0) Txt(g, L.T("Монітор не дає змінювати яскравість"), fXS, T.Sub, new RectangleF(400, 192, 220, 46), 0);
            Chip(g, new RectangleF(366, 248, 149, 40), L.T("Нічне світло"), "cnight", () => { Collapse(); try { Process.Start("ms-settings:nightlight"); } catch { } });
            Chip(g, new RectangleF(523, 248, 149, 40), L.T("Знімок екрана"), "cshot", () => QuickAction(0));
            Chip(g, new RectangleF(366, 298, 149, 40), L.T("Заблокувати"), "clock", () => QuickAction(7));
            Chip(g, new RectangleF(523, 298, 149, 40), L.T("Вимкнути екран"), "coff", () => { Collapse(); AfterKeysUp(() => PostMessage(Handle, 0x112, (IntPtr)0xF170, (IntPtr)2)); });
            Chip(g, new RectangleF(366, 348, 306, 40), L.T("Режим сну"), "csleep", () => { Collapse(); AfterKeysUp(() => Application.SetSuspendState(PowerState.Suspend, false, false)); });
        }

        // ───────────── програми ─────────────
        string appQ = ""; int appRow;
        readonly HashSet<string> iconAsked = new HashSet<string>();
        readonly Dictionary<string, Image> menuIcons = new Dictionary<string, Image>();

        Image MenuIcon(string path)
        {
            Image img;
            lock (menuIcons) if (menuIcons.TryGetValue(path, out img)) return img;
            if (iconAsked.Add(path))
                ThreadPool.QueueUserWorkItem(delegate { Image i = null; try { i = AppIcons.Load(path); } catch { } lock (menuIcons) menuIcons[path] = i; });
            return null;
        }

        List<KeyValuePair<string, string>> MenuApps() { return appQ.Trim().Length > 0 ? AppIndex.Find(appQ.Trim(), 60) : AppIndex.All(); }

        void DrawApps(Graphics g)
        {
            var f = new RectangleF(16, 54, 668, 38);
            Fill(g, T.Card, f, 14);
            Glyph(g, "\uE721", 14, T.Sub, 36, 73);
            if (!shotMode) AppIndex.Warm();
            var list = MenuApps();
            if (!overlay.Visible) Txt(g, appQ.Length > 0 ? appQ : L.T("Знайти програму") + " (" + list.Count + ")", fT, T.Sub, new RectangleF(54, 54, 500, 38), 0);
            if (list.Count == 0) { Txt(g, appQ.Length > 0 ? L.T("Нічого не знайдено") : L.T("Збираю список програм…"), fT, T.Sub, new RectangleF(16, 200, 668, 30), 1); return; }
            const int cols = 7, rows = 3;
            int maxRow = Math.Max(0, (list.Count + cols - 1) / cols - rows);
            appRow = Math.Max(0, Math.Min(maxRow, appRow));
            for (int n = 0; n < cols * rows; n++)
            {
                int i = appRow * cols + n;
                if (i >= list.Count) break;
                var a = list[i];
                var r = new RectangleF(16 + (n % cols) * 95, 102 + (n / cols) * 99, 92, 95);
                if (Hot("mapp" + i)) Fill(g, T.Card, r, 14);
                var img = MenuIcon(a.Value);
                if (img != null) Img(g, img, new RectangleF(r.X + 26, r.Y + 8, 40, 40), 8);
                else { Fill(g, T.Card, new RectangleF(r.X + 26, r.Y + 8, 40, 40), 10); Txt(g, a.Key.Substring(0, 1).ToUpper(), fH, T.Sub, new RectangleF(r.X + 26, r.Y + 8, 40, 40), 1); }
                br.Color = F(T.Fg);
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.LineLimit })
                    g.DrawString(a.Key, fXS, br, new RectangleF(r.X + 3, r.Y + 54, r.Width - 6, 34), sf);
                Z(r, "mapp" + i, () => LaunchApp(a.Value));
            }
            if (maxRow > 0) Fill(g, A(T.Fg, 60), new RectangleF(688, 104 + 260f * appRow / (maxRow + rows), 4, Math.Max(20, 290f * rows / (maxRow + rows))), 2);
        }

        // ───────────── екранний час ─────────────
        readonly ScreenTime screen = new ScreenTime();
        int screenScroll;

        static string Dur(double sec)
        {
            int m = (int)(sec / 60);
            if (m < 1) return "<1 " + L.T("хв ");
            return m >= 60 ? (m / 60) + " " + L.T("год") + " " + (m % 60) + " " + L.T("хв ") : m + " " + L.T("хв ");
        }

        void DrawScreenTime(Graphics g)
        {
            var today = DateTime.Now;
            var apps = screen.Apps(today);
            double total = screen.Total(today);
            Card(g, new RectangleF(16, 54, 386, 100));
            string[] v = { Dur(total), Dur(screen.Focus(today)), apps.Count + "" };
            string[] n = { L.T("Сьогодні"), L.T("Найдовше поспіль"), L.T("Програм") };
            for (int i = 0; i < 3; i++)
            {
                var c = new RectangleF(16 + i * 128.6f, 76, 128.6f, 30);
                using (var f = new Font("Segoe UI Semibold", 20, GraphicsUnit.Pixel)) Txt(g, v[i], f, T.Fg, c, 1);
                Txt(g, n[i], fXS, T.Sub, new RectangleF(c.X, 108, c.Width, 18), 1);
            }
            Card(g, new RectangleF(16, 164, 386, 234));
            Cap(g, L.T("Останні 7 днів"), 30, 174, 200);
            double max = 1, sum = 0; int cnt = 0;
            var d = new double[7];
            for (int i = 0; i < 7; i++) { d[i] = screen.Total(today.AddDays(i - 6)); max = Math.Max(max, d[i]); if (d[i] > 0) { sum += d[i]; cnt++; } }
            if (cnt > 0) Txt(g, L.T("у середньому") + " " + Dur(sum / cnt), fXS, T.Sub, new RectangleF(200, 174, 190, 18), 2);
            for (int i = 0; i < 7; i++)
            {
                float x = 30 + i * 52, h = Math.Max(4, (float)(130 * d[i] / max));
                Fill(g, i == 6 ? T.Accent : A(T.Fg, T.Light ? 50 : 70), new RectangleF(x + 8, 366 - h, 30, h), 8);
                if (d[i] > 0) Txt(g, d[i] >= 3600 ? (d[i] / 3600).ToString("0.0", L.Culture) + " " + L.T("год") : (int)(d[i] / 60) + " " + L.T("хв "), fXS, T.Sub, new RectangleF(x - 4, 348 - h, 54, 16), 1);
                Txt(g, WeatherService.Cap(today.AddDays(i - 6).ToString("ddd", L.Culture)), fXS, i == 6 ? T.Fg : T.Sub, new RectangleF(x, 372, 46, 18), 1);
            }
            Card(g, new RectangleF(412, 54, 272, 344));
            Cap(g, L.T("За програмами"), 426, 64, 200);
            screenScroll = Math.Max(0, Math.Min(Math.Max(0, apps.Count - 7), screenScroll));
            if (apps.Count == 0) Txt(g, L.T("Рахую з цієї хвилини"), fS, T.Sub, new RectangleF(412, 200, 272, 24), 1);
            Color[] pal = { Purple, Green, Blue, Orange, Red };
            for (int k = 0; k < 7 && k + screenScroll < apps.Count; k++)
            {
                var a = apps[k + screenScroll];
                float y = 88 + k * 44;
                var img = a.Key.IndexOf('\\') >= 0 ? MenuIcon(a.Key) : null;
                if (img != null) Img(g, img, new RectangleF(426, y + 5, 26, 26), 6); else Fill(g, A(pal[k % 5], 90), new RectangleF(426, y + 5, 26, 26), 7);
                Txt(g, a.Key.IndexOf('\\') >= 0 ? AppTitle(a.Key) : a.Key, fS, T.Fg, new RectangleF(460, y, 140, 20), 0);
                Txt(g, Dur(a.Value), fS, T.Fg, new RectangleF(590, y, 82, 20), 2);
                Bar(g, 462, y + 28, 166, (float)(a.Value / Math.Max(1, apps[0].Value)), pal[(k + screenScroll) % 5], 4);
                Txt(g, (int)Math.Round(a.Value * 100 / Math.Max(1, total)) + "%", fXS, T.Sub, new RectangleF(630, y + 19, 42, 18), 2);
            }
        }

        // ───────────── завдання й таймери ─────────────
        int taskView;   // 0 завдання, 1 помодоро, 2 таймер, 3 секундомір, 4 відлік, 5 нагадування, 6 вода
        List<Todo> todos;
        bool pomRun, pomRest; DateTime pomEnd; double pomLeft = 25 * 60; int pomDone;

        static string TodoPath { get { return Path.Combine(Settings.Dir, "tasks.txt"); } }

        List<Todo> Todos
        {
            get
            {
                if (todos != null) return todos;
                todos = new List<Todo>();
                try { if (!shotMode && File.Exists(TodoPath)) foreach (var l in File.ReadAllLines(TodoPath, Encoding.UTF8)) { var t = Todo.FromLine(l); if (t != null) todos.Add(t); } } catch { }
                return todos;
            }
        }

        void SaveTodos()
        {
            if (shotMode) return;
            try { var l = new List<string>(); foreach (var t in Todos) l.Add(t.Line()); File.WriteAllLines(TodoPath, l.ToArray(), Encoding.UTF8); } catch { }
        }

        static char KindOf(int view) { return view == 4 ? 'C' : view == 5 ? 'R' : 'T'; }
        bool TaskInput { get { return taskView == 0 || taskView == 4 || taskView == 5; } }

        void AddTodo(string s)
        {
            if ((s ?? "").Trim().Length == 0) return;
            var t = Todo.Parse(s, KindOf(taskView), DateTime.Now);
            if (t.Text.Length == 0) t.Text = L.T("Нагадування");
            if (t.Kind != 'T' && t.When == DateTime.MinValue)
            {
                Activity("\uE783", t.Kind == 'C' ? L.T("Додайте дату, наприклад 01.07") : L.T("Додайте час, наприклад 18:30"), null, -1, Orange, 3000);
                taskHint = DateTime.Now.AddSeconds(4);
                return;
            }
            Todos.Insert(0, t); SaveTodos();
            overlay.Box.Text = "";
        }
        DateTime taskHint;

        double PomLeft { get { return pomRun ? Math.Max(0, (pomEnd - DateTime.Now).TotalSeconds) : pomLeft; } }

        void PomToggle()
        {
            if (pomRun) { pomLeft = PomLeft; pomRun = false; } else { pomEnd = DateTime.Now.AddSeconds(pomLeft); pomRun = true; }
        }

        /// Раз на секунду: нагадування, завдання з часом і помодоро.
        void TasksTick(DateTime now)
        {
            bool changed = false;
            foreach (var t in Todos)
            {
                if (t.Done || t.Fired || t.Kind == 'C' || t.When == DateTime.MinValue || t.When.TimeOfDay == TimeSpan.Zero || t.When > now) continue;
                t.Fired = true; changed = true;
                Activity("\uEA8F", t.Text, t.When.ToString("HH:mm"), -1, Orange, 12000);
                SystemSounds.Exclamation.Play();
            }
            if (changed) SaveTodos();
            if (pomRun && PomLeft <= 0)
            {
                if (!pomRest) pomDone++;
                pomRest = !pomRest;
                pomLeft = pomRest ? (pomDone % 4 == 0 ? 15 : 5) * 60 : 25 * 60;
                pomEnd = now.AddSeconds(pomLeft);
                Activity("\uE916", pomRest ? L.T("Час відпочити") : L.T("Час працювати"), (int)(pomLeft / 60) + L.T(" хв"), -1, pomRest ? Green : T.Accent, 8000);
                SystemSounds.Exclamation.Play();
            }
        }

        int Water
        {
            get { var p = (S.Water ?? "").Split(':'); int v; return p.Length == 2 && p[0] == ScreenTime.Key(DateTime.Now) && int.TryParse(p[1], out v) ? v : 0; }
            set { S.Water = ScreenTime.Key(DateTime.Now) + ":" + Math.Max(0, value); S.Save(); }
        }

        void DrawTasks(Graphics g)
        {
            int open = 0, cd = 0, rem = 0;
            foreach (var t in Todos) if (!t.Done) { if (t.Kind == 'T') open++; else if (t.Kind == 'C') cd++; else if (!t.Fired) rem++; }
            string[] ic = { "\uE73A", "\uE916", "\uE917", "\uE916", "\uE787", "\uEA8F", "\uEB42" };
            string[] nm = { L.T("Завдання"), L.T("Помодоро"), L.T("Таймер"), L.T("Секундомір"), L.T("Відлік"), L.T("Нагадування"), L.T("Вода") };
            string[] sb = { open > 0 ? open + "" : L.T("усе зроблено"), pomRun ? Clock(PomLeft) : L.T("25 хв роботи"), tmRun ? Clock(TimerRemaining) : L.T("оберіть час"), Clock(SwElapsed), cd > 0 ? cd + "" : L.T("свята, іспити"), rem > 0 ? rem + "" : L.T("немає"), Water + " / 2500 " + L.T("мл") };
            for (int i = 0; i < 7; i++)
            {
                int k = i;
                var r = new RectangleF(16, 54 + i * 49, 180, 45);
                if (taskView == i) Fill(g, A(T.Fg, T.Light ? 24 : 34), r, 12); else if (Hot("tv" + i)) Fill(g, T.Card, r, 12);
                Glyph(g, ic[i], 15, taskView == i ? T.Accent : T.Sub, r.X + 22, r.Y + 22);
                Txt(g, nm[i], fB, T.Fg, new RectangleF(r.X + 42, r.Y + 4, 134, 20), 0);
                Txt(g, sb[i], fXS, T.Sub, new RectangleF(r.X + 42, r.Y + 23, 134, 16), 0);
                Z(r, "tv" + i, () => { taskView = k; if (k == 2) swMode = false; if (k == 3) swMode = true; if (overlay.Visible) overlay.Hide(); });
            }
            Line(g, A(T.Fg, 30), 1, 206, 58, 206, 396);
            if (taskView == 2 || taskView == 3) { Scaled(g, 1.02f, 196, 24, DrawTimer); return; }
            if (taskView == 1) { DrawPomodoro(g); return; }
            if (taskView == 6) { DrawWater(g); return; }

            Fill(g, T.Card, new RectangleF(218, 54, 466, 40), 14);
            Glyph(g, "\uE710", 13, T.Accent, 238, 74);
            string ph = taskView == 0 ? L.T("Нове завдання: купити хліб 18:30") : taskView == 4 ? L.T("Відпустка 01.07") : L.T("Подзвонити завтра 9:00");
            if (!overlay.Visible) Txt(g, ph, fT, T.Sub, new RectangleF(256, 54, 410, 40), 0);
            if (DateTime.Now < taskHint) Txt(g, taskView == 4 ? L.T("Додайте дату, наприклад 01.07") : L.T("Додайте час, наприклад 18:30"), fXS, Orange, new RectangleF(222, 94, 460, 16), 0);
            char kind = KindOf(taskView);
            var list = new List<Todo>();
            foreach (var t in Todos) if (t.Kind == kind) list.Add(t);
            list.Sort((a, b) => a.Done != b.Done ? (a.Done ? 1 : -1) : (a.When == DateTime.MinValue ? DateTime.MaxValue : a.When).CompareTo(b.When == DateTime.MinValue ? DateTime.MaxValue : b.When));
            if (list.Count == 0)
            {
                Glyph(g, ic[taskView], 30, T.Sub, 451, 210);
                Txt(g, L.T("Поки порожньо"), fH, T.Fg, new RectangleF(218, 236, 466, 24), 1);
                Txt(g, L.T("Напишіть угорі й натисніть Enter"), fS, T.Sub, new RectangleF(218, 260, 466, 20), 1);
            }
            for (int i = 0; i < list.Count && i < 6; i++)
            {
                var t = list[i];
                float y = 112 + i * 48;
                var r = new RectangleF(218, y, 466, 42);
                Card(g, r);
                float x = 232;
                if (kind != 'C')
                {
                    var c = new RectangleF(230, y + 11, 20, 20);
                    pen.Width = 1.6f; pen.Color = F(t.Done ? Green : T.Sub);
                    if (t.Done) { Fill(g, Green, c, 10); Glyph(g, "\uE73E", 10, Color.White, 240, y + 21); } else g.DrawEllipse(pen, c);
                    Z(new RectangleF(222, y, 36, 42), "td" + i, () => { t.Done = !t.Done; SaveTodos(); });
                    x = 262;
                }
                string right = "";
                if (kind == 'C') { int days = (int)(t.When.Date - DateTime.Now.Date).TotalDays; right = days == 0 ? L.T("сьогодні") : days < 0 ? L.T("минуло") : days + " " + L.T("дн."); }
                else if (t.When != DateTime.MinValue) right = t.When.Date == DateTime.Now.Date ? t.When.ToString("HH:mm") : t.When.ToString(t.When.TimeOfDay == TimeSpan.Zero ? "dd.MM" : "dd.MM HH:mm");
                Txt(g, t.Text, fT, t.Done ? T.Sub : T.Fg, new RectangleF(x, y, 530 - x + 20, 42), 0);
                Txt(g, right, kind == 'C' ? fB : fS, kind == 'C' ? T.Accent : !t.Done && t.When < DateTime.Now ? Orange : T.Sub, new RectangleF(540, y, 106, 42), 2);
                BtnIcon(g, "\uE711", 10, 664, y + 21, "tx" + i, () => { Todos.Remove(t); SaveTodos(); });
            }
            if (list.Count > 6) Txt(g, L.T("ще") + " " + (list.Count - 6), fXS, T.Sub, new RectangleF(218, 396, 466, 16), 1);
        }

        void DrawPomodoro(Graphics g)
        {
            double full = pomRest ? (pomDone % 4 == 0 ? 15 : 5) * 60 : 25 * 60;
            Color c = pomRest ? Green : T.Accent;
            Ring(g, 451, 190, 96, 10, (float)(PomLeft / full), c);
            Txt(g, Clock(PomLeft), fClock, T.Fg, new RectangleF(351, 156, 200, 56), 1);
            Txt(g, pomRest ? L.T("Відпочинок") : L.T("Робота"), fS, T.Sub, new RectangleF(351, 214, 200, 20), 1);
            for (int i = 0; i < 4; i++) Fill(g, i < pomDone % 4 || (pomDone > 0 && pomDone % 4 == 0 && pomRest) ? c : A(T.Fg, 50), new RectangleF(421 + i * 16, 302, 9, 9), 5);
            var b = new RectangleF(311, 326, 136, 44);
            Fill(g, Hot("pgo") ? Theme.Mix(T.Accent, Color.White, 0.15f) : T.Accent, b, 16);
            Txt(g, pomRun ? L.T("Пауза") : L.T("Старт"), fB, OnAccent, b, 1);
            Z(b, "pgo", PomToggle);
            Chip(g, new RectangleF(455, 326, 136, 44), L.T("Скинути"), "prs", () => { pomRun = pomRest = false; pomDone = 0; pomLeft = 25 * 60; });
        }

        void DrawWater(Graphics g)
        {
            int w = Water;
            Ring(g, 451, 176, 90, 12, w / 2500f, Blue);
            using (var f = new Font("Segoe UI Light", 40, GraphicsUnit.Pixel)) Txt(g, w + "", f, T.Fg, new RectangleF(351, 142, 200, 52), 1);
            Txt(g, L.T("з 2500 мл"), fS, T.Sub, new RectangleF(351, 196, 200, 20), 1);
            int[] ml = { 150, 250, 500 };
            for (int i = 0; i < 3; i++) { int v = ml[i]; Chip(g, new RectangleF(246 + i * 104, 306, 98, 44), "+" + v + " " + L.T("мл"), "wa" + i, () => { Water = Water + v; }); }
            Chip(g, new RectangleF(558, 306, 98, 44), L.T("Скинути"), "warst", () => { Water = 0; });
            Txt(g, w >= 2500 ? L.T("Норму на сьогодні виконано") : L.T("Щодня відлік починається заново"), fXS, T.Sub, new RectangleF(218, 362, 466, 18), 1);
        }

        // ───────────── конвертер картинок ─────────────
        readonly List<string> convFiles = new List<string>();
        int convFmt, convSize; float convQ = 0.85f; bool convBusy; string convMsg;
        static readonly int[] ConvSides = { 0, 1920, 1280, 640 };

        void ConvAdd(IEnumerable<string> paths)
        {
            foreach (var p in paths) if (ImageConverter.Supported(p) && !convFiles.Contains(p) && convFiles.Count < 50) convFiles.Add(p);
            convMsg = null;
        }

        void ConvPick()
        {
            dialogOpen = true;
            try
            {
                using (var d = new OpenFileDialog { Multiselect = true, Filter = L.T("Картинки") + "|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.ico" })
                    if (FrontDialog.Show(d) == DialogResult.OK) ConvAdd(d.FileNames);
            }
            finally { dialogOpen = false; }
        }

        void ConvRun()
        {
            if (convBusy || convFiles.Count == 0) return;
            convBusy = true; convMsg = L.T("Перетворюю…");
            var files = convFiles.ToArray(); int fmt = convFmt, q = (int)(convQ * 100), side = ConvSides[convSize];
            ThreadPool.QueueUserWorkItem(delegate
            {
                int ok = 0; string last = null;
                foreach (var f in files) try { last = ImageConverter.Convert(f, fmt, q, side); ok++; } catch (Exception e) { Log.Write("convert: " + e.Message); }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        convBusy = false;
                        convMsg = L.T("Готово") + ": " + ok + " / " + files.Length;
                        if (ok == files.Length) convFiles.Clear();
                        if (last != null) AddToShelf(last);
                    }));
                }
                catch { }
            });
        }

        void DrawConverter(Graphics g)
        {
            Cap(g, L.T("Картинки"), 20, 54, 200);
            var dz = new RectangleF(16, 78, 316, 320);
            Fill(g, Hot("cvpick") ? A(T.Fg, T.Light ? 14 : 20) : A(T.Fg, T.Light ? 6 : 10), dz, 18);
            pen.Width = 1.4f; pen.Color = F(A(T.Fg, 80)); pen.DashStyle = DashStyle.Dash;
            using (var p = RR(dz, 18)) g.DrawPath(pen, p);
            pen.DashStyle = DashStyle.Solid;
            Z(dz, "cvpick", () => BeginInvoke(new Action(ConvPick)));
            if (convFiles.Count == 0)
            {
                Glyph(g, "\uEB9F", 32, T.Sub, 174, 200);
                Txt(g, L.T("Перетягніть картинки сюди"), fH, T.Fg, new RectangleF(16, 228, 316, 24), 1);
                Txt(g, L.T("або натисніть, щоб вибрати"), fS, T.Sub, new RectangleF(16, 252, 316, 20), 1);
                Txt(g, L.T("Усе лишається на цьому комп'ютері"), fXS, Green, new RectangleF(16, 276, 316, 18), 1);
            }
            for (int i = 0; i < convFiles.Count && i < 7; i++)
            {
                string f = convFiles[i];
                var r = new RectangleF(26, 88 + i * 40, 296, 34);
                Card(g, r);
                Txt(g, Path.GetFileName(f), fS, T.Fg, new RectangleF(38, r.Y, 240, 34), 0);
                BtnIcon(g, "\uE711", 10, 304, r.Y + 17, "cvx" + i, () => convFiles.Remove(f));
            }
            if (convFiles.Count > 7) Txt(g, L.T("ще") + " " + (convFiles.Count - 7), fXS, T.Sub, new RectangleF(16, 374, 316, 18), 1);

            Cap(g, L.T("Формат"), 352, 54, 200);
            Seg(g, new RectangleF(350, 78, 334, 40), ImageConverter.Formats, convFmt, "cvf", i => convFmt = i);
            Cap(g, L.T("Якість"), 352, 134, 200);
            bool hasQ = convFmt == 0 || convFmt == 3;
            if (hasQ) Slider(g, new RectangleF(350, 158, 334, 40), "\uE9E9", convQ, T.Accent, "cvq", v => convQ = Math.Max(0.1f, v));
            else Txt(g, L.T("Цей формат зберігає картинку без втрат"), fS, T.Sub, new RectangleF(352, 158, 330, 40), 0);
            Cap(g, L.T("Розмір"), 352, 214, 200);
            Seg(g, new RectangleF(350, 238, 334, 40), new[] { L.T("Як є"), "1920", "1280", "640" }, convSize, "cvs", i => convSize = i);
            Txt(g, L.T("Новий файл з'явиться поруч з оригіналом і на полиці"), fXS, T.Sub, new RectangleF(352, 290, 332, 18), 0);
            if (convMsg != null) Txt(g, convMsg, fB, Green, new RectangleF(352, 354, 170, 44), 0);
            var go = new RectangleF(534, 354, 150, 44);
            bool can = convFiles.Count > 0 && !convBusy;
            Fill(g, can ? (Hot("cvgo") ? Theme.Mix(T.Accent, Color.White, 0.15f) : T.Accent) : T.Card, go, 16);
            Txt(g, L.T("Перетворити"), fB, can ? OnAccent : T.Sub, go, 1);
            Z(go, "cvgo", ConvRun);
        }

        void Seg(Graphics g, RectangleF r, string[] items, int cur, string id, Action<int> pick)
        {
            Fill(g, T.Card, r, 13);
            float w = (r.Width - 6) / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                int k = i;
                var c = new RectangleF(r.X + 3 + i * w, r.Y + 3, w, r.Height - 6);
                if (i == cur) Fill(g, T.Light ? Color.FromArgb(24, 24, 28) : Color.White, c, 11); else if (Hot(id + i)) Fill(g, T.Card, c, 11);
                Txt(g, items[i], fB, i == cur ? (T.Light ? Color.White : Color.FromArgb(18, 18, 20)) : T.Fg, c, 1);
                Z(c, id + i, () => pick(k));
            }
        }

        // ───────────── тест швидкості ─────────────
        readonly SpeedTest speed = new SpeedTest();

        void DrawSpeed(Graphics g)
        {
            const float cx = 150, cy = 214, r = 108;
            Color teal = Color.FromArgb(255, 64, 200, 224);
            float val = speed.Running ? speed.Live : Math.Max(0, speed.Down);
            float v = Clamp01((float)(Math.Log10(1 + val) / 3));   // шкала до 1000 Мбіт/с
            pen.Width = 13; pen.Color = F(A(T.Fg, T.Light ? 28 : 36)); g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, 135, 270);
            if (v > 0.003f) { pen.Color = F(teal); g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, 135, 270 * v); }
            int[] marks = { 0, 5, 20, 100, 500, 1000 };
            foreach (int m in marks)
            {
                double a = (135 + 270 * Math.Log10(1 + m) / 3.0005) * Math.PI / 180;
                Txt(g, m + "", fXS, T.Sub, new RectangleF(cx + (float)Math.Cos(a) * 84 - 20, cy + (float)Math.Sin(a) * 84 - 8, 40, 16), 1);
            }
            var b = new RectangleF(cx - 52, cy - 52, 104, 104);
            Fill(g, Theme.Mix(T.Bg1, teal, Hot("spgo") ? 0.3f : 0.18f), b, 52);
            pen.Width = 2; pen.Color = F(teal); g.DrawEllipse(pen, b);
            using (var f = new Font("Segoe UI Semibold", speed.Running ? 26 : 22, GraphicsUnit.Pixel))
                Txt(g, speed.Running ? speed.Live.ToString(speed.Live < 10 ? "0.0" : "0", L.Culture) : L.T("Старт"), f, teal, speed.Running ? new RectangleF(b.X, b.Y - 6, 104, 104) : b, 1);
            if (speed.Running) Txt(g, L.T("Мбіт/с"), fXS, T.Sub, new RectangleF(b.X, cy + 14, 104, 16), 1);
            Z(b, "spgo", speed.Start);
            Txt(g, speed.Running ? speed.Stage : speed.Error, fS, speed.Error != null && !speed.Running ? Orange : T.Sub, new RectangleF(20, 340, 260, 20), 1);
            Txt(g, L.T("Сервер: Cloudflare. Тест витрачає трафік"), fXS, T.Sub, new RectangleF(10, 376, 290, 18), 1);

            SpeedRow(g, 54, "\uE701", Orange, L.T("Пінг"), speed.Ping, L.T("мс"));
            SpeedRow(g, 116, "\uE74B", teal, L.T("Завантаження"), speed.Down, L.T("Мбіт/с"));
            SpeedRow(g, 178, "\uE74A", Purple, L.T("Вивантаження"), speed.Up, L.T("Мбіт/с"));
            Card(g, new RectangleF(312, 244, 180, 154));
            Cap(g, L.T("Історія"), 326, 252, 150);
            lock (speed.History)
            {
                float max = 1; foreach (float h in speed.History) max = Math.Max(max, h);
                for (int i = 0; i < speed.History.Count; i++) { float h = Math.Max(4, 96 * speed.History[i] / max); Fill(g, teal, new RectangleF(326 + i * 15.5f, 384 - h, 11, h), 4); }
            }
            Card(g, new RectangleF(504, 54, 180, 344));
            Cap(g, L.T("Підійде для"), 518, 62, 150);
            string[] nm = { L.T("Відео 4K"), L.T("Відеодзвінки"), L.T("Ігри онлайн"), L.T("Великі файли") };
            string[] ic = { "\uE714", "\uE8AA", "\uE7FC", "\uE896" };
            bool done = speed.Down > 0;
            int[] lv = { speed.Down >= 25 ? 2 : speed.Down >= 12 ? 1 : 0, speed.Down >= 5 && speed.Up >= 3 ? 2 : speed.Up >= 1 ? 1 : 0, speed.Ping >= 0 && speed.Ping <= 50 ? 2 : speed.Ping >= 0 && speed.Ping <= 110 ? 1 : 0, speed.Down >= 200 ? 2 : speed.Down >= 40 ? 1 : 0 };
            for (int i = 0; i < 4; i++)
            {
                float y = 92 + i * 74;
                Fill(g, T.Card, new RectangleF(514, y, 160, 64), 14);
                Glyph(g, ic[i], 14, T.Sub, 532, y + 20);
                Txt(g, nm[i], fS, T.Fg, new RectangleF(548, y + 9, 122, 22), 0);
                Txt(g, !done ? "—" : lv[i] == 2 ? L.T("чудово") : lv[i] == 1 ? L.T("нормально") : L.T("слабо"), fB, !done ? T.Sub : lv[i] == 2 ? Green : lv[i] == 1 ? Orange : Red, new RectangleF(548, y + 33, 122, 22), 0);
            }
        }

        void SpeedRow(Graphics g, float y, string glyph, Color c, string name, float v, string unit)
        {
            Card(g, new RectangleF(312, y, 180, 54));
            Fill(g, Theme.Mix(T.Bg1, c, 0.25f), new RectangleF(320, y + 11, 32, 32), 16);
            Glyph(g, glyph, 14, c, 336, y + 27);
            Txt(g, name, fXS, T.Sub, new RectangleF(360, y + 5, 128, 18), 0);
            Txt(g, v < 0 ? "—" : v.ToString(v < 100 ? "0.#" : "0", L.Culture) + " " + unit, fH, T.Fg, new RectangleF(360, y + 24, 128, 22), 0);
        }

        /// Нові вкладки: що оновлювати, поки вони відкриті.
        void PanelTick(DateTime now)
        {
            if (shotMode) return;
            screen.Tick(now, media.Info.HasSession && media.Info.Playing);
            TasksTick(now);
            bool stats = expanded && tab == TAB_STATS;
            if (stats) sens.Update(true); else if (gameMode || SlotUses(SL_PING) || WOn(11)) sens.Update(false);
            if (!stats && (SlotUses(SL_NET) || WOn(11))) sys.UpdateNet();
        }

        void PanelOpen(int t)
        {
            if (t == TAB_CTRL) { RefreshToggles(); micMuted = mic.Muted; Brightness.Read(); }
            else if (t == TAB_APPS) AppIndex.Warm();
            else if (t == TAB_STATS) { micMuted = mic.Muted; lastDisk = DateTime.MinValue; }
        }

        bool PanelWheel(int d)
        {
            if (tab == TAB_APPS) { appRow -= d; return true; }
            if (tab == TAB_SCREEN) { screenScroll -= d; return true; }
            return false;
        }
    }
}
