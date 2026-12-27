using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    /// Дія, яку можна викликати гарячими клавішами (їх змінюють у вікні налаштувань → «Клавіші»).
    class HkAction
    {
        public string Id, Name, Desc, Def;
        public Action Run;
    }

    partial class Island
    {
        List<HkAction> hkActions;
        readonly HashSet<string> hkFailed = new HashSet<string>();
        const int HK_BASE = 20;

        List<HkAction> HkActions()
        {
            if (hkActions != null) return hkActions;
            hkActions = new List<HkAction>
            {
                new HkAction { Id = "search", Name = "Пошук і команди", Desc = "Програми, калькулятор, таймер", Def = "Alt+Space",
                               Run = () => { if (searchMode) CloseSearch(); else OpenSearch(); } },
                new HkAction { Id = "aichat", Name = "Чат із ШІ", Desc = "Острів відкривається на вкладці «Чат», курсор одразу в полі введення", Def = "Ctrl+Alt+A",
                               Run = () => { pendingAiFocus = true; OpenChat(0); } },
                new HkAction { Id = "voice", Name = "Голос у текст", Desc = "Вмикає голосове введення Windows там, де стоїть курсор. Говоріть — текст з'являється сам", Def = "Ctrl+Alt+D",
                               Run = () => AfterKeysUp(() => Native.PressKeys(0x5B, 0x48)) },
                new HkAction { Id = "record", Name = "Запис екрана", Desc = "Запис у «Ножицях» Windows", Def = "Ctrl+Alt+R",
                               Run = () => AfterKeysUp(() => Native.PressKeys(0x5B, 0x10, 0x52)) },
                new HkAction { Id = "snip", Name = "Знімок області", Desc = "Можна одразу малювати на знімку", Def = "Ctrl+Alt+S", Run = () => StartSnip(false) },
                new HkAction { Id = "snipfull", Name = "Знімок усього екрана", Def = "Ctrl+Alt+Shift+S", Run = () => StartSnip(true) },
                new HkAction { Id = "ocr", Name = "Текст з екрана (OCR)", Desc = "Виділіть область — текст з неї опиниться в буфері обміну", Def = "Ctrl+Alt+O", Run = StartOcr },
                new HkAction { Id = "translate", Name = "Перекладач", Desc = "Вкладка на панелі, перекладає без інтернету", Def = "Ctrl+Alt+L", Run = OpenTranslator },
                new HkAction { Id = "clips", Name = "Історія буфера", Def = "Ctrl+Alt+V", Run = () => OpenTab(2) },
                new HkAction { Id = "plain", Name = "Вставити без форматування", Desc = "Текст з Word чи сайту без шрифтів і кольорів", Def = "Ctrl+Alt+Shift+V", Run = PastePlain },
                new HkAction { Id = "mic", Name = "Мікрофон: вимкнути / увімкнути", Def = "Ctrl+Alt+M", Run = ToggleMic },
                new HkAction { Id = "picker", Name = "Піпетка", Desc = "Колір будь-якої точки екрана — у буфер обміну", Def = "Ctrl+Alt+C", Run = StartPicker },
                new HkAction { Id = "panel", Name = "Відкрити чи закрити панель", Def = "Ctrl+Alt+Space",
                               Run = () => { if (expanded) Collapse(); else { Expand(); pinned = true; } } },
                new HkAction { Id = "theme", Name = "Наступна тема", Def = "Ctrl+Alt+T", Run = CycleTheme },
                new HkAction { Id = "hide", Name = "Сховати чи показати острів", Def = "Ctrl+Alt+I", Run = ToggleHidden },
            };
            return hkActions;
        }

        bool pendingAiFocus;

        Dictionary<string, string> HkMap()
        {
            var d = new Dictionary<string, string>();
            foreach (var part in (S.HotkeyMap ?? "").Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq > 0) d[part.Substring(0, eq)] = part.Substring(eq + 1);
            }
            return d;
        }

        string KeyOf(HkAction a)
        {
            string v;
            return HkMap().TryGetValue(a.Id, out v) ? v : a.Def;
        }

        void SetKeyOf(HkAction a, string combo)
        {
            var d = HkMap();
            if (combo == a.Def) d.Remove(a.Id); else d[a.Id] = combo ?? "";
            var sb = new StringBuilder();
            foreach (var kv in d) { if (sb.Length > 0) sb.Append(';'); sb.Append(kv.Key).Append('=').Append(kv.Value); }
            S.HotkeyMap = sb.ToString();
            S.Save();
            RegisterHotkeys();
        }

        void RegisterActionKeys()
        {
            const uint NOREPEAT = 0x4000;
            hkFailed.Clear();
            var acts = HkActions();
            for (int i = 0; i < acts.Count; i++)
            {
                uint mods; Keys key;
                string combo = KeyOf(acts[i]);
                if (!Hotkeys.Parse(combo, out mods, out key)) continue;
                if (!Native.RegisterHotKey(Handle, HK_BASE + i, mods | NOREPEAT, (uint)key))
                {
                    hkFailed.Add(acts[i].Id);
                    Log.Write("hotkey " + combo + " (" + acts[i].Id + ") is taken by another app");
                }
            }
        }

        void UnregisterAllKeys()
        {
            for (int i = 1; i <= 6; i++) Native.UnregisterHotKey(Handle, i);
            for (int i = 0; i < 40; i++) Native.UnregisterHotKey(Handle, HK_BASE + i);
        }

        bool RunHotkey(int id)
        {
            var acts = HkActions();
            if (id < HK_BASE || id >= HK_BASE + acts.Count) return false;
            try { acts[id - HK_BASE].Run(); } catch (Exception e) { Log.Write("hotkey action: " + e.Message); }
            return true;
        }

        /// Змінити клавіші дії: те саме вікно, що й для клавіш виходу.
        void RebindAction(HkAction a)
        {
            UnregisterAllKeys();
            var taken = new List<string>();
            foreach (var o in HkActions()) if (o != a) taken.Add(KeyOf(o));
            if (S.QuitHotkey.Length > 0) taken.Add(S.QuitHotkey);
            Hotkeys.Taken = taken;
            try
            {
                using (var d = new HotkeyDialog(KeyOf(a)))
                    if (FrontDialog.Show(d) == DialogResult.OK) { SetKeyOf(a, d.Result ?? ""); return; }
            }
            finally { Hotkeys.Taken = null; RegisterHotkeys(); }
        }

        /// Чекає, поки людина відпустить Ctrl/Alt/Shift, і лише тоді натискає інші клавіші за неї.
        void AfterKeysUp(Action a)
        {
            int tries = 0;
            var t = new System.Windows.Forms.Timer { Interval = 30 };
            t.Tick += delegate
            {
                if ((Control.ModifierKeys & (Keys.Control | Keys.Alt | Keys.Shift)) != 0 && tries++ < 60) return;
                t.Stop(); t.Dispose();
                a();
            };
            t.Start();
        }

        /// Вимикає (чи вмикає) всі мікрофони, а не лише типовий.
        bool FlipMic()
        {
            bool m = !mic.Muted;
            if (MicMute.SetAll(m) == 0) mic.Muted = m;
            return m;
        }

        void ToggleMic()
        {
            micMuted = FlipMic();
            Activity(micMuted ? "" : "", L.T("Мікрофон"), micMuted ? L.T("вимкнено") : L.T("увімкнено"), -1, micMuted ? Red : Green, 1500);
        }

        // ───────── вставити без форматування ─────────
        void PastePlain()
        {
            string text = null;
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText(TextDataFormat.UnicodeText); } catch { }
            if (string.IsNullOrEmpty(text)) { Activity("", L.T("У буфері немає тексту"), null, -1, T.Sub, 1500); return; }
            AfterKeysUp(() =>
            {
                try
                {
                    quietClipUntil = DateTime.Now.AddSeconds(1.5);
                    Clipboard.SetText(text, TextDataFormat.UnicodeText);
                }
                catch { }
                Native.PressKeys(0x11, 0x56);  // Ctrl+V
            });
        }

        // ───────── піпетка ─────────
        ColorPicker picker;

        void StartPicker()
        {
            if (picker != null && !picker.IsDisposed) { picker.Activate(); return; }
            if (expanded) Collapse();
            var t = new System.Windows.Forms.Timer { Interval = 180 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                try
                {
                    picker = new ColorPicker();
                    picker.Picked = c =>
                    {
                        string hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
                        try { quietClipUntil = DateTime.Now.AddSeconds(1.5); Clipboard.SetText(hex); } catch { }
                        Activity("", hex, L.T("скопійовано") + " · rgb(" + c.R + ", " + c.G + ", " + c.B + ")", -1, c, 3500);
                        actArt = Swatch(c);
                    };
                    picker.FormClosed += delegate { picker = null; };
                    picker.Show();
                }
                catch (Exception e) { picker = null; Log.Write("picker: " + e.Message); }
            };
            t.Start();
        }

        static Bitmap Swatch(Color c)
        {
            var b = new Bitmap(44, 44);
            using (var g = Graphics.FromImage(b)) using (var br = new SolidBrush(Color.FromArgb(255, c))) g.FillRectangle(br, 0, 0, 44, 44);
            return b;
        }

        // ───────── текст з екрана ─────────
        void StartOcr()
        {
            if (SnipOpen) { snip.Activate(); return; }
            pinned = false;
            Collapse();
            var t = new System.Windows.Forms.Timer { Interval = 260 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                try
                {
                    snip = new SnipForm(false);
                    snip.Hint = L.T("Виділіть область з текстом · Esc — вийти");
                    snip.Pick = bmp =>
                    {
                        Activity("", L.T("Розпізнаю текст…"), null, -1, T.Accent, 8000);
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            string text = null, err = null;
                            try { text = Ocr.Read(bmp); } catch (Exception e) { err = e.Message; }
                            finally { bmp.Dispose(); }
                            try
                            {
                                BeginInvoke(new Action(() =>
                                {
                                    if (string.IsNullOrEmpty(text))
                                    {
                                        Activity("", err != null ? L.T("Не вдалося розпізнати текст") : L.T("Тексту не знайдено"), err, -1, T.Sub, 2500);
                                        return;
                                    }
                                    try { quietClipUntil = DateTime.Now.AddSeconds(1.5); Clipboard.SetText(text); } catch { }
                                    string first = text.Replace("\r", "").Split('\n')[0];
                                    Activity("", L.T("Текст скопійовано"), ShortName(first, 34), -1, T.Accent, 3000);
                                }));
                            }
                            catch { }
                        });
                    };
                    snip.FormClosed += delegate { snip = null; };
                    snip.Show();
                }
                catch (Exception e) { snip = null; Log.Write("ocr: " + e.Message); }
            };
            t.Start();
        }
    }

    /// Розпізнавання тексту вбудованим у Windows рушієм (Windows.Media.Ocr) — без інтернету.
    static class Ocr
    {
        static T W<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            int guard = 0;
            while (op.Status == Windows.Foundation.AsyncStatus.Started && guard++ < 3000) Thread.Sleep(5);
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new TimeoutException();
            return op.GetResults();
        }

        public static string Read(Bitmap bmp)
        {
            var main = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
            // кирилиця: української в Windows OCR немає, тож беремо рушій для іншої кириличної мови, якщо він є
            Windows.Media.Ocr.OcrEngine cyr = null;
            foreach (var lang in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages)
            {
                string tag = lang.LanguageTag.ToLowerInvariant();
                if (tag.StartsWith("uk") || tag.StartsWith("ru") || tag.StartsWith("be") || tag.StartsWith("bg") || tag.StartsWith("sr-cyrl"))
                {
                    if (cyr == null || tag.StartsWith("uk")) cyr = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(lang);
                }
            }
            if (main == null && cyr == null) throw new Exception(L.T("У Windows немає мовного пакета для розпізнавання тексту"));
            using (var sb = ToSoftware(bmp))
            {
                string a = main != null ? Recognize(main, sb) : "";
                if (cyr == null || (main != null && main.RecognizerLanguage.LanguageTag == cyr.RecognizerLanguage.LanguageTag)) return a;
                string c = Recognize(cyr, sb);
                return CyrShare(c) > 0.3 ? c : (a.Length > 0 ? a : c);
            }
        }

        static double CyrShare(string s)
        {
            int letters = 0, cyr = 0;
            foreach (char ch in s) if (char.IsLetter(ch)) { letters++; if (ch >= 'Ѐ' && ch <= 'ӿ') cyr++; }
            return letters == 0 ? 0 : (double)cyr / letters;
        }

        static string Recognize(Windows.Media.Ocr.OcrEngine engine, Windows.Graphics.Imaging.SoftwareBitmap sb)
        {
            var res = W(engine.RecognizeAsync(sb));
            var text = new StringBuilder();
            foreach (var line in res.Lines)
            {
                if (text.Length > 0) text.Append(Environment.NewLine);
                text.Append(line.Text);
            }
            return text.ToString().Trim();
        }

        static Windows.Graphics.Imaging.SoftwareBitmap ToSoftware(Bitmap bmp)
        {
            // дрібний текст розпізнається краще, якщо картинку збільшити
            Bitmap src = bmp;
            if (bmp.Height < 400 && bmp.Width < 2000)
            {
                int k = bmp.Height < 120 ? 3 : 2;
                src = new Bitmap(bmp.Width * k, bmp.Height * k);
                using (var g = Graphics.FromImage(src)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(bmp, 0, 0, src.Width, src.Height); }
            }
            byte[] png;
            using (var ms = new MemoryStream()) { src.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
            if (src != bmp) src.Dispose();
            using (var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                using (var w = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
                {
                    w.WriteBytes(png);
                    W(w.StoreAsync());
                    W(w.FlushAsync());
                    w.DetachStream();
                }
                stream.Seek(0);
                var dec = W(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream));
                return W(dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied));
            }
        }
    }

    /// Піпетка: застиглий знімок екрана з лупою біля курсора. Клік — узяти колір, Esc — вийти.
    class ColorPicker : Form
    {
        readonly Bitmap shot;
        public Action<Color> Picked;
        Point mouse;
        float k = 1;
        readonly Font fUi;

        public ColorPicker()
        {
            var vs = SystemInformation.VirtualScreen;
            shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            fUi = new Font("Segoe UI Semibold", 13f * k, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = vs;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            Text = "Kraplia";
            mouse = PointToClientSafe(Cursor.Position);
        }

        Point PointToClientSafe(Point p) { var vs = SystemInformation.VirtualScreen; return new Point(p.X - vs.X, p.Y - vs.Y); }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Native.SetForegroundWindow(Handle); Activate(); }

        Color At(Point p)
        {
            int x = Math.Max(0, Math.Min(shot.Width - 1, p.X)), y = Math.Max(0, Math.Min(shot.Height - 1, p.Y));
            return shot.GetPixel(x, y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var old = mouse;
            mouse = e.Location;
            int r = (int)(140 * k);
            Invalidate(new Rectangle(old.X - r, old.Y - r, r * 2 + (int)(200 * k), r * 2 + (int)(60 * k)));
            Invalidate(new Rectangle(mouse.X - r, mouse.Y - r, r * 2 + (int)(200 * k), r * 2 + (int)(60 * k)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { var c = At(e.Location); Close(); if (Picked != null) Picked(c); }
            else Close();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { var c = At(mouse); Close(); if (Picked != null) Picked(c); }
            else
            {
                int dx = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0, dy = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : 0;
                if (dx != 0 || dy != 0) { var vs = SystemInformation.VirtualScreen; Cursor.Position = new Point(Cursor.Position.X + dx, Cursor.Position.Y + dy); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImage(shot, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            const int n = 11;
            float cell = 11 * k, size = n * cell;
            float lx = mouse.X + 24 * k, ly = mouse.Y + 24 * k;
            if (lx + size + 10 * k > Width) lx = mouse.X - 24 * k - size;
            if (ly + size + 44 * k > Height) ly = mouse.Y - 24 * k - size - 40 * k;
            var lens = new RectangleF(lx, ly, size, size);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(lens);
                var st = g.Save();
                g.SetClip(path);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(shot, lens, new RectangleF(mouse.X - n / 2, mouse.Y - n / 2, n, n), GraphicsUnit.Pixel);
                using (var p = new Pen(Color.FromArgb(160, 255, 255, 255), 1.5f))
                    g.DrawRectangle(p, lx + (n / 2) * cell, ly + (n / 2) * cell, cell, cell);
                g.Restore(st);
                using (var p = new Pen(Color.White, 3 * k)) g.DrawPath(p, path);
            }
            var c = At(mouse);
            string hex = "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
            var lab = new RectangleF(lx, ly + size + 8 * k, size, 30 * k);
            using (var path = RR(lab, 15 * k)) using (var b = new SolidBrush(Color.FromArgb(235, 24, 24, 28))) g.FillPath(b, path);
            using (var b = new SolidBrush(c)) g.FillEllipse(b, lab.X + 8 * k, lab.Y + 7 * k, 16 * k, 16 * k);
            using (var b = new SolidBrush(Color.White)) g.DrawString(hex, fUi, b, lab.X + 30 * k, lab.Y + 5 * k);
        }

        static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { shot.Dispose(); fUi.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
