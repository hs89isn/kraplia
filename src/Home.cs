using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kraplia
{
    /// «Головна», яку можна зібрати під себе: блоки вмикаються, вимикаються й міняються місцями.
    /// Тут же — програми швидкого запуску та знімки екрана з малюванням.
    partial class Island
    {
        static readonly string[] HomeIds = { "player", "apps", "shots", "volume", "stats" };
        static readonly string[] HomeNames = { "Музика й годинник", "Програми швидкого запуску", "Знімки екрана", "Гучність", "Показники системи" };
        static readonly float[] HomeBlockH = { 86, 44, 38, 34, 32 };
        static readonly float[] HomeBaseY = { 52, 0, 0, 228, 270 };   // де блок малювався у старій «Головній»
        const string DefaultHome = "player,apps,shots,volume";

        bool homeEdit;
        float zoneDY;               // зсув зон кліку для блоку, що зараз малюється
        DateTime quietClipUntil;    // після знімка не показуємо зайве «Скопійовано зображення»

        List<int> HomeBlocks()
        {
            var res = new List<int>();
            foreach (var part in (S.Home ?? "").Split(','))
            {
                int i = Array.IndexOf(HomeIds, part.Trim());
                if (i >= 0 && !res.Contains(i)) res.Add(i);
            }
            return res;
        }

        void SetHomeBlocks(List<int> blocks)
        {
            var ids = new List<string>();
            foreach (int b in blocks) ids.Add(HomeIds[b]);
            S.Home = string.Join(",", ids.ToArray());
            S.Save();
        }

        float HomeHeight()
        {
            if (homeEdit) return 74 + HomeIds.Length * 38 + 6 + 34 + 14;
            var blocks = HomeBlocks();
            if (blocks.Count == 0) return 130;
            float h = 52;
            foreach (int b in blocks) h += HomeBlockH[b] + 10;
            return h - 10 + 14;
        }

        // ───────────── налаштування «Головної» ─────────────
        void DrawHomeEdit(Graphics g)
        {
            Txt(g, L.T("Що показувати на головній"), fS, T.Sub, new RectangleF(20, 50, 400, 20), 0);
            var on = HomeBlocks();
            var all = new List<int>(on);
            for (int i = 0; i < HomeIds.Length; i++) if (!all.Contains(i)) all.Add(i);
            float y = 74;
            for (int n = 0; n < all.Count; n++)
            {
                int b = all[n];
                bool en = on.Contains(b);
                Fill(g, T.Card, new RectangleF(16, y, 588, 34), 12);
                Toggle(g, 26, y + 5, 450, L.T(HomeNames[b]), en, "he" + b, () =>
                {
                    var list = HomeBlocks();
                    if (list.Contains(b)) list.Remove(b); else list.Add(b);
                    SetHomeBlocks(list);
                });
                if (en)
                {
                    int pos = on.IndexOf(b);
                    if (pos > 0) BtnIcon(g, "", 12, 544, y + 17, "heu" + b, () => { var l = HomeBlocks(); int q = l.IndexOf(b); l.RemoveAt(q); l.Insert(q - 1, b); SetHomeBlocks(l); });
                    if (pos < on.Count - 1) BtnIcon(g, "", 12, 578, y + 17, "hed" + b, () => { var l = HomeBlocks(); int q = l.IndexOf(b); l.RemoveAt(q); l.Insert(q + 1, b); SetHomeBlocks(l); });
                }
                y += 38;
            }
            Chip(g, new RectangleF(16, y + 6, 150, 34), L.T("Готово"), "hedone", () => { homeEdit = false; }, true);
            Chip(g, new RectangleF(174, y + 6, 150, 34), L.T("Як було"), "hereset", () => { S.Home = DefaultHome; S.Save(); });
        }

        // ───────────── програми швидкого запуску ─────────────
        List<string> appList;
        readonly Dictionary<string, Image> appIcons = new Dictionary<string, Image>();

        List<string> Apps
        {
            get
            {
                if (appList != null) return appList;
                appList = new List<string>();
                if (string.IsNullOrEmpty(S.Apps))
                {
                    appList.AddRange(new[] { "explorer.exe", "notepad.exe", "powershell.exe", "calc.exe", "mspaint.exe", "taskmgr.exe", "ms-settings:" });
                }
                else foreach (var a in S.Apps.Split('|')) if (a.Trim().Length > 0) appList.Add(a.Trim());
                return appList;
            }
        }

        void SaveApps() { S.Apps = string.Join("|", Apps.ToArray()); S.Save(); }

        /// Повний шлях до програми: «notepad.exe» шукаємо в System32, Windows і PATH.
        static string ResolveApp(string a)
        {
            if (string.IsNullOrEmpty(a) || a.Contains(":") && !Path.IsPathRooted(a)) return null;  // ms-settings: тощо
            if (Path.IsPathRooted(a)) return File.Exists(a) || Directory.Exists(a) ? a : null;
            var dirs = new List<string> { Environment.SystemDirectory, Environment.GetFolderPath(Environment.SpecialFolder.Windows) };
            dirs.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            foreach (var d in dirs)
            {
                try { if (d.Trim().Length == 0) continue; string p = Path.Combine(d.Trim(), a); if (File.Exists(p)) return p; } catch { }
            }
            return null;
        }

        Image AppIcon(string a)
        {
            Image img;
            if (appIcons.TryGetValue(a, out img)) return img;
            string p = ResolveApp(a);
            img = p != null ? AppIcons.Load(p) : null;
            appIcons[a] = img;
            return img;
        }

        readonly Dictionary<string, string> appTitles = new Dictionary<string, string>();

        string AppTitle(string a)
        {
            string t;
            if (!appTitles.TryGetValue(a, out t)) appTitles[a] = t = FindAppTitle(a);
            return t;
        }

        static string FindAppTitle(string a)
        {
            if (a.StartsWith("ms-settings:")) return L.T("Параметри");
            try
            {
                string p = ResolveApp(a);
                if (p != null && p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    var vi = FileVersionInfo.GetVersionInfo(p);
                    if (!string.IsNullOrEmpty(vi.FileDescription)) return vi.FileDescription;
                }
            }
            catch { }
            return Path.GetFileNameWithoutExtension(a);
        }

        void DrawHomeApps(Graphics g)
        {
            var row = new RectangleF(16, 0, 588, 44);
            Fill(g, T.Card, row, 14);
            var list = Apps;
            const float s = 36, gap = 4;
            int max = (int)((row.Width - 16 - s) / (s + gap));
            float x = row.X + 8;
            string hot = null;
            for (int i = 0; i < list.Count && i < max; i++)
            {
                var r = new RectangleF(x, 4, s, s);
                string id = "app" + i, a = list[i];
                if (Hot(id)) { Fill(g, A(T.Fg, T.Light ? 20 : 32), r, 10); hot = a; }
                var img = AppIcon(a);
                if (img != null) Img(g, img, new RectangleF(r.X + 6, r.Y + 6, 24, 24), 5);
                else if (a.StartsWith("ms-settings:")) Glyph(g, "", 17, T.Fg, r.X + s / 2, r.Y + s / 2);
                else Txt(g, Path.GetFileNameWithoutExtension(a).Substring(0, 1).ToUpper(), fH, T.Fg, r, 1);
                Z(r, id, () => LaunchApp(a));
                x += s + gap;
            }
            var pr = new RectangleF(x, 4, s, s);
            Fill(g, Hot("appadd") ? A(T.Fg, T.Light ? 20 : 32) : A(T.Fg, T.Light ? 8 : 12), pr, 10);
            Glyph(g, "", 13, T.Sub, pr.X + s / 2, pr.Y + s / 2);
            Z(pr, "appadd", AddApp);
            // підпис програми під курсором — праворуч, якщо є місце
            float free = row.Right - (pr.Right + 10);
            if (hot != null && free > 60) Txt(g, AppTitle(hot), fXS, T.Sub, new RectangleF(pr.Right + 8, 0, free - 6, 44), 0);
            else if (Hot("appadd") && free > 60) Txt(g, L.T("Додати програму"), fXS, T.Sub, new RectangleF(pr.Right + 8, 0, free - 6, 44), 0);
        }

        void LaunchApp(string a)
        {
            pinned = false;
            Collapse();
            try
            {
                // Крапля від адміністратора не передає свої права програмам: файли відкриває Провідник, як звичайний користувач
                if (FpsMonitor.IsAdmin && ResolveApp(a) != null) Process.Start("explorer.exe", "\"" + ResolveApp(a) + "\"");
                else Process.Start(new ProcessStartInfo(a) { UseShellExecute = true });
            }
            catch (Exception ex) { Activity("", L.T("Не вдалося запустити"), Path.GetFileName(a), -1, Theme.Hex("#FF453A"), 1800); Log.Write("launch " + a + ": " + ex.Message); }
        }

        void AddApp()
        {
            dialogOpen = true;
            try
            {
                using (var d = new OpenFileDialog())
                {
                    d.Title = L.T("Додати програму");
                    d.Filter = L.T("Програми") + " (*.exe;*.lnk)|*.exe;*.lnk|" + L.T("Усі файли") + "|*.*";
                    d.DereferenceLinks = false;
                    d.InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), "Programs");
                    if (FrontDialog.Show(d) == DialogResult.OK && !Apps.Contains(d.FileName)) { Apps.Add(d.FileName); SaveApps(); }
                }
            }
            catch (Exception ex) { Log.Write("add app: " + ex.Message); }
            finally { dialogOpen = false; leaveStart = DateTime.MinValue; }
        }

        void AppMenu(int i)
        {
            if (i < 0 || i >= Apps.Count) return;
            var m = new ContextMenu();
            m.MenuItems.Add(L.T("Вліво"), delegate { if (i > 0) { var a = Apps[i]; Apps.RemoveAt(i); Apps.Insert(i - 1, a); SaveApps(); } }).Enabled = i > 0;
            m.MenuItems.Add(L.T("Вправо"), delegate { if (i < Apps.Count - 1) { var a = Apps[i]; Apps.RemoveAt(i); Apps.Insert(i + 1, a); SaveApps(); } }).Enabled = i < Apps.Count - 1;
            m.MenuItems.Add("-");
            m.MenuItems.Add(L.T("Прибрати з головної"), delegate { Apps.RemoveAt(i); SaveApps(); });
            dialogOpen = true;
            try { m.Show(this, PointToClient(Cursor.Position)); }
            finally { dialogOpen = false; leaveStart = DateTime.MinValue; }
        }

        // ───────────── знімки екрана ─────────────
        void DrawHomeShots(Graphics g)
        {
            string[] gl = { "", "", "" };
            string[] tx = { L.T("Область") + "  Ctrl+Alt+S", L.T("Весь екран"), L.T("Папка знімків") };
            float[] w = { 236, 172, 172 };
            float x = 16;
            for (int i = 0; i < 3; i++)
            {
                int ii = i;
                var r = new RectangleF(x, 0, w[i], 38);
                string id = "shot" + i;
                Fill(g, Hot(id) ? A(T.Fg, T.Light ? 22 : 34) : T.Card, r, 14);
                Glyph(g, gl[i], 13, i == 0 ? T.Accent : T.Fg, r.X + 22, r.Y + 19);
                Txt(g, tx[i], fS, T.Fg, new RectangleF(r.X + 40, r.Y, r.Width - 44, r.Height), 0);
                Z(r, id, () =>
                {
                    if (ii == 2) OpenShotsFolder(); else StartSnip(ii == 1);
                });
                x += w[i] + 4;
            }
        }

        static string ShotsDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Kraplia"); } }

        void OpenShotsFolder()
        {
            pinned = false; Collapse();
            try { Directory.CreateDirectory(ShotsDir); Process.Start("explorer.exe", "\"" + ShotsDir + "\""); } catch { }
        }

        SnipForm snip;
        bool SnipOpen { get { return snip != null && !snip.IsDisposed; } }

        /// Згортає острів, щоб він не потрапив у знімок, і відкриває вибір області.
        void StartSnip(bool full)
        {
            if (SnipOpen) { snip.Activate(); return; }
            pinned = false;
            Collapse();
            var t = new Timer { Interval = 260 };
            t.Tick += delegate { t.Stop(); t.Dispose(); OpenSnip(full); };
            t.Start();
        }

        void OpenSnip(bool full)
        {
            if (SnipOpen) { snip.Activate(); return; }
            try
            {
                snip = new SnipForm(full);
                snip.Done = msg => { quietClipUntil = DateTime.Now.AddSeconds(1.5); Activity("", msg, null, -1, T.Accent, 1700); };
                snip.FormClosed += delegate { snip = null; };
                snip.Show();
            }
            catch (Exception ex) { snip = null; Log.Write("snip failed: " + ex.Message); }
        }
    }
}
