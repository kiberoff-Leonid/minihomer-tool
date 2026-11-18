using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Xml;

namespace MiniHomerTool.Core
{
    internal sealed class Mark
    {
        public string Name { get; set; }
        public double Lat { get; set; }
        public double Lon { get; set; }
        public double Alt { get; set; }
        public string Note { get; set; }
        public DateTime Created { get; set; }
    }

    internal sealed class AppState
    {
        public string Port { get; set; }
        public int Baud { get; set; }
        public double MapLat { get; set; }
        public double MapLng { get; set; }
        public int Zoom { get; set; }
        public string Provider { get; set; }
        public string LastOpenDir { get; set; }
        public string LastSaveDir { get; set; }
        public List<Mark> Marks { get; set; }

        public AppState()
        {
            Port = "";
            Baud = 38400;
            MapLat = 55.751244;
            MapLng = 37.618423;
            Zoom = 4;
            Provider = "osm";
            LastOpenDir = "";
            LastSaveDir = "";
            Marks = new List<Mark>();
        }
    }

    internal static class StateStore
    {
        public static string Folder
        {
            get
            {
                string custom = Environment.GetEnvironmentVariable("MINIHOMER_HOME");
                if (!string.IsNullOrEmpty(custom))
                    return custom;

                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                if (File.Exists(Path.Combine(exeDir, "portable.txt")))
                    return Path.Combine(exeDir, "data");

                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MiniHomerTool");
                return dir;
            }
        }

        public static string FilePath
        {
            get { return Path.Combine(Folder, "state.json"); }
        }

        public static AppState Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new AppState();

                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                var state = new JavaScriptSerializer().Deserialize<AppState>(json);
                if (state == null)
                    return new AppState();
                if (state.Marks == null)
                    state.Marks = new List<Mark>();
                return state;
            }
            catch
            {
                return new AppState();
            }
        }

        public static void Save(AppState state)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string json = new JavaScriptSerializer().Serialize(state);
                File.WriteAllText(FilePath, json, new UTF8Encoding(false));
            }
            catch
            {
                // сохранение настроек не должно ронять приложение
            }
        }
    }

    internal static class PointFile
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        public static void SaveJson(string path, IList<Mark> marks)
        {
            File.WriteAllText(path, Json.Serialize(marks), new UTF8Encoding(false));
        }

        public static List<Mark> LoadJson(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            var list = Json.Deserialize<List<Mark>>(text);
            if (list != null)
                return list;

            var state = Json.Deserialize<AppState>(text);
            if (state != null && state.Marks != null)
                return state.Marks;

            return new List<Mark>();
        }

        public static void SaveGpx(string path, IList<Mark> marks)
        {
            File.WriteAllBytes(path, BuildGpx(marks));
        }

        public static byte[] BuildGpx(IList<Mark> marks)
        {
            var settings = new XmlWriterSettings
            {
                Indent = true,
                Encoding = new UTF8Encoding(false)
            };

            using (var memory = new MemoryStream())
            {
            using (var w = XmlWriter.Create(memory, settings))
            {
                w.WriteStartDocument();
                w.WriteStartElement("gpx", "http://www.topografix.com/GPX/1/1");
                w.WriteAttributeString("version", "1.1");
                w.WriteAttributeString("creator", "miniHomer Tool");
                w.WriteAttributeString("xmlns", "xsi", null, "http://www.w3.org/2001/XMLSchema-instance");
                w.WriteAttributeString("xsi", "schemaLocation", null,
                    "http://www.topografix.com/GPX/1/1 http://www.topografix.com/GPX/1/1/gpx.xsd");

                foreach (var m in marks)
                {
                    w.WriteStartElement("wpt");
                    w.WriteAttributeString("lat", m.Lat.ToString("0.0000000", CultureInfo.InvariantCulture));
                    w.WriteAttributeString("lon", m.Lon.ToString("0.0000000", CultureInfo.InvariantCulture));
                    w.WriteStartElement("name");
                    w.WriteString(m.Name ?? "");
                    w.WriteEndElement();
                    if (!string.IsNullOrEmpty(m.Note))
                    {
                        w.WriteStartElement("desc");
                        w.WriteString(m.Note);
                        w.WriteEndElement();
                    }
                    w.WriteStartElement("time");
                    w.WriteString((m.Created == default(DateTime) ? DateTime.UtcNow : m.Created.ToUniversalTime())
                        .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
                    w.WriteEndElement();
                    w.WriteEndElement();
                }

                w.WriteEndElement();
                w.WriteEndDocument();
            }

            return memory.ToArray();
            }
        }

        public static List<Mark> LoadGpx(string path)
        {
            var result = new List<Mark>();
            var doc = new XmlDocument();
            doc.Load(path);

            var nodes = doc.GetElementsByTagName("wpt");
            foreach (XmlNode node in nodes)
            {
                var el = node as XmlElement;
                if (el == null)
                    continue;

                double lat, lon;
                if (!double.TryParse(el.GetAttribute("lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out lat))
                    continue;
                if (!double.TryParse(el.GetAttribute("lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out lon))
                    continue;

                var mark = new Mark { Lat = lat, Lon = lon, Created = DateTime.UtcNow };
                var name = el.GetElementsByTagName("name");
                if (name.Count > 0)
                    mark.Name = name[0].InnerText;

                var desc = el.GetElementsByTagName("desc");
                if (desc.Count > 0)
                    mark.Note = desc[0].InnerText;

                mark.Alt = 0.0;

                if (string.IsNullOrEmpty(mark.Name))
                    mark.Name = "Метка";

                result.Add(mark);
            }

            return result;
        }
    }
}

