using System;

namespace MiniHomerTool.Core
{
    /// <summary>Геодезические преобразования WGS-84 (как в прошивке SkyTraq).</summary>
    internal static class GeoMath
    {
        public const double A = 6378137.0;
        public const double E2 = 6.69437999014e-3;
        private const double CB = 6356752.31424518;

        public static void LlaToEcef(double lat, double lon, double alt, out double x, out double y, out double z)
        {
            double llat = lat * Math.PI / 180.0;
            double llng = lon * Math.PI / 180.0;
            double s = Math.Sin(llat);
            double n = A / Math.Sqrt(1.0 - E2 * s * s);
            x = (n + alt) * Math.Cos(llat) * Math.Cos(llng);
            y = (n + alt) * Math.Cos(llat) * Math.Sin(llng);
            z = (n * (1.0 - E2) + alt) * Math.Sin(llat);
        }

        public static void EcefToLla(double x, double y, double z, out double lat, out double lon, out double alt)
        {
            double ce2 = (A * A - CB * CB) / (A * A);
            double ce_2 = (A * A - CB * CB) / (CB * CB);
            double ap = Math.Sqrt(x * x + y * y);
            if (ap < 1e-6)
            {
                lat = 0.0;
                lon = 0.0;
                alt = Math.Abs(z) - CB;
                return;
            }

            double ath = Math.Atan2(z * A, ap * CB);
            double s = Math.Sin(ath);
            double c = Math.Cos(ath);
            lat = Math.Atan2(z + ce_2 * CB * s * s * s, ap - ce2 * A * c * c * c);
            lon = Math.Atan2(y, x);
            alt = ap / Math.Cos(lat) - A / Math.Sqrt(1.0 - ce2 * Math.Sin(lat) * Math.Sin(lat));

            lat = lat * 180.0 / Math.PI;
            lon = lon * 180.0 / Math.PI;
        }

        /// <summary>Расстояние по большому кругу, метры.</summary>
        public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
        {
            const double r = 6371000.0;
            double dLat = (lat2 - lat1) * Math.PI / 180.0;
            double dLon = (lon2 - lon1) * Math.PI / 180.0;
            double a = Math.Sin(dLat / 2.0) * Math.Sin(dLat / 2.0) +
                       Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                       Math.Sin(dLon / 2.0) * Math.Sin(dLon / 2.0);
            return 2.0 * r * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        /// <summary>Азимут от точки 1 к точке 2, градусы (0 = север).</summary>
        public static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
        {
            double p1 = lat1 * Math.PI / 180.0;
            double p2 = lat2 * Math.PI / 180.0;
            double dl = (lon2 - lon1) * Math.PI / 180.0;
            double y = Math.Sin(dl) * Math.Cos(p2);
            double x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
            double brg = Math.Atan2(y, x) * 180.0 / Math.PI;
            return (brg + 360.0) % 360.0;
        }
    }
}
