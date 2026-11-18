using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace MiniHomerSetup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool silent = Has(args, "--silent");
            bool uninstall = Has(args, "--uninstall");

            if (silent)
                return RunSilent(args, uninstall);

            if (uninstall)
                Application.Run(new UninstallForm());
            else
                Application.Run(new SetupForm());

            return 0;
        }

        private static int RunSilent(string[] args, bool uninstall)
        {
            string log = Path.Combine(Path.GetTempPath(), "minihomer-setup.log");

            try
            {
                if (uninstall)
                {
                    InstallEngine.Uninstall(InstallEngine.UninstallDirectory, false);
                }
                else
                {
                    Prerequisites.EnsureNet48();
                    string dir = GetArgument(args, "--dir") ?? InstallEngine.DefaultDirectory;
                    InstallEngine.Install(dir, Has(args, "--desktop"));
                }

                File.WriteAllText(log, "OK " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(log, ex.ToString()); } catch { /* ignore */ }
                return 1;
            }
        }

        private static bool Has(string[] args, string name)
        {
            return args != null && args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        }

        private static string GetArgument(string[] args, string name)
        {
            if (args == null)
                return null;

            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }

            return null;
        }
    }
}
