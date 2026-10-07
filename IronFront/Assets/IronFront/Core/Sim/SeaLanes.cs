using System;
using System.Collections.Generic;
using IronFront.Core.Map;

namespace IronFront.Core.Sim
{
    /// <summary>
    /// Sea lanes: the shortest passage across the sea grid between two points, through the canals that are open on the
    /// date and the straits whose holders are not at war with the ship's flag. The same course drives the engine's
    /// distances and the map's convoys and fleets.
    /// </summary>
    public static class SeaLanes
    {
        public static SeaGrid Grid;
        static double[] _rowLat, _colLon, _kmX, _kmY, _kmD;
        static float[] _g;
        static int[] _came, _stamp;
        static int _gen;
        static readonly Dictionary<(int, int, int), float[]> Cache = new Dictionary<(int, int, int), float[]>();

        public static bool Ready => Grid != null;

        public static void Init(SeaGrid grid)
        {
            Grid = grid;
            Cache.Clear();
            if (grid == null) return;
            _rowLat = new double[grid.H];
            _colLon = new double[grid.W];
            _kmX = new double[grid.H];
            _kmY = new double[grid.H];
            _kmD = new double[grid.H];
            for (int x = 0; x < grid.W; x++) { Projection.Unproject(grid.Cx(x), 0, out double lon, out _); _colLon[x] = lon; }
            for (int y = 0; y < grid.H; y++) { Projection.Unproject(0, grid.Cy(y * grid.W), out _, out double lat); _rowLat[y] = lat; }
            for (int y = 0; y < grid.H; y++)
            {
                double lat = _rowLat[y], lat2 = _rowLat[Math.Min(grid.H - 1, y + 1)];
                _kmX[y] = Projection.Haversine(lat, 0, lat, _colLon[1] - _colLon[0]);
                _kmY[y] = Math.Max(1, Projection.Haversine(lat, 0, lat2, 0));
                _kmD[y] = Math.Sqrt(_kmX[y] * _kmX[y] + _kmY[y] * _kmY[y]);
            }
            _g = new float[grid.N];
            _came = new int[grid.N];
            _stamp = new int[grid.N];
        }

        /// <summary>Attach each province's harbour cell (after loading the map).</summary>
        public static void Attach(GameState g)
        {
            if (Grid == null) return;
            for (int i = 1; i < g.Provinces.Length && i < Grid.ProvCell.Length; i++) g.Provinces[i].SeaCell = g.Provinces[i].Coastal ? Grid.ProvCell[i] : -1;
        }

        public static void ClearCache() => Cache.Clear();

        /// <summary>Is a passage open to this flag today?</summary>
        public static bool PassageOpen(GameState g, string tag, Passage p)
        {
            if (p.Canal && (g.Date.Y < p.Year || (g.Date.Y == p.Year && g.Date.M < p.Month))) return false;
            if (!p.Closable || tag == null || p.Prov <= 0 || p.Prov >= g.Provinces.Length) return true;
            string holder = g.Provinces[p.Prov].Controller;
            return !Q.AtWar(g, tag, holder);
        }

        static int Mask(GameState g, string tag)
        {
            int m = 0;
            for (int i = 0; i < Grid.Passages.Count && i < 30; i++) if (PassageOpen(g, tag, Grid.Passages[i])) m |= 1 << i;
            return m;
        }

        static bool Passable(int c, int mask)
        {
            int p = Grid.Pass[c];
            if (p == 0) return Grid.Water[c] != 0;
            return (mask & (1 << (p - 1))) != 0;
        }

        public static (double lat, double lon) CellLatLon(int c) => (_rowLat[c / Grid.W], _colLon[c % Grid.W]);

        public static double CellKm(int a, int b)
        {
            var (la, lo) = CellLatLon(a);
            var (lb, lob) = CellLatLon(b);
            return Projection.Haversine(la, lo, lb, lob);
        }

        /// <summary>
        /// The course from one sea cell to another as a polyline of map pixels (unwrapped: consecutive points never
        /// jump across the date line), or null if no passage exists for this flag.
        /// </summary>
        public static float[] Course(GameState g, string tag, int from, int to)
        {
            if (Grid == null || from < 0 || to < 0) return null;
            int mask = Mask(g, tag);
            if (from == to) return new[] { Grid.Cx(from), Grid.Cy(from) };
            var key = (from, to, mask);
            if (Cache.TryGetValue(key, out var hit)) return hit;
            var cells = AStar(from, to, mask);
            float[] r = null;
            if (cells != null) r = Pull(cells, mask);
            if (Cache.Count > 4000) Cache.Clear();
            Cache[key] = r;
            return r;
        }

