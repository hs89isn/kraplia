using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Kraplia
{
    /// Майстер першого запуску: мова → куди встановити, ярлики, автозапуск, тема, місто.
    class SetupWizard : Form
    {
        public bool Done;            // користувач завершив майстер (а не закрив)
        public string LaunchPath;    // якщо встановили в іншу папку — запустити звідти

        readonly Settings S;
        readonly float k;            // масштаб під DPI
        static readonly Color Bg = Theme.Hex("#111114"), Card = Theme.Hex("#1E1E23"), Fg = Color.White,
                              Sub = Color.FromArgb(160, 160, 168), Accent = Theme.Hex("#0A84FF");
        Panel pageLang, pageInstall;
        TextBox path, city;
        CheckBox cbDesktop, cbStart, cbAuto;
        HotkeyBox quitKey;
        ComboBox theme;
        Label status;
        bool onLangPage = true;

        static readonly string[] DefaultCity = { "Київ", "London", "Київ", "Paris", "Berlin", "Madrid", "Warszawa" };

        public SetupWizard(Settings s)
        {
            S = s;
            using (var g = CreateGraphics()) k = g.DpiX / 96f;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(P(560), P(440));
            BackColor = Bg;
            ForeColor = Fg;
            Font = new Font("Segoe UI", 10f);
            Text = "Kraplia";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            DoubleBuffered = true;
            BuildLangPage();
        }

        int P(float v) { return (int)Math.Round(v * k); }

        /// Знімки обох сторінок майстра в PNG (для README і перевірки), без показу вікна.
        public static void Shots(string dir, string lang)
        {
            Directory.CreateDirectory(dir);
            L.Set("uk");
            using (var w = new SetupWizard(new Settings()))
            {
                w.StartPosition = FormStartPosition.Manual;
                w.Location = new Point(-8000, -8000);
                w.ShowInTaskbar = false;
                w.Show();
                Application.DoEvents();
                Snap(w, Path.Combine(dir, "setup-lang.png"));
                L.Set(lang);
                w.BuildInstallPage();
                w.path.Text = @"C:\Users\you\AppData\Local\Programs\Kraplia"; // без справжнього імені користувача
                Application.DoEvents();
                Snap(w, Path.Combine(dir, "setup-install-" + lang + ".png"));
                w.Close();
            }
        }

        static void Snap(Form f, string file)
        {
            using (var b = new Bitmap(f.ClientSize.Width, f.ClientSize.Height))
            {
                f.DrawToBitmap(b, new Rectangle(Point.Empty, f.ClientSize));
                b.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2; // заокруглені кути у Windows 11
            try { Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        // перетягування вікна за будь-яке порожнє місце
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            // логотип: пілюля з очима
            var pill = new RectangleF(P(28), P(30), P(74), P(30));
            using (var p = Island.RR(pill, pill.Height / 2)) using (var b = new SolidBrush(Color.Black)) g.FillPath(b, p);
            using (var p = Island.RR(pill, pill.Height / 2)) using (var pn = new Pen(Color.FromArgb(70, 255, 255, 255), 1)) g.DrawPath(pn, p);
            using (var b = new SolidBrush(Color.White))
            {
                g.FillEllipse(b, pill.X + P(14), pill.Y + P(8), P(9), P(14));
                g.FillEllipse(b, pill.X + P(27), pill.Y + P(8), P(9), P(14));
            }
            using (var b = new SolidBrush(Accent)) g.FillEllipse(b, pill.Right - P(24), pill.Y + P(10), P(10), P(10));
            using (var f = new Font("Segoe UI Semibold", 17f)) using (var b = new SolidBrush(Fg))
                g.DrawString(onLangPage ? "Kraplia · Крапля" : L.T("Встановлення"), f, b, P(116), P(24));
            using (var f = new Font("Segoe UI", 9.5f)) using (var b = new SolidBrush(Sub))
                g.DrawString(onLangPage ? "Choose your language · Оберіть мову" : L.T("Острів угорі екрана: музика, погода, буфер обміну, нотатки, таймер."),
                    f, b, new RectangleF(P(118), P(58), P(420), P(40)));
        }

        // ───────────── сторінка 1: мова ─────────────
        void BuildLangPage()
        {
            pageLang = MakePage();
            for (int i = 0; i < L.Codes.Length; i++)
            {
                int idx = i;
                var b = MakeButton(L.Names[i], false);
                b.Font = new Font("Segoe UI Semibold", 11f);
                b.Bounds = new Rectangle(P(28 + (i % 2) * 256), P(10 + (i / 2) * 62), P(248), P(52));
                if (i == L.Codes.Length - 1 && L.Codes.Length % 2 == 1) b.Width = P(504);
                if (L.Codes[i] == L.SystemCode()) { b.FlatAppearance.BorderSize = 1; b.FlatAppearance.BorderColor = Accent; }
                b.Click += delegate { L.Set(L.Codes[idx]); BuildInstallPage(); };
                pageLang.Controls.Add(b);
            }
            Controls.Add(pageLang);
            AddClose();
        }

        // ───────────── сторінка 2: встановлення ─────────────
        void BuildInstallPage()
        {
            onLangPage = false;
            if (pageInstall != null) { Controls.Remove(pageInstall); pageInstall.Dispose(); }
            pageLang.Visible = false;
            pageInstall = MakePage();
            var pg = pageInstall;

            pg.Controls.Add(MakeLabel(L.T("Куди встановити"), 28, 4));
            path = new TextBox { Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Kraplia") };
            StyleBox(path); path.Bounds = new Rectangle(P(28), P(28), P(380), P(28));
            pg.Controls.Add(path);
            var browse = MakeButton(L.T("Змінити…"), false);
            browse.Bounds = new Rectangle(P(414), P(26), P(118), P(32));
            browse.Click += delegate
            {
                using (var fb = new FolderBrowserDialog())
                {
                    fb.Description = L.T("Оберіть папку для встановлення");
                    fb.ShowNewFolderButton = true;
                    if (fb.ShowDialog(this) == DialogResult.OK)
                        path.Text = fb.SelectedPath.EndsWith("Kraplia", StringComparison.OrdinalIgnoreCase) ? fb.SelectedPath : Path.Combine(fb.SelectedPath, "Kraplia");
                }
            };
            pg.Controls.Add(browse);

            cbDesktop = MakeCheck(L.T("Ярлик на робочому столі"), 28, 70, true);
            cbStart = MakeCheck(L.T("Ярлик у меню «Пуск»"), 28, 98, true);
            cbAuto = MakeCheck(L.T("Запускати разом з Windows"), 28, 126, true);
            pg.Controls.Add(cbDesktop); pg.Controls.Add(cbStart); pg.Controls.Add(cbAuto);

            pg.Controls.Add(MakeLabel(L.T("Клавіші, щоб закрити Краплю"), 28, 156));
            quitKey = new HotkeyBox();
            StyleBox(quitKey); quitKey.Bounds = new Rectangle(P(28), P(178), P(240), P(28));
            quitKey.SetValue(S.QuitHotkey);
            pg.Controls.Add(quitKey);

            pg.Controls.Add(MakeLabel(L.T("Тема"), 300, 70));
            theme = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Fg,
                                   DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = P(22) };
            theme.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                bool sel = (e.State & DrawItemState.Selected) != 0;
                using (var b = new SolidBrush(sel ? Accent : Card)) e.Graphics.FillRectangle(b, e.Bounds);
                var t = Theme.Presets[e.Index];
                var sw = new Rectangle(e.Bounds.X + P(6), e.Bounds.Y + (e.Bounds.Height - P(14)) / 2, P(14), P(14));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(t.Bg2)) e.Graphics.FillEllipse(b, sw);
                using (var b = new SolidBrush(t.Accent)) e.Graphics.FillEllipse(b, sw.X + P(4), sw.Y + P(4), P(6), P(6));
                TextRenderer.DrawText(e.Graphics, (string)theme.Items[e.Index], theme.Font,
                    new Rectangle(sw.Right + P(8), e.Bounds.Y, e.Bounds.Width - sw.Right - P(8), e.Bounds.Height), Fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            foreach (var t in Theme.Presets) theme.Items.Add(L.T(t.Name));
            theme.SelectedIndex = Math.Max(0, Math.Min(Theme.Presets.Length - 1, S.Theme));
            theme.Bounds = new Rectangle(P(300), P(94), P(232), P(28));
            pg.Controls.Add(theme);

            pg.Controls.Add(MakeLabel(L.T("Місто погоди"), 300, 130));
            city = new TextBox { Text = DefaultCity[L.Cur] };
            StyleBox(city); city.Bounds = new Rectangle(P(300), P(154), P(232), P(28));
            pg.Controls.Add(city);

            var hint = MakeLabel(L.T("Усе це можна змінити потім на вкладці «Вигляд»."), 28, 214);
            hint.ForeColor = Sub; hint.Font = new Font("Segoe UI", 9f);
            pg.Controls.Add(hint);

            status = MakeLabel("", 28, 236);
            status.ForeColor = Theme.Hex("#FF6961"); status.Size = new Size(P(504), P(22));
            pg.Controls.Add(status);
            quitKey.Message = status;

            var back = MakeButton(L.T("Назад"), false);
            back.Bounds = new Rectangle(P(28), P(262), P(100), P(42));
            back.Click += delegate { onLangPage = true; pageInstall.Visible = false; pageLang.Visible = true; Invalidate(); };
            pg.Controls.Add(back);

            var portable = MakeButton(L.T("Запустити без встановлення"), false);
            portable.Bounds = new Rectangle(P(136), P(262), P(226), P(42));
            portable.Click += delegate { Finish(false); };
            pg.Controls.Add(portable);

            var install = MakeButton(L.T("Встановити"), true);
            install.Bounds = new Rectangle(P(370), P(262), P(162), P(42));
            install.Click += delegate { Finish(true); };
            pg.Controls.Add(install);
            AcceptButton = install;

            Controls.Add(pg);
            pg.BringToFront();
            Invalidate();
        }

        void Finish(bool install)
        {
            status.ForeColor = Sub;
            status.Text = L.T("Шукаю…");
            status.Refresh();
            Cursor = Cursors.WaitCursor;
            S.Lang = L.Code;
            S.Theme = theme.SelectedIndex;
            S.QuitHotkey = quitKey.Value;
            string c = city.Text.Trim();
            if (c.Length > 0 && c != S.City) { try { WeatherService.Geocode(c, S); } catch { } }

            if (install)
            {
                try
                {
                    string dir = path.Text.Trim();
                    Directory.CreateDirectory(dir);
                    string exe = Path.Combine(dir, "Kraplia.exe");
                    string me = Application.ExecutablePath;
                    if (!string.Equals(Path.GetFullPath(exe), Path.GetFullPath(me), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(me, exe, true);
                        LaunchPath = exe;
                    }
                    if (cbDesktop.Checked) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), LnkName), exe, dir);
                    if (cbStart.Checked) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), LnkName), exe, dir);
                    Settings.SetAutostart(cbAuto.Checked, exe);
                }
                catch (Exception ex)
                {
                    Cursor = Cursors.Default;
                    status.ForeColor = Theme.Hex("#FF6961");
                    status.Text = L.T("Не вдалося встановити: ") + ex.Message;
                    return;
                }
            }
            S.Save();
            Done = true;
            Close();
        }

        static string LnkName { get { return (L.Cur == 0 || L.Cur == 2) ? "Крапля.lnk" : "Kraplia.lnk"; } }

        static void Shortcut(string lnkPath, string target, string workDir)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnkPath });
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
            lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { workDir });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { L.T("Крапля — острів для Windows") });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }

        // ───────────── стилізовані елементи ─────────────
        Panel MakePage()
        {
            var p = new Panel { Bounds = new Rectangle(0, P(116), ClientSize.Width, ClientSize.Height - P(116)), BackColor = Bg };
            p.MouseDown += (s, e) => OnMouseDown(e);
            return p;
        }

        Button MakeButton(string text, bool primary)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : Card, ForeColor = Fg, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = primary ? Theme.Mix(Accent, Color.White, 0.15f) : Theme.Hex("#2C2C33");
            b.FlatAppearance.MouseDownBackColor = primary ? Theme.Mix(Accent, Color.Black, 0.15f) : Theme.Hex("#38383F");
            b.UseVisualStyleBackColor = false;
            return b;
        }

        Label MakeLabel(string text, int x, int y)
        {
            return new Label { Text = text, AutoSize = true, Location = new Point(P(x), P(y)), ForeColor = Sub, BackColor = Color.Transparent };
        }

        CheckBox MakeCheck(string text, int x, int y, bool on)
        {
            return new CheckBox { Text = text, Checked = on, AutoSize = true, Location = new Point(P(x), P(y)), ForeColor = Fg, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        }

        void StyleBox(TextBox t)
        {
            t.BackColor = Card; t.ForeColor = Fg; t.BorderStyle = BorderStyle.FixedSingle;
        }

        void AddClose()
        {
            var x = new Label { Text = "✕", AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Sub, Cursor = Cursors.Hand,
                                Bounds = new Rectangle(ClientSize.Width - P(44), P(8), P(36), P(32)), Font = new Font("Segoe UI", 11f) };
            x.MouseEnter += delegate { x.ForeColor = Fg; };
            x.MouseLeave += delegate { x.ForeColor = Sub; };
            x.Click += delegate { Close(); };
            Controls.Add(x);
            x.BringToFront();
        }
    }
}
