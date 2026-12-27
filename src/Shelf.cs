using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────────────────────── «Полиця»: файли, кинуті на острів, завантаження і телефон ─────────────────────────────
    partial class Island
    {
        const int SHELF_TAB = 9;
        readonly List<string> shelf = new List<string>();
        bool shelfLoaded;
        int shelfDown = -1;
        bool shelfDragged;
        float shelfDX, shelfDY;
        string actKind;
        readonly Dictionary<string, Bitmap> fileIcons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        FileSystemWatcher dlWatch;
        readonly Dictionary<string, DateTime> dlPending = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> dlShown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        PhoneLink phone;
        string[] shelfDemo;   // підписи для знімків у README
        Bitmap shotChat;
        Bitmap phoneQr;
        static readonly StringFormat sfWrapC = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord };

        static string ShelfFile { get { return Path.Combine(Settings.Dir, "shelf.txt"); } }

        void LoadShelf()
        {
            if (shelfLoaded) return;
            shelfLoaded = true;
            try
            {
                if (File.Exists(ShelfFile))
                    foreach (var l in File.ReadAllLines(ShelfFile, Encoding.UTF8))
                        if (l.Trim().Length > 0 && (File.Exists(l) || Directory.Exists(l))) shelf.Add(l.Trim());
            }
            catch (Exception e) { Log.Write("shelf: " + e.Message); }
        }

        void SaveShelf()
        {
            try { File.WriteAllLines(ShelfFile, shelf.ToArray(), new UTF8Encoding(false)); } catch { }
        }

        void AddToShelf(string path)
        {
            LoadShelf();
            shelf.RemoveAll(s => string.Equals(s, path, StringComparison.OrdinalIgnoreCase));
            shelf.Insert(0, path);
            while (shelf.Count > 30) shelf.RemoveAt(shelf.Count - 1);
            SaveShelf();
        }

        void RemoveFromShelf(int i)
        {
            if (i < 0 || i >= shelf.Count) return;
            shelf.RemoveAt(i);
            SaveShelf();
        }

        Bitmap FileIcon(string path)
        {
            Bitmap b;
            if (fileIcons.TryGetValue(path, out b)) return b;
            try
            {
                if (Directory.Exists(path)) b = AppIcons.Load(path) as Bitmap;
                else if (File.Exists(path)) using (var ic = Icon.ExtractAssociatedIcon(path)) b = ic != null ? ic.ToBitmap() : null;
            }
            catch { b = null; }
            if (b == null) b = ExtIcon(path);
            if (fileIcons.Count > 80) fileIcons.Clear();
            fileIcons[path] = b;
            return b;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attr, ref SHFILEINFO fi, uint size, uint flags);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        /// Значок за розширенням, навіть якщо файлу вже немає.
        static Bitmap ExtIcon(string path)
        {
            try
            {
                var fi = new SHFILEINFO();
                SHGetFileInfo(Path.GetExtension(path).Length > 0 ? Path.GetExtension(path) : "file", 0x80, ref fi, (uint)Marshal.SizeOf(fi), 0x100 | 0x10);
                if (fi.hIcon == IntPtr.Zero) return null;
                using (var ic = Icon.FromHandle(fi.hIcon)) { var b = ic.ToBitmap(); DestroyIcon(fi.hIcon); return b; }
            }
            catch { return null; }
        }

        static string SizeText(long b)
        {
            if (b < 1024) return b + " " + L.T("Б");
            if (b < 1024 * 1024) return (b / 1024.0).ToString("0") + " " + L.T("КБ");
            if (b < 1024L * 1024 * 1024) return (b / 1048576.0).ToString(b < 10 * 1048576 ? "0.0" : "0") + " " + L.T("МБ");
            return (b / 1073741824.0).ToString("0.0") + " " + L.T("ГБ");
        }

        static string ShortName(string name, int max)
        {
            if (name.Length <= max) return name;
            string ext = Path.GetExtension(name);
            if (ext.Length > 8) ext = "";
            int keep = Math.Max(4, max - ext.Length - 1);
            return name.Substring(0, keep) + "…" + ext;
        }

        // ───────── файли, кинуті на острів (WM_DROPFILES працює й тоді, коли Крапля запущена від адміністратора) ─────────
        [DllImport("shell32.dll")] static extern void DragAcceptFiles(IntPtr hwnd, bool accept);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint DragQueryFile(IntPtr hDrop, uint i, StringBuilder buf, int len);
        [DllImport("shell32.dll")] static extern void DragFinish(IntPtr hDrop);
        [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr hwnd, uint msg, uint action, IntPtr p);

        void InitDrop()
        {
            try
            {
                DragAcceptFiles(Handle, true);
                foreach (uint m in new uint[] { 0x0233, 0x004A, 0x0049 }) ChangeWindowMessageFilterEx(Handle, m, 1, IntPtr.Zero);
            }
            catch (Exception e) { Log.Write("drop: " + e.Message); }
        }

        void OnDropFiles(IntPtr hDrop)
        {
            int n = 0;
            string last = null;
            try
            {
                uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
                var paths = new List<string>();
                for (uint i = 0; i < count; i++)
                {
                    var sb = new StringBuilder(1024);
                    DragQueryFile(hDrop, i, sb, sb.Capacity);
                    if (sb.Length > 0) paths.Add(sb.ToString());
                }
                if (expanded && tab == TAB_CONV) { ConvAdd(paths); return; }
                for (int i = paths.Count - 1; i >= 0; i--) { AddToShelf(paths[i]); n++; last = paths[i]; }
            }
            finally { DragFinish(hDrop); }
            if (n == 0) return;
            userHidden = false;
            if (!expanded) Expand();
            SetTab(SHELF_TAB);
            Activity("", n == 1 ? L.T("На полиці") : L.T("На полиці") + ": " + n, n == 1 ? ShortName(Path.GetFileName(last), 28) : null, -1, T.Accent, 2500);
            if (n == 1) actArt = FileIcon(last);
        }

        // ───────── завантаження ─────────
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        public static string DownloadsDir
        {
            get
            {
                try
                {
                    IntPtr p;
                    if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out p) == 0)
                    {
                        string s = Marshal.PtrToStringUni(p);
                        Marshal.FreeCoTaskMem(p);
                        return s;
                    }
                }
                catch { }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            }
        }

        void InitDownloads()
        {
            LoadShelf();
            try
            {
                string dir = DownloadsDir;
                if (!Directory.Exists(dir)) return;
                dlWatch = new FileSystemWatcher(dir);
                dlWatch.IncludeSubdirectories = false;
                dlWatch.NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite;
                dlWatch.Created += (s, e) => DlSeen(e.FullPath);
                dlWatch.Renamed += (s, e) => DlSeen(e.FullPath);
                dlWatch.Changed += (s, e) => DlSeen(e.FullPath);
                dlWatch.EnableRaisingEvents = true;
            }
            catch (Exception e) { Log.Write("downloads watch: " + e.Message); }
        }

        static bool IsTempDownload(string p)
        {
            string n = Path.GetFileName(p).ToLowerInvariant();
            if (n.StartsWith("~$") || n.StartsWith(".") || n == "desktop.ini" || n.EndsWith(".lnk")) return true;
            foreach (var e in new[] { ".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload", ".!ut", ".aria2", ".temp" })
                if (n.EndsWith(e)) return true;
            return n.StartsWith("unconfirmed ");
        }

        void DlSeen(string p)
        {
            if (IsTempDownload(p)) return;
            lock (dlPending) dlPending[p] = DateTime.Now;
        }

        /// Раз на секунду: файл у «Завантаженнях», який уже не змінюється, — показуємо «Завантажено».
        void CheckDownloads(DateTime now)
        {
            List<string> ready = null;
            lock (dlPending)
            {
                if (dlPending.Count == 0) return;
                foreach (var kv in dlPending)
                    if ((now - kv.Value).TotalSeconds > 1.2) { if (ready == null) ready = new List<string>(); ready.Add(kv.Key); }
                if (ready != null) foreach (var p in ready) dlPending.Remove(p);
            }
            if (ready == null || !S.Downloads) return;
            foreach (var p in ready)
            {
                try
                {
                    if (dlShown.Contains(p) || !File.Exists(p)) continue;
                    var fi = new FileInfo(p);
                    if ((fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    if ((now - fi.CreationTime).TotalMinutes > 30 || fi.Length == 0) continue;  // старий файл просто змінили
                    using (fi.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { }
                    dlShown.Add(p);
                    AddToShelf(p);
                    if (userHidden) continue;
                    ShowDownload(fi);
                }
                catch { }
            }
        }

        void ShowDownload(FileInfo fi)
        {
            dlName = ShortName(fi.Name, 34);
            dlSize = SizeText(fi.Length);
            dlIcon = FileIcon(fi.FullName);
            dlUntil = DateTime.Now.AddSeconds(7);
        }

        void OpenDownloadBubble()
        {
            userHidden = false;
            if (searchMode) CloseSearch();
            SetTab(SHELF_TAB);
            dlUntil = DateTime.MinValue;
            if (!expanded) Expand();
            pinned = true;
        }

        bool hidden { get { return userHidden || hiddenFs || SnipOpen; } }

        // ───────── вкладка «Полиця» ─────────
        void DrawShelf(Graphics g)
        {
            LoadShelf();
            float top = 52, h = ExpH - top - 14;
            DrawPhoneCard(g, new RectangleF(16, top, 178, h));

            var sr = new RectangleF(204, top, EXP_W - 204 - 16, h);
            if (shelf.Count == 0)
            {
                float cx = sr.X + sr.Width / 2, cy = sr.Y + sr.Height / 2 - 34;
                Glyph(g, "", 24, T.Sub, cx, cy);
                Txt(g, L.T("Полиця порожня"), fB, T.Fg, new RectangleF(sr.X, cy + 20, sr.Width, 24), 1);
                br.Color = F(T.Sub);
                g.DrawString(L.T("Киньте файли на острів — вони чекатимуть тут, поки ви не перетягнете їх у потрібне вікно. Сюди ж потрапляють нові завантаження."),
                             fXS, br, new RectangleF(sr.X + 8, cy + 48, sr.Width - 16, 60), sfWrapC);
                return;
            }
            Txt(g, L.T("Полиця") + " · " + shelf.Count, fS, T.Sub, new RectangleF(sr.X + 4, sr.Y, 160, 24), 0);
            var clr = new RectangleF(sr.Right - 84, sr.Y - 2, 84, 26);
            Chip(g, clr, L.T("Очистити"), "shelfclear", () => { shelf.Clear(); SaveShelf(); });
            float rowH = 42, y = sr.Y + 30;
            int max = (int)((sr.Bottom - y) / rowH);
            for (int i = 0; i < shelf.Count && i < max; i++)
            {
                int ii = i;
                string p = shelf[i];
                var r = new RectangleF(sr.X, y, sr.Width, rowH - 4);
                string id = "shelf" + i;
                Fill(g, Hot(id) ? A(T.Fg, T.Light ? 22 : 34) : T.Card, r, 12);
                var ic = FileIcon(p);
                if (ic != null) Img(g, ic, new RectangleF(r.X + 8, r.Y + 5, 28, 28), 4);
                else Glyph(g, "", 16, T.Sub, r.X + 22, r.Y + 19);
                string name = Path.GetFileName(p.TrimEnd('\\'));
                if (name.Length == 0) name = p;
                Txt(g, name, fS, T.Fg, new RectangleF(r.X + 44, r.Y + 2, r.Width - 52, 20), 0);
                string sub;
                if (shelfDemo != null) sub = shelfDemo[i % shelfDemo.Length];
                else try
                {
                    if (Directory.Exists(p)) sub = L.T("Папка");
                    else { var fi = new FileInfo(p); sub = fi.Exists ? SizeText(fi.Length) + " · " + Path.GetDirectoryName(p) : L.T("файл зник"); }
                }
                catch { sub = ""; }
                Txt(g, sub, fXS, T.Sub, new RectangleF(r.X + 44, r.Y + 19, r.Width - 52, 16), 0);
                var z = Z(r, id, null);
                z.Down = (x, yy) => { shelfDown = ii; shelfDragged = false; shelfDX = x; shelfDY = yy; };
                z.Drag = (x, yy) =>
                {
                    if (shelfDragged || shelfDown != ii) return;
                    if (Math.Abs(x - shelfDX) + Math.Abs(yy - shelfDY) < 8) return;
                    shelfDragged = true;
                    DragOut(ii);
                };
                y += rowH;
            }
            if (shelf.Count > max) Txt(g, L.T("ще") + " " + (shelf.Count - max), fXS, T.Sub, new RectangleF(sr.X, sr.Bottom - 14, sr.Width, 14), 2);
        }

        /// Відпустили кнопку над файлом без перетягування — відкриваємо його.
        void ShelfMouseUp()
        {
            int i = shelfDown;
            shelfDown = -1;
            if (i < 0 || shelfDragged || i >= shelf.Count) return;
            OpenShelf(i);
        }

        void OpenShelf(int i)
        {
            try { Process.Start(new ProcessStartInfo(shelf[i]) { UseShellExecute = true }); }
            catch { Activity("", L.T("Не вдалося відкрити"), ShortName(Path.GetFileName(shelf[i]), 28), -1, Red, 2500); }
        }

        void DragOut(int i)
        {
            if (i >= shelf.Count) return;
            string p = shelf[i];
            dragZone = null;
            try
            {
                var data = new DataObject(DataFormats.FileDrop, new[] { p });
                dialogOpen = true;
                DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
            }
            catch (Exception e) { Log.Write("drag out: " + e.Message); }
            finally { dialogOpen = false; shelfDown = -1; }
        }

        void ShelfMenu(int i)
        {
            if (i < 0 || i >= shelf.Count) return;
            string p = shelf[i];
            var m = new ContextMenu();
            m.MenuItems.Add(L.T("Відкрити"), delegate { OpenShelf(i); });
            m.MenuItems.Add(L.T("Показати в папці"), delegate { try { Process.Start("explorer.exe", "/select,\"" + p + "\""); } catch { } });
            m.MenuItems.Add(L.T("Скопіювати"), delegate
            {
                try
                {
                    var sc = new System.Collections.Specialized.StringCollection();
                    sc.Add(p);
                    Clipboard.SetFileDropList(sc);
                    quietClipUntil = DateTime.Now.AddSeconds(2);
                    Activity("", L.T("Скопійовано"), L.T("вставте в будь-яке вікно"), -1, T.Accent, 1800);
                }
                catch { }
            });
            m.MenuItems.Add("-");
            m.MenuItems.Add(L.T("Прибрати з полиці"), delegate { RemoveFromShelf(i); });
            dialogOpen = true;
            m.Collapse += delegate { dialogOpen = false; };
            m.Show(this, PointToClient(Cursor.Position));
        }

        // ───────── картка телефона ─────────
        void DrawPhoneCard(Graphics g, RectangleF pc)
        {
            Fill(g, T.Card, pc, 16);
            bool on = phone != null && phone.Running;
            Fill(g, on ? Green : A(T.Fg, 60), new RectangleF(pc.X + 14, pc.Y + 17, 8, 8), 4);
            Txt(g, L.T("Телефон"), fB, T.Fg, new RectangleF(pc.X + 28, pc.Y + 8, pc.Width - 36, 26), 0);
            string st = on ? (phone.Clients > 0 ? L.T("підключено") : L.T("чекаю на телефон")) : L.T("не підключено");
            Txt(g, st, fXS, T.Sub, new RectangleF(pc.X + 14, pc.Y + 30, pc.Width - 24, 16), 0);
            var area = new RectangleF(pc.X + 12, pc.Y + 52, pc.Width - 24, pc.Height - 52 - 50);
            if (on && phoneQr != null)
            {
                float q = Math.Min(area.Width, area.Height - 30);
                var qr = new RectangleF(area.X + (area.Width - q) / 2, area.Y, q, q);
                Fill(g, Color.White, qr, 10);
                var st2 = g.Save();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                float m = 6;
                g.DrawImage(phoneQr, new RectangleF(qr.X + m, qr.Y + m, q - 2 * m, q - 2 * m));
                g.Restore(st2);
                br.Color = F(T.Sub);
                g.DrawString(L.T("Наведіть камеру телефона. Телефон і комп'ютер мають бути в одній мережі Wi‑Fi."), fTiny, br, new RectangleF(area.X - 4, qr.Bottom + 4, area.Width + 8, area.Bottom - qr.Bottom), sfWrapC);
            }
            else
            {
                using (var p = new Pen(F(A(T.Fg, 70)), 1.2f) { DashStyle = DashStyle.Dash })
                using (var path = RR(area, 12)) g.DrawPath(p, path);
                Glyph(g, "", 20, T.Sub, area.X + area.Width / 2, area.Y + area.Height / 2 - 26);
                br.Color = F(T.Sub);
                g.DrawString(L.T("Фото, файли й текст з телефона — за QR-кодом, через домашній Wi‑Fi"), fXS, br,
                             new RectangleF(area.X + 8, area.Y + area.Height / 2 - 6, area.Width - 16, area.Height / 2), sfWrapC);
            }
            var b = new RectangleF(pc.X + 12, pc.Bottom - 44, pc.Width - 24, 34);
            Chip(g, b, on ? L.T("Відключити") : L.T("Підключити"), "phone", TogglePhone, !on);
        }

        void TogglePhone()
        {
            if (phone != null && phone.Running) { phone.Stop(); return; }
            if (phone == null)
            {
                phone = new PhoneLink();
                phone.FileReceived = p => BeginInvoke(new Action(() =>
                {
                    AddToShelf(p);
                    Activity("", L.T("З телефона"), ShortName(Path.GetFileName(p), 28), -1, T.Accent, 3500);
                    actArt = FileIcon(p);
                }));
                phone.TextReceived = t => BeginInvoke(new Action(() =>
                {
                    try { Clipboard.SetText(t); } catch { }
                    Activity("", L.T("Текст з телефона скопійовано"), null, -1, T.Accent, 3000);
                }));
                phone.ShelfFiles = () => shelf.ToArray();
            }
            string err = phone.Start();
            if (err != null) { Activity("", L.T("Не вдалося підключити телефон"), err, -1, Red, 4000); return; }
            if (phoneQr != null) phoneQr.Dispose();
            phoneQr = QrCode.Render(phone.Url);
            pinned = true;
        }
    }
}
