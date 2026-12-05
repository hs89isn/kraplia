using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Kraplia
{
    /// Вкладка «ШІ»: Claude і Gemini у компактному вікні Edge (режим застосунку, без адресного рядка і вкладок).
    /// Вхід в акаунт відбувається на самому сайті; Крапля паролів не бачить. Профіль окремий (%APPDATA%\Kraplia\ai),
    /// тож після першого входу ви лишаєтеся в акаунті.
    static class AiWindows
    {
        public const int Claude = 0, Gemini = 1;
        public static readonly string[] Names = { "Claude", "Gemini" };
        public static readonly string[] Urls = { "https://claude.ai/new", "https://gemini.google.com/app" };
        public static readonly string[] Hosts = { "claude.ai", "gemini.google.com" };
        static readonly string[] TitleWords = { "Claude", "Gemini" };

        static readonly IntPtr[] hwnd = new IntPtr[2];
        static readonly bool[] waiting = new bool[2];

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hgt, bool repaint);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int max);

        public static string ProfileDir { get { return Path.Combine(Settings.Dir, "ai"); } }

        /// Edge (є в кожній Windows 10/11) або Chrome. null — тоді відкриваємо у звичайному браузері.
        public static string Browser()
        {
            var cands = new List<string>();
            foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetEnvironmentVariable("ProgramFiles"),
                                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) })
            {
                if (string.IsNullOrEmpty(pf)) continue;
                cands.Add(Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"));
                cands.Add(Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"));
            }
            foreach (var c in cands) if (File.Exists(c)) return c;
            return null;
        }

        public static bool IsOpen(int k)
        {
            IntPtr h = hwnd[k];
            return h != IntPtr.Zero && IsWindow(h);
        }

        public static bool IsWaiting(int k) { return waiting[k]; }

        /// Відкриває (або показує вже відкрите) вікно в заданих межах екрана.
        public static void Open(int k, Rectangle bounds)
        {
            if (IsOpen(k))
            {
                IntPtr h = hwnd[k];
                if (IsIconic(h)) Native.ShowWindow(h, 9 /* SW_RESTORE */);
                MoveWindow(h, bounds.X, bounds.Y, bounds.Width, bounds.Height, true);
                Native.SetForegroundWindow(h);
                return;
            }
            string exe = Browser();
            if (exe == null)
            {
                try { Process.Start(Urls[k]); } catch { }
                return;
            }
            if (waiting[k]) return;
            var before = new HashSet<IntPtr>(BrowserWindows(exe));
            Directory.CreateDirectory(ProfileDir);
            string args = "--app=" + Urls[k] +
                          " --user-data-dir=\"" + ProfileDir + "\"" +
                          " --no-first-run --no-default-browser-check" +
                          " --window-size=" + bounds.Width + "," + bounds.Height +
                          " --window-position=" + bounds.X + "," + bounds.Y;
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false }); }
            catch { try { Process.Start(Urls[k]); } catch { } return; }

            // шукаємо нове вікно браузера (до 15 с), щоб потім показувати / закривати саме його
            waiting[k] = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    var until = DateTime.Now.AddSeconds(15);
                    while (DateTime.Now < until)
                    {
                        Thread.Sleep(250);
                        IntPtr found = IntPtr.Zero;
                        foreach (var h in BrowserWindows(exe))
                            if (!before.Contains(h) && h != hwnd[1 - k]) { found = h; if (Native.WindowTitle(h).IndexOf(TitleWords[k], StringComparison.OrdinalIgnoreCase) >= 0) break; }
                        if (found != IntPtr.Zero)
                        {
                            hwnd[k] = found;
                            MoveWindow(found, bounds.X, bounds.Y, bounds.Width, bounds.Height, true);
                            Native.SetForegroundWindow(found);
                            break;
                        }
                    }
                }
                catch { }
                waiting[k] = false;
            });
        }

        public static void Close(int k)
        {
            if (IsOpen(k)) PostMessage(hwnd[k], 0x0010 /* WM_CLOSE */, IntPtr.Zero, IntPtr.Zero);
            hwnd[k] = IntPtr.Zero;
        }

        /// Видимі вікна верхнього рівня, що належать браузеру exe.
        static List<IntPtr> BrowserWindows(string exe)
        {
            var res = new List<IntPtr>();
            var pathCache = new Dictionary<uint, bool>();
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                var cls = new StringBuilder(64);
                GetClassName(h, cls, cls.Capacity);
                if (cls.ToString() != "Chrome_WidgetWin_1") return true;
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                bool ok;
                if (!pathCache.TryGetValue(pid, out ok))
                {
                    ok = string.Equals(Native.ProcessPath(pid), exe, StringComparison.OrdinalIgnoreCase);
                    pathCache[pid] = ok;
                }
                if (ok) res.Add(h);
                return true;
            }, IntPtr.Zero);
            return res;
        }
    }
}
