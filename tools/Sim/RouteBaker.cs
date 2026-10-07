using System;
using System.Collections.Generic;
using IronFront.Core.Map;

namespace IronFront.Tools
{
    /// <summary>
    /// Surveys a road route between the seats of every pair of neighbouring provinces: the cheapest way over the real
    /// relief (gradients and altitude cost dearly, water is impassable, straying into a third province costs a little),
    /// then simplified and smoothed into the gentle curves of a real road. Straits get a ferry line that keeps to the water
    /// (from each seat down to its shore, then across).
    /// Routes are map-pixel polylines from the lower province id to the higher.
    /// </summary>
    public static class RouteBaker
    {
        public static List<(int a, int b, float[] pts)> Bake(MapData map)
        {
            var list = new List<(int, int, float[])>();
            var seen = new HashSet<int>();
            int W = map.Width, H = map.Height;
            var heap = new MinHeap(4096);
            for (int i = 1; i < map.Provinces.Length; i++)
            {
                var p = map.Provinces[i];
                if (p == null || p.Area == 0) continue;
                foreach (int nb in p.Neighbors)
                {
                    if (!seen.Add(MapData.PairKey(i, nb))) continue;
                    int a = Math.Min(i, nb), b = Math.Max(i, nb);
                    list.Add((a, b, Survey(map, a, b, heap)));
                }
                foreach (int st in p.Straits)
                {
                    if (!seen.Add(MapData.PairKey(i, st))) continue;
                    int a = Math.Min(i, st), b = Math.Max(i, st);
                    list.Add((a, b, Ferry(map, a, b, heap)));
                }
            }
            return list;
        }

        static float HeightAt(MapData map, int x, int y)
        {
            int s = map.Width / map.HeightW;
            int hx = ((x / s) % map.HeightW + map.HeightW) % map.HeightW, hy = Math.Clamp(y / s, 0, map.HeightH - 1);
            return Math.Max(0, map.Heights[hy * map.HeightW + hx]);
        }

        /// <summary>
        /// A road never runs over open water: the survey looks further afield before it gives up (two towns on either
        /// side of a bay are joined around its shore), bridges only gaps a pixel wide, and the smoothed curve is checked
        /// against the coast.
        /// </summary>
        static float[] Survey(MapData map, int a, int b, MinHeap heap)
        {
            var pa = map.Provinces[a];
            var pb = map.Provinces[b];
            int W = map.Width;
            float ax = pa.SeedX, bx = Projection.Wraps ? pb.SeedX + (float)Math.Round((ax - pb.SeedX) / W) * W : pb.SeedX;
            float dist = MathF.Sqrt((bx - ax) * (bx - ax) + (pb.SeedY - pa.SeedY) * (pb.SeedY - pa.SeedY));
            foreach (var (k, extra) in new[] { (0.45f, 10), (1.2f, 40), (3f, 120) })
            {
                var r = SurveyIn(map, a, b, heap, (int)Math.Max(extra, dist * k));
                if (r != null) return r;
            }
            return new[] { ax, pa.SeedY, bx, pb.SeedY };
        }

        /// <summary>Open water: a sea or lake pixel that is not a one-pixel gap between two shores.</summary>
        static bool OpenWater(MapData map, int x, int y)
        {
            int W = map.Width, H = map.Height;
            bool Land(int px, int py) => py >= 0 && py < H && Projection.Col(px, W) >= 0 && map.Ids[py * W + Projection.Col(px, W)] != 0;
            if (Land(x, y)) return false;
            return !(Land(x - 1, y) && Land(x + 1, y) || Land(x, y - 1) && Land(x, y + 1) || Land(x - 1, y - 1) && Land(x + 1, y + 1) || Land(x - 1, y + 1) && Land(x + 1, y - 1));
        }

