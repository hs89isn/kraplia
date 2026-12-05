using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kraplia
{
    /// Запобіжник: якщо острів «заблокований» відкритим діалогом Краплі (вибір кольору тощо),
    /// Windows не пускає до нього кліки й лише «дзенькає». Тоді виносимо цей діалог на передній план.
    static class Rescue
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        static readonly uint myPid = (uint)Process.GetCurrentProcess().Id;
        static IntPtr lastRaised = IntPtr.Zero;

        /// Повертає true, якщо острів був заблокований і діалог винесено наперед.
        public static bool Check(IntPtr island, bool pointerOver)
        {
            if (IsWindowEnabled(island)) { lastRaised = IntPtr.Zero; return false; }
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == myPid && h != island && IsWindowVisible(h) && IsWindowEnabled(h)) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (found == lastRaised && !pointerOver) return true; // уже показали; знову — лише коли наводять на острів
            // HWND_TOPMOST, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW
            SetWindowPos(found, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0040);
            SetForegroundWindow(found);
            if (found != lastRaised) { lastRaised = found; Log.Write("a Kraplia dialog was hidden and blocked the island; brought it to the front"); }
            return true;
        }
    }
}
