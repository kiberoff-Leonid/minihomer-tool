using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MiniHomerSetup
{
    internal static class Prerequisites
    {
        private static string PrereqDirectory =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Prereq");

        public static string NetInstaller => Find("NDP48*.exe");
        public static string DriverInstaller => Find("PL23XX*.exe");

        public static bool Net48Installed
        {
            get
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(
                        @"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                    {
                        object value = key == null ? null : key.GetValue("Release");
                        if (value is int)
                            return (int)value >= 528040;
                    }
                }
                catch
                {
                    // ignore
                }

                return false;
            }
        }

        public static bool ProlificDriverInstalled
        {
            get
            {
                string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string system = Environment.SystemDirectory;

                return File.Exists(Path.Combine(system, "drivers", "ser2pl64.sys")) ||
                       File.Exists(Path.Combine(system, "drivers", "ser2pl.sys")) ||
                       File.Exists(Path.Combine(windows, "SysWOW64", "drivers", "ser2pl64.sys")) ||
                       File.Exists(Path.Combine(windows, "SysWOW64", "drivers", "ser2pl.sys"));
            }
        }

        public static void EnsureNet48()
        {
            if (Net48Installed)
                return;

            string installer = NetInstaller;
            if (string.IsNullOrEmpty(installer))
                throw new InvalidOperationException(
                    "Не установлен .NET Framework 4.8, а файл Prereq\\NDP48-x86-x64-AllOS-ENU.exe не найден.");

            int code = Run(installer, "/q /norestart");
            if (code != 0 && code != 3010)
                throw new InvalidOperationException(
                    "Установка .NET Framework 4.8 завершилась с кодом " + code + ".");

            if (!Net48Installed && code == 3010)
                throw new InvalidOperationException(
                    "Для завершения установки .NET Framework 4.8 нужна перезагрузка. " +
                    "Перезагрузите компьютер и запустите установку снова.");
        }

        public static int Run(string exe, string arguments)
        {
            var info = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false
            };

            using (var process = Process.Start(info))
            {
                if (process == null)
                    return -1;

                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private static string Find(string pattern)
        {
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                string[] directories = { root, PrereqDirectory };

                foreach (string directory in directories)
                {
                    if (!Directory.Exists(directory))
                        continue;

                    string found = Directory.GetFiles(directory, pattern)
                        .OrderBy(p => p)
                        .FirstOrDefault();

                    if (found != null)
                        return found;
                }
            }
            catch
            {
                // ignore
            }

            return null;
        }
    }
}