        /// <summary>Does the polyline stay off open water (sampled every half pixel, ends excepted)?</summary>
        public static (float x, float y, int seg, int n) LastWet;
        public static bool Dry(MapData map, List<(float x, float y)> p)
        {
            for (int k = 0; k + 1 < p.Count; k++)
            {
                var (x0, y0) = p[k];
                var (x1, y1) = p[k + 1];
                int n = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 2);
                for (int s = 0; s <= n; s++)
                {
                    float f = n == 0 ? 0 : s / (float)n;
                    float x = x0 + (x1 - x0) * f, y = y0 + (y1 - y0) * f;
                    // a port's seat stands on the waterfront: the road's first and last few kilometres may touch the harbour
                    const float quay = 2.5f;
                    if (Math.Abs(x - p[0].x) + Math.Abs(y - p[0].y) < quay || Math.Abs(x - p[p.Count - 1].x) + Math.Abs(y - p[p.Count - 1].y) < quay) continue;
                    // wet only if every pixel within a fifth of a pixel is open water (a road clipping a corner of the shore is not at sea)
                    bool wet = true;
                    for (int q = 0; q < 4 && wet; q++) wet = OpenWater(map, (int)Math.Floor(x + (q % 2 == 0 ? -0.2f : 0.2f)), (int)Math.Floor(y + (q < 2 ? -0.2f : 0.2f)));
                    if (wet) { LastWet = (x, y, k, p.Count); return false; }
                }
            }
            return true;
        }

