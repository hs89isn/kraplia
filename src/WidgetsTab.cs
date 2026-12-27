using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────── віджети робочого столу і сторінка, де їх додають ─────────────
    partial class Island
    {
        const int TAB_WIDGETS = 17;
        static readonly string[] WNames = { "Навантаження", "Годинник і погода", "Музика", "Календар", "Екранний час", "Завдання", "Привітання", "Диски", "Відлік", "Вода", "Нотатка", "Мережа" };
        static readonly string[] WDesc = { "Процесор, відео, пам'ять", "Час, дата, погода", "Пісня й кнопки", "Сітка на місяць", "Сьогодні й за програмами", "Список із галочками", "Вітання й дата",
            "Вільне місце", "Днів до події", "Клік — плюс 250 мл", "Текст із «Нотаток»", "Швидкість і пінг" };
        static readonly string[] WIcons = { "\uE9D9", "\uE823", "\uE8D6", "\uE787", "\uE916", "\uE73A", "\uE706", "\uEDA2", "\uE7C1", "\uEB42", "\uE70F", "\uE701" };
        public static readonly int[] WHeights = { 176, 156, 104, 206, 160, 160, 104, 130, 104, 104, 150, 104 };
        readonly List<DesktopWidget> dws = new List<DesktopWidget>();

        bool WOn(int kind) { foreach (var w in dws) if (w.Kind == kind) return true; return false; }

        /// Запис у налаштуваннях: «вид:x:y:розмір;…».
        List<int[]> WList()
        {
            var l = new List<int[]>();
            foreach (var part in (S.WidgetList ?? "").Split(';'))
            {
                var p = part.Split(':'); var v = new int[4]; bool ok = p.Length == 4;
                for (int i = 0; ok && i < 4; i++) ok = int.TryParse(p[i], out v[i]);
                if (ok && v[0] >= 0 && v[0] < WNames.Length) l.Add(v);
            }
            return l;
        }

        void SaveWList(List<int[]> l)
        {
            var s = new List<string>();
            foreach (var v in l) s.Add(v[0] + ":" + v[1] + ":" + v[2] + ":" + v[3]);
            S.WidgetList = string.Join(";", s.ToArray()); S.Save();
        }

        const int NOPOS = -99999;

        void UpdateWidgets()
        {
            if (shotMode) return;
            foreach (var w in dws) w.Close();
            dws.Clear();
            if (!S.Widgets) return;
            var list = WList();
            if (list.Count == 0)   // уперше: два віджети зі старих версій на своїх місцях
            {
                list.Add(new[] { 0, S.WLoadX >= 0 ? S.WLoadX : NOPOS, S.WLoadY, 1 });
                list.Add(new[] { 1, S.WClockX >= 0 ? S.WClockX : NOPOS, S.WClockY, 1 });
            }
            foreach (var v in list)
            {
                if (v[1] == NOPOS) FreeSpot(v, list);
                var w = new DesktopWidget(this, v[0], v[1], v[2], v[3]);
                dws.Add(w); w.Show();
            }
            SaveWList(list);
        }

        /// Вільне місце: стовпчиком від правого краю.
        void FreeSpot(int[] v, List<int[]> list)
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            int gap = (int)(12 * scale), w = (int)(230 * scale), h = (int)(WHeights[v[0]] * scale);
            for (int x = wa.Right - w - gap; x > wa.Left; x -= w + gap)
                for (int y = wa.Top + (int)(60 * scale); y + h < wa.Bottom; y += gap)
                {
                    var r = new Rectangle(x, y, w, h); bool free = true;
                    foreach (var o in list) if (o != v && o[1] != NOPOS && r.IntersectsWith(new Rectangle(o[1], o[2], (int)(w * WSize(o[3])), (int)(WHeights[o[0]] * scale * WSize(o[3]))))) free = false;
                    if (free) { v[1] = x; v[2] = y; return; }
                }
            v[1] = wa.Right - w - gap; v[2] = wa.Top + gap;
        }

        public static float WSize(int s) { return s == 0 ? 0.85f : s == 2 ? 1.25f : 1; }

        void WToggle(int kind)
        {
            var l = S.Widgets ? WList() : new List<int[]>();
            int at = l.FindIndex(v => v[0] == kind);
            if (at >= 0) l.RemoveAt(at); else l.Add(new[] { kind, NOPOS, 0, 1 });
            SaveWList(l);
            S.Widgets = l.Count > 0; S.Save();
            UpdateWidgets(); BuildTrayMenu();
        }

        public float WidgetScale { get { return scale; } }
        public bool WidgetsTop { get { return S.WidgetsTop; } }

        public void WidgetMoved(int kind, int x, int y)
        {
            var l = WList();
            foreach (var v in l) if (v[0] == kind) { v[1] = x; v[2] = y; }
            SaveWList(l);
        }

        public void WidgetMenu(int kind)
        {
            var m = new ContextMenu();
            string[] sz = { L.T("Малий"), L.T("Звичайний"), L.T("Великий") };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                m.MenuItems.Add(sz[i], delegate { var l = WList(); foreach (var v in l) if (v[0] == kind) v[3] = k; SaveWList(l); UpdateWidgets(); });
            }
            m.MenuItems.Add("-");
            m.MenuItems.Add(L.T("Прибрати віджет"), delegate { WToggle(kind); });
            m.MenuItems.Add(L.T("Сховати віджети"), delegate { S.Widgets = false; S.Save(); UpdateWidgets(); BuildTrayMenu(); });
            m.Show(this, PointToClient(Cursor.Position));
        }

        /// Клік по віджету (не перетягування).
        public void WidgetClick(int kind, float x, float y)
        {
            if (kind == 2 && y > 62) { if (x > 100 && x < 134) media.Prev(); else if (x < 168 && x >= 134) media.Toggle(); else if (x < 202 && x >= 168) media.Next(); }
            else if (kind == 5)
            {
                int row = (int)((y - 38) / 23), i = 0;
                if (y >= 38) foreach (var t in Todos) if (t.Kind == 'T' && !t.Done && i++ == row) { t.Done = true; SaveTodos(); break; }
            }
            else if (kind == 9) Water = Water + 250;
        }

        void WidgetsTick(DateTime now)
        {
            foreach (var w in dws)
                if (w.Kind == 0 || w.Kind == 2 || w.Kind == 11 || now.Second % 10 == 0 || w.Dirty) { w.Dirty = false; w.Redraw(); }
        }

        void PaintWidget2(Graphics g, int kind, float w, float h)
        {
            var now = DateTime.Now;
            if (kind == 2)
            {
                var m = media.Info;
                var art = new RectangleF(16, 16, 72, 72);
                if (m.HasSession && m.Art != null) Img(g, m.Art, art, 14); else { Fill(g, A(T.Accent, 60), art, 14); Glyph(g, "\uE8D6", 24, T.Accent, 52, 52); }
                Txt(g, m.HasSession ? (m.Title.Length > 0 ? m.Title : L.T("Без назви")) : L.T("Нічого не грає"), fB, T.Fg, new RectangleF(98, 15, w - 110, 20), 0);
                if (!m.HasSession) return;
                Txt(g, m.Artist, fXS, T.Sub, new RectangleF(98, 34, w - 110, 16), 0);
                if (m.DurSec > 1) Bar(g, 101, 58, w - 118, (float)(m.Position / m.DurSec), T.Accent, 3);
                Glyph(g, "\uE892", 13, T.Fg, 117, 78); Glyph(g, m.Playing ? "\uE769" : "\uE768", 16, T.Fg, 151, 78); Glyph(g, "\uE893", 13, T.Fg, 185, 78);
            }
            else if (kind == 3)
            {
                Txt(g, WeatherService.Cap(now.ToString("MMMM yyyy", L.Culture)), fB, T.Fg, new RectangleF(16, 10, w - 32, 20), 0);
                var first = new DateTime(now.Year, now.Month, 1);
                int off = ((int)first.DayOfWeek + 6) % 7;
                float cw7 = (w - 24) / 7;
                for (int i = 0; i < 7; i++) Txt(g, first.AddDays(i - off).ToString("ddd", L.Culture).Substring(0, 2), fXS, T.Sub, new RectangleF(12 + i * cw7, 34, cw7, 16), 1);
                for (int d = 1; d <= DateTime.DaysInMonth(now.Year, now.Month); d++)
                {
                    int c = off + d - 1;
                    var r = new RectangleF(12 + c % 7 * cw7, 53 + c / 7 * 24, cw7, 22);
                    if (d == now.Day) Fill(g, T.Accent, new RectangleF(r.X + cw7 / 2 - 11, r.Y, 22, 22), 11);
                    Txt(g, d + "", fS, d == now.Day ? OnAccent : c % 7 > 4 ? T.Sub : T.Fg, r, 1);
                }
            }
            else if (kind == 4)
            {
                Txt(g, L.T("Екранний час"), fXS, T.Sub, new RectangleF(16, 10, w - 32, 18), 0);
                Txt(g, Dur(screen.Total(now)), fTemp2, T.Fg, new RectangleF(13, 26, w - 26, 40), 0);
                var apps = screen.Apps(now);
                Color[] pal = { Purple, Green, Blue };
                for (int i = 0; i < 3 && i < apps.Count; i++)
                {
                    float y = 74 + i * 26;
                    Txt(g, apps[i].Key.IndexOf('\\') >= 0 ? AppTitle(apps[i].Key) : apps[i].Key, fXS, T.Fg, new RectangleF(16, y, 120, 16), 0);
                    Txt(g, Dur(apps[i].Value), fXS, T.Sub, new RectangleF(w - 96, y, 80, 16), 2);
                    Bar(g, 18, y + 19, w - 36, (float)(apps[i].Value / Math.Max(1, apps[0].Value)), pal[i], 3);
                }
            }
            else if (kind == 5)
            {
                Txt(g, L.T("Завдання"), fB, T.Fg, new RectangleF(16, 10, w - 32, 20), 0);
                int n = 0;
                foreach (var t in Todos)
                {
                    if (t.Kind != 'T' || t.Done || n >= 5) continue;
                    float y = 38 + n++ * 23;
                    pen.Width = 1.5f; pen.Color = F(T.Sub); g.DrawEllipse(pen, 18, y + 4, 13, 13);
                    Txt(g, t.Text, fS, T.Fg, new RectangleF(38, y, w - 52, 21), 0);
                }
                if (n == 0) Txt(g, L.T("усе зроблено"), fS, T.Sub, new RectangleF(16, 60, w - 32, 30), 1);
            }
            else if (kind == 6)
            {
                int hh = now.Hour;
                Txt(g, hh < 5 ? L.T("Доброї ночі") : hh < 12 ? L.T("Добрий ранок") : hh < 18 ? L.T("Добрий день") : L.T("Добрий вечір"), fTemp2Small, T.Fg, new RectangleF(14, 14, w - 26, 36), 0);
                Txt(g, WeatherService.Cap(now.ToString("dddd, d MMMM", L.Culture)), fS, T.Sub, new RectangleF(16, 50, w - 32, 18), 0);
                if (weather.Data != null) Txt(g, Deg(weather.Data.Temp) + "  ·  " + WeatherService.Describe(weather.Data.Code), fS, T.Sub, new RectangleF(16, 70, w - 32, 18), 0);
            }
            else if (kind == 7)
            {
                Txt(g, L.T("Диски"), fXS, T.Sub, new RectangleF(16, 10, w - 32, 18), 0);
                int n = 0;
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady || n >= 3) continue;
                        double free = d.TotalFreeSpace / 1073741824.0, all = d.TotalSize / 1073741824.0;
                        float y = 32 + n++ * 31, used = (float)(1 - free / all);
                        Txt(g, d.Name.TrimEnd('\\'), fB, T.Fg, new RectangleF(16, y, 50, 18), 0);
                        Txt(g, L.T("вільно") + " " + free.ToString("0") + " " + L.T("ГБ"), fXS, T.Sub, new RectangleF(66, y, w - 82, 18), 2);
                        Bar(g, 18, y + 22, w - 36, used, used > 0.9f ? Red : Blue, 4);
                    }
                    catch { }
                }
            }
            else if (kind == 8)
            {
                Todo best = null;
                foreach (var t in Todos) if (t.Kind == 'C' && !t.Done && t.When.Date >= now.Date && (best == null || t.When < best.When)) best = t;
                var when = best != null ? best.When.Date : new DateTime(now.Year + 1, 1, 1);
                Txt(g, (when - now.Date).Days + "", fClock, T.Accent, new RectangleF(12, 12, 110, 54), 0);
                Txt(g, L.T("дн."), fS, T.Sub, new RectangleF(w - 80, 34, 64, 20), 2);
                Txt(g, best != null ? best.Text : L.T("до Нового року"), fT, T.Fg, new RectangleF(16, 70, w - 32, 20), 0);
            }
            else if (kind == 9)
            {
                Ring(g, 52, 52, 30, 7, Water / 2500f, Blue);
                Glyph(g, "\uEB42", 18, Blue, 52, 52);
                Txt(g, Water + " " + L.T("мл"), fH, T.Fg, new RectangleF(98, 28, w - 110, 22), 0);
                Txt(g, L.T("з 2500 мл"), fS, T.Sub, new RectangleF(98, 52, w - 110, 18), 0);
            }
            else if (kind == 10)
            {
                br.Color = F(T.Fg);
                g.DrawString(notes.Length > 0 ? notes : L.T("Напишіть щось у вкладці «Нотатки»"), fT, br, new RectangleF(14, 14, w - 28, h - 26), sfWrap);
            }
            else if (kind == 11)
            {
                Txt(g, L.T("Мережа"), fXS, T.Sub, new RectangleF(16, 10, 100, 18), 0);
                Txt(g, sens.Ping >= 0 ? L.T("Пінг") + " " + sens.Ping + " " + L.T("мс") : "", fXS, Green, new RectangleF(w - 116, 10, 100, 18), 2);
                Glyph(g, "\uE74B", 14, Green, 25, 45); Txt(g, SysInfo.Speed(sys.NetDown), fH, T.Fg, new RectangleF(42, 34, 160, 22), 0);
                Glyph(g, "\uE74A", 14, Purple, 25, 75); Txt(g, SysInfo.Speed(sys.NetUp), fH, T.Fg, new RectangleF(42, 64, 160, 22), 0);
            }
        }
        readonly Font fTemp2Small = new Font("Segoe UI Semibold", 22, GraphicsUnit.Pixel);

        // ───────── сторінка «Віджети» ─────────
        void DrawWidgetsTab(Graphics g)
        {
            var on = new List<int>();
            if (S.Widgets) foreach (var v in WList()) on.Add(v[0]);
            Color[] pal = { Green, Blue, Purple, Red, Orange };
            for (int i = 0; i < WNames.Length; i++)
            {
                int k = i; bool sel = on.Contains(i), hot = Hot("wg" + i);
                var r = new RectangleF(16 + (i % 4) * 169, 54 + (i / 4) * 94, 161, 86);
                Color c = pal[i % 5];
                Fill(g, sel ? Theme.Mix(T.Bg1, c, 0.24f) : hot ? A(T.Fg, T.Light ? 22 : 34) : T.Card, r, 16);
                Fill(g, Theme.Mix(T.Bg1, c, 0.32f), new RectangleF(r.X + 10, r.Y + 10, 28, 28), 9);
                Glyph(g, WIcons[i], 14, c, r.X + 24, r.Y + 24);
                var b = new RectangleF(r.Right - 36, r.Y + 10, 26, 26);
                Fill(g, sel ? c : A(T.Fg, T.Light ? 26 : 40), b, 13);
                Glyph(g, sel ? "\uE73E" : "\uE710", 11, sel ? Color.White : T.Fg, b.X + 13, b.Y + 13);
                Txt(g, L.T(WNames[i]), fB, T.Fg, new RectangleF(r.X + 10, r.Y + 42, r.Width - 16, 20), 0);
                Txt(g, L.T(WDesc[i]), fXS, T.Sub, new RectangleF(r.X + 10, r.Y + 61, r.Width - 16, 18), 0);
                Z(r, "wg" + i, () => WToggle(k));
            }
            Toggle(g, 20, 342, 240, L.T("Показувати віджети"), S.Widgets, "wgon", () => { S.Widgets = !S.Widgets; S.Save(); UpdateWidgets(); BuildTrayMenu(); });
            Toggle(g, 290, 342, 220, L.T("Поверх вікон"), S.WidgetsTop, "wgtop", () => { S.WidgetsTop = !S.WidgetsTop; S.Save(); UpdateWidgets(); });
            Txt(g, L.T("Перетягніть віджет, куди хочете. Правий клік — розмір або прибрати"), fXS, T.Sub, new RectangleF(20, 378, 660, 18), 0);
        }
    }
}
