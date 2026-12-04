using System;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Крапля — острів для Windows")]
[assembly: AssemblyProduct("Kraplia")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace Kraplia
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            int open = -1; // --open N : одразу відкрити вкладку N (0..6)
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--open") int.TryParse(args[i + 1], out open);
            bool first;
            using (var mutex = new Mutex(true, "Kraplia.Island.SingleInstance", out first))
            {
                if (!first) return; // уже запущено
                try { Native.SetProcessDPIAware(); } catch { }
                try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; }
                catch { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "--shots") { new Island().Shots(args[i + 1]); return; }
                Application.Run(new Island(open));
            }
        }
    }
}
