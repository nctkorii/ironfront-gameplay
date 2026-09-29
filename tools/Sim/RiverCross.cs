using System;
using System.Collections.Generic;
using System.Linq;
using IronFront.Core.Map;
using IronFront.Core.Util;

namespace IronFront.Tools
{
    /// <summary>
    /// Which road links cross a major river: the route between two provinces is tested against the Natural Earth
    /// river centrelines (scale rank ≤ 5: the Rhine, the Danube, the Vistula, the Marne…). The engine makes attacks
    /// across them harder and crossings slower.
    /// </summary>
    public static class RiverCross
    {
        const int Cell = 32;

        public static List<(int a, int b)> Find(MapData map, List<object> rivers, List<(int a, int b, float[] pts)> routes, int maxRank = 5)
        {
            // bucket the river segments on a coarse grid
            var buckets = new Dictionary<int, List<(float x0, float y0, float x1, float y1)>>();
            int W = map.Width;
            int gw = W / Cell + 1;
            foreach (var ro in rivers)
            {
                var r = (Dictionary<string, object>)ro;
                if ((int)Json.Num(r["rank"]) > maxRank) continue;
                var pts = ((List<object>)r["pts"]).Select(Json.Num).ToArray();
                for (int i = 2; i + 1 < pts.Length; i += 2)
                {
                    float x0 = (float)pts[i - 2], y0 = (float)pts[i - 1], x1 = (float)pts[i], y1 = (float)pts[i + 1];
                    if (Math.Abs(x1 - x0) > W / 2) continue;
                    int cx0 = (int)Math.Floor(Math.Min(x0, x1) / Cell), cx1 = (int)Math.Floor(Math.Max(x0, x1) / Cell);
                    int cy0 = (int)Math.Floor(Math.Min(y0, y1) / Cell), cy1 = (int)Math.Floor(Math.Max(y0, y1) / Cell);
                    for (int cy = cy0; cy <= cy1; cy++)
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            int k = cy * gw + ((cx % gw) + gw) % gw;
                            if (!buckets.TryGetValue(k, out var l)) buckets[k] = l = new List<(float, float, float, float)>();
                            l.Add((x0, y0, x1, y1));
                        }
                }
            }
            var o = new List<(int, int)>();
            foreach (var (a, b, pts) in routes)
            {
                bool hit = false;
                for (int i = 2; i + 1 < pts.Length && !hit; i += 2)
                {
                    float x0 = pts[i - 2], y0 = pts[i - 1], x1 = pts[i], y1 = pts[i + 1];
                    int cx0 = (int)Math.Floor(Math.Min(x0, x1) / Cell), cx1 = (int)Math.Floor(Math.Max(x0, x1) / Cell);
                    int cy0 = (int)Math.Floor(Math.Min(y0, y1) / Cell), cy1 = (int)Math.Floor(Math.Max(y0, y1) / Cell);
                    for (int cy = cy0; cy <= cy1 && !hit; cy++)
                        for (int cx = cx0; cx <= cx1 && !hit; cx++)
                        {
                            int k = cy * gw + ((cx % gw) + gw) % gw;
                            if (!buckets.TryGetValue(k, out var l)) continue;
                            // unwrap the route segment to the river's copy of the world
                            foreach (var s in l)
                            {
                                float shift = (float)Math.Round((s.x0 - x0) / W) * W;
                                if (Cross(x0 + shift, y0, x1 + shift, y1, s.x0, s.y0, s.x1, s.y1)) { hit = true; break; }
                            }
                        }
                }
                if (hit) o.Add((a, b));
            }
            return o;
        }

        /// <summary>Straight seat-to-seat links (for the native simulation, which does not bake road routes).</summary>
        public static List<(int a, int b, float[] pts)> SeatLinks(MapData map)
        {
            var o = new List<(int, int, float[])>();
            var seen = new HashSet<int>();
            for (int i = 1; i < map.Provinces.Length; i++)
            {
                var p = map.Provinces[i];
                if (p == null) continue;
                foreach (int nb in p.Neighbors)
                {
                    if (!seen.Add(MapData.PairKey(i, nb))) continue;
                    var q = map.Provinces[nb];
                    float qx = q.SeedX + (float)Math.Round((p.SeedX - q.SeedX) / map.Width) * map.Width;
                    o.Add((Math.Min(i, nb), Math.Max(i, nb), new[] { p.SeedX, p.SeedY, qx, q.SeedY }));
                }
            }
            return o;
        }

        static bool Cross(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            float d1 = Orient(cx, cy, dx, dy, ax, ay), d2 = Orient(cx, cy, dx, dy, bx, by);
            float d3 = Orient(ax, ay, bx, by, cx, cy), d4 = Orient(ax, ay, bx, by, dx, dy);
            return ((d1 > 0) != (d2 > 0)) && ((d3 > 0) != (d4 > 0));
        }

        static float Orient(float ax, float ay, float bx, float by, float cx, float cy) => (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
    }
}
