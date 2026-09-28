using System;

namespace IronFront.Core.Map
{
    /// <summary>
    /// Miller cylindrical projection onto a fixed pixel grid shared by the province bitmap,
    /// the heightmap and the 3D world (x right, y down; one pixel = <see cref="WorldPerPx"/> world units).
    /// </summary>
    public static class Projection
    {
        public const int W = 4096;
        public const double LatTop = 80;
        public const double LatBottom = -58;
        const double Deg = Math.PI / 180;

        public static double MillerY(double lat) => 1.25 * Math.Log(Math.Tan(Math.PI / 4 + 0.4 * lat * Deg));

        static readonly double YTop = MillerY(LatTop);
        static readonly double YBottom = MillerY(LatBottom);
        public static readonly double PxPerRad = W / (2 * Math.PI);
        public static readonly int H = (int)Math.Ceiling((YTop - YBottom) * PxPerRad / 2) * 2;

        public const float WorldPerPx = 0.1f;
        public static float WorldW => W * WorldPerPx;
        public static float WorldH => H * WorldPerPx;

        public static void Project(double lon, double lat, out double x, out double y)
        {
            x = (lon + 180) / 360 * W;
            y = (YTop - MillerY(Math.Max(-89, Math.Min(89, lat)))) * PxPerRad;
        }

        public static void Unproject(double x, double y, out double lon, out double lat)
        {
            lon = x / W * 360 - 180;
            double my = YTop - y / PxPerRad;
            lat = (Math.Atan(Math.Exp(my / 1.25)) - Math.PI / 4) / 0.4 / Deg;
        }

        /// <summary>Great-circle distance in km.</summary>
        public static double Haversine(double lat1, double lon1, double lat2, double lon2)
        {
            double dLat = (lat2 - lat1) * Deg, dLon = (lon2 - lon1) * Deg;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Deg) * Math.Cos(lat2 * Deg) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        /// <summary>Horizontal pixel distance accounting for the east-west wrap.</summary>
        public static double WrapDx(double ax, double bx)
        {
            double dx = bx - ax;
            if (dx > W / 2.0) dx -= W;
            else if (dx < -W / 2.0) dx += W;
            return dx;
        }
    }
}
