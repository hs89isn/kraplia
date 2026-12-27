using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Windows.Devices.Radios;
using Windows.Foundation;

namespace Kraplia
{
    // ───────────────────────────── Завантаження відеокарти (PDH, без прав адміністратора) ─────────────────────────────
    class GpuMeter
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string src, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr q, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr q);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr counter, uint fmt, ref uint size, out uint count, IntPtr buf);

        IntPtr query, counter;
        bool failed;
        public float Value = -1; // −1 = невідомо

        public void Update()
        {
            if (failed) return;
            try
            {
                if (query == IntPtr.Zero)
                {
                    if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0 ||
                        PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out counter) != 0)
                    { failed = true; return; }
                    PdhCollectQueryData(query);
                    return;
                }
                if (PdhCollectQueryData(query) != 0) return;
                uint size = 0, count;
                PdhGetFormattedCounterArray(counter, 0x200, ref size, out count, IntPtr.Zero);
                if (size == 0) { Value = 0; return; }
                IntPtr buf = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, 0x200, ref size, out count, buf) != 0) return;
                    // PDH_FMT_COUNTERVALUE_ITEM: 24 байти в обох розрядностях, double — на зсуві 16
                    double sum = 0;
                    for (int i = 0; i < count; i++)
                    {
                        long bitsV = Marshal.ReadInt64(buf, i * 24 + 16);
                        double v = BitConverter.Int64BitsToDouble(bitsV);
                        if (v > 0 && v < 1000) sum += v;
                    }
                    Value = (float)Math.Min(100, sum);
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { failed = true; }
        }
    }

    // ───────────────────────────── FPS в іграх (ETW, потрібні права адміністратора) ─────────────────────────────
    /// Рахує кадри, які програми передають на екран (DXGI Present і D3D9 Present), окремо для кожного процесу.
    class FpsMonitor
    {
        [StructLayout(LayoutKind.Sequential)]
        struct EVENT_TRACE_HEADER
        {
            public ushort Size; public byte HeaderType, MarkerFlags, Type, Level; public ushort Version;
            public uint ThreadId, ProcessId; public long TimeStamp; public Guid Guid; public uint KernelTime, UserTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct EVENT_TRACE
        {
            public EVENT_TRACE_HEADER Header; public uint InstanceId, ParentInstanceId; public Guid ParentGuid;
            public IntPtr MofData; public uint MofLength, ClientContext;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TRACE_LOGFILE_HEADER
        {
            public uint BufferSize, Version, ProviderVersion, NumberOfProcessors;
            public long EndTime;
            public uint TimerResolution, MaximumFileSize, LogFileMode, BuffersWritten;
            public Guid LogInstanceGuid;
            public IntPtr LoggerName, LogFileName;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 172)] public byte[] TimeZone;
            public long BootTime, PerfFreq, StartTime;
            public uint ReservedFlags, BuffersLost;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void EventRecordCallback(IntPtr record);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct EVENT_TRACE_LOGFILE
        {
            public string LogFileName, LoggerName;
            public long CurrentTime;
            public uint BuffersRead, ProcessTraceMode;
            public EVENT_TRACE CurrentEvent;
            public TRACE_LOGFILE_HEADER LogfileHeader;
            public IntPtr BufferCallback;
            public uint BufferSize, Filled, EventsLost;
            public EventRecordCallback EventCallback;
            public uint IsKernelTrace;
            public IntPtr Context;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTrace(out ulong handle, string name, IntPtr props);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTrace(ulong handle, string name, IntPtr props, uint code);
        [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong handle, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr param);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern ulong OpenTrace(ref EVENT_TRACE_LOGFILE log);
        [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
        [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong handle);

        const string Session = "Kraplia-FPS";
        static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        static readonly Guid D3D9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

        readonly Dictionary<int, int> frames = new Dictionary<int, int>();
        readonly Dictionary<int, float> fps = new Dictionary<int, float>();
        readonly object gate = new object();
        EventRecordCallback cb; // тримаємо посилання, щоб GC не зібрав делегат
        ulong session, trace;
        DateTime lastSample = DateTime.Now;
        public bool Running { get; private set; }
        public string Error;

        public static bool IsAdmin
        {
            get { try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { return false; } }
        }

        static int PropsSize { get { return IntPtr.Size == 8 ? 120 : 116; } }

        static IntPtr MakeProps()
        {
            int total = PropsSize + 1024;
            IntPtr p = Marshal.AllocHGlobal(total);
            for (int i = 0; i < total; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteInt32(p, 0, total);          // Wnode.BufferSize
            Marshal.WriteInt32(p, 40, 1);             // Wnode.ClientContext = QPC
            Marshal.WriteInt32(p, 44, 0x00020000);    // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);            // BufferSize, КБ
            Marshal.WriteInt32(p, 52, 4);             // MinimumBuffers
            Marshal.WriteInt32(p, 56, 16);            // MaximumBuffers
            Marshal.WriteInt32(p, 64, 0x100);         // EVENT_TRACE_REAL_TIME_MODE
            Marshal.WriteInt32(p, 68, 1);             // FlushTimer, с
            Marshal.WriteInt32(p, PropsSize - 4, PropsSize); // LoggerNameOffset
            return p;
        }

        public void Start()
        {
            if (Running) return;
            if (!IsAdmin) { Error = "admin"; return; }
            var t = new Thread(Run) { IsBackground = true, Name = "fps" };
            t.Start();
        }

        void Run()
        {
            IntPtr props = MakeProps();
            try
            {
                uint r = StartTrace(out session, Session, props);
                if (r == 183) // ERROR_ALREADY_EXISTS: лишилося з минулого запуску
                {
                    ControlTrace(0, Session, props, 1);
                    Marshal.FreeHGlobal(props); props = MakeProps();
                    r = StartTrace(out session, Session, props);
                }
                if (r != 0) { Error = "start " + r; Log.Write("FPS: StartTrace failed, code " + r); return; }
                var g1 = Dxgi; var g2 = D3D9;
                EnableTraceEx2(session, ref g1, 1, 4, 0, 0, 0, IntPtr.Zero);
                EnableTraceEx2(session, ref g2, 1, 4, 0, 0, 0, IntPtr.Zero);

                cb = OnEvent;
                var log = new EVENT_TRACE_LOGFILE();
                log.LoggerName = Session;
                log.ProcessTraceMode = 0x100 | 0x10000000; // REAL_TIME | EVENT_RECORD
                log.EventCallback = cb;
                log.LogfileHeader.TimeZone = new byte[172];
                trace = OpenTrace(ref log);
                if (trace == ulong.MaxValue || trace == 0xFFFFFFFFUL) { Error = "open"; Log.Write("FPS: OpenTrace failed"); Stop(); return; }
                Running = true;
                ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero); // блокує, доки сесію не зупинять
            }
            catch (Exception e) { Error = e.Message; Log.Write("FPS: " + e); }
            finally { Running = false; Marshal.FreeHGlobal(props); }
        }

        void OnEvent(IntPtr rec)
        {
            // EVENT_HEADER: ProcessId — зсув 12, ProviderId — 24, EventDescriptor.Id — 40
            int id = (ushort)Marshal.ReadInt16(rec, 40);
            int a = Marshal.ReadInt32(rec, 24);
            bool present = (a == unchecked((int)0xCA11C036) && id == 42) || (a == unchecked((int)0x783ACA0A) && id == 1);
            if (!present) return;
            int pid = Marshal.ReadInt32(rec, 12);
            lock (gate) { int n; frames.TryGetValue(pid, out n); frames[pid] = n + 1; }
        }

        /// Викликати раз на ~секунду: перераховує FPS.
        public void Sample()
        {
            var now = DateTime.Now;
            double dt = (now - lastSample).TotalSeconds;
            if (dt < 0.25) return;
            lastSample = now;
            lock (gate)
            {
                fps.Clear();
                foreach (var kv in frames) fps[kv.Key] = (float)(kv.Value / dt);
                frames.Clear();
            }
        }

        public float FpsOf(int pid)
        {
            lock (gate) { float f; return fps.TryGetValue(pid, out f) ? f : -1; }
        }

        public void Stop()
        {
            IntPtr props = MakeProps();
            try { ControlTrace(0, Session, props, 1); } catch { }
            Marshal.FreeHGlobal(props);
            if (trace != 0) { try { CloseTrace(trace); } catch { } trace = 0; }
        }
    }

    // ───────────────────────────── Хто зараз користується мікрофоном (дзвінки) ─────────────────────────────
    static class MicWatch
    {
        const string Root = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

        /// Назва програми, яка зараз пише з мікрофона, або null.
        public static string ActiveApp()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Root))
                {
                    if (k == null) return null;
                    foreach (var name in k.GetSubKeyNames())
                    {
                        if (name == "NonPackaged")
                        {
                            using (var np = k.OpenSubKey(name))
                                if (np != null)
                                    foreach (var sub in np.GetSubKeyNames())
                                        if (InUse(np, sub)) return Pretty(sub.Substring(sub.LastIndexOf('#') + 1));
                        }
                        else if (InUse(k, name)) return PrettyPackage(name);
                    }
                }
            }
            catch { }
            return null;
        }

        static bool InUse(RegistryKey parent, string name)
        {
            using (var s = parent.OpenSubKey(name))
            {
                if (s == null) return false;
                object stop = s.GetValue("LastUsedTimeStop"), start = s.GetValue("LastUsedTimeStart");
                return stop is long && (long)stop == 0 && start is long && (long)start > 0;
            }
        }

        static string Pretty(string exe)
        {
            if (exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = exe.Substring(0, exe.Length - 4);
            string l = exe.ToLowerInvariant();
            if (l == "telegram") return "Telegram";
            if (l == "discord") return "Discord";
            if (l == "zoom") return "Zoom";
            if (l.Contains("teams")) return "Teams";
            if (l == "chrome") return "Chrome";
            if (l == "msedge") return "Edge";
            if (l == "firefox") return "Firefox";
            if (l == "viber") return "Viber";
            if (l == "skype") return "Skype";
            if (l == "whatsapp") return "WhatsApp";
            return exe.Length > 0 ? char.ToUpper(exe[0]) + exe.Substring(1) : exe;
        }

        static string PrettyPackage(string pkg)
        {
            int us = pkg.IndexOf('_'); if (us > 0) pkg = pkg.Substring(0, us);
            int dot = pkg.LastIndexOf('.'); if (dot >= 0 && dot < pkg.Length - 1) pkg = pkg.Substring(dot + 1);
            if (pkg.ToLowerInvariant().Contains("whatsapp")) return "WhatsApp";
            if (pkg.ToLowerInvariant().Contains("skype")) return "Skype";
            return Pretty(pkg);
        }
    }

    // ───────────────────────────── Wi‑Fi, Bluetooth, темна тема ─────────────────────────────
    static class Toggles
    {
        static T W<T>(IAsyncOperation<T> op)
        {
            int guard = 0;
            while (op.Status == AsyncStatus.Started && guard++ < 600) Thread.Sleep(5);
            return op.Status == AsyncStatus.Completed ? op.GetResults() : default(T);
        }

        static Radio Find(RadioKind kind)
        {
            W(Radio.RequestAccessAsync());
            var list = W(Radio.GetRadiosAsync());
            if (list == null) return null;
            foreach (var r in list) if (r.Kind == kind) return r;
            return null;
        }

        /// −1 = радіо немає, 0 = вимкнено, 1 = увімкнено. Викликати не з UI-потоку.
        public static int RadioState(RadioKind kind)
        {
            try { var r = Find(kind); return r == null ? -1 : r.State == Windows.Devices.Radios.RadioState.On ? 1 : 0; }
            catch { return -1; }
        }

        public static bool SetRadio(RadioKind kind, bool on)
        {
            try
            {
                var r = Find(kind);
                if (r == null) return false;
                return W(r.SetStateAsync(on ? Windows.Devices.Radios.RadioState.On : Windows.Devices.Radios.RadioState.Off)) == RadioAccessStatus.Allowed;
            }
            catch { return false; }
        }

        const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static bool DarkMode
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(Personalize)) return k != null && Convert.ToInt32(k.GetValue("AppsUseLightTheme", 1)) == 0; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(Personalize))
                    {
                        k.SetValue("AppsUseLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
                        k.SetValue("SystemUsesLightTheme", value ? 0 : 1, RegistryValueKind.DWord);
                    }
                    UIntPtr res;
                    Native.SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, UIntPtr.Zero, "ImmersiveColorSet", 2, 200, out res);
                }
                catch { }
            }
        }
    }

    // ───────────────────────────── Значки програм (плеєр у пілюлі) ─────────────────────────────
    static class AppIcons
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(Native.SIZE size, int flags, out IntPtr phbm); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }

        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int size, out BITMAP bm);

        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();

        /// Лише з кешу (для малювання): null, якщо значок ще не завантажено.
        public static Image Cached(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return null;
            Image img;
            lock (cache) return cache.TryGetValue(aumid, out img) ? img : null;
        }

        /// Значок програми за її AppUserModelID (як його дає Windows для медіасесії). Може повернути null.
        public static Image For(string aumid)
        {
            if (string.IsNullOrEmpty(aumid)) return null;
            Image img;
            lock (cache) if (cache.TryGetValue(aumid, out img)) return img;
            img = Load("shell:AppsFolder\\" + aumid, 0) ?? FromProcess(aumid);
            lock (cache) cache[aumid] = img;
            return img;
        }

        static Image FromProcess(string aumid)
        {
            try
            {
                string name = Path.GetFileNameWithoutExtension(aumid);
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try { string f = Native.ProcessPath((uint)p.Id); if (f.Length > 0 && File.Exists(f)) return Load(f); }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
            return null;
        }

        public static Image Load(string path) { return Load(path, 0x4 /* ICONONLY */); }

        public static Image Load(string path, int flags)
        {
            IntPtr hbm = IntPtr.Zero;
            try
            {
                IShellItemImageFactory f;
                SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out f);
                int hr = f.GetImage(new Native.SIZE(48, 48), flags, out hbm);
                Marshal.ReleaseComObject(f);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                BITMAP bm;
                GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), out bm);
                if (bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) return null;
                var res = new Bitmap(bm.bmWidth, bm.bmHeight, PixelFormat.Format32bppPArgb);
                using (var src = new Bitmap(bm.bmWidth, bm.bmHeight, bm.bmWidthBytes, PixelFormat.Format32bppPArgb, bm.bmBits))
                using (var g = Graphics.FromImage(res))
                {
                    g.DrawImageUnscaled(src, 0, 0);
                }
                res.RotateFlip(RotateFlipType.RotateNoneFlipY); // DIB від оболонки йде знизу вгору
                return res;
            }
            catch { return null; }
            finally { if (hbm != IntPtr.Zero) Native.DeleteObject(hbm); }
        }
    }

    // ───────────────────────────── Пошук (Alt+Space): програми, таймер, калькулятор, інтернет ─────────────────────────────
    class SearchItem
    {
        public string Icon, Title, Sub;
        public Action Run;
    }

    static class AppIndex
    {
        static List<KeyValuePair<string, string>> apps; // назва → шлях до ярлика
        static bool loading;

        public static void Warm()
        {
            if (apps != null || loading) return;
            loading = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var list = new List<KeyValuePair<string, string>>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu) })
                {
                    try
                    {
                        foreach (var f in Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories))
                        {
                            string n = Path.GetFileNameWithoutExtension(f);
                            string l = n.ToLowerInvariant();
                            if (l.Contains("uninstall") || l.Contains("видалити") || l.Contains("удалить") || l.Contains("readme")) continue;
                            if (seen.Add(n)) list.Add(new KeyValuePair<string, string>(n, f));
                        }
                    }
                    catch { }
                }
                list.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.CurrentCultureIgnoreCase));
                apps = list;
                loading = false;
            });
        }

        public static List<KeyValuePair<string, string>> All() { return apps ?? new List<KeyValuePair<string, string>>(); }

        public static List<KeyValuePair<string, string>> Find(string q, int max)
        {
            var res = new List<KeyValuePair<string, string>>();
            var a = apps;
            if (a == null || q.Length == 0) return res;
            q = q.ToLowerInvariant();
            foreach (var kv in a) if (kv.Key.ToLowerInvariant().StartsWith(q)) { res.Add(kv); if (res.Count >= max) return res; }
            foreach (var kv in a)
            {
                string l = kv.Key.ToLowerInvariant();
                if (!l.StartsWith(q) && (l.Contains(" " + q) || (q.Length >= 3 && l.Contains(q)))) { res.Add(kv); if (res.Count >= max) return res; }
            }
            return res;
        }
    }

    /// Простий калькулятор: + − * / ^ % і дужки.
    static class Calc
    {
        public static bool TryEval(string s, out double v)
        {
            v = 0;
            s = s.Replace(" ", "").Replace(",", ".").Replace("×", "*").Replace("÷", "/").Replace("−", "-").TrimStart('=');
            if (s.Length < 3) return false;
            bool op = false, digit = false;
            foreach (char c in s)
            {
                if ("0123456789.".IndexOf(c) >= 0) digit = true;
                else if ("+-*/^%()".IndexOf(c) >= 0) { if (c != '(' && c != ')') op = true; }
                else return false;
            }
            if (!op || !digit) return false;
            try
            {
                int i = 0;
                v = Expr(s, ref i);
                return i == s.Length && !double.IsNaN(v) && !double.IsInfinity(v);
            }
            catch { return false; }
        }

        static double Expr(string s, ref int i)
        {
            double v = Term(s, ref i);
            while (i < s.Length && (s[i] == '+' || s[i] == '-')) { char o = s[i++]; double r = Term(s, ref i); v = o == '+' ? v + r : v - r; }
            return v;
        }

        static double Term(string s, ref int i)
        {
            double v = Pow(s, ref i);
            while (i < s.Length && (s[i] == '*' || s[i] == '/' || s[i] == '%'))
            {
                char o = s[i++]; double r = Pow(s, ref i);
                v = o == '*' ? v * r : o == '/' ? v / r : v % r;
            }
            return v;
        }

        static double Pow(string s, ref int i)
        {
            double b = Unary(s, ref i);
            if (i < s.Length && s[i] == '^') { i++; return Math.Pow(b, Pow(s, ref i)); }
            return b;
        }

        static double Unary(string s, ref int i)
        {
            if (s[i] == '-') { i++; return -Unary(s, ref i); }
            if (s[i] == '+') { i++; return Unary(s, ref i); }
            if (s[i] == '(') { i++; double v = Expr(s, ref i); if (i < s.Length && s[i] == ')') i++; return v; }
            int st = i;
            while (i < s.Length && ("0123456789.".IndexOf(s[i]) >= 0)) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
    }

    // ───────────────────────────── Сповіщення від інших програм (Claude Code) ─────────────────────────────
    static class Ipc
    {
        public const string WindowTitle = "Kraplia.Island";

        [StructLayout(LayoutKind.Sequential)]
        public struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, ref COPYDATASTRUCT l, int flags, int timeout, out IntPtr res);

        /// Надсилає сповіщення запущеному острову. Формат: «заголовок \x1F текст \x1F підпис \x1F вид».
        public static bool Send(string title, string text, string sub, string kind)
        {
            IntPtr h = FindWindow(null, WindowTitle);
            if (h == IntPtr.Zero) return false;
            string msg = (title ?? "") + "\x1F" + (text ?? "") + "\x1F" + (sub ?? "") + "\x1F" + (kind ?? "");
            IntPtr mem = Marshal.StringToHGlobalUni(msg);
            try
            {
                var cds = new COPYDATASTRUCT { dwData = (IntPtr)0x4B52, cbData = (msg.Length + 1) * 2, lpData = mem };
                IntPtr res;
                SendMessageTimeout(h, 0x004A, IntPtr.Zero, ref cds, 2, 2000, out res);
                return true;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

        /// Читає JSON від хука Claude Code зі stdin і пересилає острову.
        public static void FromClaudeHook()
        {
            string input = "";
            var t = new Thread(() =>
            {
                try { using (var r = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8)) input = r.ReadToEnd(); } catch { }
            }) { IsBackground = true };
            t.Start();
            t.Join(3000);
            string ev = "", message = "", cwd = "";
            try
            {
                var j = Json.Parse(input);
                ev = Json.Text(Json.Get(j, "hook_event_name"));
                message = Json.Text(Json.Get(j, "message"));
                cwd = Json.Text(Json.Get(j, "cwd"));
            }
            catch { }
            var s = Settings.Load();
            L.Set(s.Lang.Length > 0 ? s.Lang : L.SystemCode());
            if (ev == "Stop" || ev == "SubagentStop") message = L.T("Готово — Claude чекає на вас");
            else if (message.Length == 0) message = L.T("Claude потребує вашої уваги");
            string project = "";
            try { if (cwd.Length > 0) project = Path.GetFileName(cwd.TrimEnd('\\', '/')); } catch { }
            Send("Claude Code", message, project, ev == "Stop" || ev == "SubagentStop" ? "claude-done" : "claude");
        }

        /// Додає хуки Kraplia в ~/.claude/settings.json (Notification і Stop). Повертає true, якщо щось змінилось.
        public static bool InstallClaudeHooks(string exePath, out string error)
        {
            error = null;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
                string file = Path.Combine(dir, "settings.json");
                Dictionary<string, object> root = null;
                if (File.Exists(file))
                {
                    string text = File.ReadAllText(file, Encoding.UTF8);
                    if (text.Trim().Length > 0)
                    {
                        root = Json.Parse(text) as Dictionary<string, object>;
                        if (root == null) { error = "settings.json"; return false; }
                    }
                }
                if (root == null) root = new Dictionary<string, object>();
                string cmd = "\"" + exePath.Replace('\\', '/') + "\" --claude-hook";
                object ho; Dictionary<string, object> hooks;
                if (root.TryGetValue("hooks", out ho) && ho is Dictionary<string, object>) hooks = (Dictionary<string, object>)ho;
                else { hooks = new Dictionary<string, object>(); root["hooks"] = hooks; }
                bool changed = false;
                foreach (var ev in new[] { "Notification", "Stop" })
                {
                    object eo; List<object> arr;
                    if (hooks.TryGetValue(ev, out eo) && eo is List<object>) arr = (List<object>)eo;
                    else { arr = new List<object>(); hooks[ev] = arr; }
                    bool has = false;
                    foreach (var m in arr)
                    {
                        var inner = Json.Get(m, "hooks") as List<object>;
                        if (inner != null) foreach (var h in inner) if (Json.Text(Json.Get(h, "command")).Contains("--claude-hook")) has = true;
                    }
                    if (has) continue;
                    var hook = new Dictionary<string, object>(); hook["type"] = "command"; hook["command"] = cmd;
                    var matcher = new Dictionary<string, object>(); matcher["hooks"] = new List<object> { hook };
                    arr.Add(matcher);
                    changed = true;
                }
                if (!changed) return false;
                Directory.CreateDirectory(dir);
                if (File.Exists(file)) File.Copy(file, file + ".kraplia-backup", true);
                File.WriteAllText(file, JsonWriter.Write(root, 0) + "\n", new UTF8Encoding(false));
                return true;
            }
            catch (Exception e) { error = e.Message; return false; }
        }
    }

    static class JsonWriter
    {
        public static string Write(object o, int ind)
        {
            var sb = new StringBuilder();
            W(sb, o, ind);
            return sb.ToString();
        }

        static void Pad(StringBuilder sb, int n) { sb.Append('\n'); sb.Append(' ', n * 2); }

        static void W(StringBuilder sb, object o, int ind)
        {
            if (o == null) { sb.Append("null"); return; }
            if (o is bool) { sb.Append((bool)o ? "true" : "false"); return; }
            if (o is double)
            {
                double d = (double)o;
                sb.Append(d == Math.Floor(d) && Math.Abs(d) < 1e15 ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            var s = o as string;
            if (s != null) { Str(sb, s); return; }
            var d2 = o as Dictionary<string, object>;
            if (d2 != null)
            {
                if (d2.Count == 0) { sb.Append("{}"); return; }
                sb.Append('{');
                bool first = true;
                foreach (var kv in d2)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    Pad(sb, ind + 1); Str(sb, kv.Key); sb.Append(": "); W(sb, kv.Value, ind + 1);
                }
                Pad(sb, ind); sb.Append('}');
                return;
            }
            var l = o as List<object>;
            if (l != null)
            {
                if (l.Count == 0) { sb.Append("[]"); return; }
                sb.Append('[');
                for (int i = 0; i < l.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    Pad(sb, ind + 1); W(sb, l[i], ind + 1);
                }
                Pad(sb, ind); sb.Append(']');
                return;
            }
            Str(sb, o.ToString());
        }

        static void Str(StringBuilder sb, string s)
        {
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
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

    // ───────────────────────────── Журнал (%APPDATA%\Kraplia\kraplia.log) ─────────────────────────────
    /// Короткий журнал запусків, виходів і помилок, щоб було видно, чому програма закрилася.
    static class Log
    {
        static readonly object gate = new object();

        public static void Write(string s)
        {
            try
            {
                lock (gate)
                {
                    string f = Path.Combine(Settings.Dir, "kraplia.log");
                    var fi = new FileInfo(f);
                    if (fi.Exists && fi.Length > 200000)
                    {
                        if (File.Exists(f + ".old")) File.Delete(f + ".old");
                        File.Move(f, f + ".old");
                    }
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine);
                }
            }
            catch { }
        }
    }
}
