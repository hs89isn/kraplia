using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Kraplia
{
    // ───────────── WebView2 (рушій Edge, вбудований у Windows 10/11) без додаткових DLL ─────────────
    // Порядок методів у цих інтерфейсах має збігатися з WebView2.h; невикористані — лише заглушки місця.

    [StructLayout(LayoutKind.Sequential)]
    struct WvRect { public int Left, Top, Right, Bottom; }

    [ComImport, Guid("4e8a3389-c9d8-4bd2-b6b5-124fee6cc14d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvEnvCompleted { void Invoke(int hr, IWvEnvironment env); }

    [ComImport, Guid("6c4819f3-c9b7-4260-8127-c9f5bde7f68c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvControllerCompleted { void Invoke(int hr, IWvController controller); }

    [ComImport, Guid("b96d755e-0319-4e92-a296-23436f46a1fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvEnvironment { void CreateCoreWebView2Controller(IntPtr parent, IWvControllerCompleted handler); }

    [ComImport, Guid("4d00c0d1-9434-4eb6-8078-8697a560334f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvController
    {
        int get_IsVisible();
        void put_IsVisible(int v);
        WvRect get_Bounds();
        void put_Bounds(WvRect r);
        double get_ZoomFactor();
        void put_ZoomFactor(double z);
        void _addZoomChanged();
        void _removeZoomChanged();
        void _setBoundsAndZoom();
        void MoveFocus(int reason);
        void _addMoveFocusRequested();
        void _removeMoveFocusRequested();
        void _addGotFocus();
        void _removeGotFocus();
        void _addLostFocus();
        void _removeLostFocus();
        void _addAcceleratorKeyPressed();
        void _removeAcceleratorKeyPressed();
        IntPtr get_ParentWindow();
        void put_ParentWindow(IntPtr h);
        void NotifyParentWindowPositionChanged();
        void Close();
        IWvWebView get_CoreWebView2();
    }

    [ComImport, Guid("76eceacb-0462-4d94-ac83-423a6793775e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvWebView
    {
        IWvSettings get_Settings();
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Source();
        void Navigate([MarshalAs(UnmanagedType.LPWStr)] string uri);
        void _navigateToString();
        void _addNavigationStarting(); void _removeNavigationStarting();
        void _addContentLoading(); void _removeContentLoading();
        void _addSourceChanged(); void _removeSourceChanged();
        void _addHistoryChanged(); void _removeHistoryChanged();
        void _addNavigationCompleted(); void _removeNavigationCompleted();
        void _addFrameNavigationStarting(); void _removeFrameNavigationStarting();
        void _addFrameNavigationCompleted(); void _removeFrameNavigationCompleted();
        void _addScriptDialogOpening(); void _removeScriptDialogOpening();
        void _addPermissionRequested(); void _removePermissionRequested();
        void _addProcessFailed(); void _removeProcessFailed();
        void _addScriptOnDocumentCreated(); void _removeScriptOnDocumentCreated();
        void _executeScript();
        void _capturePreview();
        void Reload();
        void PostWebMessageAsJson([MarshalAs(UnmanagedType.LPWStr)] string json); void _postWebMessageAsString();
        void add_WebMessageReceived(IWvMessageHandler handler, out long token); void _removeWebMessageReceived();
        void _callDevToolsProtocolMethod();
        uint get_BrowserProcessId();
        int get_CanGoBack();
        int get_CanGoForward();
        void GoBack();
        void GoForward();
        void _getDevToolsProtocolEventReceiver();
        void Stop();
        void add_NewWindowRequested(IWvNewWindowHandler handler, out long token);
    }

    [ComImport, Guid("e562e4f0-d7fa-43ac-8d71-c05150499f00"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvSettings
    {
        int get_IsScriptEnabled(); void put_IsScriptEnabled(int v);
        int get_IsWebMessageEnabled(); void put_IsWebMessageEnabled(int v);
        int get_AreDefaultScriptDialogsEnabled(); void put_AreDefaultScriptDialogsEnabled(int v);
        int get_IsStatusBarEnabled(); void put_IsStatusBarEnabled(int v);
        int get_AreDevToolsEnabled(); void put_AreDevToolsEnabled(int v);
    }

    [ComImport, Guid("d4c185fe-c81c-4989-97af-2d3fa7ab5651"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvNewWindowHandler { void Invoke(IWvWebView sender, IWvNewWindowArgs args); }

    [ComImport, Guid("34acb11c-fc37-4418-9132-f9c21d1eafb9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWvNewWindowArgs
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string get_Uri();
        void put_NewWindow(IntPtr w);
        IntPtr get_NewWindow();
        void put_Handled(int v);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class WvEnvCompleted : IWvEnvCompleted
    {
        readonly Action<int, IWvEnvironment> done;
        public WvEnvCompleted(Action<int, IWvEnvironment> d) { done = d; }
        public void Invoke(int hr, IWvEnvironment env) { done(hr, env); }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class WvControllerCompleted : IWvControllerCompleted
    {
        readonly Action<int, IWvController> done;
        public WvControllerCompleted(Action<int, IWvController> d) { done = d; }
        public void Invoke(int hr, IWvController c) { done(hr, c); }
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    class WvNewWindow : IWvNewWindowHandler
    {
        public void Invoke(IWvWebView sender, IWvNewWindowArgs args)
        {
            // вікна входу (Google, Apple, Microsoft…) лишаються у WebView, щоб вхід зберігся;
            // звичайні посилання з відповідей відкриваються у вашому браузері
            string uri = null;
            try { uri = args.get_Uri(); } catch { }
            if (string.IsNullOrEmpty(uri) || WebChat.IsSignIn(uri)) return;
            try { args.put_Handled(1); } catch { }
            try { Process.Start(uri); } catch { }
        }
    }

    /// Чати Claude і Gemini прямо в острові: окреме вікно без рамки, що лежить точно над панеллю вкладки «ШІ».
    /// Вхід в акаунт — на самому сайті; профіль у %APPDATA%\Kraplia\chat, тож вхід зберігається.
    class WebChat : Form
    {
        public static readonly string[] Urls = { "https://claude.ai/new", "https://gemini.google.com/app" };

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateEnvInternal([MarshalAs(UnmanagedType.U1)] bool checkRunningInstance, int runtimeType,
                                       [MarshalAs(UnmanagedType.LPWStr)] string userDataFolder, IntPtr options, IWvEnvCompleted handler);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr h, string name);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);

        static string runtimeDll;
        static bool runtimeChecked;

        /// Шлях до рушія WebView2 (є в Windows 11 і в оновленій Windows 10) або null.
        public static string RuntimeDll
        {
            get
            {
                if (runtimeChecked) return runtimeDll;
                runtimeChecked = true;
                string arch = IntPtr.Size == 8 ? "x64" : "x86";
                var dirs = new List<string>();
                foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
                    foreach (var key in new[] { @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
                                                @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}" })
                    {
                        try
                        {
                            using (var k = root.OpenSubKey(key))
                            {
                                if (k == null) continue;
                                string pv = k.GetValue("pv") as string, loc = k.GetValue("location") as string;
                                if (!string.IsNullOrEmpty(pv) && !string.IsNullOrEmpty(loc)) dirs.Add(Path.Combine(loc, pv));
                            }
                        }
                        catch { }
                    }
                foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles"),
                                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
                {
                    if (string.IsNullOrEmpty(pf)) continue;
                    string app = Path.Combine(pf, @"Microsoft\EdgeWebView\Application");
                    if (!Directory.Exists(app)) continue;
                    var vers = new List<Version>();
                    foreach (var d in Directory.GetDirectories(app))
                    {
                        Version v;
                        if (Version.TryParse(Path.GetFileName(d), out v)) vers.Add(v);
                    }
                    vers.Sort(); vers.Reverse();
                    foreach (var v in vers) dirs.Add(Path.Combine(app, v.ToString()));
                }
                foreach (var d in dirs)
                {
                    string p = Path.Combine(d, @"EBWebView\" + arch + @"\EmbeddedBrowserWebView.dll");
                    if (File.Exists(p)) { runtimeDll = p; break; }
                }
                return runtimeDll;
            }
        }

        public static bool Available { get { return RuntimeDll != null; } }

        public static bool IsSignIn(string uri)
        {
            Uri u;
            if (!Uri.TryCreate(uri, UriKind.Absolute, out u)) return false;
            string h = u.Host.ToLowerInvariant();
            foreach (var s in new[] { "accounts.google.com", "claude.ai", "anthropic.com", "gemini.google.com", "appleid.apple.com", "login.microsoftonline.com", "login.live.com" })
                if (h == s || h.EndsWith("." + s)) return true;
            return false;
        }

        IWvEnvironment env;
        bool envStarting;
        readonly IWvController[] ctl = new IWvController[2];
        readonly bool[] starting = new bool[2];
        public readonly string[] Error = new string[2];
        readonly List<object> keepAlive = new List<object>();  // обробники COM, поки рушій їх викликає
        int cur = -1;
        int radius;

        public WebChat()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(28, 28, 30);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW; return cp; }
        }

        public bool IsForeground { get { return Visible && Native.GetForegroundWindow() == Handle; } }
        public bool IsReady(int k) { return ctl[k] != null; }
        public bool IsLoading(int k) { return starting[k] || (ctl[k] == null && Error[k] == null && envStarting); }

        /// Показує чат k у прямокутнику екрана r (заокруглення rad пікселів).
        public void ShowAt(Rectangle r, int k, int rad, Color back)
        {
            if (BackColor != back) BackColor = back;
            if (Bounds != r) Bounds = r;   // OnResize сам оновить регіон і розмір чату
            if (rad != radius || !Visible) { radius = rad; ApplyRegion(); }
            if (!Visible) { Show(); Fit(); }
            Ensure(k);
            if (cur != k)
            {
                cur = k;
                for (int i = 0; i < 2; i++) if (ctl[i] != null) try { ctl[i].put_IsVisible(i == k ? 1 : 0); } catch { }
                Fit();
            }
        }

        public void HideChat()
        {
            if (!Visible) return;
            Hide();
        }

        void ApplyRegion()
        {
            if (!IsHandleCreated) CreateHandle();
            IntPtr rgn = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, radius * 2, radius * 2);
            SetWindowRgn(Handle, rgn, true);  // регіон тепер належить вікну
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (IsHandleCreated) ApplyRegion(); Fit(); }
        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            for (int i = 0; i < 2; i++) if (ctl[i] != null) try { ctl[i].NotifyParentWindowPositionChanged(); } catch { }
        }

        void Fit()
        {
            var b = new WvRect { Left = 0, Top = 0, Right = ClientSize.Width, Bottom = ClientSize.Height };
            for (int i = 0; i < 2; i++) if (ctl[i] != null) try { ctl[i].put_Bounds(b); } catch { }
        }

        void Ensure(int k)
        {
            if (ctl[k] != null || starting[k] || Error[k] != null) return;
            if (env == null) { StartEnv(); return; }  // контролер створимо, щойно буде готове середовище
            starting[k] = true;
            int kk = k;
            var h = new WvControllerCompleted((hr, c) =>
            {
                starting[kk] = false;
                if (hr < 0 || c == null) { Error[kk] = "0x" + hr.ToString("X8"); Log.Write("WebView2 controller failed: " + Error[kk]); return; }
                ctl[kk] = c;
                try
                {
                    var wv = c.get_CoreWebView2();
                    try { var st = wv.get_Settings(); st.put_IsStatusBarEnabled(0); st.put_AreDevToolsEnabled(0); } catch { }
                    try { long tok; var nw = new WvNewWindow(); keepAlive.Add(nw); wv.add_NewWindowRequested(nw, out tok); } catch { }
                    c.put_IsVisible(cur == kk ? 1 : 0);
                    Fit();
                    wv.Navigate(Urls[kk]);
                }
                catch (Exception ex) { Log.Write("WebView2 setup failed: " + ex.Message); }
            });
            keepAlive.Add(h);
            try { env.CreateCoreWebView2Controller(Handle, h); }
            catch (Exception ex) { starting[k] = false; Error[k] = ex.Message; Log.Write("WebView2 controller error: " + ex.Message); }
        }

        /// Запускає рушій WebView2 зі своєю папкою профілю; результат приходить у h.
        public static void CreateEnv(string udf, IWvEnvCompleted h)
        {
            IntPtr lib = LoadLibraryExW(RuntimeDll, IntPtr.Zero, 0x8 /* LOAD_WITH_ALTERED_SEARCH_PATH */);
            if (lib == IntPtr.Zero) throw new Exception("LoadLibrary " + Marshal.GetLastWin32Error());
            IntPtr fn = GetProcAddress(lib, "CreateWebViewEnvironmentWithOptionsInternal");
            if (fn == IntPtr.Zero) throw new Exception("no entry point");
            var create = (CreateEnvInternal)Marshal.GetDelegateForFunctionPointer(fn, typeof(CreateEnvInternal));
            Directory.CreateDirectory(udf);
            int r = create(true, 0, udf, IntPtr.Zero, h);
            if (r < 0) throw new Exception("0x" + r.ToString("X8"));
        }

        void StartEnv()
        {
            if (envStarting || env != null) return;
            if (RuntimeDll == null) { Error[0] = Error[1] = "no runtime"; return; }
            envStarting = true;
            try
            {
                var h = new WvEnvCompleted((hr, e) =>
                {
                    envStarting = false;
                    if (hr < 0 || e == null) { Error[0] = Error[1] = "0x" + hr.ToString("X8"); Log.Write("WebView2 environment failed: " + Error[0]); return; }
                    env = e;
                    Log.Write("WebView2 ready");
                    if (cur >= 0) Ensure(cur);
                });
                keepAlive.Add(h);
                CreateEnv(Path.Combine(Settings.Dir, "chat"), h);
            }
            catch (Exception ex)
            {
                envStarting = false;
                Error[0] = Error[1] = ex.Message;
                Log.Write("WebView2 start failed: " + ex.Message);
            }
        }

        public void Reload(int k)
        {
            if (Error[k] != null) { Error[k] = null; if (env == null) { Error[1 - k] = null; StartEnv(); } else Ensure(k); return; }
            try { if (ctl[k] != null) ctl[k].get_CoreWebView2().Reload(); } catch { }
        }

        public void Back(int k)
        {
            try { if (ctl[k] != null) { var wv = ctl[k].get_CoreWebView2(); if (wv.get_CanGoBack() != 0) wv.GoBack(); } } catch { }
        }

        public void Home(int k)
        {
            try { if (ctl[k] != null) ctl[k].get_CoreWebView2().Navigate(Urls[k]); } catch { }
        }

        public void FocusChat()
        {
            if (cur < 0 || ctl[cur] == null) return;
            Native.SetForegroundWindow(Handle);
            try { ctl[cur].MoveFocus(0 /* PROGRAMMATIC */); } catch { }
        }
    }
}
