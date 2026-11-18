using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;
using MiniHomerTool.Core;
using MiniHomerTool.UI;

namespace MiniHomerTool
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                ServicePointManager.Expect100Continue = false;
            }
            catch
            {
                // старые системы — оставляем как есть
            }

            if (args != null && args.Length >= 3 && args[0] == "--copyfile")
            {
                RunCopyFile(args[1], args[2]);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--devtest")
            {
                RunDeviceTest(args);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--devwrite")
            {
                RunDeviceWrite(args);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--devload")
            {
                RunDevLoad(args);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--writetest")
            {
                RunWriteTest(args);
                return;
            }

            if (args != null && args.Length > 0 && args[0] == "--filetest")
            {
                RunFileTest(args);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => ShowFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowFatal(e.ExceptionObject as Exception);

            if (!CanWriteAppData())
            {
                MessageBox.Show(
                    "Программа запущена из папки с ограниченным доступом (например, из чата).\n\n" +
                    "Windows блокирует ей запись на другие диски. Скопируйте MiniHomerTool.exe " +
                    "в обычную папку (например, C:\\Tools) и запустите оттуда — тогда сохранение " +
                    "на D:\\ и настройки будут работать.",
                    "miniHomer Tool", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            MainForm form;
            try
            {
                form = new MainForm();
            }
            catch (Exception ex)
            {
                ShowFatal(ex);
                return;
            }

            string shot = GetArgument(args, "--shot");
            string demo = GetArgument(args, "--demo");

            if (demo != null)
            {
                form.Shown += (s, e) => form.StartDemo(demo);
            }

            if (shot != null)
            {
                var timer = new Timer { Interval = demo != null ? 11000 : 6000 };
                timer.Tick += (s, e) =>
                {
                    timer.Stop();
                    try
                    {
                        using (var bmp = new Bitmap(form.Width, form.Height))
                        {
                            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                            bmp.Save(shot, ImageFormat.Png);
                        }
                    }
                    catch (Exception ex)
                    {
                        try { File.WriteAllText(shot + ".error.txt", ex.ToString()); } catch { /* ignore */ }
                    }
                    form.Close();
                };
                timer.Start();
            }

            Application.Run(form);
        }

        private static bool CanWriteAppData()
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MiniHomerTool");

                Directory.CreateDirectory(dir);
                string probe = Path.Combine(dir, ".write-test");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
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

        /// <summary>Проверка сохранения/загрузки меток: --filetest <папка></summary>
        private static void RunFileTest(string[] args)
        {
            string dir = args.Length > 1 ? args[1] : ".";
            var sb = new StringBuilder();

            try
            {
                System.IO.Directory.CreateDirectory(dir);

                var marks = new List<Mark>
                {
                    new Mark
                    {
                        Name = "Дом на озере", Lat = 58.5436603, Lon = 30.6930045, Alt = 76.4,
                        Note = "тест", Created = DateTime.UtcNow
                    },
                    new Mark
                    {
                        Name = "Rock & Roll <b>", Lat = -33.8688, Lon = 151.2093, Alt = 12.0,
                        Created = DateTime.UtcNow
                    }
                };

                string jsonPath = System.IO.Path.Combine(dir, "marks.json");
                string gpxPath = System.IO.Path.Combine(dir, "marks.gpx");

                PointFile.SaveJson(jsonPath, marks);
                var fromJson = PointFile.LoadJson(jsonPath);

                PointFile.SaveGpx(gpxPath, marks);
                var fromGpx = PointFile.LoadGpx(gpxPath);

                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "json: {0} marks, first={1} {2:0.0000000},{3:0.0000000}",
                    fromJson.Count, fromJson[0].Name, fromJson[0].Lat, fromJson[0].Lon));

                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "gpx: {0} marks, first={1} {2:0.0000000},{3:0.0000000}",
                    fromGpx.Count, fromGpx[0].Name, fromGpx[0].Lat, fromGpx[0].Lon));

                bool ok = fromJson.Count == 2 && fromGpx.Count == 2 &&
                          Math.Abs(fromGpx[0].Lat - marks[0].Lat) < 1e-7 &&
                          Math.Abs(fromGpx[0].Lon - marks[0].Lon) < 1e-7 &&
                          fromJson[1].Name == marks[1].Name;

                sb.AppendLine(ok ? "FILE OK" : "FILE MISMATCH");
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex);
            }

            try
            {
                File.WriteAllText(System.IO.Path.Combine(dir, "filetest.txt"), sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>Копирование файла с повышенными правами (вызывается через runas).</summary>
        private static void RunCopyFile(string source, string destination)
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c copy /y \"" + source + "\" \"" + destination + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = System.Diagnostics.Process.Start(info))
                {
                    if (p != null) p.WaitForExit(30000);
                }
                if (File.Exists(destination))
                    File.WriteAllText(source + ".result", "1");
                else
                    File.WriteAllText(source + ".result", "0\ncmd copy failed");
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(source + ".result", "0\n" + ex.Message); } catch { /* ignore */ }
            }
        }

        /// <summary>Диагностика прав записи: --writetest <путь>.</summary>
        private static void RunWriteTest(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "writetest.txt";
            var sb = new StringBuilder();

            try
            {
                File.WriteAllText(path, "probe");
                sb.AppendLine("OK: " + path);
            }
            catch (Exception ex)
            {
                sb.AppendLine("FAIL: " + path);
                sb.AppendLine(ex.ToString());
            }

            try
            {
                sb.AppendLine("user=" + Environment.UserName);
                var wid = System.Security.Principal.WindowsIdentity.GetCurrent();
                sb.AppendLine("identity=" + wid.Name);
                sb.AppendLine("64bit=" + Environment.Is64BitProcess);
                sb.AppendLine("admin=" + new System.Security.Principal.WindowsPrincipal(wid).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator));
                foreach (var g in wid.Groups) sb.AppendLine("group=" + g.Value);
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "writetest.log"),
                    sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>Диагностика: загрузить точки из GPX и вывести отчёт.</summary>
        private static void RunDevLoad(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "points.gpx";
            var sb = new StringBuilder();

            try
            {
                var points = PointImporter.Load(path, null);
                sb.AppendLine("file=" + path);

                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    sb.AppendLine(i + (p != null && p.Present
                        ? string.Format(CultureInfo.InvariantCulture, ": {0:0.0000000},{1:0.0000000}", p.Lat, p.Lon)
                        : ": empty"));
                }

                sb.AppendLine("OK");
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex);
            }

            try
            {
                File.WriteAllText(path + ".load.txt", sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>Диагностика записи: перезаписывает слот его же координатами или заданными.</summary>
        private static void RunDeviceWrite(string[] args)
        {
            string port = args.Length > 1 ? args[1] : "COM4";
            int index = 0;
            if (args.Length > 2)
                int.TryParse(args[2], out index);

            double? newLat = null;
            double newLon = 0.0;
            string output;

            if (args.Length >= 6 &&
                double.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) &&
                double.TryParse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon))
            {
                newLat = lat;
                newLon = lon;
                output = args.Length > 6 ? args[6] : "devwrite.txt";
            }
            else
            {
                output = args.Length > 3 ? args[3] : "devwrite.txt";
            }

            var sb = new StringBuilder();

            try
            {
                using (var device = new MiniHomerDevice())
                {
                    device.Connect(port, 0);
                    sb.AppendLine("firmware=" + device.Firmware);

                    var before = device.ReadPoi(index);
                    if (!before.Present)
                    {
                        sb.AppendLine("slot " + index + " is empty");
                    }
                    else
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "before: {0:0.0000000},{1:0.0000000}",
                            before.Lat, before.Lon));
                    }

                    if (newLat.HasValue)
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "write:  {0:0.0000000},{1:0.0000000}", newLat.Value, newLon));
                        device.WritePoi(index, newLat.Value, newLon, true);
                    }
                    else if (before.Present)
                    {
                        device.WritePoi(index, before.Lat, before.Lon, true);
                    }
                    else
                    {
                        sb.AppendLine("nothing to write");
                    }

                    var after = device.ReadPoi(index);
                    if (after.Present)
                    {
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "after:  {0:0.0000000},{1:0.0000000}",
                            after.Lat, after.Lon));

                        double checkLat = newLat ?? before.Lat;
                        double checkLon = newLat.HasValue ? newLon : before.Lon;
                        double distance = GeoMath.DistanceMeters(after.Lat, after.Lon, checkLat, checkLon);
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "delta={0:0.00} m", distance));
                        sb.AppendLine(distance <= 5.0 ? "WRITE OK" : "WRITE MISMATCH");
                    }
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex);
            }

            try
            {
                File.WriteAllText(output, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // ignore
            }
        }

        /// <summary>Диагностика без интерфейса: MiniHomerTool.exe --devtest COM4 report.txt</summary>
        private static void RunDeviceTest(string[] args)
        {
            string port = args.Length > 1 ? args[1] : "COM4";
            string output = args.Length > 2 ? args[2] : "devtest.txt";
            var sb = new StringBuilder();

            try
            {
                using (var device = new MiniHomerDevice())
                {
                    device.Connect(port, 0);

                    sb.AppendLine("port=" + device.PortName);
                    sb.AppendLine("baud=" + device.Baud);
                    sb.AppendLine("firmware=" + device.Firmware);

                    for (int i = 0; i < 5; i++)
                    {
                        var point = device.ReadPoi(i);
                        if (!point.Present)
                        {
                            sb.AppendLine(i + ": empty");
                            continue;
                        }

                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                            "{0}: {1:0.0000000},{2:0.0000000} ecef={3:0.0},{4:0.0},{5:0.0}",
                            i, point.Lat, point.Lon, point.X, point.Y, point.Z));
                    }
                }

                sb.AppendLine("OK");
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex);
            }

            try
            {
                File.WriteAllText(output, sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // некуда писать — молча выходим
            }
        }

        private static void ShowFatal(Exception ex)
        {
            try
            {
                MessageBox.Show(
                    ex == null ? "Неизвестная ошибка." : ex.ToString(),
                    "miniHomer Tool — ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
                // ignore
            }
        }
    }
}






