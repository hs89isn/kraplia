using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    [ComImport, Guid("57213f19-00e6-49fa-8e07-898ea01ecbd2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvMessageHandler { void Invoke(IWvWebView sender, IWvMessageArgs args); }

    [ComImport, Guid("0f99a40c-e962-4207-9e92-e3d542eff849"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvMessageArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Source();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_WebMessageAsJson();
        [return: MarshalAs(UnmanagedType.LPWStr)] string TryGetWebMessageAsString();
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class WvMessage : IWvMessageHandler
    {
        readonly Action<string> got;
        public WvMessage(Action<string> g) { got = g; }
        public void Invoke(IWvWebView sender, IWvMessageArgs args)
        {
            string s = null;
            try { s = args.TryGetWebMessageAsString(); } catch { }
            if (s != null) got(s);
        }
    }

    /// Рушій і мови перекладача на диску: %APPDATA%\Kraplia\translate\models.
    /// Адреси й контрольні суми записані в translator/models.json, тож підмінений файл не встановиться.
    static class TrFiles
    {
        static object man;
        public static string Root { get { return Path.Combine(Settings.Dir, "translate"); } }
        static string Models { get { return Path.Combine(Root, "models"); } }
        static string FileOf(string name) { return Path.Combine(Models, name + ".js"); }

        public static string Res(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("tr." + name))
            using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }

        static object Man { get { return man ?? (man = Json.Parse(Res("models.json"))); } }

        public static List<string> Langs
        {
            get
            {
                var l = new List<string> { "en" };
                foreach (var o in (List<object>)Json.Get(Man, "langs")) l.Add(Json.Text(o));
                return l;
            }
        }

        // англійська — міст між усіма мовами: для неї потрібен лише сам рушій
        static string[] Names(string lang) { return lang == "en" ? new[] { "engine" } : new[] { lang + "-en", "en-" + lang }; }

        public static bool Has(string lang)
        {
            foreach (var n in Names(lang)) if (!File.Exists(FileOf(n))) return false;
            return true;
        }

        static double SizeOf(string name)
        {
            if (name == "engine") return Json.Num(Json.Get(Man, "engine", "size"));
            double s = 0;
            foreach (var f in (Dictionary<string, object>)Json.Get(Man, "pairs", name)) s += Json.Num(Json.Get(f.Value, "size"));
            return s;
        }

        public static double Size(string lang) { double s = 0; foreach (var n in Names(lang)) s += SizeOf(n); return s; }

        /// Розкладає сторінку перекладача на диск (рушій браузера відкриває її як файл) і повертає її адресу.
        public static string Page()
        {
            string app = Path.Combine(Root, "app");
            Directory.CreateDirectory(app);
            Directory.CreateDirectory(Models);
            File.WriteAllText(Path.Combine(app, "app.js"), Res("app.js"), new UTF8Encoding(false));
            string html = Path.Combine(app, "index.html");
            File.WriteAllText(html, Res("index.html").Replace("/*WORKER*/", Res("worker.js")), new UTF8Encoding(false));
            return new Uri(html).AbsoluteUri;
        }

        public static void Delete(string lang)
        {
            if (lang == "en" || !Langs.Contains(lang)) return;
            foreach (var n in Names(lang)) File.Delete(FileOf(n));
        }

        public static void Download(string lang, Action<int> progress, CancellationToken ct)
        {
            if (!Langs.Contains(lang)) return;
            Directory.CreateDirectory(Models);
            double total = Size(lang), done = 0;
            foreach (var n in Names(lang))
            {
                if (File.Exists(FileOf(n))) { done += SizeOf(n); continue; }
                var parts = new Dictionary<string, byte[]>();
                double before = done;
                Action<long> step = got => progress((int)Math.Min(99, (before + got) * 100 / total));
                if (n == "engine")
                {
                    var tgz = Fetch(Json.Text(Json.Get(Man, "engine", "url")), Json.Text(Json.Get(Man, "engine", "sha256")), step, ct);
                    var tar = Untar(tgz, "package/worker/bergamot-translator-worker.js", "package/worker/bergamot-translator-worker.wasm");
                    parts["glue"] = Gzip(tar[0]);
                    parts["wasm"] = Gzip(tar[1]);
                }
                else
                {
                    string root = Json.Text(Json.Get(Man, "base"));
                    foreach (var f in (Dictionary<string, object>)Json.Get(Man, "pairs", n))
                    {
                        parts[f.Key] = Fetch(root + Json.Text(Json.Get(f.Value, "path")), Json.Text(Json.Get(f.Value, "sha256")), step, ct);
                        before += parts[f.Key].Length;
                    }
                }
                done += SizeOf(n);
                Write(n, parts);
            }
        }

        static void Write(string name, Dictionary<string, byte[]> parts)
        {
            string tmp = FileOf(name) + ".part";
            using (var w = new StreamWriter(tmp, false, new UTF8Encoding(false)))
            {
                w.Write("KT.put(\"" + name + "\",{");
                bool first = true;
                foreach (var p in parts)
                {
                    w.Write((first ? "" : ",") + "\"" + p.Key + "\":\"");
                    w.Write(Convert.ToBase64String(p.Value));
                    w.Write("\"");
                    first = false;
                }
                w.Write("});");
            }
            File.Delete(FileOf(name));
            File.Move(tmp, FileOf(name));
        }

        static byte[] Fetch(string url, string sha, Action<long> step, CancellationToken ct)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Kraplia/" + Updater.Current;
            req.Timeout = req.ReadWriteTimeout = 30000;
            using (var resp = req.GetResponse())
            using (var src = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[64 * 1024];
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    ms.Write(buf, 0, n);
                    step(ms.Length);
                }
                var data = ms.ToArray();
                using (var h = SHA256.Create())
                    if (!BitConverter.ToString(h.ComputeHash(data)).Replace("-", "").Equals(sha, StringComparison.OrdinalIgnoreCase))
                        throw new Exception(L.T("Завантажений файл пошкоджений"));
                return data;
            }
        }

        static byte[] Gzip(byte[] b)
        {
            using (var ms = new MemoryStream())
            {
                using (var z = new GZipStream(ms, CompressionMode.Compress, true)) z.Write(b, 0, b.Length);
                return ms.ToArray();
            }
        }

        static byte[][] Untar(byte[] tgz, params string[] want)
        {
            var res = new byte[want.Length][];
            byte[] t;
            using (var z = new GZipStream(new MemoryStream(tgz), CompressionMode.Decompress))
            using (var ms = new MemoryStream()) { z.CopyTo(ms); t = ms.ToArray(); }
            for (int p = 0; p + 512 <= t.Length && t[p] != 0; )
            {
                string name = Encoding.ASCII.GetString(t, p, 100).TrimEnd('\0');
                int size = Convert.ToInt32(Encoding.ASCII.GetString(t, p + 124, 12).Trim('\0', ' '), 8);
                int i = Array.IndexOf(want, name);
                if (i >= 0) { res[i] = new byte[size]; Buffer.BlockCopy(t, p + 512, res[i], 0, size); }
                p += 512 + (size + 511) / 512 * 512;
            }
            foreach (var r in res) if (r == null) throw new Exception(L.T("Завантажений файл пошкоджений"));
            return res;
        }
    }

    /// Перекладач: на вкладці острова (docked) або окремим вікном. Переклад рахує рушій Bergamot (той самий, що у Firefox) на цьому комп'ютері;
    /// інтернет потрібен лише один раз — щоб завантажити мову.
    class TranslatorForm : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        readonly Settings S;
        Theme T;
        readonly float dpi;
        readonly List<object> keepAlive = new List<object>();   // обробники COM, поки рушій їх викликає
        readonly Label note = new Label();
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);

        readonly bool docked;
        IWvController ctl;
        IWvWebView web;
        int radius;
        public static string LastText = "";      // текст переходить між вкладкою і вікном
        public Action Switch, Quit;               // «окремим вікном / назад на вкладку» і Esc
        public DateTime HiddenAt = DateTime.MaxValue;

        // завантаження спільні для вкладки й вікна і тривають, навіть коли панель згорнута
        static readonly object gate = new object();
        static readonly Dictionary<string, int> busy = new Dictionary<string, int>();
        static readonly Queue<string> queue = new Queue<string>();
        static CancellationTokenSource cancel;
        static event Action<bool, string> Changed;

        public static bool Downloading { get { lock (gate) return busy.Count > 0; } }
        public bool IsForeground { get { return Visible && Native.GetForegroundWindow() == Handle; } }

        public TranslatorForm(Settings s, Theme t, bool docked)
        {
            S = s; T = t; this.docked = docked;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            Text = L.T("Перекладач") + " — Kraplia";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Back;
            ForeColor = T.Fg;
            Changed += OnChanged;
            if (docked)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
            }
            else
            {
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)(760 * dpi), (int)(400 * dpi));
            MinimumSize = new Size((int)(420 * dpi), (int)(320 * dpi));
            TopMost = S.TrTop;
            }
            note.Dock = DockStyle.Fill;
            note.TextAlign = ContentAlignment.MiddleCenter;
            note.Font = new Font("Segoe UI", 15 * dpi, GraphicsUnit.Pixel);
            note.Text = WebChat.Available ? "" : L.T("Для перекладача потрібен Microsoft Edge WebView2. Він є у Windows 11 і в оновленій Windows 10.");
            Controls.Add(note);
        }

        protected override bool ShowWithoutActivation { get { return docked; } }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; if (docked) cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        Color Back { get { return Opaque(docked ? Theme.Mix(T.Bg1, T.Bg2, 0.5f) : T.Bg1); } }

        /// Показує перекладач у прямокутнику екрана r — точно над вкладкою панелі.
        public void ShowAt(Rectangle r, int rad, Theme t)
        {
            if (t != T) { T = t; BackColor = Back; ForeColor = T.Fg; SendInit(); }
            bool shape = rad != radius || Size != r.Size || !Visible;
            if (Bounds != r) Bounds = r;
            if (!Visible) { HiddenAt = DateTime.MaxValue; Show(); SetShown(1); }
            if (shape) { radius = rad; SetWindowRgn(Handle, CreateRoundRectRgn(0, 0, Width + 1, Height + 1, rad * 2, rad * 2), true); }
        }

        public void HidePane()
        {
            if (!Visible) return;
            Hide();
            HiddenAt = DateTime.Now;
            SetShown(0);
        }

        void SetShown(int v) { if (ctl != null) try { ctl.put_IsVisible(v); } catch { } }

        public void FocusInput()
        {
            Native.SetForegroundWindow(Handle);
            if (ctl != null) try { ctl.MoveFocus(0); } catch { }
        }

        static Color Opaque(Color c) { return Color.FromArgb(255, c.R, c.G, c.B); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (docked) return;
            try
            {
                int dark = T.Light ? 0 : 1, cap = ColorTranslator.ToWin32(BackColor), txt = ColorTranslator.ToWin32(Opaque(T.Fg));
                DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                DwmSetWindowAttribute(Handle, 35, ref cap, 4);
                DwmSetWindowAttribute(Handle, 36, ref txt, 4);
            }
            catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!WebChat.Available) return;
            try
            {
                string page = TrFiles.Page();
                var made = new WvControllerCompleted((hr, c) =>
                {
                    if (IsDisposed) { if (c != null) c.Close(); return; }
                    if (hr < 0 || c == null) { Fail("controller 0x" + hr.ToString("X8")); return; }
                    ctl = c;
                    web = c.get_CoreWebView2();
                    try { var st = web.get_Settings(); st.put_IsStatusBarEnabled(0); st.put_AreDevToolsEnabled(0); } catch { }
                    var h = new WvMessage(OnMessage);
                    keepAlive.Add(h);
                    long token;
                    web.add_WebMessageReceived(h, out token);
                    c.put_IsVisible(Visible ? 1 : 0);
                    Fit();
                    web.Navigate(page);
                    note.Visible = false;
                });
                keepAlive.Add(made);
                var env = new WvEnvCompleted((hr, en) =>
                {
                    if (IsDisposed) return;
                    if (hr < 0 || en == null) { Fail("environment 0x" + hr.ToString("X8")); return; }
                    keepAlive.Add(en);
                    try { en.CreateCoreWebView2Controller(Handle, made); } catch (Exception ex) { Fail(ex.Message); }
                });
                keepAlive.Add(env);
                WebChat.CreateEnv(Path.Combine(TrFiles.Root, "web"), env);
            }
            catch (Exception ex) { Fail(ex.Message); }
        }

        void Fail(string why)
        {
            Log.Write("translator: " + why);
            note.Text = L.T("Не вдалося відкрити перекладач") + "\n" + why;
            note.Visible = true;
        }

        void Fit()
        {
            if (ctl == null || WindowState == FormWindowState.Minimized) return;
            try { ctl.put_Bounds(new WvRect { Right = ClientSize.Width, Bottom = ClientSize.Height }); } catch { }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); }
        protected override void OnMove(EventArgs e) { base.OnMove(e); if (ctl != null) try { ctl.NotifyParentWindowPositionChanged(); } catch { } }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (ctl != null) try { ctl.MoveFocus(0); } catch { } }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Changed -= OnChanged;
            if (ctl != null) try { ctl.Close(); } catch { }
            ctl = null; web = null;
            base.OnFormClosed(e);
        }

        // ───────────── розмова зі сторінкою ─────────────
        void OnMessage(string m)
        {
            int bar = m.IndexOf('|');
            string cmd = bar < 0 ? m : m.Substring(0, bar), arg = bar < 0 ? "" : m.Substring(bar + 1);
            try
            {
                switch (cmd)
                {
                    case "ready": SendInit(); break;
                    case "close": if (Quit != null) BeginInvoke(Quit); break;
                    case "move": if (Switch != null) BeginInvoke(Switch); break;
                    case "text": LastText = arg; break;
                    case "copy": Clipboard.SetText(arg); break;
                    case "paste": if (Clipboard.ContainsText()) Send("{\"type\":\"paste\",\"value\":" + Q(Clipboard.GetText()) + "}"); break;
                    case "pin": S.TrTop = TopMost = arg == "1"; S.Save(); break;
                    case "save":
                        var p = arg.Split(',');
                        if (p.Length == 2) { S.TrFrom = p[0]; S.TrTo = p[1]; S.Save(); }
                        break;
                    case "get": Get(arg); break;
                    case "cancel": lock (gate) { queue.Clear(); busy.Clear(); if (cancel != null) cancel.Cancel(); } Tell(false, null); break;
                    case "del": TrFiles.Delete(arg); State(true); break;
                    case "log": Log.Write("translator engine: " + arg); break;
                }
            }
            catch (Exception ex) { Log.Write("translator " + cmd + ": " + ex.Message); }
        }

        void Send(string json) { if (web != null) try { web.PostWebMessageAsJson(json); } catch (Exception ex) { Log.Write("translator send: " + ex.Message); } }

        static string Q(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < ' ' || c == '\u2028' || c == '\u2029' || char.IsSurrogate(c)) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            return b.Append('"').ToString();
        }

        static string Arr(IEnumerable<string> l)
        {
            var b = new List<string>();
            foreach (var s in l) b.Add(Q(s));
            return "[" + string.Join(",", b) + "]";
        }

        static string Css(Color c) { return Q("#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2")); }
        static string Installed() { return Arr(TrFiles.Langs.FindAll(TrFiles.Has)); }

        void SendInit()
        {
            var text = new Dictionary<string, string>
            {
                { "title", L.T("Переклад") }, { "hint", L.T("Введіть або вставте текст") }, { "auto", L.T("Визначити мову") },
                { "offline", L.T("Працює без інтернету") }, { "working", L.T("Перекладаю…") }, { "loading", L.T("Готую мову…") },
                { "failed", L.T("Не вдалося перекласти") }, { "copied", L.T("Скопійовано") }, { "mb", L.T("МБ") },
                { "need", L.T("Щоб перекладати без інтернету, один раз завантажте: {0}") }, { "getting", L.T("Завантажую: {0}") },
                { "get", L.T("Завантажити") }, { "cancel", L.T("Скасувати") }, { "del", L.T("Видалити") }, { "ready", L.T("Завантажено") },
                { "langs", L.T("Мови без інтернету") }, { "move", docked ? L.T("Відкрити окремим вікном") : L.T("Повернути на панель") }, { "swap", L.T("Поміняти мови місцями") }, { "pin", L.T("Поверх інших вікон") },
                { "paste", L.T("Вставити") }, { "clear", L.T("Очистити") }, { "copy", L.T("Копіювати") }, { "close", L.T("Закрити") },
                { "fromLabel", L.T("З якої мови") }, { "toLabel", L.T("Якою мовою") },
            };
            var b = new StringBuilder("{\"type\":\"init\",\"text\":{");
            bool first = true;
            foreach (var kv in text) { b.Append(first ? "" : ",").Append(Q(kv.Key)).Append(':').Append(Q(kv.Value)); first = false; }
            b.Append("},\"langs\":").Append(Arr(TrFiles.Langs)).Append(",\"sizes\":{");
            first = true;
            foreach (var l in TrFiles.Langs) { b.Append(first ? "" : ",").Append(Q(l)).Append(':').Append((long)TrFiles.Size(l)); first = false; }
            Color bg = Back, over = Opaque(T.Fg);
            b.Append("},\"installed\":").Append(Installed())
             .Append(",\"ui\":").Append(Q(L.Codes[L.Cur])).Append(",\"from\":").Append(Q(S.TrFrom))
             .Append(",\"to\":").Append(Q(S.TrTo.Length > 0 ? S.TrTo : L.Cur == 0 ? "uk" : "en"))
             .Append(",\"docked\":").Append(docked ? "true" : "false").Append(",\"value\":").Append(Q(LastText)).Append(",\"pinned\":").Append(S.TrTop ? "true" : "false").Append(",\"light\":").Append(T.Light ? "true" : "false")
             .Append(",\"colors\":{\"bg\":").Append(Css(bg)).Append(",\"fg\":").Append(Css(over))
             .Append(",\"sub\":").Append(Css(Theme.Mix(bg, over, 0.62f))).Append(",\"card\":").Append(Css(Theme.Mix(bg, over, T.Light ? 0.06f : 0.1f)))
             .Append(",\"line\":").Append(Css(Theme.Mix(bg, over, 0.22f))).Append(",\"accent\":").Append(Css(T.Accent))
             .Append(",\"on\":").Append(Q(Theme.IsLight(T.Accent) ? "#111114" : "#ffffff")).Append("}}");
            Send(b.ToString());
        }

        void State(bool changed)
        {
            var b = new StringBuilder();
            lock (gate) foreach (var kv in busy) b.Append(b.Length > 0 ? "," : "").Append(Q(kv.Key)).Append(':').Append(kv.Value);
            Send("{\"type\":\"state\",\"changed\":" + (changed ? "true" : "false") + ",\"installed\":" + Installed() + ",\"busy\":{" + b + "}}");
        }

        static void Tell(bool changed, string error) { var h = Changed; if (h != null) h(changed, error); }

        void OnChanged(bool changed, string error)
        {
            try
            {
                if (!IsHandleCreated || IsDisposed) return;
                BeginInvoke(new Action(() =>
                {
                    State(changed);
                    if (error != null) Send("{\"type\":\"error\",\"message\":" + Q(L.T("Не вдалося завантажити") + ": " + error) + "}");
                }));
            }
            catch { }
        }

        // ───────────── завантаження мов: по одній, у фоні ─────────────
        static void Get(string lang)
        {
            if (!TrFiles.Langs.Contains(lang)) return;
            lock (gate)
            {
                if (busy.ContainsKey(lang)) return;
                if (!TrFiles.Has("en") && lang != "en" && !busy.ContainsKey("en")) { busy["en"] = 0; queue.Enqueue("en"); }
                busy[lang] = 0;
                queue.Enqueue(lang);
                if (cancel == null)
                {
                    cancel = new CancellationTokenSource();
                    new Thread(Work) { IsBackground = true }.Start();
                }
            }
            Tell(false, null);
        }

        static void Work()
        {
            while (true)
            {
                string lang; CancellationToken ct;
                lock (gate)
                {
                    if (queue.Count == 0) { cancel = null; return; }
                    if (cancel.IsCancellationRequested) cancel = new CancellationTokenSource();
                    lang = queue.Dequeue(); ct = cancel.Token;
                }
                string err = null;
                int last = -1;
                try
                {
                    TrFiles.Download(lang, p =>
                    {
                        if (p == last) return;
                        last = p;
                        lock (gate) if (busy.ContainsKey(lang)) busy[lang] = p;
                        Tell(false, null);
                    }, ct);
                    Log.Write("translator: " + lang + " is ready");
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { err = ex.Message; Log.Write("translator download " + lang + ": " + ex.Message); }
                lock (gate) if (!ct.IsCancellationRequested) busy.Remove(lang);
                Tell(true, err);
            }
        }
    }

    partial class Island
    {
        TranslatorForm trPane, trWin;    // на вкладці й окремим вікном; одночасно живе лише одне
        bool pendingTrFocus;
        Image shotTr;                    // лише для знімків у README

        RectangleF TrRect { get { return new RectangleF(14, 50, EXP_W - 28, ExpH - 64); } }

        /// Гаряча клавіша, трей і пошук: вкладка перекладача або вже відкрите вікно.
        void OpenTranslator()
        {
            if (trWin != null) { ShowTranslatorWindow(); return; }
            OpenTab(TAB_TR);
            pendingTrFocus = true;
        }

        void ShowTranslatorWindow()
        {
            if (trPane != null) { trPane.Close(); trPane = null; }
            if (trWin == null)
            {
                trWin = new TranslatorForm(S, T, false);
                trWin.FormClosed += delegate { trWin = null; };
                trWin.Quit = () => { if (trWin != null) trWin.Close(); };
                trWin.Switch = DockTranslator;
                trWin.Show();
            }
            if (trWin.WindowState == FormWindowState.Minimized) trWin.WindowState = FormWindowState.Normal;
            if (expanded) Collapse();
            trWin.FocusInput();
        }

        void DockTranslator()
        {
            if (trWin != null) trWin.Close();
            OpenTranslator();
        }

        /// Перекладач лежить точно над своєю вкладкою, коли панель повністю розгорнута.
        void UpdateTranslator()
        {
            bool open = !shotMode && shownNow && expanded && tab == TAB_TR && !searchMode && trWin == null && WebChat.Available
                        && Math.Abs(cw - EXP_W) < 1 && Math.Abs(ch - ExpH) < 1;
            if (open)
            {
                RectangleF r = TrRect;
                if (trPane == null)
                {
                    trPane = new TranslatorForm(S, T, true);
                    trPane.Owner = this;
                    trPane.Quit = Collapse;
                    trPane.Switch = ShowTranslatorWindow;
                }
                trPane.ShowAt(new Rectangle((int)Math.Round(winX + (OX + r.X) * scale), (int)Math.Round(winY + (OY + r.Y) * scale),
                                            (int)Math.Round(r.Width * scale), (int)Math.Round(r.Height * scale)), (int)(14 * scale), T);
                if (pendingTrFocus) { pendingTrFocus = false; trPane.FocusInput(); }
            }
            else if (trPane != null)
            {
                trPane.HidePane();
                // довго не користуються — звільняємо пам'ять; текст лишається
                if (trPane.HiddenAt != DateTime.MaxValue && (DateTime.Now - trPane.HiddenAt).TotalMinutes > 5) { trPane.Close(); trPane = null; }
            }
        }

        void DrawTranslator(Graphics g)
        {
            var r = TrRect;
            if (shotTr != null) { g.DrawImage(shotTr, r); return; }
            if (!WebChat.Available)
                Txt(g, L.T("Для перекладача потрібен Microsoft Edge WebView2. Він є у Windows 11 і в оновленій Windows 10."), fXS, T.Sub, r, 1);
            else if (trWin != null)
            {
                Txt(g, L.T("Перекладач відкрито окремим вікном"), fB, T.Fg, new RectangleF(r.X, r.Y + 90, r.Width, 24), 1);
                Chip(g, new RectangleF(r.X + r.Width / 2 - 95, r.Y + 128, 190, 32), L.T("Повернути на панель"), "trdock", DockTranslator, true);
            }
            else Txt(g, L.T("Відкриваю перекладач…"), fS, T.Sub, new RectangleF(r.X, r.Y + 100, r.Width, 24), 1);
        }
    }
}
