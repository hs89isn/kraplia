using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace Kraplia
{
    // ───────────────────────────── оновлення й пульсація в такт музиці ─────────────────────────────
    partial class Island
    {
        UpdateForm updWin;
        DateTime nextUpdCheck = DateTime.Now.AddSeconds(30);
        bool updChecking;

        /// Раз на 6 годин (і за 30 с після запуску) тихо питаємо GitHub, чи є нова версія.
        void CheckUpdatesTick(DateTime now)
        {
            if (shotMode || !S.AutoUpdate || now < nextUpdCheck) return;
            nextUpdCheck = now.AddHours(6);
            CheckUpdates(false);
        }

        void CheckUpdates(bool manual)
        {
            if (updChecking) return;
            updChecking = true;
            if (manual) Activity("\uE895", L.T("Перевіряю оновлення…"), null, -1, T.Accent, 4000);
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateInfo info = null;
                try { info = Updater.Latest(); }
                catch (Exception e) { Log.Write("update check: " + e.Message); }
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        updChecking = false;
                        if (info == null)
                        {
                            if (manual) Activity("\uE895", L.T("Не вдалося перевірити оновлення"), L.T("немає з'єднання з GitHub"), -1, T.Sub, 2500);
                            return;
                        }
                        if (!Updater.IsNewer(info.Version, Updater.Current))
                        {
                            if (manual) Activity("\uE930", L.T("У вас найновіша версія"), Updater.Current.ToString(3), -1, Green, 2500);
                            return;
                        }
                        if (!manual && S.SkipVersion == info.Tag) return;
                        Log.Write("update available: " + info.Tag);
                        ShowUpdate(info);
                    }));
                }
                catch { updChecking = false; }
            });
        }

        void ShowUpdate(UpdateInfo info)
        {
            if (updWin != null && !updWin.IsDisposed) { updWin.Activate(); return; }
            if (expanded) Collapse();
            updWin = new UpdateForm(info, T.Accent, InstallUpdate, () => { S.SkipVersion = info.Tag; S.Save(); });
            updWin.FormClosed += delegate { updWin = null; };
            updWin.Show();
            updWin.Activate();
        }

        /// Нова Kraplia.exe вже завантажена й перевірена: ставимо її на місце й перезапускаємося.
        void InstallUpdate(string file)
        {
            string exe = Application.ExecutablePath;
            try { Updater.Swap(exe, file); }
            catch (Exception e)
            {
                Log.Write("update swap: " + e.Message);
                if (updWin != null) updWin.Close();
                Activity("\uE783", L.T("Не вдалося оновити"), e.Message, -1, Red, 4000);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(exe, "--wait-pid " + Process.GetCurrentProcess().Id) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(exe) });
                Log.Write("updated, restarting");
                if (updWin != null) updWin.Close();
                ExitApp();
            }
            catch (Exception e) { Log.Write("update restart: " + e.Message); }
        }

        // ───────── острів «дихає» в такт музиці ─────────
        float pulse, peakAvg;

        bool PulseOn { get { return S.MusicPulse && !expanded && !gameMode && !alarm && media.Info.HasSession && media.Info.Playing; } }

        /// Ловимо не гучність, а удари: наскільки поточний пік вищий за середній рівень пісні.
        void UpdatePulse(float dt)
        {
            if (!PulseOn) { pulse = Math.Max(0, pulse - dt * 4); peakAvg = 0; return; }
            float pk = vol.Peak;
            peakAvg += (pk - peakAvg) * Math.Min(1, dt * 1.6f);
            float hit = Math.Max(0, pk - peakAvg * 1.08f) * 3.2f;
            pulse = Math.Min(1, Math.Max(hit, pulse - dt * 4.5f));
        }
    }
}
