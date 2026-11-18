using System;

namespace MiniHomerTool.Core
{
    /// <summary>Загрузка пяти точек из GPX.</summary>
    internal static class PointImporter
    {
        private static readonly string[] DefaultNames = { "Дом", "Машина", "Лодка", "Сердце", "Бар" };

        public static PoiPoint[] Load(string path, string[] slotNames)
        {
            if (!path.EndsWith(".gpx", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException("Поддерживается только формат GPX (.gpx).");

            return LoadGpx(path, slotNames ?? DefaultNames);
        }

        private static PoiPoint[] LoadGpx(string path, string[] slotNames)
        {
            var marks = PointFile.LoadGpx(path);
            var result = new PoiPoint[5];
            int next = 0;

            foreach (var mark in marks)
            {
                int index = -1;
                for (int i = 0; i < slotNames.Length && i < 5; i++)
                {
                    if (string.Equals(slotNames[i], mark.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        index = i;
                        break;
                    }
                }

                if (index < 0)
                {
                    while (next < 5 && result[next] != null)
                        next++;

                    if (next >= 5)
                        break;

                    index = next;
                }

                if (result[index] != null)
                    continue;

                result[index] = new PoiPoint
                {
                    Present = true,
                    Lat = mark.Lat,
                    Lon = mark.Lon,
                    Alt = mark.Alt
                };
            }

            return result;
        }
    }
}
