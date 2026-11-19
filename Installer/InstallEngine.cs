using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MiniHomerSetup
{
    internal static class InstallEngine
    {
        public const string AppName = "miniHomer Tool";
        public const string Version = "1.0.1";
        private const string UninstallKey =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\miniHomer Tool";

        private static readonly string[,] Payload =
        {
            { "Payload.MiniHomerTool.exe", "MiniHomerTool.exe" },
            { "Payload.MiniHomerTool.exe.config", "MiniHomerTool.exe.config" },
            { "Payload.README.md", "README.md" },
            { "Payload.SmartScreenOff.reg", "Отключить-SmartScreen.reg" },
            { "Payload.SmartScreenOn.reg", "Включить-SmartScreen.reg" }
        };

        public static string DefaultDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "miniHomer Tool");

        public static string UninstallDirectory =>
            Path.GetDirectoryName(Application.ExecutablePath) ?? DefaultDirectory;

        public static void Install(string directory, bool desktopShortcut)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new InvalidOperationException("Укажите папку для установки.");

            directory = Path.GetFullPath(directory.Trim());
            string root = Path.GetPathRoot(directory) ?? "";
            if (string.Equals(directory.TrimEnd('\\'), root.TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Нельзя устанавливать программу в корень диска.");

            if (Process.GetProcessesByName("MiniHomerTool").Length > 0)
                throw new InvalidOperationException(
                    "miniHomer Tool уже запущена. Закройте её и повторите установку.");

            Directory.CreateDirectory(directory);

            var assembly = Assembly.GetExecutingAssembly();
            for (int i = 0; i < Payload.GetLength(0); i++)
            {
                string resource = Payload[i, 0];
                string file = Payload[i, 1];

                using (var stream = assembly.GetManifestResourceStream(resource))
                {
                    if (stream == null)
                        throw new InvalidOperationException("Не найден ресурс установщика: " + resource);

                    using (var target = File.Create(Path.Combine(directory, file)))
                        stream.CopyTo(target);
                }
            }

            string exe = Path.Combine(directory, "MiniHomerTool.exe");
            string uninstaller = Path.Combine(directory, "Uninstall.exe");
            string self = Application.ExecutablePath;

            if (!string.Equals(self, uninstaller, StringComparison.OrdinalIgnoreCase))
                File.Copy(self, uninstaller, true);

            CreateShortcuts(directory, exe, desktopShortcut);
            WriteUninstallRegistry(directory, exe, uninstaller);
        }

        public static void Uninstall(string directory, bool removeSettings)
        {
            if (string.IsNullOrWhiteSpace(directory))
                directory = UninstallDirectory;

            if (Process.GetProcessesByName("MiniHomerTool").Length > 0)
                throw new InvalidOperationException(
                    "miniHomer Tool запущена. Закройте программу и повторите удаление.");

            RemoveShortcuts();

            try
            {
                Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
            }
            catch
            {
                // ключа может не быть
            }

            if (removeSettings)
            {
                try
                {
                    string data = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "MiniHomerTool");
                    if (Directory.Exists(data))
                        Directory.Delete(data, true);
                }
                catch
                {
                    // настройки не критичны
                }
            }

            // Папку удаляем после выхода из Uninstall.exe.
            string command = "/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + directory + "\"";
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = command,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            });
        }

        private static void CreateShortcuts(string directory, string exe, bool desktop)
        {
            string startMenu = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName);
            Directory.CreateDirectory(startMenu);
            CreateShortcut(Path.Combine(startMenu, AppName + ".lnk"), exe, directory);

            if (desktop)
            {
                string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktopDir, AppName + ".lnk"), exe, directory);
            }
        }

        private static void CreateShortcut(string path, string target, string workingDirectory)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = target;
            link.WorkingDirectory = workingDirectory;
            link.IconLocation = target + ",0";
            link.Description = "miniHomer Tool — точки и карта";
            link.Save();
        }

        private static void RemoveShortcuts()
        {
            try
            {
                string desktop = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    AppName + ".lnk");
                if (File.Exists(desktop))
                    File.Delete(desktop);
            }
            catch
            {
                // ignore
            }

            try
            {
                string startMenu = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName);
                if (Directory.Exists(startMenu))
                    Directory.Delete(startMenu, true);
            }
            catch
            {
                // ignore
            }
        }

        private static void WriteUninstallRegistry(string directory, string exe, string uninstaller)
        {
            using (var key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", AppName);
                key.SetValue("DisplayVersion", Version);
                key.SetValue("Publisher", AppName);
                key.SetValue("InstallLocation", directory);
                key.SetValue("DisplayIcon", exe + ",0");
                key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
                key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" --uninstall --silent");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }
    }
}
