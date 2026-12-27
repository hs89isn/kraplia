using System;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Kraplia")]
[assembly: AssemblyDescription("Kraplia — Dynamic Island-style widget for Windows")]
[assembly: AssemblyProduct("Kraplia")]
[assembly: AssemblyVersion("1.9.0.0")]
[assembly: AssemblyFileVersion("1.9.0.0")]

namespace Kraplia
{
    static class Program
    {
        // Параметри запуску:
        //   --setup          показати майстер встановлення ще раз
        //   --open N         одразу відкрити вкладку N (0..6)
        //   --shots DIR      намалювати всі вкладки й теми в PNG (для README)
        //   --lang CODE      мова для --shots (uk, en, ru, fr, de, es, pl)
        [STAThread]
        static void Main(string[] args)
        {
            int open = -1; string shots = null, lang = null, wizShots = null; bool setup = false, waitPid = false;
            for (int i = 0; i < args.Length; i++)
            {
                string next = i + 1 < args.Length ? args[i + 1] : null;
                if (args[i] == "--open" && next != null) int.TryParse(next, out open);
                if (args[i] == "--shots") shots = next;
                if (args[i] == "--wizard-shots") wizShots = next;
                if (args[i] == "--lang") lang = next;
                if (args[i] == "--setup") setup = true;
                // сповіщення для вже запущеного острова (наприклад, із хука Claude Code)
                if (args[i] == "--claude-hook") { Ipc.FromClaudeHook(); return; }
                if (args[i] == "--notify") { Ipc.Send(next ?? "Kraplia", i + 2 < args.Length ? args[i + 2] : "", "", ""); return; }
                // перезапуск від адміністратора: чекаємо, доки стара копія закриється
                if (args[i] == "--wait-pid" && next != null)
                {
                    waitPid = true;
                    int pid;
                    if (int.TryParse(next, out pid)) { try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(8000); } catch { } }
                }
            }

            if (shots != null || wizShots != null)
            {
                Settings.DirOverride = System.IO.Path.Combine(System.IO.Path.GetFullPath(shots ?? wizShots), "_profile");
                // знімки екрана не заважають уже запущеному острову: без м'ютекса, трею й гарячих клавіш
                try { Native.SetProcessDPIAware(); } catch { }
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (shots != null) new Island(-1, lang, true).Shots(shots);
                else SetupWizard.Shots(wizShots, lang ?? "uk");
                return;
            }

            string relaunch = null;
            bool first;
            using (var mutex = new Mutex(true, "Kraplia.Island.SingleInstance", out first))
            {
                // після перезапуску від адміністратора стара копія може закриватися довше — чекаємо її, а не виходимо мовчки
                if (!first && waitPid)
                {
                    try { first = mutex.WaitOne(20000); } catch (AbandonedMutexException) { first = true; }
                }
                if (!first)
                {
                    // уже запущено: не виходимо мовчки, а показуємо на острові, що Крапля працює
                    if (waitPid) Log.Write("start skipped: the old copy did not close in time");
                    else
                    {
                        try { var s0 = Settings.Load(); if (s0.Lang.Length > 0) L.Set(s0.Lang); } catch { }
                        Ipc.Send("Kraplia", L.T("Крапля вже працює"), "", "");
                    }
                    return;
                }
                Log.Write("start " + Assembly.GetExecutingAssembly().GetName().Version + (FpsMonitor.IsAdmin ? " (administrator)" : "") + (waitPid ? ", after restart" : ""));
                // помилка в інтерфейсі не закриває програму: записуємо її в журнал і працюємо далі
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (sender, e) => Log.Write("error: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (sender, e) => Log.Write("FATAL: " + e.ExceptionObject);
                try { Native.SetProcessDPIAware(); } catch { }
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; }
                catch { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);


                var s = Settings.Load();
                if (setup || s.Lang == "")
                {
                    L.Set(L.SystemCode());
                    var w = new SetupWizard(s);
                    Application.Run(w);
                    if (!w.Done) return;
                    relaunch = w.LaunchPath;
                }
                Updater.Cleanup();   // після оновлення прибираємо стару копію
                if (relaunch == null) { Application.Run(new Island(open)); Log.Write("exit"); }
            }
            // встановили в іншу папку — запускаємо вже звідти (після звільнення м'ютекса)
            if (relaunch != null) { try { Process.Start(relaunch); } catch { } }
        }
    }
}
