using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Kraplia
{
    /// Скільки часу яка програма була на екрані. Дані лише на цьому комп'ютері: screentime.txt.
    class ScreenTime
    {
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, uint flags, StringBuilder sb, ref uint size);

        // день (yyyyMMdd) → шлях до програми → секунди; ключ «*focus» — найдовша безперервна робота в одній програмі
        readonly Dictionary<string, Dictionary<string, double>> days = new Dictionary<string, Dictionary<string, double>>();
        DateTime last = DateTime.MinValue, saved = DateTime.Now;
        string curApp; double run;
        bool loaded, dirty;

        static string FilePath { get { return Path.Combine(Settings.Dir, "screentime.txt"); } }
        public static string Key(DateTime d) { return d.ToString("yyyyMMdd", CultureInfo.InvariantCulture); }

        void Load()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(FilePath)) return;
                string min = Key(DateTime.Now.AddDays(-30));
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    var p = line.Split('|');
                    double sec;
                    if (p.Length != 3 || string.CompareOrdinal(p[0], min) < 0 || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out sec)) continue;
                    Day(p[0])[p[1]] = sec;
                }
            }
            catch { }
        }

        Dictionary<string, double> Day(string key)
        {
            Dictionary<string, double> d;
            if (!days.TryGetValue(key, out d)) days[key] = d = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            return d;
        }

        public void Tick(DateTime now, bool watching)
        {
            Load();
            double dt = (now - last).TotalSeconds;
            last = now;
            if (dt <= 0 || dt > 6) return;   // сон, перерва
            var li = new LASTINPUTINFO(); li.cbSize = 8;
            bool idle = GetLastInputInfo(ref li) && unchecked((uint)Environment.TickCount - li.dwTime) > 120000;
            string app = idle && !watching ? null : Foreground();
            if (app == null) { curApp = null; run = 0; return; }
            var d = Day(Key(now));
            double v; d.TryGetValue(app, out v); d[app] = v + dt;
            if (app == curApp) run += dt; else { curApp = app; run = dt; }
            double f; d.TryGetValue("*focus", out f); if (run > f) d["*focus"] = run;
            dirty = true;
            if ((now - saved).TotalSeconds > 60) Save();
        }

        static string Foreground()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid == 0) return null;
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024); uint n = 1024;
                if (!QueryFullProcessImageName(h, 0, sb, ref n)) return null;
                string p = sb.ToString(), name = Path.GetFileName(p).ToLowerInvariant();
                return name == "lockapp.exe" || name == "logonui.exe" || name == "kraplia.exe" ? null : p;
            }
            finally { CloseHandle(h); }
        }

        public void Save()
        {
            saved = DateTime.Now;
            if (!dirty) return;
            try
            {
                var sb = new StringBuilder();
                foreach (var d in days) foreach (var a in d.Value)
                    sb.Append(d.Key).Append('|').Append(a.Key).Append('|').Append(a.Value.ToString("0", CultureInfo.InvariantCulture)).Append("\r\n");
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
                dirty = false;
            }
            catch { }
        }

        public double Total(DateTime day)
        {
            Load();
            Dictionary<string, double> d; double t = 0;
            if (days.TryGetValue(Key(day), out d)) foreach (var a in d) if (a.Key[0] != '*') t += a.Value;
            return t;
        }

        public double Focus(DateTime day)
        {
            Load();
            Dictionary<string, double> d; double v = 0;
            if (days.TryGetValue(Key(day), out d)) d.TryGetValue("*focus", out v);
            return v;
        }

        public List<KeyValuePair<string, double>> Apps(DateTime day)
        {
            Load();
            var l = new List<KeyValuePair<string, double>>();
            Dictionary<string, double> d;
            if (days.TryGetValue(Key(day), out d)) foreach (var a in d) if (a.Key[0] != '*' && a.Value >= 1) l.Add(a);
            l.Sort((a, b) => b.Value.CompareTo(a.Value));
            return l;
        }

        public void SetDemo(DateTime today, string[] apps, double[] secs, double[] week)
        {
            loaded = true; days.Clear();
            for (int i = 0; i < apps.Length; i++) Day(Key(today))[apps[i]] = secs[i];
            Day(Key(today))["*focus"] = 2700;
            for (int i = 0; i < week.Length; i++) Day(Key(today.AddDays(-i - 1)))["demo"] = week[i];
            dirty = false;
        }
    }

    /// Те, чого немає в SysInfo: відеокарта NVIDIA, пінг, диск. Працює у фоні, лише поки відкрито «Показники».
    class Sensors
    {
        public volatile string GpuName;
        public float GpuTemp = -1, GpuPower = -1, GpuFan = -1, VramUsed = -1, VramTotal = -1;
        public int Ping = -1, Loss;
        public float DiskRead = -1, DiskWrite = -1;
        int busy; bool noSmi; int sent, lost;
        PerformanceCounter dr, dw; bool noDisk;
        DateTime at = DateTime.MinValue;

        public void Update(bool full)
        {
            if ((DateTime.Now - at).TotalSeconds < (full ? 2 : 6) || Interlocked.Exchange(ref busy, 1) == 1) return;
            at = DateTime.Now;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { if (full) Smi(); DoPing(); if (full) Disk(); }
                catch { }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }

        static float Num(string s) { float v; return float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1; }

        void Smi()
        {
            string exe = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
            if (noSmi || !File.Exists(exe)) { noSmi = true; return; }
            var psi = new ProcessStartInfo(exe, "--query-gpu=name,temperature.gpu,power.draw,fan.speed,memory.used,memory.total --format=csv,noheader,nounits")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = Process.Start(psi))
            {
                string line = p.StandardOutput.ReadLine();
                if (!p.WaitForExit(3000)) p.Kill();
                var f = (line ?? "").Split(',');
                if (f.Length < 6) { noSmi = true; return; }
                GpuName = f[0].Replace("NVIDIA", "").Replace("GeForce", "").Trim();
                GpuTemp = Num(f[1]); GpuPower = Num(f[2]); GpuFan = Num(f[3]); VramUsed = Num(f[4]) / 1024f; VramTotal = Num(f[5]) / 1024f;
            }
        }

        void DoPing()
        {
            sent++;
            try
            {
                using (var p = new Ping())
                {
                    var r = p.Send("1.1.1.1", 1500);
                    if (r.Status == IPStatus.Success) Ping = (int)r.RoundtripTime; else { lost++; Ping = -1; }
                }
            }
            catch { lost++; Ping = -1; }
            Loss = lost * 100 / sent;
        }

        void Disk()
        {
            if (noDisk) return;
            try
            {
                if (dr == null)
                {
                    dr = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total", true);
                    dw = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total", true);
                }
                DiskRead = dr.NextValue(); DiskWrite = dw.NextValue();
            }
            catch { noDisk = true; }
        }
    }

    /// Яскравість монітора (DDC/CI). Не кожен монітор її підтримує.
    static class Brightness
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PHYSICAL_MONITOR { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string name; }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
        [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
        [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PHYSICAL_MONITOR[] a);
        [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] a);
        [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
        [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);

        public static float Value = -1;   // 0..1; −1 — невідомо
        static int busy, wanted = -1;

        static void With(Action<IntPtr> f)
        {
            IntPtr m = MonitorFromPoint(Point.Empty, 1);
            uint n;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) return;
            var a = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(m, n, a)) return;
            try { f(a[0].h); } finally { DestroyPhysicalMonitors(n, a); }
        }

        public static void Read()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { With(h => { uint lo, c, hi; if (GetMonitorBrightness(h, out lo, out c, out hi) && hi > lo) Value = (c - lo) / (float)(hi - lo); }); }
                catch { }
            });
        }

        public static void Set(float v)
        {
            Value = v; wanted = (int)(v * 100);
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int done = -1;
                    while (done != wanted)
                    {
                        done = wanted; int t = done;
                        With(h => { uint lo, c, hi; if (GetMonitorBrightness(h, out lo, out c, out hi)) SetMonitorBrightness(h, lo + (uint)((hi - lo) * t / 100)); });
                    }
                }
                catch { }
                finally { Interlocked.Exchange(ref busy, 0); }
            });
        }
    }

    /// Тест швидкості через сервери Cloudflare. Запускається лише кнопкою.
    class SpeedTest
    {
        public volatile bool Running;
        public string Stage, Error;
        public float Ping = -1, Down = -1, Up = -1, Live;
        public DateTime At = DateTime.MinValue;
        public readonly List<float> History = new List<float>();
        long bytes;

        public void Start()
        {
            if (Running) return;
            Running = true; Error = null; Ping = Down = Up = -1; Live = 0;
            var t = new Thread(Run); t.IsBackground = true; t.Start();
        }

        void Run()
        {
            try
            {
                ServicePointManager.DefaultConnectionLimit = Math.Max(16, ServicePointManager.DefaultConnectionLimit);
                Stage = L.T("Пінг");
                double sum = 0; int ok = 0;
                using (var p = new Ping()) for (int i = 0; i < 5; i++)
                    try { var r = p.Send("speed.cloudflare.com", 1500); if (r.Status == IPStatus.Success) { sum += r.RoundtripTime; ok++; } } catch { }
                Ping = ok > 0 ? (float)(sum / ok) : -1;
                Stage = L.T("Завантаження");
                Down = Measure(DownWorker);
                Stage = L.T("Вивантаження");
                Up = Measure(UpWorker);
                if (Down <= 0) Error = L.T("Немає з'єднання з інтернетом");
                else { At = DateTime.Now; lock (History) { History.Add(Down); if (History.Count > 10) History.RemoveAt(0); } }
            }
            catch (Exception e) { Error = e.Message; }
            finally { Live = 0; Stage = null; Running = false; }
        }

        float Measure(Action<Stopwatch> worker)
        {
            Interlocked.Exchange(ref bytes, 0);
            var sw = Stopwatch.StartNew();
            var th = new List<Thread>();
            for (int i = 0; i < 4; i++) { var t = new Thread(() => { try { worker(sw); } catch { } }); t.IsBackground = true; t.Start(); th.Add(t); }
            long b0 = 0; double t0 = 0;
            while (sw.Elapsed.TotalSeconds < 7)
            {
                Thread.Sleep(120);
                double s = sw.Elapsed.TotalSeconds; long b = Interlocked.Read(ref bytes);
                if (t0 == 0 && s > 1) { t0 = s; b0 = b; }   // перша секунда — розгін, її не рахуємо
                Live = (float)((b - b0) * 8 / 1e6 / Math.Max(0.2, s - t0));
                bool alive = false; foreach (var t in th) alive |= t.IsAlive;
                if (!alive) break;
            }
            double el = sw.Elapsed.TotalSeconds; long total = Interlocked.Read(ref bytes);
            foreach (var t in th) t.Join(1500);
            return el - t0 < 0.3 ? 0 : (float)((total - b0) * 8 / 1e6 / (el - t0));
        }

        static HttpWebRequest Req(string path)
        {
            var r = (HttpWebRequest)WebRequest.Create("https://speed.cloudflare.com/" + path);
            r.UserAgent = "Kraplia"; r.Timeout = 6000; r.ReadWriteTimeout = 6000; r.Proxy = null;
            return r;
        }

        void DownWorker(Stopwatch sw)
        {
            var buf = new byte[65536];
            while (sw.Elapsed.TotalSeconds < 7)
                using (var resp = Req("__down?bytes=25000000").GetResponse())
                using (var s = resp.GetResponseStream())
                {
                    int n;
                    while (sw.Elapsed.TotalSeconds < 7 && (n = s.Read(buf, 0, buf.Length)) > 0) Interlocked.Add(ref bytes, n);
                    if (sw.Elapsed.TotalSeconds >= 7) return;
                }
        }

        void UpWorker(Stopwatch sw)
        {
            var buf = new byte[32768];
            new Random().NextBytes(buf);
            while (sw.Elapsed.TotalSeconds < 7)
            {
                var r = Req("__up"); r.Method = "POST"; r.ContentType = "application/octet-stream"; r.AllowWriteStreamBuffering = false;
                const int size = 4 * 1024 * 1024;
                r.ContentLength = size;
                using (var s = r.GetRequestStream())
                    for (int left = size; left > 0; left -= buf.Length) { if (sw.Elapsed.TotalSeconds >= 7) { r.Abort(); return; } s.Write(buf, 0, buf.Length); Interlocked.Add(ref bytes, buf.Length); }
                using (r.GetResponse()) { }
            }
        }
    }

    /// Конвертер картинок. Оригінал не змінюється: новий файл лягає поруч.
    static class ImageConverter
    {
        public static readonly string[] Formats = { "JPG", "PNG", "BMP", "PDF", "ICO" };

        public static bool Supported(string path)
        {
            return Array.IndexOf(new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico" }, Path.GetExtension(path).ToLowerInvariant()) >= 0;
        }

        public static string Convert(string path, int format, int quality, int maxSide)
        {
            using (var src = Image.FromFile(path))
            {
                foreach (int id in src.PropertyIdList)
                    if (id == 0x112)
                    {
                        int o = src.GetPropertyItem(id).Value[0];   // фото з телефона: повертаємо, як показує телефон
                        if (o == 3) src.RotateFlip(RotateFlipType.Rotate180FlipNone);
                        else if (o == 6) src.RotateFlip(RotateFlipType.Rotate90FlipNone);
                        else if (o == 8) src.RotateFlip(RotateFlipType.Rotate270FlipNone);
                        break;
                    }
                if (format == 4) maxSide = maxSide > 0 ? Math.Min(256, maxSide) : 256;
                float k = maxSide > 0 ? Math.Min(1f, maxSide / (float)Math.Max(src.Width, src.Height)) : 1;
                int w = Math.Max(1, (int)Math.Round(src.Width * k)), h = Math.Max(1, (int)Math.Round(src.Height * k));
                bool opaque = format == 0 || format == 2 || format == 3;
                using (var bmp = new Bitmap(w, h, opaque ? PixelFormat.Format24bppRgb : PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        if (opaque) g.Clear(Color.White);
                        g.DrawImage(src, new Rectangle(0, 0, w, h));
                    }
                    string dst = Free(path, Formats[format].ToLowerInvariant());
                    if (format == 0) File.WriteAllBytes(dst, Jpeg(bmp, quality));
                    else if (format == 1) bmp.Save(dst, ImageFormat.Png);
                    else if (format == 2) bmp.Save(dst, ImageFormat.Bmp);
                    else if (format == 3) Pdf(dst, Jpeg(bmp, quality), w, h);
                    else Ico(dst, bmp);
                    return dst;
                }
            }
        }

        static string Free(string path, string ext)
        {
            string b = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path));
            string p = b + "." + ext;
            for (int i = 2; File.Exists(p); i++) p = b + " (" + i + ")." + ext;
            return p;
        }

        static byte[] Jpeg(Bitmap b, int quality)
        {
            ImageCodecInfo c = null;
            foreach (var e in ImageCodecInfo.GetImageEncoders()) if (e.FormatID == ImageFormat.Jpeg.Guid) c = e;
            using (var ms = new MemoryStream())
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
                b.Save(ms, c, ep);
                return ms.ToArray();
            }
        }

        static void Ico(string dst, Bitmap b)
        {
            byte[] png;
            using (var ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); png = ms.ToArray(); }
            using (var w = new BinaryWriter(File.Create(dst)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)1);
                w.Write((byte)(b.Width >= 256 ? 0 : b.Width)); w.Write((byte)(b.Height >= 256 ? 0 : b.Height));
                w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png.Length); w.Write(22); w.Write(png);
            }
        }

        static void Pdf(string dst, byte[] jpg, int w, int h)
        {
            float k = Math.Min(1f, 842f / Math.Max(w, h));
            string pw = (w * k).ToString("0.##", CultureInfo.InvariantCulture), ph = (h * k).ToString("0.##", CultureInfo.InvariantCulture);
            string draw = "q " + pw + " 0 0 " + ph + " 0 0 cm /I Do Q";
            using (var f = File.Create(dst))
            {
                var off = new List<long>();
                Action<string> put = s => { var b = Encoding.ASCII.GetBytes(s); f.Write(b, 0, b.Length); };
                put("%PDF-1.4\n");
                off.Add(f.Position); put("1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n");
                off.Add(f.Position); put("2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n");
                off.Add(f.Position); put("3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + pw + " " + ph + "]/Resources<</XObject<</I 4 0 R>>>>/Contents 5 0 R>>endobj\n");
                off.Add(f.Position); put("4 0 obj<</Type/XObject/Subtype/Image/Width " + w + "/Height " + h + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + jpg.Length + ">>stream\n");
                f.Write(jpg, 0, jpg.Length); put("\nendstream endobj\n");
                off.Add(f.Position); put("5 0 obj<</Length " + draw.Length + ">>stream\n" + draw + "\nendstream endobj\n");
                long x = f.Position;
                put("xref\n0 6\n0000000000 65535 f \n");
                foreach (long o in off) put(o.ToString("0000000000") + " 00000 n \n");
                put("trailer<</Size 6/Root 1 0 R>>\nstartxref\n" + x + "\n%%EOF");
            }
        }
    }

    /// Завдання, нагадування і відлік до дати. Рядок файлу: вид|зроблено|час|текст.
    class Todo
    {
        public char Kind;          // T завдання, R нагадування, C відлік
        public bool Done, Fired;
        public DateTime When = DateTime.MinValue;
        public string Text;

        /// «подзвонити 18:30», «завтра 9:00 лікар», «відпустка 01.07» — дата й час беруться з тексту.
        public static Todo Parse(string s, char kind, DateTime now)
        {
            var t = new Todo { Kind = kind };
            DateTime day = now.Date; bool hasDay = false, hasTime = false;
            var m = Regex.Match(s, @"(?<!\d)(\d{1,2})\.(\d{1,2})(?:\.(\d{4}))?(?!\d)");
            if (m.Success)
            {
                try
                {
                    int y = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : now.Year;
                    day = new DateTime(y, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value));
                    if (!m.Groups[3].Success && day < now.Date) day = day.AddYears(1);
                    hasDay = true; s = s.Remove(m.Index, m.Length);
                }
                catch { }
            }
            foreach (var w in new[] { "завтра", "tomorrow", L.T("завтра") })
            {
                int i = s.IndexOf(w, StringComparison.OrdinalIgnoreCase);
                if (i >= 0 && !hasDay) { day = now.Date.AddDays(1); hasDay = true; s = s.Remove(i, w.Length); }
            }
            m = Regex.Match(s, @"(?<!\d)([01]?\d|2[0-3]):([0-5]\d)(?!\d)");
            if (m.Success)
            {
                day = day.Date.AddHours(int.Parse(m.Groups[1].Value)).AddMinutes(int.Parse(m.Groups[2].Value));
                if (!hasDay && day <= now) day = day.AddDays(1);
                hasTime = true; s = s.Remove(m.Index, m.Length);
            }
            t.Text = Regex.Replace(s, @"\s+", " ").Replace("|", "/").Trim();
            if (hasDay || hasTime) t.When = day;
            return t;
        }

        public string Line() { return Kind + "|" + (Done ? 1 : 0) + (Fired ? 1 : 0) + "|" + When.Ticks + "|" + Text; }

        public static Todo FromLine(string s)
        {
            var p = s.Split(new[] { '|' }, 4);
            long ticks;
            if (p.Length != 4 || p[0].Length != 1 || p[1].Length != 2 || !long.TryParse(p[2], out ticks)) return null;
            return new Todo { Kind = p[0][0], Done = p[1][0] == '1', Fired = p[1][1] == '1', When = new DateTime(ticks), Text = p[3] };
        }
    }
}
