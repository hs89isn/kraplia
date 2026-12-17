using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Kraplia
{
    // ───────────────────────────── Музика (системний медіаплеєр Windows) ─────────────────────────────
    class MediaInfo
    {
        public bool HasSession, Playing;
        public string Title = "", Artist = "", App = "";
        public double PosSec, DurSec;
        public DateTime PosStampUtc;
        public Image Art;

        public double Position
        {
            get
            {
                double p = PosSec;
                if (Playing) p += (DateTime.UtcNow - PosStampUtc).TotalSeconds;
                if (DurSec > 0) p = Math.Max(0, Math.Min(DurSec, p));
                return p;
            }
        }
    }

    class MediaService
    {
        GlobalSystemMediaTransportControlsSessionManager mgr;
        GlobalSystemMediaTransportControlsSession cur;
        readonly AutoResetEvent poke = new AutoResetEvent(false);
        public volatile MediaInfo Info = new MediaInfo();
        public volatile bool Fast;
        public event Action<MediaInfo> TrackChanged;

        public void Start()
        {
            var t = new Thread(Loop);
            t.IsBackground = true;
            t.Name = "media";
            t.Start();
        }

        static T W<T>(IAsyncOperation<T> op)
        {
            int guard = 0;
            while (op.Status == AsyncStatus.Started && guard++ < 600) Thread.Sleep(5);
            return op.GetResults();
        }

        void Loop()
        {
            try { mgr = W(GlobalSystemMediaTransportControlsSessionManager.RequestAsync()); }
            catch { return; }
            string lastKey = null;
            Image art = null;
            while (true)
            {
                try
                {
                    var s = mgr.GetCurrentSession();
                    cur = s;
                    var mi = new MediaInfo();
                    if (s != null)
                    {
                        var p = W(s.TryGetMediaPropertiesAsync());
                        mi.HasSession = true;
                        mi.Title = p.Title ?? "";
                        mi.Artist = p.Artist ?? "";
                        mi.App = s.SourceAppUserModelId ?? "";
                        mi.Playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                        var tl = s.GetTimelineProperties();
                        mi.DurSec = (tl.EndTime - tl.StartTime).TotalSeconds;
                        mi.PosSec = tl.Position.TotalSeconds;
                        var stamp = tl.LastUpdatedTime.UtcDateTime;
                        mi.PosStampUtc = (stamp.Year < 2000 || stamp > DateTime.UtcNow) ? DateTime.UtcNow : stamp;
                        string key = mi.Title + "|" + mi.Artist;
                        if (key != lastKey)
                        {
                            lastKey = key;
                            art = null;
                            try { art = LoadArt(p.Thumbnail); } catch { }
                            mi.Art = art;
                            Info = mi;
                            var h = TrackChanged;
                            if (h != null && mi.Title.Length > 0) h(mi);
                        }
                        mi.Art = art;
                    }
                    else lastKey = null;
                    Info = mi;
                }
                catch { }
                poke.WaitOne(Fast ? 700 : 2000);
            }
        }

        static Image LoadArt(IRandomAccessStreamReference r)
        {
            if (r == null) return null;
            var st = W(r.OpenReadAsync());
            if (st.Size == 0 || st.Size > 20000000) return null;
            var dr = new DataReader(st);
            var op = dr.LoadAsync((uint)st.Size);
            int guard = 0;
            while (op.Status == AsyncStatus.Started && guard++ < 600) Thread.Sleep(5);
            var bytes = new byte[st.Size];
            dr.ReadBytes(bytes);
            using (var ms = new MemoryStream(bytes))
            using (var src = Image.FromStream(ms))
            {
                // зменшуємо обкладинку до 128px — менше пам'яті
                var bmp = new Bitmap(128, 128, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    int side = Math.Min(src.Width, src.Height);
                    var srcRect = new Rectangle((src.Width - side) / 2, (src.Height - side) / 2, side, side);
                    g.DrawImage(src, new Rectangle(0, 0, 128, 128), srcRect, GraphicsUnit.Pixel);
                }
                return bmp;
            }
        }

        void Run(Func<GlobalSystemMediaTransportControlsSession, object> a)
        {
            var s = cur;
            if (s == null) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { a(s); Thread.Sleep(150); poke.Set(); } catch { }
            });
        }

        public void Toggle() { Run(s => s.TryTogglePlayPauseAsync()); }
        public void Next() { Run(s => s.TrySkipNextAsync()); }
        public void Prev() { Run(s => s.TrySkipPreviousAsync()); }
        public void Seek(double sec) { Run(s => s.TryChangePlaybackPositionAsync((long)(sec * 10000000))); }
    }

    // ───────────────────────────── Текст пісні (lrclib.net, без ключів) ─────────────────────────────
    class LyricsService
    {
        class Data { public string Key; public List<double> T = new List<double>(); public List<string> L = new List<string>(); }
        volatile Data data;
        public string Status = "";

        public void Load(MediaInfo m)
        {
            string artist = m.Artist, title = m.Title;
            Clean(ref artist, ref title);
            string key = artist + "|" + title;
            var d0 = data;
            if (d0 != null && d0.Key == key) return;
            data = new Data { Key = key };
            Status = L.T("Шукаю текст…");
            double dur = m.DurSec;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string url = "https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(title) +
                                 (artist.Length > 0 ? "&artist_name=" + Uri.EscapeDataString(artist) : "");
                    var arr = Json.Parse(Json.Download(url)) as List<object>;
                    string best = null; double bestDiff = double.MaxValue;
                    if (arr != null)
                        foreach (var it in arr)
                        {
                            var synced = Json.Text(Json.Get(it, "syncedLyrics"));
                            if (synced.Length == 0) continue;
                            double diff = dur > 0 ? Math.Abs(Json.Num(Json.Get(it, "duration")) - dur) : 0;
                            if (diff < bestDiff) { bestDiff = diff; best = synced; }
                        }
                    var d = new Data { Key = key };
                    if (best != null)
                    {
                        var rx = new Regex(@"\[(\d+):(\d+(?:\.\d+)?)\]");
                        foreach (var raw in best.Split('\n'))
                        {
                            var ms = rx.Matches(raw);
                            if (ms.Count == 0) continue;
                            string text = rx.Replace(raw, "").Trim();
                            foreach (Match mm in ms)
                            {
                                d.T.Add(int.Parse(mm.Groups[1].Value) * 60 + double.Parse(mm.Groups[2].Value, CultureInfo.InvariantCulture));
                                d.L.Add(text);
                            }
                        }
                        // сортуємо за часом
                        var idx = new List<int>();
                        for (int i = 0; i < d.T.Count; i++) idx.Add(i);
                        idx.Sort((a, b) => d.T[a].CompareTo(d.T[b]));
                        var t2 = new List<double>(); var l2 = new List<string>();
                        foreach (var i in idx) { t2.Add(d.T[i]); l2.Add(d.L[i]); }
                        d.T = t2; d.L = l2;
                    }
                    var cd = data;
                    if (cd != null && cd.Key == key) { data = d; Status = ""; }
                }
                catch { Status = ""; }
            });
        }

        static void Clean(ref string artist, ref string title)
        {
            title = Regex.Replace(title, @"\s*[\(\[][^\)\]]*(official|video|audio|lyric|mv|clip|hd|4k|кліп|відео)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase).Trim();
            int dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0 && (artist.Length == 0 || artist.EndsWith("Topic") || artist.EndsWith("VEVO") || title.Substring(0, dash).Trim().Length > 0 && title.IndexOf(artist, StringComparison.OrdinalIgnoreCase) == 0))
            {
                artist = title.Substring(0, dash).Trim();
                title = title.Substring(dash + 3).Trim();
            }
            artist = Regex.Replace(artist, @"\s*-\s*Topic$", "");
        }

        /// Повертає поточний рядок (або null).
        public string LineAt(double pos)
        {
            var d = data;
            if (d == null || d.T.Count == 0) return null;
            int lo = 0, hi = d.T.Count - 1, ans = -1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (d.T[mid] <= pos + 0.25) { ans = mid; lo = mid + 1; } else hi = mid - 1;
            }
            if (ans < 0) return null;
            return d.L[ans].Length == 0 ? "♪" : d.L[ans];
        }

        public string NextLine(double pos)
        {
            var d = data;
            if (d == null) return null;
            for (int i = 0; i < d.T.Count; i++) if (d.T[i] > pos + 0.25) return d.L[i];
            return null;
        }

        public bool Has { get { var d = data; return d != null && d.T.Count > 0; } }

        public void SetDemo(double[] t, string[] l)
        {
            var d = new Data { Key = "demo" };
            d.T.AddRange(t); d.L.AddRange(l);
            data = d; Status = "";
        }

        public int Count { get { var d = data; return d == null ? 0 : d.T.Count; } }

        public string Line(int i) { var d = data; return d != null && i >= 0 && i < d.L.Count ? d.L[i] : ""; }

        /// Індекс поточного рядка (0, якщо пісня ще не дійшла до першого).
        public int IndexAt(double pos)
        {
            var d = data;
            if (d == null) return 0;
            int ans = 0;
            for (int i = 0; i < d.T.Count; i++) { if (d.T[i] <= pos + 0.25) ans = i; else break; }
            return ans;
        }
    }

    // ───────────────────────────── Погода (open-meteo.com, без ключів) ─────────────────────────────
    class Hour { public string Time; public int Code; public double Temp; public bool Day; }
    class Day { public string Name; public int Code; public double Max, Min; }

    class WeatherData
    {
        public string City;
        public double Temp, Feels, Wind, WindDir, Humidity, Pressure;
        public int Code; public bool IsDay = true;
        public string Sunrise = "", Sunset = "";
        public List<Hour> Hours = new List<Hour>();
        public List<Day> Days = new List<Day>();
    }

    class WeatherService
    {
        public volatile WeatherData Data;
        public volatile string Error;
        public DateTime LastFetch = DateTime.MinValue;
        volatile bool busy;
        static readonly CultureInfo Uk = new CultureInfo("uk-UA");

        public void Refresh(Settings s)
        {
            if (busy) return;
            busy = true;
            LastFetch = DateTime.Now;
            double lat = s.Lat, lon = s.Lon; string city = s.City;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Data = Fetch(lat, lon, city); Error = null; }
                catch { Error = L.T("Немає з'єднання"); LastFetch = DateTime.Now.AddMinutes(-17); }
                busy = false;
            });
        }

        /// Пошук міста за назвою. Повертає true і оновлює налаштування.
        public static bool Geocode(string name, Settings s)
        {
            var j = Json.Parse(Json.Download("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + L.Code + "&name=" + Uri.EscapeDataString(name)));
            var r = Json.Get(j, "results", 0);
            if (r == null) return false;
            s.Lat = Json.Num(Json.Get(r, "latitude"));
            s.Lon = Json.Num(Json.Get(r, "longitude"));
            s.City = Json.Text(Json.Get(r, "name"));
            return true;
        }

        static WeatherData Fetch(double lat, double lon, string city)
        {
            var ci = CultureInfo.InvariantCulture;
            string url = "https://api.open-meteo.com/v1/forecast?latitude=" + lat.ToString(ci) + "&longitude=" + lon.ToString(ci) +
                "&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m,wind_direction_10m,surface_pressure,is_day" +
                "&hourly=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset" +
                "&timezone=auto&forecast_days=4&wind_speed_unit=ms";
            var j = Json.Parse(Json.Download(url));
            var w = new WeatherData { City = city };
            w.Temp = Json.Num(Json.Get(j, "current", "temperature_2m"));
            w.Feels = Json.Num(Json.Get(j, "current", "apparent_temperature"));
            w.Humidity = Json.Num(Json.Get(j, "current", "relative_humidity_2m"));
            w.Code = (int)Json.Num(Json.Get(j, "current", "weather_code"));
            w.Wind = Json.Num(Json.Get(j, "current", "wind_speed_10m"));
            w.WindDir = Json.Num(Json.Get(j, "current", "wind_direction_10m"));
            w.Pressure = Json.Num(Json.Get(j, "current", "surface_pressure")) * 0.750062;
            w.IsDay = Json.Num(Json.Get(j, "current", "is_day"), 1) > 0;
            string now = Json.Text(Json.Get(j, "current", "time"));
            if (now.Length >= 13) now = now.Substring(0, 13) + ":00";
            var ht = Json.Get(j, "hourly", "time") as List<object>;
            if (ht != null)
            {
                int start = 0;
                for (int i = 0; i < ht.Count; i++) if (string.CompareOrdinal((string)ht[i], now) >= 0) { start = i; break; }
                for (int i = start; i < Math.Min(ht.Count, start + 6); i++)
                {
                    string t = (string)ht[i];
                    w.Hours.Add(new Hour
                    {
                        Time = i == start ? L.T("Зараз") : t.Substring(11, 5),
                        Temp = Json.Num(Json.Get(j, "hourly", "temperature_2m", i)),
                        Code = (int)Json.Num(Json.Get(j, "hourly", "weather_code", i)),
                        Day = Json.Num(Json.Get(j, "hourly", "is_day", i), 1) > 0
                    });
                }
            }
            var dt = Json.Get(j, "daily", "time") as List<object>;
            if (dt != null)
            {
                for (int i = 0; i < dt.Count; i++)
                {
                    DateTime d;
                    DateTime.TryParseExact((string)dt[i], "yyyy-MM-dd", ci, DateTimeStyles.None, out d);
                    w.Days.Add(new Day
                    {
                        Name = i == 0 ? L.T("Сьогодні") : i == 1 ? L.T("Завтра") : Cap(d.ToString("dddd", L.Culture)),
                        Code = (int)Json.Num(Json.Get(j, "daily", "weather_code", i)),
                        Max = Json.Num(Json.Get(j, "daily", "temperature_2m_max", i)),
                        Min = Json.Num(Json.Get(j, "daily", "temperature_2m_min", i))
                    });
                }
                string sr = Json.Text(Json.Get(j, "daily", "sunrise", 0)), ss = Json.Text(Json.Get(j, "daily", "sunset", 0));
                if (sr.Length >= 16) w.Sunrise = sr.Substring(11, 5);
                if (ss.Length >= 16) w.Sunset = ss.Substring(11, 5);
            }
            return w;
        }

        public static string Cap(string s) { return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }

        public static string Describe(int c)
        {
            if (c == 0) return L.T("Ясно");
            if (c == 1) return L.T("Переважно ясно");
            if (c == 2) return L.T("Мінлива хмарність");
            if (c == 3) return L.T("Хмарно");
            if (c == 45 || c == 48) return L.T("Туман");
            if (c >= 51 && c <= 57) return L.T("Мряка");
            if (c >= 61 && c <= 65) return L.T("Дощ");
            if (c == 66 || c == 67) return L.T("Крижаний дощ");
            if (c >= 71 && c <= 77) return L.T("Сніг");
            if (c >= 80 && c <= 82) return L.T("Злива");
            if (c == 85 || c == 86) return L.T("Снігопад");
            if (c >= 95) return L.T("Гроза");
            return "—";
        }

        public static string WindName(double deg)
        {
            string[] n = { L.T("Пн"), L.T("ПнСх"), L.T("Сх"), L.T("ПдСх"), L.T("Пд"), L.T("ПдЗх"), L.T("Зх"), L.T("ПнЗх") };
            return n[(int)Math.Round(((deg % 360) + 360) % 360 / 45.0) % 8];
        }
    }

    // ───────────────────────────── Гучність (Core Audio через COM) ─────────────────────────────
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    /// Вимикає чи вмикає всі підключені мікрофони одразу: Telegram, Discord, Zoom часто пишуть
    /// не з «типового» мікрофона, а з «типового для зв'язку» чи з вибраного вручну.
    static class MicMute
    {
        public static int SetAll(bool mute)
        {
            int n = 0;
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IntPtr pc;
                if (en.EnumAudioEndpoints(1, 1, out pc) == 0 && pc != IntPtr.Zero)   // мікрофони, лише активні
                {
                    var col = (IMMDeviceCollection)Marshal.GetObjectForIUnknown(pc);
                    Marshal.Release(pc);
                    uint count;
                    col.GetCount(out count);
                    for (uint i = 0; i < count; i++)
                    {
                        IMMDevice dev;
                        if (col.Item(i, out dev) != 0 || dev == null) continue;
                        try
                        {
                            var iid = typeof(IAudioEndpointVolume).GUID;
                            object o;
                            if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) == 0)
                            {
                                var ep = o as IAudioEndpointVolume;
                                var g = Guid.Empty;
                                if (ep != null && ep.SetMute(mute, ref g) >= 0) n++;   // S_FALSE — стан уже такий
                                if (o != null) Marshal.ReleaseComObject(o);
                            }
                        }
                        catch { }
                        Marshal.ReleaseComObject(dev);
                    }
                    Marshal.ReleaseComObject(col);
                }
                Marshal.ReleaseComObject(en);
            }
            catch { }
            return n;
        }
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
        [PreserveSig] int GetChannelCount(out int c);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }

    class VolumeService
    {
        readonly int flow; // 0 — динаміки, 1 — мікрофон
        public VolumeService() : this(0) { }
        public VolumeService(int flow) { this.flow = flow; }
        IAudioEndpointVolume ep;
        DateTime acquired = DateTime.MinValue;

        IAudioEndpointVolume Ep
        {
            get
            {
                // перевідкриваємо пристрій раз на 5 с — на випадок зміни навушників/колонок
                if (ep == null || (DateTime.Now - acquired).TotalSeconds > 5)
                {
                    try
                    {
                        if (ep != null) Marshal.ReleaseComObject(ep);
                        ep = null;
                        var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                        IMMDevice dev;
                        if (en.GetDefaultAudioEndpoint(flow, 1, out dev) == 0)
                        {
                            var iid = typeof(IAudioEndpointVolume).GUID;
                            object o;
                            dev.Activate(ref iid, 23, IntPtr.Zero, out o);
                            ep = o as IAudioEndpointVolume;
                            Marshal.ReleaseComObject(dev);
                        }
                        Marshal.ReleaseComObject(en);
                    }
                    catch { ep = null; }
                    acquired = DateTime.Now;
                }
                return ep;
            }
        }

        IAudioMeterInformation meter;
        DateTime meterAt = DateTime.MinValue;

        /// Поточна гучність звуку, що грає (0..1) — для гірлянди, яка світиться в такт.
        public float Peak
        {
            get
            {
                try
                {
                    if (meter == null || (DateTime.Now - meterAt).TotalSeconds > 5)
                    {
                        if (meter != null) Marshal.ReleaseComObject(meter);
                        meter = null;
                        var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                        IMMDevice dev;
                        if (en.GetDefaultAudioEndpoint(flow, 1, out dev) == 0)
                        {
                            var iid = typeof(IAudioMeterInformation).GUID;
                            object o;
                            dev.Activate(ref iid, 23, IntPtr.Zero, out o);
                            meter = o as IAudioMeterInformation;
                            Marshal.ReleaseComObject(dev);
                        }
                        Marshal.ReleaseComObject(en);
                        meterAt = DateTime.Now;
                    }
                    float v = 0;
                    if (meter != null) meter.GetPeakValue(out v);
                    return v;
                }
                catch { meter = null; return 0; }
            }
        }

        public float Level
        {
            get { float v = 0; try { var e = Ep; if (e != null) e.GetMasterVolumeLevelScalar(out v); } catch { } return v; }
            set { try { var e = Ep; var g = Guid.Empty; if (e != null) e.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, value)), ref g); } catch { } }
        }

        public bool Muted
        {
            get { bool m = false; try { var e = Ep; if (e != null) e.GetMute(out m); } catch { } return m; }
            set { try { var e = Ep; var g = Guid.Empty; if (e != null) e.SetMute(value, ref g); } catch { } }
        }
    }

    // ───────────────────────────── Система ─────────────────────────────
    class SysInfo
    {
        long pIdle, pKernel, pUser;
        long pNetRx, pNetTx; DateTime pNetT;
        public float Cpu, Ram, NetDown, NetUp;
        public double RamUsedGb, RamTotalGb;

        public void UpdateCpuRam()
        {
            long idle, kernel, user;
            if (Native.GetSystemTimes(out idle, out kernel, out user))
            {
                long di = idle - pIdle, dk = kernel - pKernel, du = user - pUser;
                long total = dk + du;
                if (pKernel != 0 && total > 0) Cpu = Math.Max(0, Math.Min(100, (total - di) * 100f / total));
                pIdle = idle; pKernel = kernel; pUser = user;
            }
            var m = new Native.MEMORYSTATUSEX();
            m.dwLength = (uint)Marshal.SizeOf(typeof(Native.MEMORYSTATUSEX));
            if (Native.GlobalMemoryStatusEx(ref m))
            {
                Ram = m.dwMemoryLoad;
                RamTotalGb = m.ullTotalPhys / 1073741824.0;
                RamUsedGb = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
            }
        }

        public void UpdateNet()
        {
            try
            {
                long rx = 0, tx = 0;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var st = ni.GetIPv4Statistics();
                    rx += st.BytesReceived; tx += st.BytesSent;
                }
                var now = DateTime.Now;
                double dt = (now - pNetT).TotalSeconds;
                if (pNetRx != 0 && dt > 0.2)
                {
                    NetDown = (float)Math.Max(0, (rx - pNetRx) / dt);
                    NetUp = (float)Math.Max(0, (tx - pNetTx) / dt);
                }
                pNetRx = rx; pNetTx = tx; pNetT = now;
            }
            catch { }
        }

        public static string Speed(float bps)
        {
            if (bps > 1048576) return (bps / 1048576).ToString("0.0") + L.T(" МБ/с");
            return (bps / 1024).ToString("0") + L.T(" КБ/с");
        }
    }
}