        static float[] SurveyIn(MapData map, int a, int b, MinHeap heap, int margin)
        {
            int W = map.Width, H = map.Height;
            var pa = map.Provinces[a];
            var pb = map.Provinces[b];
            float ax = pa.SeedX, ay = pa.SeedY;
            // unwrap b next to a across the date line (on a world map)
            float bx = Projection.Wraps ? pb.SeedX + (float)Math.Round((ax - pb.SeedX) / W) * W : pb.SeedX, by = pb.SeedY;
            int x0 = (int)Math.Floor(Math.Min(ax, bx)) - margin, x1 = (int)Math.Ceiling(Math.Max(ax, bx)) + margin;
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, by)) - margin), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(ay, by)) + margin);
            int gw = x1 - x0 + 1, gh = y1 - y0 + 1;
            if (gw <= 2 || gh <= 2) return new[] { ax, ay, bx, by };
            if (gw * gh > 9_000_000) return null;
            int Idx(int x, int y) => (y - y0) * gw + (x - x0);
            int sx = (int)Math.Round(ax), sy = (int)Math.Round(ay), tx = (int)Math.Round(bx), ty = (int)Math.Round(by);
            var cost = new float[gw * gh];
            var from = new int[gw * gh];
            for (int k = 0; k < cost.Length; k++) { cost[k] = float.MaxValue; from[k] = -1; }
            // per-cell traversal cost
            var cell = new float[gw * gh];
            // metres per pixel at the equator; roads only compare gradients locally, so a constant is fine
            float metresPerPx = (float)(40075000.0 * (Projection.LonEast - Projection.LonWest) / 360 / Projection.W);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int mx = Projection.Col(x, W);
                    if (mx < 0) { cell[Idx(x, y)] = float.MaxValue; continue; }
                    int id = map.Ids[y * W + mx];
                    if (id == 0)
                    {
                        // a bridge over a gap one pixel wide (a river mouth, a narrows) at a price; open water never
                        cell[Idx(x, y)] = y < 0 || y >= H || OpenWater(map, x, y) ? float.MaxValue : 40;
                        continue;
                    }
                    float h = HeightAt(map, x, y);
                    float gx = HeightAt(map, x + 2, y) - HeightAt(map, x - 2, y);
                    float gy = HeightAt(map, x, y + 2) - HeightAt(map, x, y - 2);
                    float grade = MathF.Sqrt(gx * gx + gy * gy) / (4 * metresPerPx);
                    float c = 1 + grade * 450 + h / 2500f;
                    if (id != a && id != b) c += 0.6f;
                    cell[Idx(x, y)] = c;
                }
            if (!In(sx, sy) || !In(tx, ty)) return null;
            // seats on tiny islands or coasts may fall on water pixels: let the ends be passable
            cell[Idx(sx, sy)] = Math.Min(cell[Idx(sx, sy)], 1);
            cell[Idx(tx, ty)] = Math.Min(cell[Idx(tx, ty)], 1);
            bool In(int x, int y) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

            heap.Clear();
            int s0 = Idx(sx, sy), t0 = Idx(tx, ty);
            cost[s0] = 0;
            heap.Push(s0, Heur(sx, sy));
            float Heur(int x, int y) => MathF.Sqrt((x - tx) * (x - tx) + (y - ty) * (y - ty));
            int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DY = { 0, 0, 1, -1, 1, -1, 1, -1 };
            float[] DL = { 1, 1, 1, 1, 1.4142f, 1.4142f, 1.4142f, 1.4142f };
            bool found = false;
            while (heap.Count > 0)
            {
                int cur = heap.Pop();
                if (cur == t0) { found = true; break; }
                int cx = cur % gw + x0, cy = cur / gw + y0;
                float cc = cost[cur];
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + DX[k], ny = cy + DY[k];
                    if (!In(nx, ny)) continue;
                    int ni = Idx(nx, ny);
                    float step = cell[ni];
                    if (step == float.MaxValue) continue;
                    float nc = cc + DL[k] * (step + Math.Min(cell[cur], 50)) * 0.5f;
                    if (nc >= cost[ni]) continue;
                    cost[ni] = nc;
                    from[ni] = cur;
                    heap.Push(ni, nc + Heur(nx, ny));
                }
            }
            if (!found) return null;
            var pts = new List<(float x, float y)>();
            for (int c = t0; c >= 0; c = from[c]) pts.Add((c % gw + x0 + 0.5f, c / gw + y0 + 0.5f));
            pts.Reverse();
            pts[0] = (ax, ay);
            pts[pts.Count - 1] = (bx, by);
            var simple = Simplify(pts, 0.9f);
            var smooth = Chaikin(Chaikin(simple));
            // the rounded road must still keep to the shore; else the plainer survey, else the raw one
            if (!Dry(map, smooth)) smooth = Dry(map, simple) ? simple : pts;
            var o = new float[smooth.Count * 2];
            for (int k = 0; k < smooth.Count; k++) { o[k * 2] = (float)Math.Round(smooth[k].x, 1); o[k * 2 + 1] = (float)Math.Round(smooth[k].y, 1); }
            return o;
        }

        /// <summary>
        /// A ferry crossing: the cheapest way from seat to seat where water costs little and land a great deal (so the line
        /// runs down to the nearest shore and across the strait, never over a peninsula), simplified and rounded.
        /// </summary>
        static float[] Ferry(MapData map, int a, int b, MinHeap heap)
        {
            int W = map.Width, H = map.Height;
            var pa = map.Provinces[a];
            var pb = map.Provinces[b];
            float ax = pa.SeedX, ay = pa.SeedY;
            float bx = Projection.Wraps ? pb.SeedX + (float)Math.Round((ax - pb.SeedX) / W) * W : pb.SeedX, by = pb.SeedY;
            var straight = new[] { ax, ay, bx, by };
            float dist = MathF.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            // on a grid two pixels to the cell
            const int S = 2;
            int margin = (int)Math.Max(30, dist * 0.6f);
            int x0 = (int)Math.Floor(Math.Min(ax, bx)) - margin, x1 = (int)Math.Ceiling(Math.Max(ax, bx)) + margin;
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, by)) - margin), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(ay, by)) + margin);
            int gw = (x1 - x0) / S + 1, gh = (y1 - y0) / S + 1;
            if (gw * gh > 4_000_000 || gw < 2 || gh < 2) return straight;
            var cost = new float[gw * gh];
            var from = new int[gw * gh];
            var cell = new float[gw * gh];
            for (int j = 0; j < gh; j++)
                for (int i = 0; i < gw; i++)
                {
                    int x = Projection.Col(x0 + i * S, W), y = y0 + j * S;
                    int k = j * gw + i;
                    cost[k] = float.MaxValue; from[k] = -1;
                    if (x < 0 || y >= H) { cell[k] = float.MaxValue; continue; }
                    cell[k] = map.Ids[y * W + x] == 0 ? 1 : 25;
                }
            int Cx(float px) => Math.Clamp((int)Math.Round((px - x0) / S), 0, gw - 1);
            int Cy(float py) => Math.Clamp((int)Math.Round((py - y0) / S), 0, gh - 1);
            int s0 = Cy(ay) * gw + Cx(ax), t0 = Cy(by) * gw + Cx(bx);
            int tx = t0 % gw, ty = t0 / gw;
            float Heur(int i, int j) => MathF.Sqrt((i - tx) * (i - tx) + (j - ty) * (j - ty));
            heap.Clear();
            cost[s0] = 0;
            heap.Push(s0, Heur(s0 % gw, s0 / gw));
            int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DY = { 0, 0, 1, -1, 1, -1, 1, -1 };
            float[] DL = { 1, 1, 1, 1, 1.4142f, 1.4142f, 1.4142f, 1.4142f };
            bool found = false;
            while (heap.Count > 0)
            {
                int cur = heap.Pop();
                if (cur == t0) { found = true; break; }
                int ci = cur % gw, cj = cur / gw;
                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + DX[k], nj = cj + DY[k];
                    if (ni < 0 || nj < 0 || ni >= gw || nj >= gh) continue;
                    int nk = nj * gw + ni;
                    if (cell[nk] == float.MaxValue) continue;
                    float nc = cost[cur] + DL[k] * (cell[nk] + cell[cur]) * 0.5f;
                    if (nc >= cost[nk]) continue;
                    cost[nk] = nc;
                    from[nk] = cur;
                    heap.Push(nk, nc + Heur(ni, nj));
                }
            }
            if (!found) return straight;
            var pts = new List<(float x, float y)>();
            for (int c = t0; c >= 0; c = from[c]) pts.Add((x0 + (c % gw) * S + 0.5f, y0 + (c / gw) * S + 0.5f));
            pts.Reverse();
            pts[0] = (ax, ay);
            pts[pts.Count - 1] = (bx, by);
            var smooth = Chaikin(Chaikin(Simplify(pts, 1.2f)));
            var o = new float[smooth.Count * 2];
            for (int k = 0; k < smooth.Count; k++) { o[k * 2] = (float)Math.Round(smooth[k].x, 1); o[k * 2 + 1] = (float)Math.Round(smooth[k].y, 1); }
            return o;
        }

        static List<(float x, float y)> Simplify(List<(float x, float y)> p, float eps)
        {
            if (p.Count < 3) return p;
            var keep = new bool[p.Count];
            keep[0] = keep[p.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, p.Count - 1));
            while (stack.Count > 0)
            {
                var (i, j) = stack.Pop();
                float dmax = 0;
                int idx = -1;
                for (int k = i + 1; k < j; k++)
                {
                    float d = SegDist(p[k], p[i], p[j]);
                    if (d > dmax) { dmax = d; idx = k; }
                }
                if (idx >= 0 && dmax > eps) { keep[idx] = true; stack.Push((i, idx)); stack.Push((idx, j)); }
            }
            var o = new List<(float, float)>();
            for (int k = 0; k < p.Count; k++) if (keep[k]) o.Add(p[k]);
            return o;
        }

        static float SegDist((float x, float y) q, (float x, float y) a, (float x, float y) b)
        {
            float dx = b.x - a.x, dy = b.y - a.y;
            float l = dx * dx + dy * dy;
            float t = l > 0 ? Math.Clamp(((q.x - a.x) * dx + (q.y - a.y) * dy) / l, 0, 1) : 0;
            float px = a.x + t * dx - q.x, py = a.y + t * dy - q.y;
            return MathF.Sqrt(px * px + py * py);
        }

        /// <summary>Corner cutting: each pass rounds the bends, keeping the ends in place.</summary>
        static List<(float x, float y)> Chaikin(List<(float x, float y)> p)
        {
            if (p.Count < 3) return p;
            var o = new List<(float, float)> { p[0] };
            for (int k = 0; k + 1 < p.Count; k++)
            {
                var (x0, y0) = p[k];
                var (x1, y1) = p[k + 1];
                if (k > 0) o.Add((0.75f * x0 + 0.25f * x1, 0.75f * y0 + 0.25f * y1));
                if (k + 2 < p.Count) o.Add((0.25f * x0 + 0.75f * x1, 0.25f * y0 + 0.75f * y1));
            }
            o.Add(p[p.Count - 1]);
            return o;
        }

        /// <summary>A binary min-heap of grid indices keyed by priority.</summary>
        sealed class MinHeap
        {
            int[] _items;
            float[] _keys;
            public int Count;
            public MinHeap(int cap) { _items = new int[cap]; _keys = new float[cap]; }
            public void Clear() => Count = 0;
            public void Push(int item, float key)
            {
                if (Count == _items.Length) { Array.Resize(ref _items, Count * 2); Array.Resize(ref _keys, Count * 2); }
                int i = Count++;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (_keys[parent] <= key) break;
                    _items[i] = _items[parent]; _keys[i] = _keys[parent];
                    i = parent;
                }
                _items[i] = item; _keys[i] = key;
            }
            public int Pop()
            {
                int top = _items[0];
                int last = _items[--Count];
                float lk = _keys[Count];
                int i = 0;
                while (true)
                {
                    int c = i * 2 + 1;
                    if (c >= Count) break;
                    if (c + 1 < Count && _keys[c + 1] < _keys[c]) c++;
                    if (_keys[c] >= lk) break;
                    _items[i] = _items[c]; _keys[i] = _keys[c];
                    i = c;
                }
                _items[i] = last; _keys[i] = lk;
                return top;
            }
        }
    }
}
