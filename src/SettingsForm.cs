using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kraplia
{
    /// Один рядок налаштувань: перемикач, вибір зі списку, кнопка, поле або просто текст.
    class SRow
    {
        public const int Toggle = 0, Choice = 1, Button = 2, Field = 3, Info = 4, Hotkey = 5;
        public Func<bool> Warn;
        public int Kind;
        public string Title, Desc;
        public Func<bool> Get;
        public Action<bool> Set;
        public Func<string> Value;
        public Func<string[]> Options;
        public Action<int> Pick;
        public string Btn;
        public Action Click;
        public Func<string> FieldText;
        public Action<string> Commit;
        public string Cue;
        // розкладка
        public RectangleF R, Ctl;
        public TextBox Box;
    }

    class SSection
    {
        public string Name, Glyph;
        public List<SRow> Rows = new List<SRow>();
        public SSection(string name, string glyph) { Name = name; Glyph = glyph; }
        public SRow Toggle(string t, string d, Func<bool> get, Action<bool> set) { var r = new SRow { Kind = SRow.Toggle, Title = t, Desc = d, Get = get, Set = set }; Rows.Add(r); return r; }
        public SRow Choice(string t, string d, Func<string[]> opts, Func<int> cur, Action<int> pick)
        {
            var r = new SRow { Kind = SRow.Choice, Title = t, Desc = d, Options = opts, Pick = pick };
            r.Value = () => { var o = opts(); int i = cur(); return i >= 0 && i < o.Length ? o[i] : ""; };
            Rows.Add(r); return r;
        }
        public SRow Button(string t, string d, string btn, Action click) { var r = new SRow { Kind = SRow.Button, Title = t, Desc = d, Btn = btn, Click = click }; Rows.Add(r); return r; }
        public SRow Field(string t, string d, Func<string> text, Action<string> commit, string cue) { var r = new SRow { Kind = SRow.Field, Title = t, Desc = d, FieldText = text, Commit = commit, Cue = cue }; Rows.Add(r); return r; }
        public SRow Hotkey(string t, string d, Func<string> combo, Func<bool> warn, Action click) { var r = new SRow { Kind = SRow.Hotkey, Title = t, Desc = d, Value = combo, Warn = warn, Click = click }; Rows.Add(r); return r; }
        public SRow Info(string t, string d) { var r = new SRow { Kind = SRow.Info, Title = t, Desc = d }; Rows.Add(r); return r; }
    }

    /// Вікно налаштувань: розділи ліворуч, живий вигляд згорнутого острова вгорі, рядки праворуч.
    class SettingsForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        readonly Func<List<SSection>> build;
        readonly Func<Bitmap> preview;
        readonly Func<Color> accentOf;
        readonly Action quit;
        List<SSection> sections;
        int cur;
        public int Section { get { return cur; } }
        float scroll, contentH;
        int hot = -1;
        readonly List<KeyValuePair<RectangleF, Action>> zones = new List<KeyValuePair<RectangleF, Action>>();
        readonly Timer tick = new Timer();
        Bitmap pill;
        float k = 1;
        Font fTitle, fH, fRow, fDesc, fSmall, fGlyph, fBold;
        readonly List<TextBox> boxes = new List<TextBox>();

        static readonly Color Bg = Color.FromArgb(255, 24, 24, 27), Side = Color.FromArgb(255, 19, 19, 21), Card = Color.FromArgb(255, 34, 34, 38),
                              Line = Color.FromArgb(255, 44, 44, 49), Fg = Color.FromArgb(255, 240, 240, 244), Sub = Color.FromArgb(255, 150, 150, 160),
                              Off = Color.FromArgb(255, 70, 70, 78), RedC = Color.FromArgb(255, 255, 99, 88);

        const float SIDE = 236, PREV_Y = 62, PREV_H = 150;

        public SettingsForm(Func<List<SSection>> build, Func<Bitmap> preview, Func<Color> accent, Action quit, int section)
        {
            this.build = build; this.preview = preview; accentOf = accent; this.quit = quit;
            Text = L.T("Крапля — налаштування");
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BackColor = Bg;
            StartPosition = FormStartPosition.CenterScreen;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            k = DeviceDpi / 96f;
            ClientSize = new Size((int)(900 * k), (int)(680 * k));
            MinimumSize = new Size((int)(720 * k), (int)(480 * k));
            fTitle = new Font("Segoe UI Semibold", 24 * k, GraphicsUnit.Pixel);
            fH = new Font("Segoe UI Semibold", 20 * k, GraphicsUnit.Pixel);
            fBold = new Font("Segoe UI Semibold", 15 * k, GraphicsUnit.Pixel);
            fRow = new Font("Segoe UI", 15 * k, GraphicsUnit.Pixel);
            fDesc = new Font("Segoe UI", 13 * k, GraphicsUnit.Pixel);
            fSmall = new Font("Segoe UI", 12 * k, GraphicsUnit.Pixel);
            fGlyph = new Font("Segoe MDL2 Assets", 16 * k, GraphicsUnit.Pixel);
            sections = build();
            cur = Math.Max(0, Math.Min(sections.Count - 1, section));
            tick.Interval = 400;
            tick.Tick += delegate { RefreshPreview(); };
            tick.Start();
            RefreshPreview();
            MakeBoxes();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        public void ShowSection(int i)
        {
            if (i < 0 || i >= sections.Count) return;
            cur = i; scroll = 0; MakeBoxes(); Invalidate();
        }

        /// Малює вікно в PNG без показу (для знімків у README).
        public void RenderTo(string path, int section, Size client)
        {
            client = new Size((int)(client.Width * k), (int)(client.Height * k));
            ClientSize = client;
            cur = section; scroll = 0;
            if (pill != null) { pill.Dispose(); pill = null; }
            pill = preview();
            using (var b = new Bitmap(client.Width, client.Height))
            {
                using (var g = Graphics.FromImage(b)) { g.Clear(Bg); OnPaint(new PaintEventArgs(g, new Rectangle(Point.Empty, client))); }
                b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        void RefreshPreview()
        {
            if (!Visible) return;
            try { var b = preview(); if (pill != null) { pill.Dispose(); pill = null; } pill = b; } catch { }
            Invalidate(new Rectangle((int)(SIDE * k), 0, Width, (int)((PREV_Y + PREV_H + 4) * k)));
        }

        void Rebuild()
        {
            int c = cur;
            float sc = scroll;
            sections = build();
            cur = Math.Min(c, sections.Count - 1);
            scroll = sc;
            Text = L.T("Крапля — налаштування");
            MakeBoxes();
            Invalidate();
        }

        void MakeBoxes()
        {
            foreach (var b in boxes) { Controls.Remove(b); b.Dispose(); }
            boxes.Clear();
            foreach (var r in sections[cur].Rows)
            {
                if (r.Kind != SRow.Field) continue;
                var row = r;
                var tb = new TextBox { BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(255, 48, 48, 54), ForeColor = Fg, Font = fRow, Text = r.FieldText() };
                tb.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; row.Commit(tb.Text); Rebuild(); } };
                tb.Leave += delegate { if (tb.Text != row.FieldText()) row.Commit(tb.Text); };
                if (r.Cue != null) tb.HandleCreated += delegate { SendMessage(tb.Handle, 0x1501, (IntPtr)1, row.Cue); };
                r.Box = tb;
                boxes.Add(tb);
                Controls.Add(tb);
                tb.Visible = false;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            tick.Stop();
            foreach (var b in boxes) if (b.Focused && b.Text != null) { }
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { tick.Dispose(); if (pill != null) { pill.Dispose(); pill = null; } }
            base.Dispose(disposing);
        }

        // ───────── миша ─────────
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = -1;
            for (int i = 0; i < zones.Count; i++) if (zones[i].Key.Contains(e.Location)) h = i;
            if (h != hot) { hot = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hot >= 0) { hot = -1; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = zones.Count - 1; i >= 0; i--)
                if (zones[i].Key.Contains(e.Location)) { zones[i].Value(); return; }
            Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll = Math.Max(0, Math.Min(Math.Max(0, contentH - RowsArea.Height), scroll - e.Delta / 120f * 70 * k));
            Invalidate();
        }

        RectangleF RowsArea { get { float x = (SIDE + 24) * k, y = (PREV_Y + PREV_H + 18) * k; return new RectangleF(x, y, ClientSize.Width - x - 24 * k, ClientSize.Height - y); } }

        bool IsHot(RectangleF r) { return hot >= 0 && hot < zones.Count && zones[hot].Key == r; }
        void Zone(RectangleF r, Action a) { zones.Add(new KeyValuePair<RectangleF, Action>(r, a)); }

        // ───────── малювання ─────────
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var oldZones = new List<KeyValuePair<RectangleF, Action>>(zones);
            zones.Clear();
            Color acc = accentOf();
            float W = ClientSize.Width, H = ClientSize.Height;

            // бокова панель
            using (var b = new SolidBrush(Side)) g.FillRectangle(b, 0, 0, SIDE * k, H);
            Drop(g, 24 * k, 22 * k, 40 * k, acc);
            Str(g, L.T("Крапля"), fH, Fg, 76 * k, 20 * k);
            Str(g, L.T("Версія") + " " + Application.ProductVersion, fSmall, Sub, 77 * k, 48 * k);
            float y = 92 * k, step = Math.Min(40 * k, (H - 178 * k) / sections.Count);   // розділів багато — рядки щільніші
            for (int i = 0; i < sections.Count; i++)
            {
                int ii = i;
                var r = new RectangleF(10 * k, y, (SIDE - 20) * k, step - 2 * k);
                bool sel = i == cur;
                bool h = Contains(oldZones, r) && hot >= 0 && hot < oldZones.Count && oldZones[hot].Key == r;
                if (sel || h) Fill(g, sel ? Color.FromArgb(255, 44, 44, 50) : Color.FromArgb(255, 32, 32, 36), r, 9 * k);
                Glyph(g, sections[i].Glyph, sel ? acc : Sub, new RectangleF(r.X + 6 * k, r.Y, 30 * k, r.Height));
                Str(g, sections[i].Name, fRow, sel ? Fg : Color.FromArgb(255, 210, 210, 216), r.X + 42 * k, r.Y + (r.Height - 20 * k) / 2);
                Zone(r, () => ShowSection(ii));
                y += step;
            }
            Str(g, L.T("Зміни зберігаються одразу"), fSmall, Sub, 22 * k, H - 78 * k);
            var qr = new RectangleF(10 * k, H - 52 * k, (SIDE - 20) * k, 38 * k);
            if (hot >= 0 && hot < oldZones.Count && oldZones[hot].Key == qr) Fill(g, Color.FromArgb(40, 255, 99, 88), qr, 9 * k);
            Glyph(g, "", RedC, new RectangleF(qr.X + 6 * k, qr.Y, 30 * k, qr.Height));
            Str(g, L.T("Вийти з Краплі"), fRow, RedC, qr.X + 42 * k, qr.Y + 9 * k);
            Zone(qr, () => { Close(); quit(); });

            // заголовок і живий вигляд острова
            float x0 = (SIDE + 24) * k, cw = W - x0 - 24 * k;
            Str(g, sections[cur].Name, fTitle, Fg, x0, 16 * k);
            var pr = new RectangleF(x0, PREV_Y * k, cw, PREV_H * k);
            using (var path = RR(pr, 18 * k))
            {
                using (var lg = new LinearGradientBrush(pr, Color.FromArgb(255, 44, 62, 92), Color.FromArgb(255, 76, 58, 96), 20f)) g.FillPath(lg, path);
                if (pill != null)
                {
                    var st = g.Save();
                    g.SetClip(path);
                    float pw = pill.Width / 2f * k, ph = pill.Height / 2f * k;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(pill, pr.X + (pr.Width - pw) / 2, pr.Y - 4 * k, pw, ph);
                    g.Restore(st);
                }
            }
            Str(g, L.T("Згорнутий острів"), fSmall, Color.FromArgb(200, 255, 255, 255), pr.X + 14 * k, pr.Bottom - 24 * k);

            // рядки
            var area = RowsArea;
            var save = g.Save();
            g.SetClip(new RectangleF(area.X - 2, area.Y, area.Width + 4, area.Height));
            float ry = area.Y - scroll;
            float ctlW = 200 * k;
            foreach (var row in sections[cur].Rows)
            {
                float textW = area.Width - 32 * k - (row.Kind == SRow.Info ? 0 : ctlW + 16 * k);
                float dh = string.IsNullOrEmpty(row.Desc) ? 0 : g.MeasureString(row.Desc, fDesc, (int)textW).Height;
                float rh = Math.Max(54 * k, 16 * k + fBold.Height + (dh > 0 ? dh + 4 * k : 0) + 14 * k);
                var r = new RectangleF(area.X, ry, area.Width, rh);
                row.R = r;
                Fill(g, Card, r, 12 * k);
                Str(g, row.Title, row.Kind == SRow.Info ? fBold : fBold, Fg, r.X + 16 * k, r.Y + 14 * k);
                if (dh > 0)
                    using (var b = new SolidBrush(Sub)) g.DrawString(row.Desc, fDesc, b, new RectangleF(r.X + 16 * k, r.Y + 16 * k + fBold.Height + 2 * k, textW, dh + 4));
                float cy = r.Y + rh / 2;
                var rr = row;
                if (row.Kind == SRow.Toggle)
                {
                    bool on = row.Get();
                    var t = new RectangleF(r.Right - 16 * k - 46 * k, cy - 13 * k, 46 * k, 26 * k);
                    Fill(g, on ? acc : Off, t, 13 * k);
                    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, on ? t.Right - 23 * k : t.X + 3 * k, t.Y + 3 * k, 20 * k, 20 * k);
                    var hz = new RectangleF(t.X - 8 * k, r.Y, r.Right - t.X + 8 * k, rh);
                    Zone(r, () => { rr.Set(!rr.Get()); Invalidate(); RefreshPreview(); });
                }
                else if (row.Kind == SRow.Choice)
                {
                    var b = new RectangleF(r.Right - 16 * k - ctlW, cy - 17 * k, ctlW, 34 * k);
                    Fill(g, IsHotOld(oldZones, b) ? Color.FromArgb(255, 58, 58, 66) : Color.FromArgb(255, 48, 48, 54), b, 10 * k);
                    using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    using (var br = new SolidBrush(Fg)) g.DrawString(row.Value(), fRow, br, new RectangleF(b.X + 12 * k, b.Y, b.Width - 40 * k, b.Height), sf);
                    Glyph(g, "", Sub, new RectangleF(b.Right - 32 * k, b.Y, 26 * k, b.Height));
                    Zone(b, () => ChoiceMenu(rr, b));
                }
                else if (row.Kind == SRow.Button)
                {
                    var b = new RectangleF(r.Right - 16 * k - ctlW, cy - 17 * k, ctlW, 34 * k);
                    bool h = IsHotOld(oldZones, b);
                    Fill(g, h ? Theme.Mix(acc, Color.White, 0.15f) : Color.FromArgb(255, 48, 48, 54), b, 10 * k);
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    using (var br = new SolidBrush(h ? Color.White : Fg)) g.DrawString(row.Btn, fRow, br, b, sf);
                    Zone(b, () => { rr.Click(); Rebuild(); });
                }
                else if (row.Kind == SRow.Hotkey)
                {
                    string combo = row.Value();
                    var parts = string.IsNullOrEmpty(combo) ? new[] { L.T("немає") } : Hotkeys.Display(combo).Split(new[] { " + " }, StringSplitOptions.None);
                    float cwTot = 0;
                    var ws = new float[parts.Length];
                    for (int i = 0; i < parts.Length; i++) { ws[i] = Math.Max(26 * k, g.MeasureString(parts[i], fDesc).Width + 12 * k); cwTot += ws[i] + 5 * k; }
                    var b = new RectangleF(r.Right - 16 * k - ctlW, cy - 17 * k, ctlW, 34 * k);
                    bool h = IsHotOld(oldZones, b);
                    bool warn = row.Warn != null && row.Warn();
                    Fill(g, h ? Color.FromArgb(255, 58, 58, 66) : Color.FromArgb(255, 44, 44, 50), b, 10 * k);
                    if (warn) using (var p = new Pen(RedC, 1.4f * k)) using (var path = RR(b, 10 * k)) g.DrawPath(p, path);
                    float kx = b.X + (b.Width - cwTot + 5 * k) / 2;
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (var br = new SolidBrush(string.IsNullOrEmpty(combo) ? Sub : Fg))
                        for (int i = 0; i < parts.Length; i++)
                        {
                            var kr = new RectangleF(kx, b.Y + 6 * k, ws[i], b.Height - 12 * k);
                            if (!string.IsNullOrEmpty(combo)) Fill(g, Color.FromArgb(255, 66, 66, 74), kr, 5 * k);
                            g.DrawString(parts[i], fDesc, br, kr, sf);
                            kx += ws[i] + 5 * k;
                        }
                    Zone(b, () => BeginInvoke(new Action(() => { rr.Click(); Rebuild(); })));
                }
                else if (row.Kind == SRow.Field && row.Box != null)
                {
                    var b = new RectangleF(r.Right - 16 * k - ctlW, cy - 17 * k, ctlW, 34 * k);
                    Fill(g, Color.FromArgb(255, 48, 48, 54), b, 10 * k);
                    row.Ctl = b;
                    var tb = Rectangle.Round(new RectangleF(b.X + 10 * k, b.Y + 7 * k, b.Width - 20 * k, b.Height - 12 * k));
                    bool vis = b.Y >= area.Y && b.Bottom <= area.Bottom;
                    if (row.Box.Bounds != tb) row.Box.Bounds = tb;
                    if (row.Box.Visible != vis) row.Box.Visible = vis;
                }
                ry += rh + 8 * k;
            }
            contentH = ry + scroll - area.Y + 16 * k;
            g.Restore(save);
            if (contentH > area.Height)
            {
                float th = Math.Max(30 * k, area.Height * area.Height / contentH);
                float ty = area.Y + (area.Height - th) * scroll / Math.Max(1, contentH - area.Height);
                Fill(g, Color.FromArgb(90, 255, 255, 255), new RectangleF(W - 10 * k, ty, 4 * k, th), 2 * k);
            }
        }

        static bool Contains(List<KeyValuePair<RectangleF, Action>> z, RectangleF r) { foreach (var kv in z) if (kv.Key == r) return true; return false; }
        bool IsHotOld(List<KeyValuePair<RectangleF, Action>> z, RectangleF r) { return hot >= 0 && hot < z.Count && z[hot].Key == r; }

        void ChoiceMenu(SRow row, RectangleF b)
        {
            var m = new ContextMenu();
            var opts = row.Options();
            string curV = row.Value();
            for (int i = 0; i < opts.Length; i++)
            {
                int ii = i;
                var mi = new MenuItem(opts[i], delegate { row.Pick(ii); Rebuild(); RefreshPreview(); });
                mi.Checked = opts[i] == curV;
                m.MenuItems.Add(mi);
            }
            m.Show(this, new Point((int)b.X, (int)b.Bottom + 2));
        }

        void Str(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }

        void Glyph(Graphics g, string s, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(s, fGlyph, b, r, sf);
        }

        static void Fill(Graphics g, Color c, RectangleF r, float rad)
        {
            using (var p = RR(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        static void Drop(Graphics g, float x, float y, float s, Color c)
        {
            using (var p = new GraphicsPath())
            {
                float cx = x + s / 2;
                p.AddBezier(cx, y, cx + s * 0.1f, y + s * 0.2f, x + s, y + s * 0.42f, x + s, y + s * 0.64f);
                p.AddArc(x, y + s * 0.28f, s, s * 0.72f, 0, 180);
                p.AddBezier(x, y + s * 0.64f, x, y + s * 0.42f, cx - s * 0.1f, y + s * 0.2f, cx, y);
                p.CloseFigure();
                using (var lg = new LinearGradientBrush(new RectangleF(x, y, s, s), Theme.Mix(c, Color.White, 0.35f), c, 70f)) g.FillPath(lg, p);
            }
        }

        static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
