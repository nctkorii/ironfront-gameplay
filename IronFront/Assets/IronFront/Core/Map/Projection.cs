using System;

namespace IronFront.Core.Map
{
    /// <summary>
    /// Miller cylindrical projection of East Asia (68°E–150°E, 11°S–56°N: Tashkent to Hokkaido, Lake Baikal to Java)
    /// onto a fixed pixel grid shared by the province bitmap, the heightmap and the 3D world (x right, y down; one pixel
    /// = <see cref="WorldPerPx"/> world units). The frame is regional, so the map does not wrap east–west.
    /// </summary>
    public static class Projection
    {
        public const double LonWest = 68;
        public const double LonEast = 150;
        public const double LatTop = 56;
        public const double LatBottom = -11;
        /// <summary>A world map wraps at the date line; this regional frame does not.</summary>
        public const bool Wraps = false;
        public const int W = 3072;
        const double Deg = Math.PI / 180;

        public static double MillerY(double lat) => 1.25 * Math.Log(Math.Tan(Math.PI / 4 + 0.4 * lat * Deg));

        static readonly double YTop = MillerY(LatTop);
        static readonly double YBottom = MillerY(LatBottom);
        public static readonly double PxPerRad = W / ((LonEast - LonWest) * Deg);
        public static readonly int H = (int)Math.Ceiling((YTop - YBottom) * PxPerRad / 2) * 2;

        /// <summary>
        /// World units per pixel, chosen so that a world unit is the same distance on the ground (≈ 98 km) as on the
        /// 4096-pixel world map the art and camera were tuned for: figures, towns and heights keep their physical size.
        /// </summary>
        public static readonly float WorldPerPx = (float)(0.1 * ((LonEast - LonWest) / W) / (360.0 / 4096));
        public static float WorldW => W * WorldPerPx;
        public static float WorldH => H * WorldPerPx;

        public static void Project(double lon, double lat, out double x, out double y)
        {
            x = (lon - LonWest) / (LonEast - LonWest) * W;
            y = (YTop - MillerY(Math.Max(-89, Math.Min(89, lat)))) * PxPerRad;
        }

        public static void Unproject(double x, double y, out double lon, out double lat)
        {
            lon = LonWest + x / W * (LonEast - LonWest);
            double my = YTop - y / PxPerRad;
            lat = (Math.Atan(Math.Exp(my / 1.25)) - Math.PI / 4) / 0.4 / Deg;
        }

        /// <summary>Whether a geographic point falls inside the map's frame.</summary>
        public static bool Inside(double lon, double lat) => lon >= LonWest && lon <= LonEast && lat >= LatBottom && lat <= LatTop;

        /// <summary>Great-circle distance in km.</summary>
        public static double Haversine(double lat1, double lon1, double lat2, double lon2)
        {
            double dLat = (lat2 - lat1) * Deg, dLon = (lon2 - lon1) * Deg;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Deg) * Math.Cos(lat2 * Deg) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        /// <summary>Horizontal pixel distance (across the date line when the map wraps).</summary>
        public static double WrapDx(double ax, double bx)
        {
            double dx = bx - ax;
            if (!Wraps) return dx;
            if (dx > W / 2.0) dx -= W;
            else if (dx < -W / 2.0) dx += W;
            return dx;
        }

        /// <summary>
        /// A column index brought onto the map: wrapped round on a world map; on a regional map, -1 when it falls off
        /// either edge (callers skip it).
        /// </summary>
        public static int Col(int x, int w)
        {
            if (Wraps) return ((x % w) + w) % w;
            return x >= 0 && x < w ? x : -1;
        }
    }
}
