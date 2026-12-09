using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────────────────────── Чат із ШІ за власним ключем API ─────────────────────────────
    // Запити йдуть просто з комп'ютера до сервісу ШІ. Ключ зберігається лише тут,
    // зашифрований для поточного облікового запису Windows (DPAPI).

    static class AiApi
    {
        public static readonly string[] Names = { "Claude", "Gemini", "ChatGPT", "DeepSeek", "Groq" };
        public static readonly string[] DefModels = { "claude-opus-5-5", "gemini-flash-latest", "gpt-5-mini", "deepseek-chat", "llama-3.3-70b-versatile" };
        public static readonly string[] KeyUrls = { "https://console.anthropic.com/settings/keys", "https://aistudio.google.com/apikey",
                                                    "https://platform.openai.com/api-keys", "https://platform.deepseek.com/api_keys", "https://console.groq.com/keys" };
        public static readonly bool[] Free = { false, true, false, false, true };
        static readonly string[] OpenAiBase = { null, null, "https://api.openai.com/v1", "https://api.deepseek.com", "https://api.groq.com/openai/v1" };

        public const string SystemPrompt =
            "You are a helpful assistant inside Kraplia, a small Dynamic Island-style app at the top of the user's Windows desktop. " +
            "Reply in the language the user writes in. Keep answers clear and fairly short unless the user asks for detail. " +
            "You may use simple Markdown: **bold**, `code`, fenced code blocks, headings and lists.";

        public static int Provider;
        static readonly string[] keys = new string[5], models = new string[5];
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Kraplia AI key");
        static bool loaded;
        public static bool NoFile;   // знімки для README: без справжніх ключів

        static string FilePath { get { return Path.Combine(Settings.Dir, "ai.ini"); } }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            if (NoFile) { Provider = 1; return; }
            try
            {
                if (!File.Exists(FilePath)) { Provider = 1; return; }
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    int n;
                    if (k == "provider") { if (int.TryParse(v, out n)) Provider = Math.Max(0, Math.Min(Names.Length - 1, n)); }
                    else if (k.StartsWith("key.") && int.TryParse(k.Substring(4), out n) && n >= 0 && n < keys.Length) keys[n] = Unprotect(v);
                    else if (k.StartsWith("model.") && int.TryParse(k.Substring(6), out n) && n >= 0 && n < models.Length) models[n] = v;
                }
            }
            catch (Exception e) { Log.Write("ai.ini: " + e.Message); }
        }

        public static void Save()
        {
            if (NoFile) return;
            try
            {
                var sb = new StringBuilder();
                sb.Append("provider=").Append(Provider).Append('\n');
                for (int i = 0; i < keys.Length; i++)
                {
                    if (!string.IsNullOrEmpty(keys[i])) sb.Append("key.").Append(i).Append('=').Append(Protect(keys[i])).Append('\n');
                    if (!string.IsNullOrEmpty(models[i])) sb.Append("model.").Append(i).Append('=').Append(models[i]).Append('\n');
                }
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) { Log.Write("ai.ini save: " + e.Message); }
        }

        public static string Key(int p) { return keys[p] ?? ""; }
        public static bool HasKey(int p) { return !string.IsNullOrEmpty(keys[p]); }
        public static string Model(int p) { return string.IsNullOrEmpty(models[p]) ? DefModels[p] : models[p]; }
        public static string ModelSetting(int p) { return models[p] ?? ""; }
        public static void Set(int p, string key, string model)
        {
            keys[p] = (key ?? "").Trim();
            models[p] = (model ?? "").Trim();
        }

        static string Protect(string s)
        {
            return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), Entropy, DataProtectionScope.CurrentUser));
        }

        static string Unprotect(string s)
        {
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), Entropy, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }

        static string Q(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        static bool ClaudeHasFallbacks(string m)
        {
            return m == "claude-opus-5-5" || m == "claude-opus-5" || m == "claude-fable-5-2" || m == "claude-fable-5-1" || m == "claude-sonnet-5-5";
        }

        static bool ClaudeHasEffort(string m)
        {
            return m.StartsWith("claude-opus-5") || m.StartsWith("claude-sonnet-5") || m.StartsWith("claude-fable-5") || m.StartsWith("claude-haiku-5")
                   || m.StartsWith("claude-opus-4-") || m.StartsWith("claude-mythos");
        }

        /// Будує запит до сервісу p. history: пари (це користувач?, текст).
        public static void Build(int p, string key, string model, List<KeyValuePair<bool, string>> history,
                                 out string url, out string body, List<KeyValuePair<string, string>> headers)
        {
            var sb = new StringBuilder();
            if (p == 0)
            {
                url = "https://api.anthropic.com/v1/messages";
                headers.Add(new KeyValuePair<string, string>("x-api-key", key));
                headers.Add(new KeyValuePair<string, string>("anthropic-version", "2026-10-21"));
                bool fb = ClaudeHasFallbacks(model);
                if (fb) headers.Add(new KeyValuePair<string, string>("anthropic-beta", "server-side-fallback-2026-07-01"));
                sb.Append("{\"model\":").Append(Q(model)).Append(",\"max_tokens\":64000,\"stream\":true,\"system\":").Append(Q(SystemPrompt));
                if (ClaudeHasEffort(model)) sb.Append(",\"output_config\":{\"effort\":\"medium\"}");
                if (fb) sb.Append(",\"fallbacks\":\"default\"");
                sb.Append(",\"messages\":[");
                for (int i = 0; i < history.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"role\":\"").Append(history[i].Key ? "user" : "assistant").Append("\",\"content\":").Append(Q(history[i].Value)).Append('}');
                }
                sb.Append("]}");
            }
            else if (p == 1)
            {
                url = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(model) + ":streamGenerateContent?alt=sse";
                headers.Add(new KeyValuePair<string, string>("x-goog-api-key", key));
                sb.Append("{\"systemInstruction\":{\"parts\":[{\"text\":").Append(Q(SystemPrompt)).Append("}]},\"contents\":[");
                for (int i = 0; i < history.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"role\":\"").Append(history[i].Key ? "user" : "model").Append("\",\"parts\":[{\"text\":").Append(Q(history[i].Value)).Append("}]}");
                }
                sb.Append("]}");
            }
            else
            {
                url = OpenAiBase[p] + "/chat/completions";
                headers.Add(new KeyValuePair<string, string>("Authorization", "Bearer " + key));
                sb.Append("{\"model\":").Append(Q(model)).Append(",\"stream\":true,\"messages\":[{\"role\":\"system\",\"content\":").Append(Q(SystemPrompt)).Append('}');
                foreach (var h in history)
                    sb.Append(",{\"role\":\"").Append(h.Key ? "user" : "assistant").Append("\",\"content\":").Append(Q(h.Value)).Append('}');
                sb.Append("]}");
            }
            body = sb.ToString();
        }

        /// Витягує шматок тексту з одного рядка data: потоку SSE. err — повідомлення про помилку чи відмову.
        public static string Piece(int p, object j, ref string err)
        {
            var e = Json.Get(j, "error", "message") as string;
            if (e != null) { err = e; return null; }
            if (p == 0)
            {
                string type = Json.Text(Json.Get(j, "type"));
                if (type == "content_block_delta" && Json.Text(Json.Get(j, "delta", "type")) == "text_delta") return Json.Text(Json.Get(j, "delta", "text"));
                if (type == "message_delta" && Json.Text(Json.Get(j, "delta", "stop_reason")) == "refusal") err = L.T("Claude не відповів на цей запит. Спробуйте сформулювати інакше.");
                return null;
            }
            if (p == 1)
            {
                var parts = Json.Get(j, "candidates", 0, "content", "parts") as List<object>;
                if (parts == null) return null;
                var sb = new StringBuilder();
                foreach (var part in parts)
                {
                    if (Json.Get(part, "thought") is bool && (bool)Json.Get(part, "thought")) continue;
                    sb.Append(Json.Text(Json.Get(part, "text")));
                }
                return sb.ToString();
            }
            return Json.Get(j, "choices", 0, "delta", "content") as string;
        }
    }

    /// Один запит у фоновому потоці з потоковою відповіддю.
    class AiRequest
    {
        volatile HttpWebRequest req;
        volatile bool cancelled;

        public void Cancel()
        {
            cancelled = true;
            var r = req;
            if (r != null) try { r.Abort(); } catch { }
        }

        public void Start(int p, List<KeyValuePair<bool, string>> history, Action<string> delta, Action<string> done)
        {
            string key = AiApi.Key(p), model = AiApi.Model(p);
            var t = new Thread(() => Run(p, key, model, history, delta, done));
            t.IsBackground = true;
            t.Start();
        }

        void Run(int p, string key, string model, List<KeyValuePair<bool, string>> history, Action<string> delta, Action<string> done)
        {
            string err = null;
            try
            {
                string url, body;
                var headers = new List<KeyValuePair<string, string>>();
                AiApi.Build(p, key, model, history, out url, out body, headers);
                var r = (HttpWebRequest)WebRequest.Create(url);
                r.Method = "POST";
                r.ContentType = "application/json";
                r.UserAgent = "Kraplia";
                r.Timeout = 60000;
                r.ReadWriteTimeout = 300000;
                foreach (var h in headers) r.Headers[h.Key] = h.Value;
                req = r;
                var bytes = Encoding.UTF8.GetBytes(body);
                r.ContentLength = bytes.Length;
                using (var s = r.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                using (var resp = r.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string line;
                    while (!cancelled && (line = sr.ReadLine()) != null)
                    {
                        if (!line.StartsWith("data:")) continue;
                        string data = line.Substring(5).Trim();
                        if (data == "[DONE]") break;
                        object j;
                        try { j = Json.Parse(data); } catch { continue; }
                        string piece = AiApi.Piece(p, j, ref err);
                        if (!string.IsNullOrEmpty(piece)) delta(piece);
                        if (err != null) break;
                    }
                }
            }
            catch (WebException we)
            {
                if (!cancelled) err = Describe(we);
            }
            catch (Exception e)
            {
                if (!cancelled) err = e.Message;
            }
            done(cancelled ? null : err);
        }

        static string Describe(WebException we)
        {
            var resp = we.Response as HttpWebResponse;
            if (resp == null)
            {
                if (we.Status == WebExceptionStatus.NameResolutionFailure || we.Status == WebExceptionStatus.ConnectFailure)
                    return L.T("Немає з'єднання з інтернетом");
                if (we.Status == WebExceptionStatus.Timeout) return L.T("Сервіс ШІ не відповідає. Спробуйте ще раз.");
                return we.Message;
            }
            string msg = null;
            try
            {
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string text = sr.ReadToEnd();
                    object j = Json.Parse(text.TrimStart().StartsWith("[") ? text.Trim().TrimStart('[').TrimEnd(']') : text);
                    msg = Json.Get(j, "error", "message") as string;
                }
            }
            catch { }
            int code = (int)resp.StatusCode;
            if (code == 401 || code == 403 || (code == 400 && msg != null && msg.IndexOf("API key", StringComparison.OrdinalIgnoreCase) >= 0)) return L.T("Ключ не підходить. Перевірте його в налаштуваннях чату.") + (msg != null ? "\n" + msg : "");
            if (code == 429) return L.T("Забагато запитів або скінчився ліміт. Спробуйте пізніше.") + (msg != null ? "\n" + msg : "");
            if (code == 404) return L.T("Модель не знайдено. Перевірте назву моделі в налаштуваннях чату.") + (msg != null ? "\n" + msg : "");
            return msg ?? (L.T("Помилка") + " " + code);
        }
    }

    /// Багаторядкове поле з підказкою, коли воно порожнє (EM_SETCUEBANNER працює лише для однорядкових).
    class CueBox : TextBox
    {
        public string Cue = "";
        public Color CueColor = Color.Gray;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && TextLength == 0 && Cue.Length > 0)
            {
                using (var g = Graphics.FromHwnd(Handle))
                    TextRenderer.DrawText(g, Cue, Font, new Point(1, 0), CueColor, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    /// Вікно чату поверх області чату на вкладці «ШІ». Його малюємо самі, а для введення є звичайне поле.
    class AiChatForm : Form
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);

        class Msg
        {
            public bool User, Error, Busy;
            public string Text = "";
            public float LaidW = -1, H;
            public int LaidLen = -1;
            public List<Run> Runs = new List<Run>();
            public List<RectangleF> Code = new List<RectangleF>();
            public RectangleF Bubble, CopyBtn;
        }

        class Run
        {
            public string Text;
            public float X, Y;
            public int Style; // 0 звичайний, 1 жирний, 2 код, 3 маркер списку
        }

        readonly List<Msg> msgs = new List<Msg>();
        AiRequest busy;
        readonly CueBox input = new CueBox();
        readonly TextBox keyBox = new TextBox(), modelBox = new TextBox();
        readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer();
        readonly List<KeyValuePair<RectangleF, Action>> zones = new List<KeyValuePair<RectangleF, Action>>();
        int hotZone = -1;
        bool settings;
        int setProv;
        float sc = 1, scroll, contentH;
        bool stick = true;
        int radius;
        int inputLines = 1;
        Msg copied; DateTime copiedAt;

        Color back, fg, sub, accent, card, field;
        bool light;
        Font fText, fBold, fCode, fSmall, fTitle, fGlyph, fGlyphS;
        readonly Bitmap measureBmp = new Bitmap(1, 1);
        readonly Graphics mg;
        static readonly StringFormat SF = MakeSF();

        static StringFormat MakeSF()
        {
            var f = (StringFormat)StringFormat.GenericTypographic.Clone();
            f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            return f;
        }

        public AiChatForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            mg = Graphics.FromImage(measureBmp);
            mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            AiApi.Load();

            foreach (var tb in new[] { input, keyBox, modelBox })
            {
                tb.BorderStyle = BorderStyle.None;
                Controls.Add(tb);
            }
            input.Multiline = true;
            input.WordWrap = true;
            input.AcceptsReturn = false;
            input.KeyDown += InputKeyDown;
            input.TextChanged += delegate { UpdateInputHeight(); Invalidate(); };
            input.MouseWheel += (s, e) => Wheel(e.Delta);
            keyBox.UseSystemPasswordChar = true;
            keyBox.Visible = modelBox.Visible = false;
            keyBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SaveSettings(); } };
            modelBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SaveSettings(); } };
            anim.Interval = 60;
            anim.Tick += delegate { Invalidate(); };
            if (!AiApi.HasKey(AiApi.Provider)) OpenSettings();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        public bool IsForeground { get { return Visible && Native.GetForegroundWindow() == Handle; } }
        public bool Busy { get { return busy != null; } }

        /// Показує чат у прямокутнику екрана r з кольорами теми t.
        public void ShowAt(Rectangle r, int rad, float scale, Theme t)
        {
            bool restyle = Restyle(scale, t);
            if (Bounds != r) Bounds = r;
            if (rad != radius || !Visible) { radius = rad; ApplyRegion(); }
            if (!Visible) { Show(); LayoutControls(); }
            if (restyle) { LayoutControls(); Invalidate(); }
        }

        bool Restyle(float scale, Theme t)
        {
            bool restyle = Math.Abs(scale - sc) > 0.001f || fText == null || t.Fg != fg || t.Accent != accent || t.Bg1 != back || t.Light != light;
            if (restyle)
            {
                sc = scale;
                light = t.Light;
                fg = t.Fg; accent = t.Accent; back = t.Bg1;
                Color bg = Theme.Mix(t.Bg1, t.Bg2, 0.5f);
                card = Over(bg, t.Card);
                BackColor = card;
                sub = t.Sub.A < 255 ? Over(card, t.Sub) : t.Sub;
                field = Theme.Mix(card, t.Fg, light ? 0.07f : 0.09f);
                foreach (var f in new[] { fText, fBold, fCode, fSmall, fTitle, fGlyph, fGlyphS }) if (f != null) f.Dispose();
                fText = new Font("Segoe UI", 14 * sc, GraphicsUnit.Pixel);
                fBold = new Font("Segoe UI Semibold", 14 * sc, GraphicsUnit.Pixel);
                fCode = new Font("Consolas", 13 * sc, GraphicsUnit.Pixel);
                fSmall = new Font("Segoe UI", 12 * sc, GraphicsUnit.Pixel);
                fTitle = new Font("Segoe UI Semibold", 19 * sc, GraphicsUnit.Pixel);
                fGlyph = new Font("Segoe MDL2 Assets", 15 * sc, GraphicsUnit.Pixel);
                fGlyphS = new Font("Segoe MDL2 Assets", 12 * sc, GraphicsUnit.Pixel);
                foreach (var tb in new[] { input, keyBox, modelBox })
                {
                    tb.Font = fText;
                    tb.BackColor = field;
                    tb.ForeColor = fg;
                }
                foreach (var m in msgs) m.LaidW = -1;
                UpdateInputHeight();
            }
            return restyle;
        }

        /// Картинка чату без показу вікна (для знімків у README).
        public Bitmap Snapshot(Size size, float scale, Theme t)
        {
            Restyle(scale, t);
            Size = size;
            CreateControl();
            LayoutControls();
            var b = new Bitmap(size.Width, size.Height);
            DrawToBitmap(b, new Rectangle(0, 0, size.Width, size.Height));
            return b;
        }

        public void HideChat() { if (Visible) Hide(); }

        public void NewChat()
        {
            if (busy != null) { busy.Cancel(); busy = null; }
            msgs.Clear();
            scroll = 0; stick = true;
            anim.Stop();
            if (settings) CloseSettings();
            Invalidate();
            FocusInput();
        }

        public void ToggleSettings() { if (settings) CloseSettings(); else OpenSettings(); }

        /// Відкриває налаштування одразу на сервісі p.
        public void OpenKey(int p)
        {
            if (!settings) OpenSettings();
            setProv = p;
            LoadProv();
            Invalidate();
        }

        public void FocusInput()
        {
            if (!Visible) return;
            Activate();
            if (settings) keyBox.Focus(); else input.Focus();
        }

        static Color Over(Color b, Color c)
        {
            float a = c.A / 255f;
            return Color.FromArgb(255, (int)(b.R + (c.R - b.R) * a), (int)(b.G + (c.G - b.G) * a), (int)(b.B + (c.B - b.B) * a));
        }

        static Color A(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        void ApplyRegion()
        {
            if (!IsHandleCreated) CreateHandle();
            SetWindowRgn(Handle, CreateRoundRectRgn(0, 0, Width + 1, Height + 1, radius * 2, radius * 2), true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) ApplyRegion();
            LayoutControls();
        }

        // ───────── розкладка ─────────
        float Pad { get { return 14 * sc; } }
        float InputH { get { return (22 + 20 * inputLines) * sc; } }
        RectangleF InputRect { get { return new RectangleF(Pad, Height - Pad - InputH, Width - 2 * Pad, InputH); } }
        RectangleF ListRect { get { return new RectangleF(0, 0, Width, settings ? Height : InputRect.Y - 6 * sc); } }

        void UpdateInputHeight()
        {
            int lines = 1;
            if (input.TextLength > 0 && input.IsHandleCreated) lines = input.GetLineFromCharIndex(input.TextLength) + 1;
            if (input.Text.EndsWith("\n")) lines++;
            lines = Math.Max(1, Math.Min(5, lines));
            if (lines != inputLines) { inputLines = lines; LayoutControls(); Invalidate(); }
        }

        void LayoutControls()
        {
            if (fText == null) return;
            var ir = InputRect;
            input.Visible = !settings;
            input.ScrollBars = inputLines >= 5 ? ScrollBars.Vertical : ScrollBars.None;
            input.Bounds = Rectangle.Round(new RectangleF(ir.X + 16 * sc, ir.Y + 11 * sc, ir.Width - 16 * sc - 48 * sc, ir.Height - 20 * sc));
            keyBox.Visible = modelBox.Visible = settings;
            if (settings)
            {
                var kr = KeyField; var mr = ModelField;
                keyBox.Bounds = Rectangle.Round(new RectangleF(kr.X + 12 * sc, kr.Y + 9 * sc, kr.Width - 24 * sc, kr.Height - 16 * sc));
                modelBox.Bounds = Rectangle.Round(new RectangleF(mr.X + 12 * sc, mr.Y + 9 * sc, mr.Width - 24 * sc, mr.Height - 16 * sc));
            }
        }

        // ───────── налаштування ключа ─────────
        float SetTop { get { return 16 * sc; } }
        RectangleF KeyField { get { return new RectangleF(Pad + 4 * sc, SetTop + 128 * sc, Width - 2 * Pad - 8 * sc - 150 * sc, 38 * sc); } }
        RectangleF ModelField { get { return new RectangleF(Pad + 4 * sc, SetTop + 204 * sc, Width - 2 * Pad - 8 * sc, 38 * sc); } }

        void OpenSettings()
        {
            settings = true;
            setProv = AiApi.Provider;
            LoadProv();
            LayoutControls();
            Invalidate();
            if (Visible) BeginInvoke(new Action(() => keyBox.Focus()));
        }

        void LoadProv()
        {
            keyBox.Text = AiApi.Key(setProv);
            modelBox.Text = AiApi.ModelSetting(setProv);
            SetCue(modelBox, AiApi.DefModels[setProv]);
            SetCue(keyBox, L.T("Вставте ключ сюди"));
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        static void SetCue(TextBox tb, string cue)
        {
            if (tb.IsHandleCreated) SendMessage(tb.Handle, 0x1501, (IntPtr)1, cue); // EM_SETCUEBANNER
            else tb.HandleCreated += (s, e) => SendMessage(tb.Handle, 0x1501, (IntPtr)1, cue);
        }

        void CloseSettings()
        {
            settings = false;
            LayoutControls();
            Invalidate();
            if (Visible) input.Focus();
        }

        void SaveSettings()
        {
            AiApi.Set(setProv, keyBox.Text, modelBox.Text);
            if (AiApi.HasKey(setProv)) AiApi.Provider = setProv;
            AiApi.Save();
            if (AiApi.HasKey(AiApi.Provider)) CloseSettings();
            else Invalidate();
        }

        // ───────── надсилання ─────────
        void InputKeyDown(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                Send();
            }
            else if (e.KeyCode == Keys.Enter && e.Shift)
            {
                e.SuppressKeyPress = true;
                int at = input.SelectionStart;
                input.SelectedText = "\r\n";
                input.SelectionStart = at + 2;
            }
            else if (e.KeyCode == Keys.A && e.Control) { e.SuppressKeyPress = true; input.SelectAll(); }
        }

        void Send()
        {
            if (busy != null) return;
            string text = input.Text.Trim();
            if (text.Length == 0) return;
            int p = AiApi.Provider;
            if (!AiApi.HasKey(p)) { OpenSettings(); return; }
            input.Clear();
            msgs.Add(new Msg { User = true, Text = text });
            var history = new List<KeyValuePair<bool, string>>();
            foreach (var m in msgs) if (!m.Error && m.Text.Length > 0) history.Add(new KeyValuePair<bool, string>(m.User, m.Text));
            var reply = new Msg { Busy = true };
            msgs.Add(reply);
            stick = true;
            var req = new AiRequest();
            busy = req;
            anim.Start();
            var pending = new StringBuilder();
            object lk = new object();
            bool posted = false;
            req.Start(p, history,
                piece =>
                {
                    lock (lk)
                    {
                        pending.Append(piece);
                        if (posted) return;
                        posted = true;
                    }
                    Post(() =>
                    {
                        string add;
                        lock (lk) { add = pending.ToString(); pending.Length = 0; posted = false; }
                        if (busy != req) return;
                        reply.Text += add;
                        Invalidate();
                    });
                },
                err => Post(() =>
                {
                    string rest;
                    lock (lk) { rest = pending.ToString(); pending.Length = 0; }
                    if (busy != req) return;
                    reply.Text += rest;
                    reply.Busy = false;
                    if (err != null)
                    {
                        if (reply.Text.Length > 0) msgs.Add(new Msg { Error = true, Text = err });
                        else { reply.Error = true; reply.Text = err; }
                    }
                    else if (reply.Text.Length == 0) { reply.Error = true; reply.Text = L.T("Порожня відповідь. Спробуйте ще раз."); }
                    busy = null;
                    anim.Stop();
                    Invalidate();
                }));
            Invalidate();
        }

        void Stop()
        {
            if (busy == null) return;
            busy.Cancel();
            busy = null;
            anim.Stop();
            foreach (var m in msgs) m.Busy = false;
            if (msgs.Count > 0 && !msgs[msgs.Count - 1].User && msgs[msgs.Count - 1].Text.Length == 0) msgs.RemoveAt(msgs.Count - 1);
            Invalidate();
        }

        void Post(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch { }
        }

        // ───────── миша ─────────
        void Wheel(int delta)
        {
            if (settings) return;
            scroll -= delta / 120f * 60 * sc;
            ClampScroll();
            stick = scroll >= MaxScroll - 2;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Wheel(e.Delta); }

        float MaxScroll { get { return Math.Max(0, contentH - ListRect.Height); } }
        void ClampScroll() { scroll = Math.Max(0, Math.Min(MaxScroll, scroll)); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = -1;
            for (int i = 0; i < zones.Count; i++) if (zones[i].Key.Contains(e.Location)) h = i;
            if (h != hotZone) { hotZone = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hotZone >= 0) { hotZone = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                for (int i = zones.Count - 1; i >= 0; i--)
                    if (zones[i].Key.Contains(e.Location)) { zones[i].Value(); Invalidate(); return; }
                if (!settings && InputRect.Contains(e.Location)) input.Focus();
            }
            else if (e.Button == MouseButtons.Right && !settings)
            {
                foreach (var m in msgs)
                {
                    var b = m.Bubble; b.Offset(0, -scroll);
                    if (!b.Contains(e.Location)) continue;
                    var mm = m;
                    var menu = new ContextMenu();
                    menu.MenuItems.Add(L.T("Скопіювати"), delegate { CopyMsg(mm); });
                    menu.MenuItems.Add(L.T("Нова розмова"), delegate { NewChat(); });
                    menu.Show(this, e.Location);
                    return;
                }
            }
        }

        void CopyMsg(Msg m)
        {
            try { Clipboard.SetText(m.Text); copied = m; copiedAt = DateTime.Now; } catch { }
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (busy != null) Stop();
                else if (settings && AiApi.HasKey(AiApi.Provider)) CloseSettings();
            }
        }

        // ───────── розкладка тексту з простим Markdown ─────────
        float W(string s, Font f) { return s.Length == 0 ? 0 : mg.MeasureString(s, f, PointF.Empty, SF).Width; }

        void LayoutMsg(Msg m, float maxW)
        {
            m.Runs.Clear(); m.Code.Clear();
            float lh = 20 * sc, y = 0, used = 0;
            bool inCode = false;
            var lines = m.Text.Replace("\r\n", "\n").Split('\n');
            float codeStart = 0;
            for (int li = 0; li < lines.Length; li++)
            {
                string line = lines[li];
                string t = line.TrimStart();
                if (t.StartsWith("```"))
                {
                    if (!inCode) { inCode = true; codeStart = y; y += 6 * sc; }
                    else { inCode = false; y += 6 * sc; m.Code.Add(new RectangleF(0, codeStart, maxW, y - codeStart)); y += 6 * sc; used = maxW; }
                    continue;
                }
                if (inCode)
                {
                    // рядки коду: перенос за символами
                    string rest = line.Replace("\t", "    ");
                    float avail = maxW - 20 * sc;
                    do
                    {
                        int n = rest.Length;
                        while (n > 1 && W(rest.Substring(0, n), fCode) > avail) n = Math.Max(1, n * 9 / 10);
                        m.Runs.Add(new Run { Text = rest.Substring(0, n), X = 10 * sc, Y = y, Style = 2 });
                        rest = rest.Substring(n);
                        y += 18 * sc;
                    } while (rest.Length > 0);
                    continue;
                }
                if (t.Length == 0) { if (li > 0 && li < lines.Length - 1) y += 8 * sc; continue; }

                float indent = 0;
                bool bold = false;
                if (t.StartsWith("#")) { t = t.TrimStart('#').Trim(); bold = true; }
                else if (t.StartsWith("- ") || t.StartsWith("* ") || t.StartsWith("• "))
                {
                    m.Runs.Add(new Run { Text = "•", X = 4 * sc, Y = y, Style = 3 });
                    t = t.Substring(2); indent = 18 * sc;
                }
                else
                {
                    int d = 0;
                    while (d < t.Length && d < 3 && char.IsDigit(t[d])) d++;
                    if (d > 0 && d + 1 < t.Length && (t[d] == '.' || t[d] == ')') && t[d + 1] == ' ')
                    {
                        m.Runs.Add(new Run { Text = t.Substring(0, d + 1), X = 0, Y = y, Style = 1 });
                        t = t.Substring(d + 2); indent = 22 * sc;
                    }
                }

                // вбудоване: **жирний**, `код`
                float x = indent;
                int style = bold ? 1 : 0;
                var word = new StringBuilder();
                Action<int> flush = st =>
                {
                    if (word.Length == 0) return;
                    string w = word.ToString();
                    word.Length = 0;
                    Font f = st == 2 ? fCode : st == 1 ? fBold : fText;
                    float ww = W(w, f);
                    if (x + W(w.TrimEnd(), f) > maxW && x > indent + 0.5f) { x = indent; y += lh; if (w.Trim().Length == 0) return; w = w.TrimStart(); ww = W(w, f); }
                    m.Runs.Add(new Run { Text = w, X = x, Y = y, Style = st });
                    x += ww;
                    used = Math.Max(used, x);
                };
                for (int i = 0; i < t.Length; i++)
                {
                    char c = t[i];
                    if (c == '*' && i + 1 < t.Length && t[i + 1] == '*' && style != 2) { flush(style); style = style == 1 ? (bold ? 1 : 0) : 1; if (bold) style = 1; i++; continue; }
                    if (c == '`') { flush(style); style = style == 2 ? (bold ? 1 : 0) : 2; continue; }
                    word.Append(c);
                    if (c == ' ') flush(style);
                }
                flush(style);
                y += lh;
            }
            if (inCode) m.Code.Add(new RectangleF(0, codeStart, maxW, y + 6 * sc - codeStart));
            m.H = Math.Max(lh, y);
            m.LaidW = maxW;
            m.LaidLen = m.Text.Length;
            m.Bubble = new RectangleF(0, 0, Math.Min(maxW, used), m.H);
        }

        // ───────── малювання ─────────
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(card);
            zones.Clear();
            if (fText == null) return;
            if (settings) { DrawSettings(g); return; }

            var lr = ListRect;
            if (msgs.Count == 0) DrawEmpty(g, lr);
            else DrawMessages(g, lr);

            // поле введення
            var ir = InputRect;
            using (var p = Round(ir, 18 * sc)) using (var b = new SolidBrush(field)) g.FillPath(b, p);
            string hint = AiApi.HasKey(AiApi.Provider) ? L.T("Напишіть повідомлення…") : L.T("Спершу додайте ключ ШІ");
            if (input.Cue != hint || input.CueColor != sub) { input.Cue = hint; input.CueColor = sub; input.Invalidate(); }
            var sendR = new RectangleF(ir.Right - 42 * sc, ir.Bottom - 40 * sc, 34 * sc, 34 * sc);
            bool canSend = busy != null || input.Text.Trim().Length > 0;
            using (var p = Round(sendR, 17 * sc)) using (var b = new SolidBrush(canSend ? accent : A(fg, 30))) g.FillPath(b, p);
            Glyph(g, busy != null ? "" : "", busy != null ? fGlyphS : fGlyph, canSend ? Color.White : sub, sendR);
            Zone(sendR, () => { if (busy != null) Stop(); else Send(); });
        }

        void DrawEmpty(Graphics g, RectangleF lr)
        {
            int p = AiApi.Provider;
            bool hasKey = AiApi.HasKey(p);
            float cx = lr.Width / 2, cy = lr.Height / 2 - (hasKey ? 30 : 60) * sc;
            var ic = new RectangleF(cx - 26 * sc, cy - 26 * sc, 52 * sc, 52 * sc);
            using (var path = Round(ic, 16 * sc)) using (var b = new SolidBrush(A(accent, 60))) g.FillPath(b, path);
            Star(g, cx, cy, 15 * sc, light ? accent : Color.White);
            Center(g, L.T("Спитайте що завгодно"), fTitle, fg, cy + 38 * sc);
            Center(g, AiApi.Names[p] + " · " + AiApi.Model(p), fSmall, sub, cy + 66 * sc);
            Center(g, L.T("пам'ятає всю розмову") + " · Shift+Enter — " + L.T("новий рядок"), fSmall, sub, cy + 84 * sc);
            if (!hasKey)
            {
                var r = new RectangleF(30 * sc, cy + 112 * sc, lr.Width - 60 * sc, 40 * sc);
                using (var b = new SolidBrush(fg))
                using (var f = new StringFormat { Alignment = StringAlignment.Center })
                    g.DrawString(L.T("Додайте ключ ШІ: для Gemini і Groq він безкоштовний. Ключ зберігається тільки на цьому комп'ютері."), fSmall, b, r, f);
                Button(g, new RectangleF(cx - 80 * sc, cy + 160 * sc, 160 * sc, 34 * sc), L.T("Додати ключ"), true, OpenSettings);
            }
        }

        void DrawMessages(Graphics g, RectangleF lr)
        {
            float maxW = lr.Width - 2 * Pad - 6 * sc;
            float y = 12 * sc;
            foreach (var m in msgs)
            {
                float w = m.User ? maxW * 0.8f - 24 * sc : maxW;
                if (m.Error) w = maxW - 28 * sc;
                if (m.LaidW != w || m.LaidLen != m.Text.Length) LayoutMsg(m, w);
                float bx;
                if (m.User)
                {
                    float bw = m.Bubble.Width + 24 * sc;
                    bx = lr.Width - Pad - bw;
                    m.Bubble = new RectangleF(bx, y, bw, m.H + 18 * sc);
                    y += m.H + 18 * sc + 12 * sc;
                }
                else
                {
                    bx = Pad;
                    float h = m.Busy && m.Text.Length == 0 ? 24 * sc : m.H;
                    m.Bubble = new RectangleF(bx, y, maxW, h);
                    y += h + (m.Busy || m.Error ? 14 : 34) * sc;
                }
            }
            contentH = y;
            if (stick) scroll = MaxScroll;
            ClampScroll();

            var st = g.Save();
            g.SetClip(lr);
            g.TranslateTransform(0, -scroll);
            foreach (var m in msgs)
            {
                var b = m.Bubble;
                if (b.Bottom < scroll - 40 * sc || b.Top > scroll + lr.Height + 40 * sc) continue;
                if (m.User)
                {
                    using (var p = Round(b, 16 * sc)) using (var br = new SolidBrush(A(accent, light ? 50 : 80))) g.FillPath(br, p);
                    DrawRuns(g, m, b.X + 12 * sc, b.Y + 8 * sc);
                }
                else if (m.Error)
                {
                    Color red = Color.FromArgb(255, 255, 99, 88);
                    using (var p = Round(new RectangleF(b.X, b.Y - 4 * sc, b.Width, b.Height + 8 * sc), 12 * sc)) using (var br = new SolidBrush(A(red, 30))) g.FillPath(br, p);
                    Glyph(g, "", fGlyphS, red, new RectangleF(b.X + 4 * sc, b.Y, 20 * sc, 20 * sc));
                    DrawRuns(g, m, b.X + 28 * sc, b.Y);
                }
                else
                {
                    DrawRuns(g, m, b.X, b.Y);
                    if (m.Busy)
                    {
                        double t = DateTime.Now.TimeOfDay.TotalSeconds;
                        float dy = m.Text.Length == 0 ? b.Y + 10 * sc : b.Bottom + 6 * sc;
                        for (int i = 0; i < 3; i++)
                        {
                            float a = (float)(0.35 + 0.65 * Math.Max(0, Math.Sin(t * 5 - i * 0.7)));
                            using (var br = new SolidBrush(A(fg, (int)(255 * a))))
                                g.FillEllipse(br, b.X + 4 * sc + i * 12 * sc, dy, 7 * sc, 7 * sc);
                        }
                    }
                    else if (!m.Busy)
                    {
                        var cr = new RectangleF(b.X - 4 * sc, b.Bottom + 4 * sc, 26 * sc, 24 * sc);
                        m.CopyBtn = cr;
                        bool done = copied == m && (DateTime.Now - copiedAt).TotalSeconds < 2;
                        var screen = cr; screen.Offset(0, -scroll);
                        bool hot = hotZone >= 0 && hotZone < zones.Count && zones[hotZone].Key == screen;
                        Glyph(g, done ? "" : "", fGlyphS, done ? accent : hot ? fg : sub, cr);
                        if (done) using (var br = new SolidBrush(sub)) g.DrawString(L.T("Скопійовано"), fSmall, br, cr.Right, cr.Y + 4 * sc, SF);
                        var mm = m;
                        Zone(screen, () => { CopyMsg(mm); var t = new System.Windows.Forms.Timer { Interval = 2100 }; t.Tick += delegate { t.Dispose(); Invalidate(); }; t.Start(); });
                    }
                }
            }
            g.Restore(st);

            // смуга прокрутки
            if (MaxScroll > 0)
            {
                float vh = lr.Height, th = Math.Max(30 * sc, vh * vh / contentH);
                float ty = (vh - th) * scroll / MaxScroll;
                using (var p = Round(new RectangleF(lr.Width - 6 * sc, ty + 2 * sc, 3 * sc, th - 4 * sc), 1.5f * sc)) using (var br = new SolidBrush(A(fg, 50))) g.FillPath(br, p);
            }
        }

        void DrawRuns(Graphics g, Msg m, float ox, float oy)
        {
            foreach (var c in m.Code)
                using (var p = Round(new RectangleF(ox + c.X, oy + c.Y, c.Width, c.Height), 10 * sc))
                using (var br = new SolidBrush(light ? Color.FromArgb(18, 0, 0, 0) : Color.FromArgb(70, 0, 0, 0))) g.FillPath(br, p);
            using (var bf = new SolidBrush(m.Error ? Color.FromArgb(255, 255, 120, 110) : fg))
            using (var bc = new SolidBrush(light ? Color.FromArgb(255, 170, 60, 40) : Color.FromArgb(255, 255, 190, 150)))
            using (var bs = new SolidBrush(sub))
                foreach (var r in m.Runs)
                {
                    Font f = r.Style == 2 ? fCode : r.Style == 1 ? fBold : fText;
                    float yy = oy + r.Y + (r.Style == 2 ? 1.5f * sc : 0);
                    if (r.Style == 2 && m.Code.Count == 0 || r.Style == 2 && !InCode(m, r))
                    {
                        float w = W(r.Text, f);
                        using (var p = Round(new RectangleF(ox + r.X - 2 * sc, oy + r.Y + 1 * sc, w + 4 * sc, 19 * sc), 5 * sc))
                        using (var br = new SolidBrush(A(fg, light ? 16 : 26))) g.FillPath(br, p);
                        g.DrawString(r.Text, f, bc, ox + r.X, yy, SF);
                    }
                    else g.DrawString(r.Text, f, r.Style == 3 ? bs : bf, ox + r.X, yy, SF);
                }
        }

        static bool InCode(Msg m, Run r)
        {
            foreach (var c in m.Code) if (r.Y >= c.Y && r.Y < c.Bottom) return true;
            return false;
        }

        void DrawSettings(Graphics g)
        {
            float x = Pad + 4 * sc, y = SetTop, w = Width - 2 * Pad - 8 * sc;
            using (var b = new SolidBrush(fg)) g.DrawString(L.T("Ключ для чату"), fTitle, b, x, y, SF);
            y += 34 * sc;
            // провайдери
            float cw = (w - 4 * 6 * sc) / 5;
            for (int i = 0; i < AiApi.Names.Length; i++)
            {
                int ii = i;
                var r = new RectangleF(x + i * (cw + 6 * sc), y, cw, 34 * sc);
                bool sel = i == setProv;
                bool hot = IsHot(r);
                using (var p = Round(r, 11 * sc))
                using (var br = new SolidBrush(sel ? A(accent, light ? 60 : 90) : hot ? A(fg, 30) : field)) g.FillPath(br, p);
                using (var b = new SolidBrush(fg))
                using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(AiApi.Names[i], sel ? fBold : fText, b, r, f);
                if (AiApi.HasKey(i))
                    using (var br = new SolidBrush(Color.FromArgb(255, 48, 209, 88))) g.FillEllipse(br, r.Right - 10 * sc, r.Y + 5 * sc, 6 * sc, 6 * sc);
                Zone(r, () => { if (setProv != ii) { setProv = ii; LoadProv(); } });
            }
            y += 44 * sc;
            string note = AiApi.Free[setProv] ? L.T("Безкоштовний ключ: достатньо увійти в акаунт на сайті.") : L.T("Платний сервіс: оплата за використання на сайті сервісу.");
            using (var b = new SolidBrush(AiApi.Free[setProv] ? Color.FromArgb(255, 48, 200, 90) : sub)) g.DrawString(note, fSmall, b, x, y, SF);
            y += 26 * sc;
            using (var b = new SolidBrush(sub)) g.DrawString(L.T("Ключ API"), fSmall, b, x, y, SF);

            var kr = KeyField;
            using (var p = Round(kr, 12 * sc)) using (var br = new SolidBrush(field)) g.FillPath(br, p);
            var gk = new RectangleF(kr.Right + 8 * sc, kr.Y, 142 * sc, kr.Height);
            Button(g, gk, L.T("Отримати ключ"), false, () => { try { System.Diagnostics.Process.Start(AiApi.KeyUrls[setProv]); } catch { } });

            using (var b = new SolidBrush(sub)) g.DrawString(L.T("Модель (можна не міняти)"), fSmall, b, x, ModelField.Y - 22 * sc, SF);
            var mr = ModelField;
            using (var p = Round(mr, 12 * sc)) using (var br = new SolidBrush(field)) g.FillPath(br, p);

            y = mr.Bottom + 18 * sc;
            float bw = 130 * sc;
            Button(g, new RectangleF(x, y, bw, 36 * sc), L.T("Зберегти"), true, SaveSettings);
            if (AiApi.HasKey(AiApi.Provider)) Button(g, new RectangleF(x + bw + 8 * sc, y, bw, 36 * sc), L.T("Скасувати"), false, CloseSettings);
            if (AiApi.HasKey(setProv))
                Button(g, new RectangleF(x + w - bw, y, bw, 36 * sc), L.T("Видалити ключ"), false, () =>
                {
                    AiApi.Set(setProv, "", modelBox.Text);
                    AiApi.Save();
                    LoadProv();
                });
            y += 52 * sc;
            using (var b = new SolidBrush(sub))
                g.DrawString(L.T("Ключ зберігається тільки на цьому комп'ютері, зашифрований для вашого облікового запису Windows. Повідомлення йдуть напряму до вибраного сервісу."),
                             fSmall, b, new RectangleF(x, y, w, 60 * sc));
        }

        bool IsHot(RectangleF r)
        {
            var p = PointToClient(Cursor.Position);
            return ClientRectangle.Contains(p) && r.Contains(p);
        }

        void Button(Graphics g, RectangleF r, string text, bool primary, Action a)
        {
            bool hot = IsHot(r);
            using (var p = Round(r, 12 * sc))
            using (var br = new SolidBrush(primary ? (hot ? Theme.Mix(accent, Color.White, 0.12f) : accent) : hot ? A(fg, 36) : field)) g.FillPath(br, p);
            using (var b = new SolidBrush(primary ? Color.White : fg))
            using (var f = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(text, fText, b, r, f);
            Zone(r, a);
        }

        void Zone(RectangleF r, Action a) { zones.Add(new KeyValuePair<RectangleF, Action>(r, a)); }

        void Center(Graphics g, string s, Font f, Color c, float y)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(s, f, b, new RectangleF(8 * sc, y, Width - 16 * sc, f.Height + 4), sf);
        }

        void Glyph(Graphics g, string s, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(s, f, b, r, sf);
        }

        static void Star(Graphics g, float cx, float cy, float r, Color c)
        {
            using (var p = new GraphicsPath())
            {
                float k = r * 0.28f;
                p.AddBezier(cx, cy - r, cx + k * 0.3f, cy - k, cx + k, cy - k * 0.3f, cx + r, cy);
                p.AddBezier(cx + r, cy, cx + k, cy + k * 0.3f, cx + k * 0.3f, cy + k, cx, cy + r);
                p.AddBezier(cx, cy + r, cx - k * 0.3f, cy + k, cx - k, cy + k * 0.3f, cx - r, cy);
                p.AddBezier(cx - r, cy, cx - k, cy - k * 0.3f, cx - k * 0.3f, cy - k, cx, cy - r);
                p.CloseFigure();
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
            }
        }

        static GraphicsPath Round(RectangleF r, float rad)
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

        // для знімків у README: показати розмову-приклад без мережі
        public void Demo(string q, string a)
        {
            if (settings) CloseSettings();
            msgs.Clear();
            msgs.Add(new Msg { User = true, Text = q });
            msgs.Add(new Msg { Text = a });
            stick = true;
            Invalidate();
        }

        public void ShowSettingsDemo() { OpenSettings(); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { if (busy != null) busy.Cancel(); anim.Dispose(); mg.Dispose(); measureBmp.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
