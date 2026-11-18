using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace MiniHomerTool.Map
{
    public struct LatLng
    {
        public double Lat;
        public double Lon;

        public LatLng(double lat, double lon)
        {
            Lat = lat;
            Lon = lon;
        }
    }

    public enum MarkerKind
    {
        Device,
        Mark,
        Slot,
        Target
    }

    public sealed class MapMarker
    {
        public MarkerKind Kind;
        public double Lat;
        public double Lon;
        public string Title;
        public string Badge;
        public Color Color = Color.RoyalBlue;
        public object Tag;
        public bool Selected;
    }

    public sealed class MapClickEventArgs : EventArgs
    {
        public double Lat;
        public double Lon;
    }

    public sealed class MapCursorEventArgs : EventArgs
    {
        public double Lat;
        public double Lon;
    }

    public sealed class MarkerMoveEventArgs : EventArgs
    {
        public MapMarker Marker;
        public double Lat;
        public double Lon;
    }

    /// <summary>Карта на тайлах (Web Mercator) без внешних библиотек.</summary>
    public sealed class MapControl : Control
    {
        private const double MaxLat = 85.0511287798066;
        private const int TileSize = 256;

        private readonly List<MapMarker> _markers = new List<MapMarker>();
        private TileCache _cache;

        private int _zoom = 4;
        private double _lat = 55.751244;
        private double _lng = 37.618423;

        private bool _dragMoved;
        private Point _dragStart;
        private double _dragCenterX;
        private double _dragCenterY;
        private bool _suppressClick;

        private MapMarker _dragMarker;
        private bool _dragMarkerMoved;
        private Point _dragMarkerStart;

        private int _hoverButton = -1;
        private int _tileFailures;

        private static readonly Font LabelFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
        private static readonly Font LabelBoldFont = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular);
        private static readonly Font AttributionFont = new Font("Segoe UI", 7.5f, FontStyle.Regular);
        private static readonly Font ScaleFont = new Font("Segoe UI", 7.5f, FontStyle.Regular);

        public MapControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);

            BackColor = Color.FromArgb(232, 229, 222);
            TabStop = true;
            Source = TileSource.Osm;
        }

        public TileSource Source { get; set; }

        public int Zoom
        {
            get { return _zoom; }
            set
            {
                int max = Source != null ? Source.MaxZoom : 19;
                int z = Math.Max(2, Math.Min(max, value));
                if (z == _zoom)
                    return;
                _zoom = z;
                Invalidate();
                RaiseViewChanged();
            }
        }

        public double CenterLat
        {
            get { return _lat; }
            set
            {
                double v = Math.Max(-MaxLat, Math.Min(MaxLat, value));
                if (Math.Abs(v - _lat) < 1e-12)
                    return;
                _lat = v;
                Invalidate();
                RaiseViewChanged();
            }
        }

        public double CenterLng
        {
            get { return _lng; }
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                    return;
                _lng = NormalizeLng(value);
                Invalidate();
                RaiseViewChanged();
            }
        }

        public event EventHandler<MapMarker> MarkerClicked;
        public event EventHandler<MapClickEventArgs> MapClicked;
        public event EventHandler<MapCursorEventArgs> CursorMoved;
        public event EventHandler<MarkerMoveEventArgs> MarkerMoved;
        public event EventHandler<MarkerMoveEventArgs> MarkerMoveCompleted;
        public event EventHandler ViewChanged;

        public void AttachCache(TileCache cache)
        {
            _cache = cache;
            Invalidate();
        }

        public void SetMarkers(IEnumerable<MapMarker> markers)
        {
            _markers.Clear();
            if (markers != null)
                _markers.AddRange(markers);

            // Если набор маркеров пересобрали во время перетаскивания,
            // старый объект больше не рисуем (иначе остаётся «двойник»).
            if (_dragMarker != null && !_markers.Contains(_dragMarker))
                _dragMarker = null;

            Invalidate();
        }

        public void SetSource(TileSource source)
        {
            if (source == null || source == Source)
                return;

            Source = source;
            if (_zoom > source.MaxZoom)
                _zoom = source.MaxZoom;
            _tileFailures = 0;
            Invalidate();
            RaiseViewChanged();
        }

        public void NotifyTileFailed()
        {
            _tileFailures++;
            if (_tileFailures == 12)
                Invalidate();
        }

        public void NotifyTileLoaded()
        {
            _tileFailures = 0;
        }

        public void CenterOn(double lat, double lng, int? zoom = null)
        {
            if (zoom.HasValue)
                _zoom = Math.Max(2, Math.Min(Source.MaxZoom, zoom.Value));
            _lat = Math.Max(-MaxLat, Math.Min(MaxLat, lat));
            _lng = NormalizeLng(lng);
            Invalidate();
            RaiseViewChanged();
        }

        public void FitBounds(IEnumerable<LatLng> points, int padding = 110)
        {
            var list = points != null ? points.ToList() : new List<LatLng>();
            if (list.Count == 0)
                return;

            double minLat = list.Min(p => p.Lat);
            double maxLat = list.Max(p => p.Lat);
            double minLng = list.Min(p => p.Lon);
            double maxLng = list.Max(p => p.Lon);

            if (maxLat - minLat < 1e-6 && maxLng - minLng < 1e-6)
            {
                CenterOn(minLat, minLng, 15);
                return;
            }

            int best = 3;
            for (int z = 18; z >= 3; z--)
            {
                double w1, h1, w2, h2;
                World(minLat, minLng, z, out w1, out h1);
                World(maxLat, maxLng, z, out w2, out h2);
                if (Math.Abs(w2 - w1) <= Width - padding && Math.Abs(h2 - h1) <= Height - padding)
                {
                    best = z;
                    break;
                }
            }

            _zoom = Math.Min(best, Source.MaxZoom);
            _lat = (minLat + maxLat) / 2.0;
            _lng = NormalizeLng((minLng + maxLng) / 2.0);
            Invalidate();
            RaiseViewChanged();
        }

        public LatLng ScreenToLatLng(Point p)
        {
            double cx, cy;
            World(_lat, _lng, _zoom, out cx, out cy);
            return FromWorld(cx + (p.X - Width / 2.0), cy + (p.Y - Height / 2.0));
        }

        public PointF LatLngToScreen(double lat, double lng)
        {
            double cx, cy, wx, wy;
            World(_lat, _lng, _zoom, out cx, out cy);
            World(lat, lng, _zoom, out wx, out wy);
            return new PointF(
                (float)(wx - cx + Width / 2.0),
                (float)(wy - cy + Height / 2.0));
        }

        private void RaiseViewChanged()
        {
            var h = ViewChanged;
            if (h != null)
                h(this, EventArgs.Empty);
        }

        private static double NormalizeLng(double lng)
        {
            while (lng > 180.0) lng -= 360.0;
            while (lng < -180.0) lng += 360.0;
            return lng;
        }

        private static void World(double lat, double lon, int zoom, out double x, out double y)
        {
            double size = TileSize * (1 << zoom);
            double latRad = Math.Max(-MaxLat, Math.Min(MaxLat, lat)) * Math.PI / 180.0;
            x = (lon + 180.0) / 360.0 * size;
            y = (1.0 - Math.Log(Math.Tan(latRad) + 1.0 / Math.Cos(latRad)) / Math.PI) / 2.0 * size;
        }

        private LatLng FromWorld(double x, double y)
        {
            double size = TileSize * (1 << _zoom);
            double lon = x / size * 360.0 - 180.0;
            double n = Math.PI - 2.0 * Math.PI * y / size;
            double lat = 180.0 / Math.PI * Math.Atan(0.5 * (Math.Exp(n) - Math.Exp(-n)));
            return new LatLng(lat, NormalizeLng(lon));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            DrawTiles(g);
            DrawMarkers(g);
            DrawScale(g);
            DrawAttribution(g);
            DrawButtons(g);

            if (_tileFailures >= 12)
            {
                string text = "Карта не загружается — проверьте подключение к интернету";
                using (var font = new Font("Segoe UI", 9f))
                using (var brush = new SolidBrush(Color.FromArgb(190, 60, 60, 60)))
                {
                    var size = g.MeasureString(text, font);
                    g.DrawString(text, font, brush,
                        (Width - size.Width) / 2f, Height - 48 - size.Height);
                }
            }

            base.OnPaint(e);
        }

        private void DrawTiles(Graphics g)
        {
            using (var bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, ClientRectangle);

            if (_cache == null || Source == null)
                return;

            double cx, cy;
            World(_lat, _lng, _zoom, out cx, out cy);

            double left = cx - Width / 2.0;
            double top = cy - Height / 2.0;

            int count = 1 << _zoom;
            int x0 = (int)Math.Floor(left / TileSize);
            int x1 = (int)Math.Floor((left + Width) / TileSize);
            int y0 = (int)Math.Floor(top / TileSize);
            int y1 = (int)Math.Floor((top + Height) / TileSize);

            using (var empty = new SolidBrush(Color.FromArgb(233, 230, 223)))
            {
                for (int tx = x0; tx <= x1; tx++)
                {
                    int xm = ((tx % count) + count) % count;
                    int sx = (int)Math.Round(tx * TileSize - left);

                    for (int ty = y0; ty <= y1; ty++)
                    {
                        if (ty < 0 || ty >= count)
                            continue;

                        int sy = (int)Math.Round(ty * TileSize - top);
                        var key = new TileKey(Source.Id, _zoom, xm, ty);
                        var bmp = _cache.Get(key);

                        if (bmp != null)
                        {
                            g.DrawImage(bmp, new Rectangle(sx, sy, TileSize, TileSize));
                        }
                        else
                        {
                            g.FillRectangle(empty, sx, sy, TileSize, TileSize);
                            _cache.Request(key);
                        }
                    }
                }
            }
        }

        private void DrawMarkers(Graphics g)
        {
            foreach (var m in _markers)
            {
                if (m.Kind != MarkerKind.Device)
                    continue;
                DrawDevice(g, m);
            }

            foreach (var m in _markers)
            {
                if (m.Kind != MarkerKind.Mark || m == _dragMarker)
                    continue;
                DrawMarkPin(g, m);
            }

            foreach (var m in _markers)
            {
                if (m.Kind != MarkerKind.Slot || m == _dragMarker)
                    continue;
                DrawSlotPin(g, m);
            }

            foreach (var m in _markers)
            {
                if (m.Kind != MarkerKind.Target)
                    continue;
                DrawTarget(g, m);
            }

            if (_dragMarker != null)
            {
                if (_dragMarker.Kind == MarkerKind.Slot)
                    DrawSlotPin(g, _dragMarker);
                else
                    DrawMarkPin(g, _dragMarker);

                DrawDragTooltip(g);
            }
        }

        private void DrawDragTooltip(Graphics g)
        {
            var p = LatLngToScreen(_dragMarker.Lat, _dragMarker.Lon);
            string text = _dragMarker.Lat.ToString("0.000000", CultureInfo.InvariantCulture) + ", " +
                          _dragMarker.Lon.ToString("0.000000", CultureInfo.InvariantCulture);

            var size = g.MeasureString(text, LabelBoldFont);
            float x = Math.Max(6, Math.Min(Width - size.Width - 16, p.X + 16));
            float y = Math.Max(6, p.Y - 58);

            var rect = new RectangleF(x - 6, y - 3, size.Width + 12, size.Height + 6);
            using (var path = RoundedRect(Rectangle.Round(rect), 6))
            using (var brush = new SolidBrush(Color.FromArgb(225, 28, 34, 42)))
                g.FillPath(brush, path);

            using (var brush = new SolidBrush(Color.White))
                g.DrawString(text, LabelBoldFont, brush, x, y);
        }

        private void DrawDevice(Graphics g, MapMarker m)
        {
            var p = LatLngToScreen(m.Lat, m.Lon);
            if (!VisiblePoint(p))
                return;

            var color = Color.FromArgb(27, 158, 75);

            using (var halo = new SolidBrush(Color.FromArgb(40, 27, 158, 75)))
                g.FillEllipse(halo, p.X - 16, p.Y - 16, 32, 32);

            using (var pen = new Pen(Color.White, 3f))
                g.DrawEllipse(pen, p.X - 8, p.Y - 8, 16, 16);
            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, p.X - 6, p.Y - 6, 12, 12);

            DrawLabel(g, "прибор", p.X + 12, p.Y - 8, LabelFont, color);
        }

        private void DrawSlotPin(Graphics g, MapMarker m)
        {
            var p = LatLngToScreen(m.Lat, m.Lon);
            if (!VisiblePoint(p))
                return;

            DrawPin(g, p.X, p.Y, m.Color, m.Badge, m.Selected, 11f);
            DrawPinLabel(g, m.Title, p, p.Y - 34, LabelBoldFont, Color.FromArgb(45, 52, 60));
        }

        private void DrawMarkPin(Graphics g, MapMarker m)
        {
            var p = LatLngToScreen(m.Lat, m.Lon);
            if (!VisiblePoint(p))
                return;

            DrawPin(g, p.X, p.Y, m.Color, null, m.Selected, 8.5f);
            DrawPinLabel(g, m.Title, p, p.Y - 28, LabelFont, Color.FromArgb(60, 66, 74));
        }

        private void DrawTarget(Graphics g, MapMarker m)
        {
            var p = LatLngToScreen(m.Lat, m.Lon);
            if (!VisiblePoint(p))
                return;

            var color = Color.FromArgb(255, 106, 0);

            using (var pen = new Pen(Color.FromArgb(70, color), 8f))
                g.DrawEllipse(pen, p.X - 15, p.Y - 15, 30, 30);

            using (var pen = new Pen(color, 2.5f))
                g.DrawEllipse(pen, p.X - 11, p.Y - 11, 22, 22);

            using (var pen = new Pen(color, 2f))
            {
                g.DrawLine(pen, p.X - 18, p.Y, p.X - 13, p.Y);
                g.DrawLine(pen, p.X + 13, p.Y, p.X + 18, p.Y);
                g.DrawLine(pen, p.X, p.Y - 18, p.X, p.Y - 13);
                g.DrawLine(pen, p.X, p.Y + 13, p.X, p.Y + 18);
            }

            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, p.X - 3, p.Y - 3, 6, 6);
        }

        private static void DrawPin(Graphics g, float x, float y, Color color, string badge, bool selected, float r)
        {
            float cy = y - r - 9f;

            using (var shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            {
                g.FillEllipse(shadow, x - r + 2, cy - r + 3, 2 * r, 2 * r);
                g.FillPolygon(shadow, new[]
                {
                    new PointF(x - r * 0.62f + 2, y - 16 + 3),
                    new PointF(x + r * 0.62f + 2, y - 16 + 3),
                    new PointF(x + 2, y + 3)
                });
            }

            using (var brush = new SolidBrush(color))
            {
                g.FillPolygon(brush, new[]
                {
                    new PointF(x - r * 0.62f, y - 16),
                    new PointF(x + r * 0.62f, y - 16),
                    new PointF(x, y)
                });
                g.FillEllipse(brush, x - r, cy - r, 2 * r, 2 * r);
            }

            using (var pen = new Pen(Color.White, selected ? 3f : 2f))
                g.DrawEllipse(pen, x - r, cy - r, 2 * r, 2 * r);

            if (selected)
            {
                using (var pen = new Pen(color, 1.5f))
                    g.DrawEllipse(pen, x - r - 4, cy - r - 4, 2 * r + 8, 2 * r + 8);
            }

            if (!string.IsNullOrEmpty(badge))
            {
                using (var font = new Font("Segoe UI", r > 10 ? 8.5f : 7f, FontStyle.Bold))
                using (var brush = new SolidBrush(Color.White))
                {
                    var size = g.MeasureString(badge, font);
                    g.DrawString(badge, font, brush,
                        x - size.Width / 2f + 0.5f, cy - size.Height / 2f + 1f);
                }
            }
        }

        private void DrawPinLabel(Graphics g, string text, PointF point, float top, Font font, Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;

            if (point.X < 0 || point.Y < 0 || point.X > Width || point.Y > Height)
                return;

            var size = g.MeasureString(text, font);
            float x = point.X + 15;
            if (x + size.Width > Width - 6)
                x = point.X - 15 - size.Width;

            float y = Math.Max(4, Math.Min(Height - size.Height - 4, top));
            DrawLabel(g, text, x, y, font, color);
        }

        private static void DrawLabel(Graphics g, string text, float x, float y, Font font, Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;

            var size = g.MeasureString(text, font);
            using (var bg = new SolidBrush(Color.FromArgb(225, 255, 255, 255)))
                g.FillRectangle(bg, x - 2, y - 1, size.Width + 4, size.Height + 2);
            using (var brush = new SolidBrush(color))
                g.DrawString(text, font, brush, x, y);
        }

        private bool VisiblePoint(PointF p)
        {
            return p.X > -60 && p.Y > -60 && p.X < Width + 60 && p.Y < Height + 60;
        }

        private void DrawScale(Graphics g)
        {
            if (Source == null)
                return;

            double mPerPx = 156543.03392 * Math.Cos(_lat * Math.PI / 180.0) / (1 << _zoom);
            if (mPerPx <= 0)
                return;

            double nice = NiceDistance(mPerPx * 110);
            int px = (int)Math.Round(nice / mPerPx);
            if (px < 30 || px > 160)
                return;

            int x = 16;
            int y = Height - 24;

            using (var pen = new Pen(Color.FromArgb(120, 30, 35, 40), 2f))
            {
                g.DrawLine(pen, x, y, x + px, y);
                g.DrawLine(pen, x, y - 5, x, y + 3);
                g.DrawLine(pen, x + px, y - 5, x + px, y + 3);
            }

            using (var brush = new SolidBrush(Color.FromArgb(160, 30, 35, 40)))
            {
                string label = FormatDistance(nice);
                var size = g.MeasureString(label, ScaleFont);
                g.DrawString(label, ScaleFont, brush, x, y - size.Height - 3);
            }
        }

        private static double NiceDistance(double meters)
        {
            double exp = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(1, meters))));
            double f = meters / exp;
            double n = f >= 5 ? 5 : f >= 2 ? 2 : 1;
            return n * exp;
        }

        private static string FormatDistance(double meters)
        {
            if (meters >= 1000)
                return (meters / 1000.0).ToString("0.#") + " км";
            return meters.ToString("0") + " м";
        }

        private void DrawAttribution(Graphics g)
        {
            if (Source == null || string.IsNullOrEmpty(Source.Attribution))
                return;

            string text = Source.Attribution;
            var size = g.MeasureString(text, AttributionFont);
            float x = Width - size.Width - 12;
            float y = Height - size.Height - 8;

            using (var bg = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                g.FillRectangle(bg, x - 4, y - 1, size.Width + 8, size.Height + 2);
            using (var brush = new SolidBrush(Color.FromArgb(150, 40, 45, 50)))
                g.DrawString(text, AttributionFont, brush, x, y);
        }

        private static readonly MapButton[] Buttons =
        {
            MapButton.ZoomIn, MapButton.ZoomOut, MapButton.Fit, MapButton.Locate
        };

        private Rectangle ButtonRect(int index)
        {
            return new Rectangle(Width - 48, 12 + index * 40, 34, 34);
        }

        private void DrawButtons(Graphics g)
        {
            for (int i = 0; i < Buttons.Length; i++)
            {
                var r = ButtonRect(i);
                bool hover = _hoverButton == i;

                using (var path = RoundedRect(r, 8))
                {
                    using (var brush = new SolidBrush(hover ? Color.FromArgb(240, 244, 250) : Color.FromArgb(252, 253, 255)))
                        g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(210, 216, 224), 1f))
                        g.DrawPath(pen, path);
                }

                DrawButtonIcon(g, r, Buttons[i], Color.FromArgb(55, 65, 78));
            }
        }

        private static void DrawButtonIcon(Graphics g, Rectangle r, MapButton button, Color color)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;

            using (var pen = new Pen(color, 1.7f))
            {
                switch (button)
                {
                    case MapButton.ZoomIn:
                        g.DrawLine(pen, cx - 7, cy, cx + 7, cy);
                        g.DrawLine(pen, cx, cy - 7, cx, cy + 7);
                        break;

                    case MapButton.ZoomOut:
                        g.DrawLine(pen, cx - 7, cy, cx + 7, cy);
                        break;

                    case MapButton.Fit:
                        {
                            g.DrawRectangle(pen, cx - 4, cy - 4, 8, 8);
                            float d = 4f;
                            float o = 10f;

                            DrawExpandArrow(g, pen, cx - d, cy - d, cx - o, cy - o);
                            DrawExpandArrow(g, pen, cx + d, cy - d, cx + o, cy - o);
                            DrawExpandArrow(g, pen, cx - d, cy + d, cx - o, cy + o);
                            DrawExpandArrow(g, pen, cx + d, cy + d, cx + o, cy + o);
                            break;
                        }

                    case MapButton.Locate:
                        g.DrawEllipse(pen, cx - 8, cy - 8, 16, 16);
                        g.DrawLine(pen, cx - 11, cy, cx - 5, cy);
                        g.DrawLine(pen, cx + 5, cy, cx + 11, cy);
                        g.DrawLine(pen, cx, cy - 11, cx, cy - 5);
                        g.DrawLine(pen, cx, cy + 5, cx, cy + 11);
                        using (var brush = new SolidBrush(color))
                            g.FillEllipse(brush, cx - 2, cy - 2, 4, 4);
                        break;
                }
            }
        }

        private static void DrawExpandArrow(Graphics g, Pen pen, float x1, float y1, float x2, float y2)
        {
            g.DrawLine(pen, x1, y1, x2, y2);

            float dx = x2 - x1;
            float dy = y2 - y1;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f)
                return;

            dx /= len;
            dy /= len;
            float px = -dy;
            float py = dx;

            g.DrawLine(pen, x2, y2, x2 - dx * 3f + px * 2.5f, y2 - dy * 3f + py * 2.5f);
            g.DrawLine(pen, x2, y2, x2 - dx * 3f - px * 2.5f, y2 - dy * 3f - py * 2.5f);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();

            if (e.Button != MouseButtons.Left)
                return;

            for (int i = 0; i < Buttons.Length; i++)
            {
                if (ButtonRect(i).Contains(e.Location))
                {
                    ActivateButton(Buttons[i]);
                    _suppressClick = true;
                    return;
                }
            }

            var hit = HitTestMarker(e.Location);
            if (hit != null)
            {
                _dragMarker = hit;
                _dragMarkerStart = e.Location;
                _dragMarkerMoved = false;
                _dragStart = Point.Empty;
                Capture = true;
                Cursor = Cursors.SizeAll;
                return;
            }

            _dragMoved = false;
            _dragStart = e.Location;

            double cx, cy;
            World(_lat, _lng, _zoom, out cx, out cy);
            _dragCenterX = cx;
            _dragCenterY = cy;
        }

        private MapMarker HitTestMarker(Point p)
        {
            for (int i = _markers.Count - 1; i >= 0; i--)
            {
                var m = _markers[i];
                if (m.Kind == MarkerKind.Device || m.Kind == MarkerKind.Target)
                    continue;

                var pos = LatLngToScreen(m.Lat, m.Lon);
                float cy = pos.Y - (m.Kind == MarkerKind.Slot ? 20f : 17.5f);
                double dx = pos.X - p.X;
                double dy = cy - p.Y;
                if (dx * dx + dy * dy <= 14.0 * 14.0)
                    return m;
            }

            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_dragMarker != null && e.Button == MouseButtons.Left)
            {
                if (!_dragMarkerMoved)
                {
                    int mdx = e.X - _dragMarkerStart.X;
                    int mdy = e.Y - _dragMarkerStart.Y;
                    if (Math.Abs(mdx) > 3 || Math.Abs(mdy) > 3)
                        _dragMarkerMoved = true;
                }

                if (_dragMarkerMoved)
                {
                    var target = ScreenToLatLng(e.Location);
                    double lat = Math.Max(-MaxLat, Math.Min(MaxLat, target.Lat));
                    _dragMarker.Lat = lat;
                    _dragMarker.Lon = target.Lon;
                    Invalidate();

                    var handler = MarkerMoved;
                    if (handler != null)
                        handler(this, new MarkerMoveEventArgs
                        {
                            Marker = _dragMarker,
                            Lat = lat,
                            Lon = target.Lon
                        });
                }

                Cursor = Cursors.SizeAll;

                var dragPos = ScreenToLatLng(e.Location);
                var cursorHandler = CursorMoved;
                if (cursorHandler != null)
                    cursorHandler(this, new MapCursorEventArgs { Lat = dragPos.Lat, Lon = dragPos.Lon });
                return;
            }

            var cursor = Cursors.Default;
            int hover = -1;
            for (int i = 0; i < Buttons.Length; i++)
            {
                if (ButtonRect(i).Contains(e.Location))
                {
                    hover = i;
                    cursor = Cursors.Hand;
                    break;
                }
            }

            if (hover != _hoverButton)
            {
                _hoverButton = hover;
                Invalidate();
            }

            if (e.Button == MouseButtons.Left && !_suppressClick && _dragStart != Point.Empty)
            {
                int dx = e.X - _dragStart.X;
                int dy = e.Y - _dragStart.Y;
                if (!_dragMoved && (Math.Abs(dx) > 3 || Math.Abs(dy) > 3))
                {
                    _dragMoved = true;
                }

                if (_dragMoved)
                {
                    var ll = FromWorld(_dragCenterX - dx, _dragCenterY - dy);
                    _lat = Math.Max(-MaxLat, Math.Min(MaxLat, ll.Lat));
                    _lng = ll.Lon;
                    Invalidate();
                    cursor = Cursors.Hand;
                }
            }

            Cursor = cursor;

            var pos = ScreenToLatLng(e.Location);
            var h = CursorMoved;
            if (h != null)
                h(this, new MapCursorEventArgs { Lat = pos.Lat, Lon = pos.Lon });
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (_dragMarker != null)
            {
                var marker = _dragMarker;
                bool moved = _dragMarkerMoved;
                _dragMarker = null;
                _dragMarkerMoved = false;
                Capture = false;
                Cursor = Cursors.Default;

                if (moved)
                {
                    var handler = MarkerMoveCompleted;
                    if (handler != null)
                        handler(this, new MarkerMoveEventArgs
                        {
                            Marker = marker,
                            Lat = marker.Lat,
                            Lon = marker.Lon
                        });
                }
                else
                {
                    var clickHandler = MarkerClicked;
                    if (clickHandler != null)
                        clickHandler(this, marker);
                }
                return;
            }

            if (_suppressClick)
            {
                _suppressClick = false;
                _dragStart = Point.Empty;
                return;
            }

            bool wasDrag = _dragMoved;
            _dragMoved = false;
            _dragStart = Point.Empty;

            if (e.Button != MouseButtons.Left)
                return;

            if (wasDrag)
            {
                RaiseViewChanged();
                return;
            }

            for (int i = _markers.Count - 1; i >= 0; i--)
            {
                var m = _markers[i];
                if (m.Kind == MarkerKind.Device || m.Kind == MarkerKind.Target)
                    continue;

                var p = LatLngToScreen(m.Lat, m.Lon);
                float cy = p.Y - (m.Kind == MarkerKind.Slot ? 20f : 17.5f);
                double dist = Math.Sqrt((p.X - e.X) * (p.X - e.X) + (cy - e.Y) * (cy - e.Y));
                if (dist <= 14.0)
                {
                    var h = MarkerClicked;
                    if (h != null)
                        h(this, m);
                    return;
                }
            }

            var pos = ScreenToLatLng(e.Location);
            var clicked = MapClicked;
            if (clicked != null)
                clicked(this, new MapClickEventArgs { Lat = pos.Lat, Lon = pos.Lon });
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);

            if (_dragMarker == null || Capture)
                return;

            var marker = _dragMarker;
            bool moved = _dragMarkerMoved;
            _dragMarker = null;
            _dragMarkerMoved = false;
            Cursor = Cursors.Default;

            if (moved)
            {
                var handler = MarkerMoveCompleted;
                if (handler != null)
                    handler(this, new MarkerMoveEventArgs
                    {
                        Marker = marker,
                        Lat = marker.Lat,
                        Lon = marker.Lon
                    });
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverButton != -1)
            {
                _hoverButton = -1;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);

            int direction = e.Delta > 0 ? 1 : -1;
            ZoomAt(e.Location, direction);
        }

        private void ZoomAt(Point anchor, int direction)
        {
            int max = Source != null ? Source.MaxZoom : 19;
            int target = Math.Max(2, Math.Min(max, _zoom + direction));
            if (target == _zoom)
                return;

            var before = ScreenToLatLng(anchor);
            _zoom = target;

            double wx, wy;
            World(before.Lat, before.Lon, _zoom, out wx, out wy);
            double left = wx - anchor.X;
            double top = wy - anchor.Y;

            var center = FromWorld(left + Width / 2.0, top + Height / 2.0);
            _lat = Math.Max(-MaxLat, Math.Min(MaxLat, center.Lat));
            _lng = center.Lon;

            Invalidate();
            RaiseViewChanged();
        }

        private void ActivateButton(MapButton button)
        {
            switch (button)
            {
                case MapButton.ZoomIn:
                    ZoomAt(new Point(Width / 2, Height / 2), 1);
                    break;

                case MapButton.ZoomOut:
                    ZoomAt(new Point(Width / 2, Height / 2), -1);
                    break;

                case MapButton.Fit:
                    FitBounds(_markers.Where(m => m.Kind != MarkerKind.Device && m.Kind != MarkerKind.Target)
                        .Select(m => new LatLng(m.Lat, m.Lon)));
                    break;

                case MapButton.Locate:
                    var device = _markers.FirstOrDefault(m => m.Kind == MarkerKind.Device);
                    if (device != null)
                        CenterOn(device.Lat, device.Lon, 15);
                    break;
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            double cx, cy;
            World(_lat, _lng, _zoom, out cx, out cy);

            switch (e.KeyCode)
            {
                case Keys.Left:
                    PanBy(-80, 0, cx, cy);
                    e.Handled = true;
                    break;
                case Keys.Right:
                    PanBy(80, 0, cx, cy);
                    e.Handled = true;
                    break;
                case Keys.Up:
                    PanBy(0, -80, cx, cy);
                    e.Handled = true;
                    break;
                case Keys.Down:
                    PanBy(0, 80, cx, cy);
                    e.Handled = true;
                    break;
                case Keys.Add:
                case Keys.Oemplus:
                    ZoomAt(new Point(Width / 2, Height / 2), 1);
                    e.Handled = true;
                    break;
                case Keys.Subtract:
                case Keys.OemMinus:
                    ZoomAt(new Point(Width / 2, Height / 2), -1);
                    e.Handled = true;
                    break;
            }
        }

        private void PanBy(double dx, double dy, double cx, double cy)
        {
            var ll = FromWorld(cx + dx, cy + dy);
            _lat = Math.Max(-MaxLat, Math.Min(MaxLat, ll.Lat));
            _lng = ll.Lon;
            Invalidate();
            RaiseViewChanged();
        }

        private enum MapButton
        {
            ZoomIn,
            ZoomOut,
            Fit,
            Locate
        }
    }
}

