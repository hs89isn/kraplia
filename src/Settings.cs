using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

namespace Kraplia
{
    class Theme
    {
        public string Name;
        public Color Bg1, Bg2, Fg, Sub, Accent, Card, Glow;
        public bool Light;
        public float Alpha = 1;      // прозорість фону (скляні теми)
        public bool Liquid;          // «рідке скло»: блік і світлий контур

        public Theme(string name, string bg1, string bg2, string accent, string glow = null, bool light = false)
        {
            Name = name;
            Bg1 = Hex(bg1); Bg2 = Hex(bg2); Accent = Hex(accent);
            Light = light;
            Glow = glow == null ? Color.Empty : Hex(glow);
            Fg = light ? Hex("#111114") : Color.White;
            Sub = light ? Hex("#6E6E73") : Color.FromArgb(150, 255, 255, 255);
            Card = light ? Color.FromArgb(14, 0, 0, 0) : Color.FromArgb(22, 255, 255, 255);
        }

        public static Color Hex(string h)
        {
            h = h.TrimStart('#');
            return Color.FromArgb(255, Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static bool IsLight(Color c) { return (c.R * 0.299 + c.G * 0.587 + c.B * 0.114) > 150; }

        public static readonly Theme[] Presets =
        {
            new Theme("Класика", "#000000", "#000000", "#0A84FF"),
            new Theme("Графіт",  "#1C1C1E", "#2C2C2E", "#FF9F0A"),
            new Theme("Неон",    "#0D0221", "#1B0B3A", "#00F5D4", "#9B5DE5"),
            new Theme("Океан",   "#001A33", "#00416A", "#4CC9F0"),
            new Theme("Захід",   "#2B0F2E", "#6A1B3A", "#FF7A59", "#FF7A59"),
            new Theme("Ліс",     "#0B1F14", "#17402A", "#6EE7A8"),
            new Theme("Сакура",  "#2A1120", "#47203A", "#FF8FB1"),
            new Theme("Скло",    "#1E1E24", "#2A2A33", "#BF5AF2") { Alpha = 0.8f },
            new Theme("Світла",  "#F5F5F7", "#FFFFFF", "#007AFF", null, true),
            new Theme("Рідке скло", "#2A3550", "#141A2A", "#8FD3FF") { Alpha = 0.55f, Liquid = true },
        };

        public static Theme Custom(Color bg, Color accent)
        {
            bool light = IsLight(bg);
            var t = new Theme("Своя", "#000000", "#000000", "#000000", null, light);
            t.Bg1 = bg;
            t.Bg2 = Mix(bg, light ? Color.White : Color.White, light ? 0.5f : 0.10f);
            t.Accent = accent;
            return t;
        }
    }

    /// Налаштування зберігаються простим текстом у %APPDATA%\Kraplia\settings.ini
    class Settings
    {
        public string Lang = "";           // порожньо = перший запуск (покажемо майстер)
        public int Theme = 0;              // індекс пресету, або -1 = своя тема
        public int CustomBg = Color.FromArgb(255, 16, 16, 20).ToArgb();
        public int CustomAccent = Color.FromArgb(255, 10, 132, 255).ToArgb();
        public int Opacity = 100;          // 70..100 %
        public int SizeMode = 1;           // 0 малий, 1 звичайний, 2 великий
        public bool Notch = false;         // форма «виріз» замість пілюлі
        public bool Seconds = false;
        public bool Eyes = true;           // персонаж «Очі» у пілюлі
        public bool Lyrics = true;         // завантажувати текст пісні
        public bool LyricsInPill = true;   // показувати рядок пісні в пілюлі
        public bool HideFullscreen = true;
        public bool ClickToOpen = false;
        public bool WeatherInPill = true;
        public bool GameMode = true;       // у повноекранних іграх: FPS, ЦП, ГП замість приховування
        public int Snow = 0;               // 0 авто (15.12–15.01), 1 завжди, 2 ніколи
        public bool Widgets = false;       // віджети на робочому столі
        public int WLoadX = -1, WLoadY = -1, WClockX = -1, WClockY = -1;
        public bool StretchToCursor = true; // «живий» острів тягнеться до курсора
        public string QuitHotkey = "Ctrl+Alt+Q"; // закрити Краплю; порожньо — вимкнено
        public string HotkeyMap = "";     // свої клавіші для дій: id=Ctrl+Alt+X;…
        public int AiView = 0;             // вкладка «ШІ»: 0 чат за ключем, 1 Claude, 2 Gemini
        public string Home = "player,apps,shots,volume"; // блоки головної вкладки, по порядку
        public bool Downloads = true;
        public bool MusicPulse = true;     // острів «дихає» в такт музиці
        public int SlotL = 0, SlotC = 3, SlotR = 5;   // рядок спокою: що ліворуч, по центру, праворуч
        public string SlotOwn = "";
        public bool SlotIcons = true, SlotColor = true;
        public int BarWidth = 1, RotateEvery = 1;
        public int EyeStyle = 0, EyeShape = 0, EyePupil = 0, EyeTop = 0;   // EyeStyle −1 — свої очі
        public bool EyeCheeks = false;
        public int EyeWhite = Color.White.ToArgb(), EyeColor = Color.FromArgb(255, 20, 20, 24).ToArgb(), EyeTopColor = Color.FromArgb(255, 255, 179, 207).ToArgb();
        public int GlowMode = 0, GlowStyle = 0, GlowColor = 0, GlowSpeed = 1, GlowPower = 1;
        public int GlowOwn = Color.FromArgb(255, 191, 90, 242).ToArgb();
        public bool GlowBeat = false;
        public int CursorPack = 0, CursorSize = 0;
        public int CursorOwn = Color.FromArgb(255, 255, 55, 95).ToArgb();
        public string CursorFile = "";
        public int Position = 0, GamePos = 0;         // місце на екрані; GamePos 0 — там само
        public bool GameSmall = true;
        public string WidgetList = "";                // вид:x:y:розмір;…
        public bool WidgetsTop = false;
        public string Water = "";          // випита вода: день:мл
        public int Layout = 0;             // 2 — широка панель; старим користувачам один раз ставимо чорну тему
        public bool AutoUpdate = true;     // перевіряти нові версії на GitHub
        public string SkipVersion = "";    // версія, яку людина вирішила пропустити      // показувати нові завантаження й класти їх на полицю
        public string Apps = "";           // програми швидкого запуску через «|»; порожньо — стандартний набір
        public string TrFrom = "auto", TrTo = "";    // перекладач: мови; порожньо — мова інтерфейсу
        public bool TrTop = false;
        public string City = "Київ";
        public double Lat = 50.4501, Lon = 30.5234;

        public static string DirOverride;  // знімки для README робимо з чистим профілем, без даних людини
        public static string Dir
        {
            get
            {
                if (DirOverride != null) { Directory.CreateDirectory(DirOverride); return DirOverride; }
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kraplia");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public Theme CurrentTheme
        {
            get
            {
                if (Theme >= 0 && Theme < Kraplia.Theme.Presets.Length) return Kraplia.Theme.Presets[Theme];
                return Kraplia.Theme.Custom(Color.FromArgb(CustomBg), Color.FromArgb(CustomAccent));
            }
        }

        public float UserScale { get { return SizeMode == 0 ? 0.88f : SizeMode == 2 ? 1.15f : 1f; } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var f = typeof(Settings).GetField(line.Substring(0, eq).Trim(), BindingFlags.Public | BindingFlags.Instance);
                    if (f == null) continue;
                    var v = line.Substring(eq + 1).Trim();
                    if (f.FieldType == typeof(int)) f.SetValue(s, int.Parse(v, CultureInfo.InvariantCulture));
                    else if (f.FieldType == typeof(bool)) f.SetValue(s, v == "1" || v.ToLower() == "true");
                    else if (f.FieldType == typeof(double)) f.SetValue(s, double.Parse(v, CultureInfo.InvariantCulture));
                    else f.SetValue(s, v);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object v = f.GetValue(this);
                    string sv = v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture);
                    sb.Append(f.Name).Append('=').Append(sv).Append("\r\n");
                }
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Autostart
        {
            get
            {
                try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Kraplia") != null; }
                catch { return false; }
            }
            set { SetAutostart(value, System.Windows.Forms.Application.ExecutablePath); }
        }

        public static void SetAutostart(bool on, string exePath)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (on) k.SetValue("Kraplia", "\"" + exePath + "\"");
                    else k.DeleteValue("Kraplia", false);
                }
            }
            catch { }
        }
    }
}
