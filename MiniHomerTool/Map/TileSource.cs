using System;

namespace MiniHomerTool.Map
{
    public sealed class TileSource
    {
        public string Id { get; private set; }
        public string Name { get; private set; }
        public string Attribution { get; private set; }
        public string Template { get; private set; }
        public int MaxZoom { get; private set; }

        private TileSource(string id, string name, string template, string attribution, int maxZoom)
        {
            Id = id;
            Name = name;
            Template = template;
            Attribution = attribution;
            MaxZoom = maxZoom;
        }

        public string Url(int z, int x, int y)
        {
            return Template
                .Replace("{z}", z.ToString())
                .Replace("{x}", x.ToString())
                .Replace("{y}", y.ToString());
        }

        public static readonly TileSource Osm = new TileSource(
            "osm", "Схема (OSM)",
            "https://tile.openstreetmap.org/{z}/{x}/{y}.png",
            "© OpenStreetMap contributors", 19);

        public static readonly TileSource Satellite = new TileSource(
            "esri", "Спутник (Esri)",
            "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}",
            "Esri, Maxar, Earthstar Geographics", 19);

        public static readonly TileSource[] All = { Osm, Satellite };

        public static TileSource ById(string id)
        {
            foreach (var s in All)
                if (string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase))
                    return s;
            return Osm;
        }
    }
}
