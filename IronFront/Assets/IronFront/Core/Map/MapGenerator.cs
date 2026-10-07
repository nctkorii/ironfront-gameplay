using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace IronFront.Core.Map
{
    public struct SeedPoint
    {
        public double Lon, Lat;
        public char Terrain;
        public SeedPoint(double lon, double lat, char terrain) { Lon = lon; Lat = lat; Terrain = terrain; }
    }

    public sealed class GenProvince
    {
        public int Id;
        public float SeedX, SeedY, SnapDist;
        public string Region = "";
        public int Area;
        public float Cx, Cy, PoleX, PoleY;
        public int MinX, MinY, MaxX, MaxY;
        public bool Coastal;
        public int[] WaterBodies = Array.Empty<int>();
        public int[] Neighbors = Array.Empty<int>();
        public int[] Straits = Array.Empty<int>();
        /// <summary>Random interior points (x, y pairs, map pixels) for scattering props.</summary>
        public float[] Samples = Array.Empty<float>();
        /// <summary>Mean terrain height in metres.</summary>
        public float MeanHeight;
    }

    public sealed class GenBorder
    {
        public int A, B;
        public float[] Pts; // x, y pairs in map pixels
    }

    public sealed class MapData
    {
        public int Width, Height;
        public ushort[] Ids;        // province id per pixel (0 = sea or unclaimed land)
        public ushort[] RenderIds;  // ids dilated a few pixels into the sea
        public byte[] Land;
        public byte[] Coast;        // RG interleaved: signed coast distance (128 = coastline), sea depth
        public int HeightW, HeightH; // heightmap resolution (half the map)
        public float[] Heights;     // metres above sea level (negative = sea floor)
        public GenProvince[] Provinces; // index = id; [0] placeholder
        public List<GenBorder> Borders = new List<GenBorder>();
        /// <summary>Border crossing point between two provinces, key = lo * 65536 + hi.</summary>
        public Dictionary<int, (float x, float y, int len)> Crossings = new Dictionary<int, (float, float, int)>();
        public int OceanBody;
        public List<string> Warnings = new List<string>();
        public Dictionary<string, long> Timings = new Dictionary<string, long>();

        public static int PairKey(int a, int b) => a < b ? a * 65536 + b : b * 65536 + a;

        /// <summary>Bilinear height sample at map pixel coordinates.</summary>
        public float SampleHeight(float px, float py)
        {
            float hx = px / 2f - 0.5f, hy = py / 2f - 0.5f;
            int x0 = (int)Math.Floor(hx), y0 = (int)Math.Floor(hy);
            float fx = hx - x0, fy = hy - y0;
            float a = H(x0, y0), b = H(x0 + 1, y0), c = H(x0, y0 + 1), d = H(x0 + 1, y0 + 1);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        float H(int x, int y)
        {
            x = ((x % HeightW) + HeightW) % HeightW;
            y = Math.Max(0, Math.Min(HeightH - 1, y));
            return Heights[y * HeightW + x];
        }
    }

    /// <summary>
    /// Builds the province bitmap and everything derived from it: adjacency, border polylines,
    /// coast distance field, procedural heightmap and prop sample points.
    /// Provinces grow from their seed city with a noisy weighted flood fill confined to the modern
    /// country the seed lies in, so most real-world borders act as walls.
    /// </summary>
    public static class MapGenerator
    {
        static readonly int[] Dx = { -1, 1, 0, 0, -1, 1, -1, 1 };
        static readonly int[] Dy = { 0, 0, -1, 1, -1, -1, 1, 1 };

        sealed class IntQueue
        {
            int[] _d = new int[1 << 16];
            int _h, _t;
            public int Count => _t - _h;
            public void Clear() { _h = _t = 0; }
            public void Push(int v)
            {
                if (_t == _d.Length)
                {
                    if (_h > _d.Length / 2)
                    {
                        Array.Copy(_d, _h, _d, 0, _t - _h);
                        _t -= _h;
                        _h = 0;
                    }
                    else Array.Resize(ref _d, _d.Length * 2);
                }
                _d[_t++] = v;
            }
            public int Shift() => _d[_h++];
        }

        sealed class BucketQueue
        {
            public readonly int[][] Buckets;
            public readonly int[] Sizes;
            public int Total;
            public BucketQueue(int n)
            {
                Buckets = new int[n][];
                for (int i = 0; i < n; i++) Buckets[i] = new int[4096];
                Sizes = new int[n];
            }
            public void Push(int b, int v)
            {
                var arr = Buckets[b];
                if (Sizes[b] == arr.Length)
                {
                    Array.Resize(ref arr, arr.Length * 2);
                    Buckets[b] = arr;
                }
                arr[Sizes[b]++] = v;
                Total++;
            }
            public int Pop(int b)
            {
                Total--;
                return Buckets[b][--Sizes[b]];
            }
        }

        public static MapData Generate(List<CountryShape> countries, SeedPoint[] seeds, Action<string> progress = null, int rngSeed = 1900)
        {
            int W = Projection.W, H = Projection.H, N = W * H;
            var md = new MapData { Width = W, Height = H };
            var sw = Stopwatch.StartNew();
            void Mark(string name) { md.Timings[name] = sw.ElapsedMilliseconds; sw.Restart(); }
            progress?.Invoke("Charting coastlines");

            // 1. rasterize modern countries → region index (1-based)
            var region = new byte[N];
            var regionNames = new List<string> { "" };
            for (int ci = 0; ci < countries.Count; ci++)
            {
                regionNames.Add(countries[ci].Name ?? "");
                byte val = (byte)Math.Min(255, ci + 1);
                foreach (var poly in countries[ci].Polygons)
                {
                    double minX = double.MaxValue, maxX = double.MinValue;
                    var rings = new List<double[]>();
                    foreach (var ring in poly)
                    {
                        int n = ring.Length / 2;
                        var flat = new double[n * 2];
                        double shift = 0, prevLon = ring[0];
                        for (int i = 0; i < n; i++)
                        {
                            double lon = ring[i * 2];
                            if (i > 0)
                            {
                                if (lon - prevLon > 180) shift -= 360;
                                else if (lon - prevLon < -180) shift += 360;
                            }
                            prevLon = lon;
                            Projection.Project(lon + shift, ring[i * 2 + 1], out double x, out double y);
                            flat[i * 2] = x;
                            flat[i * 2 + 1] = y;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                        }
                        rings.Add(flat);
                    }
                    Rasterizer.FillPolygon(rings, W, H, region, val);
                    if (!Projection.Wraps) continue;
                    foreach (int off in new[] { -W, W })
                    {
                        if ((off > 0 && minX >= 0) || (off < 0 && maxX <= W)) continue;
                        var shifted = new List<double[]>();
                        foreach (var r in rings)
                        {
                            var s = (double[])r.Clone();
                            for (int i = 0; i < s.Length; i += 2) s[i] += off;
                            shifted.Add(s);
                        }
                        Rasterizer.FillPolygon(shifted, W, H, region, val);
                    }
                }
            }
            var land = new byte[N];
            for (int i = 0; i < N; i++) land[i] = region[i] > 0 ? (byte)1 : (byte)0;
            Mark("rasterize");

            // 2. noisy step costs so province borders wiggle naturally
            progress?.Invoke("Surveying terrain");
            var costO = new byte[N];
            var costD = new byte[N];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (land[i] == 0) continue;
                    double nz = 0.6 * Noise.Value(x / 22.0, y / 22.0, rngSeed) + 0.4 * Noise.Value(x / 8.0, y / 8.0, rngSeed + 7);
                    double f = 0.55 + 0.9 * nz;
                    costO[i] = (byte)Math.Max(1, Math.Round(10 * f));
                    costD[i] = (byte)Math.Max(1, Math.Round(14 * f));
                }
            Mark("noise");

            // 3. seeds
            int P = seeds.Length + 1;
            var owner = new ushort[N];
            var dist = new uint[N];
            for (int i = 0; i < N; i++) dist[i] = uint.MaxValue;
            var provRegion = new byte[P];
            var seedPix = new int[P];
            var snap = new float[P];
            for (int i = 0; i < P; i++) seedPix[i] = -1;
            for (int s = 0; s < seeds.Length; s++)
            {
                int id = s + 1;
                Projection.Project(seeds[s].Lon, seeds[s].Lat, out double fx, out double fy);
                int sx = Math.Min(W - 1, Math.Max(0, (int)Math.Floor(fx)));
                int sy = Math.Min(H - 1, Math.Max(0, (int)Math.Floor(fy)));
                int found = -1;
                if (land[sy * W + sx] != 0 && owner[sy * W + sx] == 0) found = sy * W + sx;
                else
                {
                    double best = double.MaxValue;
                    for (int r = 1; r <= 14 && found < 0; r++)
                        for (int dy = -r; dy <= r; dy++)
                            for (int dx = -r; dx <= r; dx++)
                            {
                                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                                int x = Projection.Col(sx + dx, W), y = sy + dy;
                                if (x < 0) continue;
                                if (y < 0 || y >= H) continue;
                                int i = y * W + x;
                                if (land[i] == 0 || owner[i] != 0) continue;
                                double d = dx * dx + dy * dy;
                                if (d < best) { best = d; found = i; }
                            }
                }
                if (found < 0)
                {
                    md.Warnings.Add($"seed {id} ({seeds[s].Lat},{seeds[s].Lon}) found no land nearby");
                    continue;
                }
                snap[id] = (float)Math.Sqrt(Math.Pow(found % W - sx, 2) + Math.Pow(found / W - sy, 2));
                seedPix[id] = found;
                owner[found] = (ushort)id;
                dist[found] = 0;
                provRegion[id] = region[found];
            }

            void Flood(List<int> starts, bool constrained)
            {
                const int B = 64;
                var q = new BucketQueue(B);
                foreach (int st in starts) q.Push((int)(dist[st] & (B - 1)), st);
                uint d = 0;
                while (q.Total > 0)
                {
                    int b = (int)(d & (B - 1));
                    while (q.Sizes[b] > 0)
                    {
                        int p = q.Pop(b);
                        if (dist[p] != d) continue;
                        int id = owner[p];
                        byte reg = provRegion[id];
                        int x = p % W, y = p / W;
                        for (int k = 0; k < 8; k++)
                        {
                            int ny = y + Dy[k];
                            if (ny < 0 || ny >= H) continue;
                            int nx = x + Dx[k];
                            nx = Projection.Col(nx, W);
                            if (nx < 0) continue;
                            int n = ny * W + nx;
                            if (land[n] == 0) continue;
                            if (constrained && region[n] != reg) continue;
                            uint nd = d + (k < 4 ? costO[n] : costD[n]);
                            if (nd < dist[n])
                            {
                                dist[n] = nd;
                                owner[n] = (ushort)id;
                                q.Push((int)(nd & (B - 1)), n);
                            }
                        }
                    }
                    d++;
                }
            }

            progress?.Invoke("Drawing provinces");
            var starts1 = new List<int>();
            for (int id = 1; id < P; id++) if (seedPix[id] >= 0) starts1.Add(seedPix[id]);
            Flood(starts1, true);
            Mark("flood1");

            // pass 2: countries without seeds are split among neighbouring provinces
            var starts2 = new List<int>();
            for (int i = 0; i < N; i++)
            {
                if (land[i] == 0) continue;
                dist[i] = owner[i] != 0 ? 0u : uint.MaxValue;
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (owner[i] == 0) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) continue;
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (land[n] != 0 && owner[n] == 0) { starts2.Add(i); break; }
                    }
                }
            Flood(starts2, false);
            Mark("flood2");

            // pass 3: nearby unseeded islands join the closest province across the water
            progress?.Invoke("Charting islands");
            {
                const int R = 22;
                var stamp = new int[N];
                var wd = new byte[N];
                var wsrc = new ushort[N];
                var frontier = new List<int>();
                for (int i = 0; i < N; i++)
                {
                    if (owner[i] == 0) continue;
                    int x = i % W, y = i / W;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) continue;
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (land[n] == 0) { frontier.Add(i); break; }
                    }
                }
                var q = new IntQueue();
                var comp = new IntQueue();
                for (int iter = 1; iter <= 80 && frontier.Count > 0; iter++)
                {
                    q.Clear();
                    foreach (int p in frontier) q.Push(p);
                    var next = new List<int>();
                    while (q.Count > 0)
                    {
                        int p = q.Shift();
                        ushort src = land[p] != 0 ? owner[p] : wsrc[p];
                        int dcur = land[p] != 0 ? 0 : wd[p];
                        int x = p % W, y = p / W;
                        for (int k = 0; k < 4; k++)
                        {
                            int ny = y + Dy[k];
                            if (ny < 0 || ny >= H) continue;
                            int nxc = Projection.Col(x + Dx[k], W);
                            if (nxc < 0) continue;
                            int n = ny * W + nxc;
                            if (land[n] == 0)
                            {
                                if (stamp[n] != iter && dcur + 1 <= R)
                                {
                                    stamp[n] = iter;
                                    wd[n] = (byte)(dcur + 1);
                                    wsrc[n] = src;
                                    q.Push(n);
                                }
                            }
                            else if (owner[n] == 0)
                            {
                                comp.Clear();
                                comp.Push(n);
                                owner[n] = src;
                                while (comp.Count > 0)
                                {
                                    int c = comp.Shift();
                                    int cx = c % W, cy = c / W;
                                    bool coastalPix = false;
                                    for (int kk = 0; kk < 8; kk++)
                                    {
                                        int my = cy + Dy[kk];
                                        if (my < 0 || my >= H) continue;
                                        int mxc = Projection.Col(cx + Dx[kk], W);
                                        if (mxc < 0) continue;
                                        int m = my * W + mxc;
                                        if (land[m] != 0)
                                        {
                                            if (owner[m] == 0) { owner[m] = src; comp.Push(m); }
                                        }
                                        else if (kk < 4) coastalPix = true;
                                    }
                                    if (coastalPix) next.Add(c);
                                }
                            }
                        }
                    }
                    frontier = next;
                }
            }
            Mark("islands");

            // 4. province stats
            progress?.Invoke("Measuring provinces");
            var area = new int[P];
            var sumDX = new double[P];
            var sumY = new double[P];
            var minXs = new int[P]; var minYs = new int[P]; var maxXs = new int[P]; var maxYs = new int[P];
            for (int i = 0; i < P; i++) { minXs[i] = int.MaxValue; minYs[i] = int.MaxValue; maxXs[i] = int.MinValue; maxYs[i] = int.MinValue; }
            var coastalP = new bool[P];
            var boundary = new byte[N];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    int id = owner[i];
                    if (land[i] == 0 || id == 0) { boundary[i] = 1; continue; }
                    area[id]++;
                    int sxp = seedPix[id] % W;
                    sumDX[id] += Projection.WrapDx(sxp, x);
                    sumY[id] += y;
                    if (x < minXs[id]) minXs[id] = x;
                    if (x > maxXs[id]) maxXs[id] = x;
                    if (y < minYs[id]) minYs[id] = y;
                    if (y > maxYs[id]) maxYs[id] = y;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) { boundary[i] = 1; continue; }
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (owner[n] != id) boundary[i] = 1;
                        if (land[n] == 0) coastalP[id] = true;
                    }
                }
            var inner = Chamfer(boundary, W, H);
            var poleBest = new int[P];
            var poleVal = new int[P];
            for (int i = 0; i < P; i++) { poleBest[i] = -1; poleVal[i] = -1; }
            for (int i = 0; i < N; i++)
            {
                int id = owner[i];
                if (id == 0 || land[i] == 0) continue;
                if (inner[i] > poleVal[id]) { poleVal[id] = inner[i]; poleBest[id] = i; }
            }
            Mark("stats");

            // 5. coast distance field
            progress?.Invoke("Filling the oceans");
            var water = new byte[N];
            for (int i = 0; i < N; i++) water[i] = land[i] != 0 ? (byte)0 : (byte)1;
            var toWater = Chamfer(water, W, H);
            var toLand = Chamfer(land, W, H);
            var coast = new byte[N * 2];
            for (int i = 0; i < N; i++)
            {
                double s = land[i] != 0 ? toWater[i] / 10.0 - 0.5 : -(toLand[i] / 10.0 - 0.5);
                coast[i * 2] = (byte)Math.Max(0, Math.Min(255, Math.Round(128 + s * 16)));
                coast[i * 2 + 1] = land[i] != 0 ? (byte)0 : (byte)Math.Min(255, Math.Round(toLand[i] / 10.0 * 3));
            }
            Mark("sdf");

            // 6. ids dilated into water for coastline shading
            var renderIds = (ushort[])owner.Clone();
            {
                var q = new IntQueue();
                var depth = new byte[N];
                for (int i = 0; i < N; i++) if (land[i] != 0) q.Push(i);
                while (q.Count > 0)
                {
                    int p = q.Shift();
                    if (depth[p] >= 6) continue;
                    int x = p % W, y = p / W;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) continue;
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (land[n] != 0 || depth[n] != 0) continue;
                        depth[n] = (byte)(depth[p] + 1);
                        renderIds[n] = renderIds[p];
                        q.Push(n);
                    }
                }
            }
            Mark("dilate");

            // 7. adjacency, border edges and crossing points
            progress?.Invoke("Tracing borders");
            var pairEdges = new Dictionary<int, List<int>>();
            var adjLen = new Dictionary<int, int>();
            var crossSum = new Dictionary<int, (double x, double y, int n)>();
            int CW = W + 1;
            void AddEdge(int a, int b, int c0, int c1, double mx, double my)
            {
                int key = MapData.PairKey(a, b);
                if (!pairEdges.TryGetValue(key, out var l)) pairEdges[key] = l = new List<int>();
                l.Add(c0);
                l.Add(c1);
                if (a != 0 && b != 0)
                {
                    crossSum.TryGetValue(key, out var cs);
                    crossSum[key] = (cs.x + mx, cs.y + my, cs.n + 1);
                }
            }
            void AddAdj(int a, int b)
            {
                if (a == 0 || b == 0) return;
                int key = MapData.PairKey(a, b);
                adjLen.TryGetValue(key, out int v);
                adjLen[key] = v + 1;
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (land[i] == 0) continue;
                    int a = owner[i];
                    if (x < W - 1)
                    {
                        int j = i + 1;
                        if (land[j] != 0 && owner[j] != a)
                        {
                            AddEdge(a, owner[j], y * CW + x + 1, (y + 1) * CW + x + 1, x + 1, y + 0.5);
                            AddAdj(a, owner[j]);
                        }
                    }
                    else
                    {
                        int j = y * W;
                        if (land[j] != 0 && owner[j] != a) AddAdj(a, owner[j]);
                    }
                    if (y < H - 1)
                    {
                        int j = i + W;
                        if (land[j] != 0 && owner[j] != a)
                        {
                            AddEdge(a, owner[j], (y + 1) * CW + x, (y + 1) * CW + x + 1, x + 0.5, y + 1);
                            AddAdj(a, owner[j]);
                        }
                    }
                }
            foreach (var kv in crossSum) md.Crossings[kv.Key] = ((float)(kv.Value.x / kv.Value.n), (float)(kv.Value.y / kv.Value.n), kv.Value.n);

            foreach (var kv in pairEdges)
            {
                int a = kv.Key / 65536, b = kv.Key % 65536;
                var edges = kv.Value;
                int m = edges.Count / 2;
                var adj = new Dictionary<int, List<int>>();
                for (int e = 0; e < m; e++)
                {
                    for (int s = 0; s < 2; s++)
                    {
                        int c = edges[e * 2 + s];
                        if (!adj.TryGetValue(c, out var l)) adj[c] = l = new List<int>(2);
                        l.Add(e);
                    }
                }
                var used = new bool[m];
                List<float> Walk(int start, int firstEdge, out bool closed)
                {
                    var pts = new List<float> { start % CW, start / CW };
                    int cur = start, e = firstEdge;
                    closed = false;
                    while (true)
                    {
                        used[e] = true;
                        int nextC = edges[e * 2] == cur ? edges[e * 2 + 1] : edges[e * 2];
                        pts.Add(nextC % CW);
                        pts.Add(nextC / CW);
                        cur = nextC;
                        if (cur == start) { closed = true; return pts; }
                        var l = adj[cur];
                        if (l.Count != 2) break;
                        int ne = used[l[0]] ? l[1] : l[0];
                        if (used[ne]) break;
                        e = ne;
                    }
                    return pts;
                }
                void Emit(List<float> pts, bool closed)
                {
                    if (closed) pts.RemoveRange(pts.Count - 2, 2);
                    var smooth = SmoothPolyline(pts, closed);
                    if (smooth.Count >= 4) md.Borders.Add(new GenBorder { A = a, B = b, Pts = smooth.ToArray() });
                }
                foreach (var ce in adj)
                {
                    if (ce.Value.Count == 2) continue;
                    foreach (int e in ce.Value) if (!used[e]) { var pts = Walk(ce.Key, e, out bool cl); Emit(pts, cl); }
                }
                for (int e = 0; e < m; e++)
                {
                    if (used[e]) continue;
                    var pts = Walk(edges[e * 2], e, out bool cl);
                    Emit(pts, cl);
                }
            }
            Mark("borders");

            // 8. water bodies & straits
            progress?.Invoke("Mapping sea lanes");
            var body = new int[N];
            for (int i = 0; i < N; i++) body[i] = -1;
            var bodySizes = new List<int>();
            {
                var q = new IntQueue();
                for (int i = 0; i < N; i++)
                {
                    if (land[i] != 0 || body[i] >= 0) continue;
                    int id = bodySizes.Count, size = 0;
                    body[i] = id;
                    q.Clear();
                    q.Push(i);
                    while (q.Count > 0)
                    {
                        int p = q.Shift();
                        size++;
                        int x = p % W, y = p / W;
                        for (int k = 0; k < 4; k++)
                        {
                            int ny = y + Dy[k];
                            if (ny < 0 || ny >= H) continue;
                            int nxc = Projection.Col(x + Dx[k], W);
                            if (nxc < 0) continue;
                            int n = ny * W + nxc;
                            if (land[n] != 0 || body[n] >= 0) continue;
                            body[n] = id;
                            q.Push(n);
                        }
                    }
                    bodySizes.Add(size);
                }
            }
            int ocean = 0;
            for (int b = 1; b < bodySizes.Count; b++) if (bodySizes[b] > bodySizes[ocean]) ocean = b;
            md.OceanBody = ocean;
            var provBodies = new HashSet<int>[P];
            for (int i = 0; i < P; i++) provBodies[i] = new HashSet<int>();
            for (int i = 0; i < N; i++)
            {
                int id = owner[i];
                if (id == 0) continue;
                int x = i % W, y = i / W;
                for (int k = 0; k < 4; k++)
                {
                    int ny = y + Dy[k];
                    if (ny < 0 || ny >= H) continue;
                    int nxc = Projection.Col(x + Dx[k], W);
                    if (nxc < 0) continue;
                    int n = ny * W + nxc;
                    if (land[n] == 0 && bodySizes[body[n]] >= 400) provBodies[id].Add(body[n]);
                }
            }
            var straitSet = new HashSet<int>();
            {
                const int R = 12;
                var wd = new byte[N];
                var wsrc = new ushort[N];
                var q = new IntQueue();
                for (int i = 0; i < N; i++)
                {
                    if (owner[i] == 0) continue;
                    int x = i % W, y = i / W;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) continue;
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (land[n] == 0 && wsrc[n] == 0) { wsrc[n] = owner[i]; wd[n] = 1; q.Push(n); }
                    }
                }
                while (q.Count > 0)
                {
                    int p = q.Shift();
                    int src = wsrc[p];
                    int x = p % W, y = p / W;
                    for (int k = 0; k < 4; k++)
                    {
                        int ny = y + Dy[k];
                        if (ny < 0 || ny >= H) continue;
                        int nxc = Projection.Col(x + Dx[k], W);
                        if (nxc < 0) continue;
                        int n = ny * W + nxc;
                        if (land[n] != 0)
                        {
                            int o = owner[n];
                            if (o != 0 && o != src) straitSet.Add(MapData.PairKey(o, src));
                        }
                        else if (wsrc[n] != 0)
                        {
                            int o = wsrc[n];
                            if (o != src && wd[n] + wd[p] <= R) straitSet.Add(MapData.PairKey(o, src));
                        }
                        else if (wd[p] < R)
                        {
                            wsrc[n] = (ushort)src;
                            wd[n] = (byte)(wd[p] + 1);
                            q.Push(n);
                        }
                    }
                }
            }
            Mark("water");

            // 9. procedural heightmap
            progress?.Invoke("Raising mountains");
            BuildHeights(md, owner, land, toWater, toLand, body, ocean, seeds, rngSeed);
            Mark("heights");

            // 10. prop samples (reservoir sampling)
            var rnd = new Util.Random32(rngSeed);
            var K = new int[P];
            for (int id = 1; id < P; id++) K[id] = Math.Max(2, Math.Min(120, (int)Math.Round(area[id] / 30.0)));
            var samp = new float[P][];
            for (int id = 0; id < P; id++) samp[id] = new float[K[id] * 2];
            var seen = new int[P];
            for (int i = 0; i < N; i++)
            {
                int id = owner[i];
                if (id == 0 || inner[i] < 10) continue;
                int c = seen[id]++;
                float x = i % W + (float)rnd.Next(), y = i / W + (float)rnd.Next();
                if (c < K[id]) { samp[id][c * 2] = x; samp[id][c * 2 + 1] = y; }
                else
                {
                    int r = (int)(rnd.Next() * (c + 1));
                    if (r < K[id]) { samp[id][r * 2] = x; samp[id][r * 2 + 1] = y; }
                }
            }
            Mark("samples");

            // 11. assemble
            var neighbors = new List<int>[P];
            var straits = new List<int>[P];
            for (int i = 0; i < P; i++) { neighbors[i] = new List<int>(); straits[i] = new List<int>(); }
            foreach (int key in adjLen.Keys) { int a = key / 65536, b = key % 65536; neighbors[a].Add(b); neighbors[b].Add(a); }
            foreach (int key in straitSet)
            {
                if (adjLen.ContainsKey(key)) continue;
                int a = key / 65536, b = key % 65536;
                straits[a].Add(b);
                straits[b].Add(a);
            }
            var heightSum = new double[P];
            var heightCnt = new int[P];
            for (int i = 0; i < N; i += 3)
            {
                int id = owner[i];
                if (id == 0) continue;
                heightSum[id] += md.SampleHeight(i % W, i / W);
                heightCnt[id]++;
            }
            md.Provinces = new GenProvince[P];
            for (int id = 0; id < P; id++)
            {
                int sp = seedPix[id];
                if (id > 0 && sp >= 0 && area[id] == 0) md.Warnings.Add($"province {id} has no area");
                if (id > 0 && sp < 0) md.Warnings.Add($"province {id} was not placed");
                int sx = sp >= 0 ? sp % W : 0, sy = sp >= 0 ? sp / W : 0;
                double cx = area[id] > 0 ? sx + sumDX[id] / area[id] : sx;
                cx = Projection.Wraps ? ((cx % W) + W) % W : Math.Max(0, Math.Min(W - 1, cx));
                int pb = poleBest[id];
                neighbors[id].Sort();
                straits[id].Sort();
                var wb = new List<int>(provBodies[id]);
                md.Provinces[id] = new GenProvince
                {
                    Id = id,
                    SeedX = sx + 0.5f,
                    SeedY = sy + 0.5f,
                    SnapDist = snap[id],
                    Region = regionNames[provRegion[id]],
                    Area = area[id],
                    Cx = (float)cx + 0.5f,
                    Cy = area[id] > 0 ? (float)(sumY[id] / area[id]) + 0.5f : sy + 0.5f,
                    PoleX = pb >= 0 ? pb % W + 0.5f : sx + 0.5f,
                    PoleY = pb >= 0 ? pb / W + 0.5f : sy + 0.5f,
                    MinX = minXs[id], MinY = minYs[id], MaxX = maxXs[id], MaxY = maxYs[id],
                    Coastal = coastalP[id],
                    WaterBodies = wb.ToArray(),
                    Neighbors = neighbors[id].ToArray(),
                    Straits = straits[id].ToArray(),
                    Samples = SubArray(samp[id], Math.Min(K[id], seen[id]) * 2),
                    MeanHeight = heightCnt[id] > 0 ? (float)(heightSum[id] / heightCnt[id]) : 0,
                };
            }
            md.Ids = owner;
            md.RenderIds = renderIds;
            md.Land = land;
            md.Coast = coast;
            return md;
        }

        static float[] SubArray(float[] a, int n)
        {
            var r = new float[n];
            Array.Copy(a, r, n);
            return r;
        }

        /// <summary>
        /// Chamfer distance transform (weights 10/14): distance to the nearest source pixel ×10. On a world map the
        /// neighbours are taken across the date line and the two sweeps run twice to carry distances over the seam.
        /// </summary>
        public static ushort[] Chamfer(byte[] isSource, int W, int H)
        {
            const int INF = 65000;
            var d = new ushort[W * H];
            for (int i = 0; i < d.Length; i++) d[i] = isSource[i] != 0 ? (ushort)0 : (ushort)INF;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        int v = d[i];
                        if (v == 0) continue;
                        int xl = x > 0 ? x - 1 : Projection.Wraps ? W - 1 : x, xr = x < W - 1 ? x + 1 : Projection.Wraps ? 0 : x;
                        if (d[y * W + xl] + 10 < v) v = d[y * W + xl] + 10;
                        if (y > 0)
                        {
                            int u = (y - 1) * W;
                            if (d[u + x] + 10 < v) v = d[u + x] + 10;
                            if (d[u + xl] + 14 < v) v = d[u + xl] + 14;
                            if (d[u + xr] + 14 < v) v = d[u + xr] + 14;
                        }
                        d[i] = (ushort)v;
                    }
                for (int y = H - 1; y >= 0; y--)
                    for (int x = W - 1; x >= 0; x--)
                    {
                        int i = y * W + x;
                        int v = d[i];
                        if (v == 0) continue;
                        int xl = x > 0 ? x - 1 : Projection.Wraps ? W - 1 : x, xr = x < W - 1 ? x + 1 : Projection.Wraps ? 0 : x;
                        if (d[y * W + xr] + 10 < v) v = d[y * W + xr] + 10;
                        if (y < H - 1)
                        {
                            int u = (y + 1) * W;
                            if (d[u + x] + 10 < v) v = d[u + x] + 10;
                            if (d[u + xr] + 14 < v) v = d[u + xr] + 14;
                            if (d[u + xl] + 14 < v) v = d[u + xl] + 14;
                        }
                        d[i] = (ushort)v;
                    }
            }
            return d;
        }

        // ---- border smoothing ---------------------------------------------------------------

        static List<float> SmoothPolyline(List<float> pts, bool closed)
        {
            int n = pts.Count / 2;
            if (n < 2) return pts;
            var outp = new List<float>();
            if (closed)
            {
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    outp.Add((pts[i * 2] + pts[j * 2]) / 2);
                    outp.Add((pts[i * 2 + 1] + pts[j * 2 + 1]) / 2);
                }
            }
            else
            {
                outp.Add(pts[0]); outp.Add(pts[1]);
                for (int i = 0; i < n - 1; i++)
                {
                    outp.Add((pts[i * 2] + pts[i * 2 + 2]) / 2);
                    outp.Add((pts[i * 2 + 1] + pts[i * 2 + 3]) / 2);
                }
                outp.Add(pts[(n - 1) * 2]); outp.Add(pts[(n - 1) * 2 + 1]);
            }
            int m = outp.Count / 2;
            if (m >= 3)
            {
                var c = new List<float>();
                if (!closed) { c.Add(outp[0]); c.Add(outp[1]); }
                int segs = closed ? m : m - 1;
                for (int i = 0; i < segs; i++)
                {
                    int j = (i + 1) % m;
                    float ax = outp[i * 2], ay = outp[i * 2 + 1], bx = outp[j * 2], by = outp[j * 2 + 1];
                    c.Add(ax * 0.75f + bx * 0.25f); c.Add(ay * 0.75f + by * 0.25f);
                    c.Add(ax * 0.25f + bx * 0.75f); c.Add(ay * 0.25f + by * 0.75f);
                }
                if (!closed) { c.Add(outp[(m - 1) * 2]); c.Add(outp[(m - 1) * 2 + 1]); }
                outp = c;
            }
            return Simplify(outp, 0.12f, closed);
        }

        static List<float> Simplify(List<float> pts, float eps, bool closed)
        {
            int n = pts.Count / 2;
            if (n <= 3) return pts;
            var keep = new bool[n];
            keep[0] = keep[n - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, n - 1));
            float eps2 = eps * eps;
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                float ax = pts[a * 2], ay = pts[a * 2 + 1], bx = pts[b * 2], by = pts[b * 2 + 1];
                float dx = bx - ax, dy = by - ay;
                float len2 = dx * dx + dy * dy;
                if (len2 < 1e-9f) len2 = 1e-9f;
                int best = -1;
                float bestD = eps2;
                for (int i = a + 1; i < b; i++)
                {
                    float px = pts[i * 2] - ax, py = pts[i * 2 + 1] - ay;
                    float t = Math.Max(0, Math.Min(1, (px * dx + py * dy) / len2));
                    float ex = px - t * dx, ey = py - t * dy;
                    float d2 = ex * ex + ey * ey;
                    if (d2 > bestD) { bestD = d2; best = i; }
                }
                if (best >= 0)
                {
                    keep[best] = true;
                    stack.Push((a, best));
                    stack.Push((best, b));
                }
            }
            var r = new List<float>();
            for (int i = 0; i < n; i++) if (keep[i]) { r.Add(pts[i * 2]); r.Add(pts[i * 2 + 1]); }
            if (closed) { r.Add(r[0]); r.Add(r[1]); }
            return r;
        }

        // ---- procedural heightmap -------------------------------------------------------------

        static float TerrainBase(char t)
        {
            switch (t)
            {
                case 'M': return 1500;
                case 'H': return 650;
                case 'D': return 450;
                case 'T': return 280;
                case 'F': return 320;
                case 'J': return 250;
                case 'S': return 30;
                default: return 170;
            }
        }

        /// <summary>
        /// Real elevation for the heightmap (set before <see cref="Generate"/>); when null the heights are procedural,
        /// raised from the provinces' terrain types.
        /// </summary>
        public static WorldElevation Elevation;

        /// <summary>
        /// Heights from real elevation. The coastline still comes from the country shapes (so provinces and the land
        /// agree): land is kept above sea level and the sea below it; a little fine noise adds texture below the data's
        /// ~9 km resolution.
        /// </summary>
        static void RealHeights(MapData md, byte[] land, ushort[] toLand, int[] body, int ocean, int seed)
        {
            int W = Projection.W, H = Projection.H;
            int HW = W / 2, HH = H / 2;
            md.HeightW = HW;
            md.HeightH = HH;
            var h = new float[HW * HH];
            var e = Elevation;
            for (int y = 0; y < HH; y++)
                for (int x = 0; x < HW; x++)
                {
                    int landN = 0; bool lake = false; float seaDist = 0;
                    float sum = 0;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int px = x * 2 + dx, py = y * 2 + dy;
                            int i = py * W + px;
                            if (land[i] != 0) landN++;
                            else { seaDist += toLand[i]; if (body[i] != ocean) lake = true; }
                            Projection.Unproject(px + 0.5, py + 0.5, out double lon, out double lat);
                            sum += e.Sample(lon, lat);
                        }
                    float real = sum / 4;
                    float fine = (float)(Noise.Fbm(x / 7.0, y / 7.0, seed + 21, 3) * (40 + Math.Max(0, real) * 0.04));
                    int o = y * HW + x;
                    if (landN >= 2) h[o] = Math.Max(3f, real + fine);
                    else if (lake) h[o] = Math.Min(real - 4, Math.Max(real - 60, -40)); // lakes keep their basin
                    else
                    {
                        // real bathymetry, but always a shallow shelf right at the coast the country shapes define
                        float d = seaDist / Math.Max(1, 4 - landN) / 10f;
                        h[o] = Math.Min(-6f - d * 4, real);
                    }
                }
            md.Heights = h;
        }

        static void BuildHeights(MapData md, ushort[] owner, byte[] land, ushort[] toWater, ushort[] toLand, int[] body, int ocean, SeedPoint[] seeds, int seed)
        {
            if (Elevation != null) { RealHeights(md, land, toLand, body, ocean, seed); return; }
            int W = Projection.W, H = Projection.H;
            int HW = W / 2, HH = H / 2;
            md.HeightW = HW;
            md.HeightH = HH;
            int HN = HW * HH;
            // downsample inputs
            var target = new float[HN];
            var mountain = new float[HN];
            var hill = new float[HN];
            var landF = new float[HN];
            var coastDist = new float[HN];
            var seaDist = new float[HN];
            var lake = new byte[HN];
            for (int y = 0; y < HH; y++)
                for (int x = 0; x < HW; x++)
                {
                    int hi = y * HW + x;
                    float tSum = 0, mSum = 0, hSum = 0, lSum = 0, cd = 0, sd = 0;
                    bool isLake = false;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int i = (y * 2 + dy) * W + x * 2 + dx;
                            if (land[i] != 0)
                            {
                                int id = owner[i];
                                char t = id > 0 && id <= seeds.Length ? seeds[id - 1].Terrain : 'P';
                                tSum += TerrainBase(t);
                                if (t == 'M') mSum += 1;
                                if (t == 'H') hSum += 1;
                                lSum += 1;
                                cd += toWater[i];
                            }
                            else
                            {
                                sd += toLand[i];
                                if (body[i] != ocean) isLake = true;
                            }
                        }
                    target[hi] = tSum / 4;
                    mountain[hi] = mSum / 4;
                    hill[hi] = hSum / 4;
                    landF[hi] = lSum / 4;
                    coastDist[hi] = cd / 4 / 10f;
                    seaDist[hi] = sd / 4 / 10f;
                    lake[hi] = isLake ? (byte)1 : (byte)0;
                }
            BoxBlur(target, HW, HH, 6, 3);
            BoxBlur(mountain, HW, HH, 5, 3);
            BoxBlur(hill, HW, HH, 4, 3);
            var h = new float[HN];
            for (int y = 0; y < HH; y++)
            {
                Projection.Unproject(0, y * 2, out _, out double lat);
                for (int x = 0; x < HW; x++)
                {
                    int i = y * HW + x;
                    double wx = x, wy = y;
                    // domain warp for organic ridgelines
                    double qx = wx + 18 * Noise.Gradient(wx / 90.0, wy / 90.0, seed + 11);
                    double qy = wy + 18 * Noise.Gradient(wx / 90.0 + 5.2, wy / 90.0 + 1.3, seed + 12);
                    if (landF[i] > 0.5f)
                    {
                        double rise = Noise.SmoothStep(0, 14, coastDist[i]);
                        double baseH = 8 + target[i] * rise;
                        double m = Math.Pow(Math.Max(0, mountain[i]), 1.2);
                        double ridge = Noise.Ridged(qx / 38.0, qy / 38.0, seed + 3);
                        double peaks = m * (Math.Pow(ridge, 1.6) * 3400 + (Noise.Fbm(qx / 14.0, qy / 14.0, seed + 5, 3) * 0.5 + 0.5) * 500);
                        double hills = Math.Max(0, hill[i]) * (Noise.Fbm(qx / 16.0, qy / 16.0, seed + 7, 4) * 0.5 + 0.5) * 520;
                        double roll = Noise.Fbm(wx / 45.0, wy / 45.0, seed + 9, 4) * 110 + Noise.Fbm(wx / 9.0, wy / 9.0, seed + 13, 2) * 25;
                        double val = baseH + (peaks + hills) * Noise.SmoothStep(0, 6, coastDist[i]) + roll * rise;
                        h[i] = (float)Math.Max(2, val);
                    }
                    else
                    {
                        double d = seaDist[i];
                        double depth;
                        if (lake[i] != 0) depth = 8 + 60 * Noise.SmoothStep(0, 6, d);
                        else depth = 15 + 160 * Noise.SmoothStep(0, 6, d) + 3600 * Noise.SmoothStep(8, 60, d)
                                     + (Noise.Fbm(wx / 30.0, wy / 30.0, seed + 17, 3) * 0.5 + 0.5) * 700 * Noise.SmoothStep(10, 40, d);
                        h[i] = (float)-depth;
                    }
                }
            }
            md.Heights = h;
        }

        /// <summary>Repeated separable box blur ≈ gaussian; wraps horizontally.</summary>
        static void BoxBlur(float[] a, int W, int H, int r, int passes)
        {
            var tmp = new float[a.Length];
            float inv = 1f / (2 * r + 1);
            for (int p = 0; p < passes; p++)
            {
                for (int y = 0; y < H; y++)
                {
                    int row = y * W;
                    float acc = 0;
                    for (int k = -r; k <= r; k++) acc += a[row + ((k % W) + W) % W];
                    for (int x = 0; x < W; x++)
                    {
                        tmp[row + x] = acc * inv;
                        acc += a[row + (x + r + 1) % W] - a[row + ((x - r) % W + W) % W];
                    }
                }
                for (int x = 0; x < W; x++)
                {
                    float acc = 0;
                    for (int k = -r; k <= r; k++) acc += tmp[Math.Max(0, Math.Min(H - 1, k)) * W + x];
                    for (int y = 0; y < H; y++)
                    {
                        a[y * W + x] = acc * inv;
                        int add = Math.Min(H - 1, y + r + 1), sub = Math.Max(0, y - r);
                        acc += tmp[add * W + x] - tmp[sub * W + x];
                    }
                }
            }
        }
    }
}