        static List<int> AStar(int s, int t, int mask)
        {
            if (!Passable(s, mask) && Grid.Pass[s] == 0 && Grid.Water[s] == 0) return null;
            _gen++;
            int W = Grid.W, H = Grid.H;
            var (tl, tn) = CellLatLon(t);
            var heap = new MinHeap(4096);
            _g[s] = 0;
            _came[s] = -1;
            _stamp[s] = _gen;
            heap.Push(s, (float)Projection.Haversine(CellLatLon(s).lat, CellLatLon(s).lon, tl, tn));
            int guard = 0;
            while (heap.Count > 0 && guard++ < 400_000)
            {
                int cur = heap.Pop(out float f);
                if (cur == t)
                {
                    var path = new List<int>();
                    for (int c = t; c >= 0; c = _came[c]) path.Add(c);
                    path.Reverse();
                    return path;
                }
                float gc = _g[cur];
                int cx = cur % W, cy = cur / W;
                // stale entry
                if (f - HeurCached(cur, tl, tn) > gc + 1e-3f) continue;
                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = cy + dy;
                    if (ny < 0 || ny >= H) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = Projection.Col(cx + dx, W);
                        if (nx < 0) continue;
                        int ni = ny * W + nx;
                        if (ni != t && !Passable(ni, mask)) continue;
                        // no cutting diagonally between two land cells
                        if (dx != 0 && dy != 0 && Grid.Pass[cur] == 0 && Grid.Pass[ni] == 0)
                        {
                            // (narrow straits and canals may be entered diagonally)
                            int a = cy * W + nx, b = ny * W + cx;
                            if (!Passable(a, mask) && !Passable(b, mask)) continue;
                        }
                        int row = dy > 0 ? cy : dy < 0 ? ny : cy;
                        double step = dx == 0 ? _kmY[row] : dy == 0 ? _kmX[cy] : _kmD[row];
                        float ng = gc + (float)step;
                        if (_stamp[ni] == _gen && ng >= _g[ni]) continue;
                        _stamp[ni] = _gen;
                        _g[ni] = ng;
                        _came[ni] = cur;
                        heap.Push(ni, ng + HeurCached(ni, tl, tn));
                    }
                }
            }
            return null;
        }

        static float HeurCached(int c, double tl, double tn)
        {
            var (la, lo) = CellLatLon(c);
            return (float)Projection.Haversine(la, lo, tl, tn);
        }

        /// <summary>Straighten a cell path: keep only the turns needed to stay on open water.</summary>
        static float[] Pull(List<int> cells, int mask)
        {
            var keep = new List<int> { 0 };
            int i = 0;
            while (i < cells.Count - 1)
            {
                int j = cells.Count - 1;
                // farthest cell visible from i (bounded look-ahead keeps this cheap)
                int far = Math.Min(cells.Count - 1, i + 60);
                j = i + 1;
                for (int k = far; k > i + 1; k--) if (Sight(cells[i], cells[k], mask)) { j = k; break; }
                keep.Add(j);
                i = j;
            }
            var pts = new float[keep.Count * 2];
            float prevX = 0;
            for (int k = 0; k < keep.Count; k++)
            {
                int c = cells[keep[k]];
                float x = Grid.Cx(c), y = Grid.Cy(c);
                if (k > 0 && Projection.Wraps)
                {
                    float mw = Grid.W * Grid.Step;
                    while (x - prevX > mw / 2) x -= mw;
                    while (prevX - x > mw / 2) x += mw;
                }
                pts[k * 2] = x;
                pts[k * 2 + 1] = y;
                prevX = x;
            }
            return pts;
        }

        static bool Sight(int a, int b, int mask)
        {
            int W = Grid.W;
            int x0 = a % W, y0 = a / W, x1 = b % W, y1 = b / W;
            int dxw = x1 - x0;
            if (Projection.Wraps) { if (dxw > W / 2) dxw -= W; else if (dxw < -W / 2) dxw += W; }
            int n = Math.Max(Math.Abs(dxw), Math.Abs(y1 - y0)) * 2;
            for (int s = 1; s < n; s++)
            {
                double f = s / (double)n;
                int x = (int)Math.Round(x0 + dxw * f), y = (int)Math.Round(y0 + (y1 - y0) * f);
                x = Projection.Wraps ? ((x % W) + W) % W : Math.Max(0, Math.Min(W - 1, x));
                if (!Passable(y * W + x, mask)) return false;
            }
            return true;
        }

        // ---- geometry of a course ---------------------------------------------------------------------------------

        public static double PointKm(float x0, float y0, float x1, float y1)
        {
            Projection.Unproject(x0, y0, out double lon0, out double lat0);
            Projection.Unproject(x1, y1, out double lon1, out double lat1);
            return Projection.Haversine(lat0, lon0, lat1, lon1);
        }

        public static double Length(float[] r)
        {
            if (r == null) return 0;
            double km = 0;
            for (int i = 2; i + 1 < r.Length; i += 2) km += PointKm(r[i - 2], r[i - 1], r[i], r[i + 1]);
            return km;
        }

        /// <summary>The point a given number of kilometres along a course (map pixels, wrapped into the map).</summary>
        public static (float x, float y) At(float[] r, double km)
        {
            if (r == null || r.Length < 2) return (0, 0);
            double left = Math.Max(0, km);
            for (int i = 2; i + 1 < r.Length; i += 2)
            {
                double seg = PointKm(r[i - 2], r[i - 1], r[i], r[i + 1]);
                if (left <= seg || i + 2 >= r.Length)
                {
                    double f = seg > 0 ? Math.Min(1, left / seg) : 1;
                    float x = (float)(r[i - 2] + (r[i] - r[i - 2]) * f), y = (float)(r[i - 1] + (r[i + 1] - r[i - 1]) * f);
                    return (Wrap(x), y);
                }
                left -= seg;
            }
            return (Wrap(r[r.Length - 2]), r[r.Length - 1]);
        }

        public static float Wrap(float x)
        {
            float w = Projection.W;
            return Projection.Wraps ? ((x % w) + w) % w : x;
        }

        /// <summary>A course with the harbour points at either end (from a province's coast, to a province or a sea point).</summary>
        public static float[] WithEnds(float[] course, float sx, float sy, float ex, float ey)
        {
            if (course == null) return null;
            var o = new List<float>();
            float mw = Projection.W;
            float Near(float x, float refX)
            {
                if (!Projection.Wraps) return x;
                while (x - refX > mw / 2) x -= mw;
                while (refX - x > mw / 2) x += mw;
                return x;
            }
            float first = Near(sx, course[0]);
            o.Add(first); o.Add(sy);
            for (int i = 0; i < course.Length; i++) o.Add(course[i]);
            float last = Near(ex, course[course.Length - 2]);
            o.Add(last); o.Add(ey);
            return o.ToArray();
        }

        /// <summary>A province's harbour point (its coast nearest the seat), or its seat when unknown.</summary>
        public static (float x, float y) Harbour(GameState g, int prov)
        {
            if (Grid != null && prov > 0 && prov * 2 + 1 < Grid.ProvCoast.Length && Grid.ProvCoast[prov * 2] > 0)
                return (Grid.ProvCoast[prov * 2], Grid.ProvCoast[prov * 2 + 1]);
            var p = g.Provinces[prov];
            return (p.X, p.Y);
        }

        /// <summary>Kilometres from a map point to another (great circle).</summary>
        public static double Dist(float x0, float y0, float x1, float y1) => PointKm(x0, y0, x1, y1);

        sealed class MinHeap
        {
            int[] _items;
            float[] _keys;
            public int Count;
            public MinHeap(int cap) { _items = new int[cap]; _keys = new float[cap]; }
            public void Push(int item, float key)
            {
                if (Count == _items.Length) { Array.Resize(ref _items, Count * 2); Array.Resize(ref _keys, Count * 2); }
                int i = Count++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_keys[p] <= key) break;
                    _items[i] = _items[p]; _keys[i] = _keys[p];
                    i = p;
                }
                _items[i] = item; _keys[i] = key;
            }
            public int Pop(out float key)
            {
                int top = _items[0];
                key = _keys[0];
                int last = _items[--Count];
                float lk = _keys[Count];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1;
                    if (l >= Count) break;
                    int r = l + 1;
                    int m = r < Count && _keys[r] < _keys[l] ? r : l;
                    if (_keys[m] >= lk) break;
                    _items[i] = _items[m]; _keys[i] = _keys[m];
                    i = m;
                }
                _items[i] = last; _keys[i] = lk;
                return top;
            }
        }
    }
}
