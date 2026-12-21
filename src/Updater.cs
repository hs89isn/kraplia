using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    /// Нова версія з GitHub Releases.
    class UpdateInfo
    {
        public Version Version;
        public string Tag, Notes, PageUrl, ExeUrl;
    }

    /// Перевірка оновлень і заміна Kraplia.exe новою версією.
    static class Updater
    {
        public const string Repo = "hs89isn/kraplia";
        public static string ReleasesUrl { get { return "https://github.com/" + Repo + "/releases/latest"; } }
        public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        /// Остання версія на GitHub; null, якщо не вдалося дізнатися.
        public static UpdateInfo Latest()
        {
            var j = Json.Parse(Json.Download("https://api.github.com/repos/" + Repo + "/releases/latest"));
            string tag = Json.Text(Json.Get(j, "tag_name"));
            Version v;
            if (!TryVersion(tag, out v)) return null;
            var info = new UpdateInfo { Version = v, Tag = tag, Notes = Json.Text(Json.Get(j, "body")), PageUrl = Json.Text(Json.Get(j, "html_url")) };
            var assets = Json.Get(j, "assets") as List<object>;
            if (assets != null)
                foreach (var a in assets)
                    if (string.Equals(Json.Text(Json.Get(a, "name")), "Kraplia.exe", StringComparison.OrdinalIgnoreCase))
                        info.ExeUrl = Json.Text(Json.Get(a, "browser_download_url"));
            if (info.PageUrl.Length == 0) info.PageUrl = ReleasesUrl;
            return info;
        }

        public static bool TryVersion(string tag, out Version v)
        {
            v = null;
            string s = (tag ?? "").Trim().TrimStart('v', 'V');
            try { v = new Version(s); } catch { return false; }
            return true;
        }

        /// Порівнюємо лише три перші числа: 1.6.2 == 1.6.2.0.
        public static bool IsNewer(Version remote, Version local)
        {
            if (remote == null) return false;
            return Norm(remote).CompareTo(Norm(local)) > 0;
        }

        static Version Norm(Version v) { return new Version(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build)); }

        /// Чи можна писати в папку програми (D:\Kraplia, %LOCALAPPDATA%\Programs\Kraplia…).
        public static bool CanWrite(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".kraplia-write-test");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        /// Завантажує нову Kraplia.exe поруч зі старою й перевіряє, що це справді наша програма потрібної версії.
        public static string Download(UpdateInfo info, string dir, Action<int> progress, CancellationToken ct)
        {
            string tmp = Path.Combine(dir, "Kraplia.update.exe");
            try { File.Delete(tmp); } catch { }
            var req = (HttpWebRequest)WebRequest.Create(info.ExeUrl);
            req.UserAgent = "Kraplia/" + Current + " (updater)";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var src = resp.GetResponseStream())
            using (var dst = File.Create(tmp))
            {
                long total = resp.ContentLength, got = 0;
                var buf = new byte[64 * 1024];
                int n, last = -1;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    if (ct.IsCancellationRequested) throw new OperationCanceledException();
                    dst.Write(buf, 0, n);
                    got += n;
                    int pct = total > 0 ? (int)(got * 100 / total) : -1;
                    if (pct != last && progress != null) { last = pct; progress(pct); }
                }
            }
            Verify(tmp, info.Version);
            return tmp;
        }

        public static void Verify(string path, Version expected)
        {
            var fi = new FileInfo(path);
            if (fi.Length < 100 * 1024) throw new Exception(L.T("Завантажений файл пошкоджений"));
            using (var f = File.OpenRead(path)) { if (f.ReadByte() != 'M' || f.ReadByte() != 'Z') throw new Exception(L.T("Завантажений файл пошкоджений")); }
            var vi = FileVersionInfo.GetVersionInfo(path);
            Version got;
            if (!TryVersion(vi.FileVersion, out got) || Norm(got).CompareTo(Norm(expected)) != 0)
                throw new Exception(L.T("Завантажено не ту версію"));
            if (!string.Equals(vi.ProductName, "Kraplia", StringComparison.OrdinalIgnoreCase) && !string.Equals(vi.OriginalFilename, "Kraplia.exe", StringComparison.OrdinalIgnoreCase))
                throw new Exception(L.T("Завантажений файл пошкоджений"));
        }

        /// Ставить нову версію на місце старої. Запущену програму перейменувати можна, видалити — ні.
        public static void Swap(string exe, string newFile)
        {
            string old = exe + ".old";
            try { if (File.Exists(old)) File.Delete(old); } catch { }
            File.Move(exe, old);
            try { File.Move(newFile, exe); }
            catch { File.Move(old, exe); throw; }
        }

        /// Після оновлення: прибрати стару копію.
        public static void Cleanup()
        {
            try
            {
                string exe = Application.ExecutablePath;
                foreach (var f in new[] { exe + ".old", Path.Combine(Path.GetDirectoryName(exe), "Kraplia.update.exe") })
                    if (File.Exists(f)) File.Delete(f);
            }
            catch { }
        }
    }

    /// Вікно «Доступна нова версія»: оновити зараз, відкрити GitHub чи нагадати пізніше.
    class UpdateForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        readonly UpdateInfo info;
        readonly Action<string> install;   // шлях до нового файлу → перезапуск
        readonly Action skip;
        readonly Color accent;
        readonly TextBox notes;
        readonly Label status;
        readonly ProgressBar bar;
        readonly Button bUpdate, bGithub, bLater;
        readonly LinkLabel bSkip;
        CancellationTokenSource cts;
        float k = 1;

        static readonly Color Bg = Color.FromArgb(255, 24, 24, 27), Card = Color.FromArgb(255, 34, 34, 38), Fg = Color.FromArgb(255, 240, 240, 244), Sub = Color.FromArgb(255, 150, 150, 160);

        public UpdateForm(UpdateInfo info, Color accent, Action<string> install, Action skip)
        {
            this.info = info; this.accent = accent; this.install = install; this.skip = skip;
            k = DeviceDpi / 96f;
            Text = L.T("Оновлення Краплі");
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg; ForeColor = Fg;
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(S(480), S(412));
            TopMost = true;

            var title = new Label { Text = L.T("Доступна нова версія") + " " + info.Version.ToString(3), Font = new Font("Segoe UI Semibold", 15f), AutoSize = false, Bounds = new Rectangle(S(84), S(20), S(380), S(32)), ForeColor = Fg };
            var cur = new Label { Text = L.T("У вас версія") + " " + Updater.Current.ToString(3), AutoSize = false, Bounds = new Rectangle(S(85), S(52), S(380), S(22)), ForeColor = Sub };
            var icon = new PictureBox { Bounds = new Rectangle(S(24), S(22), S(46), S(46)), SizeMode = PictureBoxSizeMode.Zoom };
            try { icon.Image = Icon.ExtractAssociatedIcon(Application.ExecutablePath).ToBitmap(); } catch { }
            var whats = new Label { Text = L.T("Що нового"), AutoSize = false, Bounds = new Rectangle(S(24), S(88), S(430), S(22)), ForeColor = Sub };
            notes = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                BackColor = Card, ForeColor = Fg, Bounds = new Rectangle(S(24), S(114), S(432), S(170)),
                Text = Clean(info.Notes)
            };
            status = new Label { AutoSize = false, Bounds = new Rectangle(S(24), S(292), S(432), S(22)), ForeColor = Sub };
            bar = new ProgressBar { Bounds = new Rectangle(S(24), S(316), S(432), S(6)), Visible = false, Style = ProgressBarStyle.Continuous };
            bUpdate = Btn(L.T("Оновити зараз"), true); bUpdate.Bounds = new Rectangle(S(24), S(336), S(150), S(38));
            bGithub = Btn(L.T("Відкрити GitHub"), false); bGithub.Bounds = new Rectangle(S(184), S(336), S(150), S(38));
            bLater = Btn(L.T("Пізніше"), false); bLater.Bounds = new Rectangle(S(344), S(336), S(112), S(38));
            bSkip = new LinkLabel { Text = L.T("Пропустити цю версію"), AutoSize = true, Location = new Point(S(24), S(378)), LinkColor = Sub, ActiveLinkColor = Fg, LinkBehavior = LinkBehavior.HoverUnderline };

            bool canSelf = !string.IsNullOrEmpty(info.ExeUrl);
            if (!canSelf) { bUpdate.Enabled = false; status.Text = L.T("У цьому випуску немає файлу для Windows: оновіть з GitHub"); }

            bUpdate.Click += delegate { StartUpdate(); };
            bGithub.Click += delegate { try { Process.Start(info.PageUrl); } catch { } Close(); };
            bLater.Click += delegate { Close(); };
            bSkip.LinkClicked += delegate { if (skip != null) skip(); Close(); };
            Controls.AddRange(new Control[] { icon, title, cur, whats, notes, status, bar, bUpdate, bGithub, bLater, bSkip });
            AcceptButton = bUpdate; CancelButton = bLater;
        }

        int S(int v) { return (int)Math.Round(v * k); }

        Button Btn(string text, bool primary)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, ForeColor = primary ? Color.White : Fg, BackColor = primary ? accent : Color.FromArgb(255, 48, 48, 54), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = primary ? Theme.Mix(accent, Color.White, 0.15f) : Color.FromArgb(255, 60, 60, 68);
            return b;
        }

        /// Нотатки релізу з GitHub — це Markdown; прибираємо розмітку, щоб читалося як звичайний текст.
        static string Clean(string md)
        {
            if (string.IsNullOrEmpty(md)) return L.T("Опис змін — на сторінці випуску на GitHub.");
            var lines = md.Replace("\r", "").Split('\n');
            var sb = new System.Text.StringBuilder();
            foreach (var raw in lines)
            {
                string l = raw.TrimEnd();
                if (l.StartsWith("#")) l = l.TrimStart('#').Trim();
                if (l.StartsWith("- ") || l.StartsWith("* ")) l = "•  " + l.Substring(2);
                l = l.Replace("**", "").Replace("`", "");
                sb.Append(l).Append("\r\n");
            }
            return sb.ToString().Trim();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            notes.SelectionStart = 0; notes.SelectionLength = 0;
            ActiveControl = bUpdate.Enabled ? (Control)bUpdate : bGithub;
        }

        void StartUpdate()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            if (!Updater.CanWrite(dir))
            {
                status.Text = L.T("Немає доступу до папки програми. Завантажте нову версію з GitHub.");
                bUpdate.Enabled = false;
                return;
            }
            bUpdate.Enabled = false; bSkip.Enabled = false;
            bLater.Text = L.T("Скасувати");
            bar.Visible = true; bar.Value = 0;
            status.Text = L.T("Завантаження…");
            cts = new CancellationTokenSource();
            var token = cts.Token;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string file = null, err = null;
                try
                {
                    file = Updater.Download(info, dir, p => Ui(() => { if (p >= 0) { bar.Value = Math.Min(100, p); status.Text = L.T("Завантаження…") + " " + p + "%"; } }), token);
                }
                catch (OperationCanceledException) { err = ""; }
                catch (Exception e) { err = e.Message; Log.Write("update download: " + e.Message); }
                Ui(() =>
                {
                    if (err != null)
                    {
                        try { File.Delete(Path.Combine(dir, "Kraplia.update.exe")); } catch { }
                        if (IsDisposed) return;
                        bar.Visible = false; bUpdate.Enabled = true; bSkip.Enabled = true; bLater.Text = L.T("Пізніше");
                        status.Text = err.Length == 0 ? "" : L.T("Не вдалося оновити") + ": " + err;
                        return;
                    }
                    status.Text = L.T("Перезапускаю Краплю…");
                    install(file);
                });
            });
        }

        void Ui(Action a) { try { if (!IsDisposed) BeginInvoke(a); } catch { } }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (cts != null) cts.Cancel();
            base.OnFormClosing(e);
        }
    }
}
