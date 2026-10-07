using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace IronFront.Core.Map
{
    /// <summary>A canal or a narrow strait: water only when open (canals by date) and passable to those its holder allows.</summary>
    public sealed class Passage
    {
        public string Name;
        /// <summary>Opening date (0 = a natural strait, always there).</summary>
        public int Year, Month;
        /// <summary>The province whose holder controls the passage (closed to its enemies).</summary>
        public int Prov;
        public List<int> Cells = new List<int>();
        public bool Canal => Year > 0;
        /// <summary>Its holder can close it to enemy shipping (canals, the Turkish straits, the Danish sounds).</summary>
        public bool Closable => Canal || Name == "Dardanelles" || Name == "Bosporus" || Name == "Øresund" || Name == "Great Belt" || Name == "Kanmon Strait" || Name == "Qiongzhou Strait";
    }

    /// <summary>
    /// A coarse grid of the map's seas (one cell = 8 map pixels, about 20–25 km) for sea lanes: fleets and convoys steam
    /// across it. Canals open on their historical dates; narrow straits are forced open (the map's coastline closes them
    /// at this resolution) and, like the canals, are shut to the enemies of whoever holds their shores.
    /// </summary>
    public sealed class SeaGrid
    {
        public int Step, W, H;
        /// <summary>1 = open sea, 0 = land.</summary>
        public byte[] Water;
        /// <summary>Per cell: passage index + 1 (0 = none).</summary>
        public ushort[] Pass;
        public List<Passage> Passages = new List<Passage>();
        /// <summary>Per province id: the sea cell off its coast (-1 = landlocked).</summary>
        public int[] ProvCell;
        /// <summary>Per province id: the point of its coast nearest its seat (map pixels; the harbour).</summary>
        public float[] ProvCoast;

        public int N => W * H;
        public int X(int c) => c % W;
        public int Y(int c) => c / W;
        public float Cx(int c) => (c % W + 0.5f) * Step;
        public float Cy(int c) => (c / W + 0.5f) * Step;

        public int CellAt(double px, double py)
        {
            int x = (int)Math.Floor(px / Step), y = (int)Math.Floor(py / Step);
            x = Projection.Wraps ? ((x % W) + W) % W : Math.Max(0, Math.Min(W - 1, x));
            y = Math.Max(0, Math.Min(H - 1, y));
            return y * W + x;
        }

        // ---- the historical passages -------------------------------------------------------------------------

        static readonly (string name, int year, int month, double[] pts)[] Defs =
        {
            // the narrows of East Asia's seas, as (lat, lon) points along each channel
            ("Tsugaru Strait", 0, 0, new[] { 41.50, 139.90, 41.45, 140.50, 41.50, 141.20 }),
            ("Kanmon Strait", 0, 0, new[] { 34.00, 130.60, 33.95, 130.95, 33.90, 131.30 }),
            ("Uraga Channel", 0, 0, new[] { 35.45, 139.80, 35.25, 139.75, 35.05, 139.78 }),
            ("Lower Yangtze", 0, 0, new[] { 31.95, 120.25, 31.80, 120.90, 31.55, 121.40, 31.35, 121.90 }),
            ("Bungo Channel", 0, 0, new[] { 33.60, 131.95, 33.30, 132.00, 33.00, 132.10 }),
            ("La Pérouse Strait", 0, 0, new[] { 45.55, 141.55, 45.70, 141.95, 45.80, 142.35 }),
            ("Strait of Tartary", 0, 0, new[] { 52.45, 141.50, 52.15, 141.60, 51.85, 141.70 }),
            ("Qiongzhou Strait", 0, 0, new[] { 20.25, 109.85, 20.20, 110.25, 20.15, 110.65 }),
            ("San Bernardino Strait", 0, 0, new[] { 12.70, 124.00, 12.55, 124.25, 12.45, 124.50 }),
            ("Surigao Strait", 0, 0, new[] { 10.60, 125.40, 10.30, 125.40, 10.00, 125.35 }),
            ("Singapore Strait", 0, 0, new[] { 1.30, 103.40, 1.20, 103.85, 1.30, 104.30 }),
            ("Sunda Strait", 0, 0, new[] { -5.70, 105.60, -6.00, 105.80, -6.30, 105.60 }),
            ("Lombok Strait", 0, 0, new[] { -8.20, 115.75, -8.50, 115.75, -8.80, 115.80 }),
            ("Palk Strait", 0, 0, new[] { 10.00, 79.50, 9.70, 79.40, 9.30, 79.30 }),
            ("Torres Strait", 0, 0, new[] { -10.30, 141.80, -10.50, 142.30, -10.60, 142.90 }),
        };

        // ---- building (map tools) ------------------------------------------------------------------------------

        /// <summary>Build the grid from the generated map's land mask and province bitmap.</summary>
        public static SeaGrid FromMap(MapData map, int step = 8)
        {
            int MW = map.Width, MH = map.Height;
            var g = new SeaGrid { Step = step, W = MW / step, H = MH / step };
            g.Water = new byte[g.N];
            g.Pass = new ushort[g.N];
            for (int cy = 0; cy < g.H; cy++)
                for (int cx = 0; cx < g.W; cx++)
                {
                    int sea = 0;
                    for (int dy = 0; dy < step; dy++)
                        for (int dx = 0; dx < step; dx++)
                            if (map.Land[(cy * step + dy) * MW + cx * step + dx] == 0) sea++;
                    // a cell is navigable when most of it is sea
                    g.Water[cy * g.W + cx] = (byte)(sea * 10 >= step * step * 6 ? 1 : 0);
                }
            // the polar ice: the Arctic seas off Siberia and Canada and the high Arctic are closed to shipping
            for (int cy = 0; cy < g.H; cy++)
            {
                Projection.Unproject(0, (cy + 0.5) * step, out _, out double lat);
                for (int cx = 0; cx < g.W; cx++)
                {
                    Projection.Unproject((cx + 0.5) * step, 0, out double lon, out _);
                    bool ice = lat > 72.5 || (lat > 66 && (lon > 58 || lon < -52)) || (lat > 62 && lon < -60 && lon > -100);
                    if (ice) g.Water[cy * g.W + cx] = 0;
                }
            }
            // passages
            for (int i = 0; i < Defs.Length; i++)
            {
                var (name, year, month, pts) = Defs[i];
                bool inside = true;
                for (int k = 0; k + 1 < pts.Length; k += 2) inside &= Projection.Inside(pts[k + 1], pts[k]);
                if (!inside) continue;
                var p = new Passage { Name = name, Year = year, Month = month };
                var cells = new HashSet<int>();
                for (int k = 0; k + 3 < pts.Length; k += 2)
                {
                    Projection.Project(pts[k + 1], pts[k], out double x0, out double y0);
                    Projection.Project(pts[k + 3], pts[k + 2], out double x1, out double y1);
                    double len = Math.Max(Math.Abs(Projection.WrapDx(x0, x1)), Math.Abs(y1 - y0));
                    int n = Math.Max(1, (int)Math.Ceiling(len / (step * 0.4)));
                    for (int s = 0; s <= n; s++)
                    {
                        double f = s / (double)n;
                        cells.Add(g.CellAt(x0 + Projection.WrapDx(x0, x1) * f, y0 + (y1 - y0) * f));
                    }
                }
                // widen by one cell where the line passes diagonally between two land cells
                foreach (int c in cells.ToList())
                {
                    int x = g.X(c), y = g.Y(c);
                    foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
                    {
                        int nx = Projection.Wraps ? (x + dx) % g.W : Math.Min(g.W - 1, x + dx), ny = Math.Min(g.H - 1, y + dy);
                        int nc = ny * g.W + nx;
                        if (cells.Contains(nc)) continue;
                        // keep the channel 4-connected
                        int xr = Projection.Wraps ? (x + 1) % g.W : Math.Min(g.W - 1, x + 1);
                        int diag = (Math.Min(g.H - 1, y + 1)) * g.W + xr;
                        if (cells.Contains(diag) && !cells.Contains(y * g.W + xr) && !cells.Contains(Math.Min(g.H - 1, y + 1) * g.W + x)) cells.Add(nc);
                    }
                }
                p.Cells = cells.Where(c => g.Water[c] == 0 || true).OrderBy(c => c).ToList();
                // the controlling province: the one under the middle of the passage (or the nearest seat)
                double midLat = pts[pts.Length / 2 / 2 * 2], midLon = pts[pts.Length / 2 / 2 * 2 + 1];
                Projection.Project(midLon, midLat, out double mx, out double my);
                int best = 0;
                double bd = double.MaxValue;
                for (int pid = 1; pid < map.Provinces.Length; pid++)
                {
                    var gp = map.Provinces[pid];
                    double d = Math.Pow(Projection.WrapDx(mx, gp.SeedX), 2) + Math.Pow(gp.SeedY - my, 2);
                    if (d < bd) { bd = d; best = pid; }
                }
                p.Prov = best;
                g.Passages.Add(p);
                foreach (int c in p.Cells) if (g.Water[c] == 0 || !p.Canal) g.Pass[c] = (ushort)g.Passages.Count;
                // straits are always water (their control is what matters); canal cells stay land until opened
                if (!p.Canal) foreach (int c in p.Cells) g.Water[c] = 1;
            }
            // each coastal province's harbour: the coast pixel nearest its seat, and the sea cell off it
            g.ProvCell = Enumerable.Repeat(-1, map.Provinces.Length).ToArray();
            g.ProvCoast = new float[map.Provinces.Length * 2];
            var bestD = Enumerable.Repeat(double.MaxValue, map.Provinces.Length).ToArray();
            var bestPx = new int[map.Provinces.Length];
            for (int y = 1; y < MH - 1; y++)
                for (int x = 0; x < MW; x++)
                {
                    int i = y * MW + x;
                    if (map.Land[i] == 0) continue;
                    int pid = map.Ids[i];
                    if (pid <= 0 || !map.Provinces[pid].Coastal) continue;
                    int xl = Projection.Wraps ? (x + MW - 1) % MW : Math.Max(0, x - 1), xr = Projection.Wraps ? (x + 1) % MW : Math.Min(MW - 1, x + 1);
                    if (map.Land[y * MW + xl] != 0 && map.Land[y * MW + xr] != 0 && map.Land[i - MW] != 0 && map.Land[i + MW] != 0) continue;
                    var gp = map.Provinces[pid];
                    double d = Math.Pow(Projection.WrapDx(gp.SeedX, x), 2) + Math.Pow(y - gp.SeedY, 2);
                    if (d < bestD[pid]) { bestD[pid] = d; bestPx[pid] = i; }
                }
            for (int pid = 1; pid < map.Provinces.Length; pid++)
            {
                if (bestD[pid] == double.MaxValue) continue;
                int px = bestPx[pid] % MW, py = bestPx[pid] / MW;
                g.ProvCoast[pid * 2] = px + 0.5f;
                g.ProvCoast[pid * 2 + 1] = py + 0.5f;
                g.ProvCell[pid] = g.NearestWater(px, py, 6, false);
            }
            return g;
        }

        /// <summary>The nearest navigable (or canal) cell to a map point, within a radius in cells (-1 if none).</summary>
        public int NearestWater(double px, double py, int radius = 12, bool canals = false)
        {
            int c0 = CellAt(px, py);
            int gx = X(c0), gy = Y(c0);
            int best = -1;
            double bd = double.MaxValue;
            for (int r = 0; r <= radius; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int y = gy + dy;
                        if (y < 0 || y >= H) continue;
                        int cxw = Projection.Col(gx + dx, W);
                        if (cxw < 0) continue;
                        int c = y * W + cxw;
                        if (Water[c] == 0 && !(canals && Pass[c] != 0)) continue;
                        double d = Math.Pow(Projection.WrapDx(px, Cx(c)), 2) + Math.Pow(Cy(c) - py, 2);
                        if (d < bd) { bd = d; best = c; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }

        // ---- (de)serialisation for the web build -------------------------------------------------------------

        public Dictionary<string, object> Encode()
        {
            var runs = new List<object>();
            byte cur = 0;
            int run = 0;
            foreach (byte b in Water)
            {
                if (b == cur) { run++; continue; }
                runs.Add(run);
                cur = b;
                run = 1;
            }
            runs.Add(run);
            return new Dictionary<string, object>
            {
                ["step"] = Step, ["w"] = W, ["h"] = H, ["runs"] = runs,
                ["passages"] = Passages.Select(p => (object)new Dictionary<string, object>
                {
                    ["name"] = p.Name, ["year"] = p.Year, ["month"] = p.Month, ["prov"] = p.Prov, ["cells"] = p.Cells.Select(c => (object)c).ToList(),
                }).ToList(),
                ["provCell"] = ProvCell.Select(c => (object)c).ToList(),
                ["provCoast"] = ProvCoast.Select(v => (object)Math.Round(v, 1)).ToList(),
            };
        }

        public static SeaGrid Decode(Dictionary<string, object> o)
        {
            double Num(object v) => Convert.ToDouble(v, CultureInfo.InvariantCulture);
            List<object> Arr(object v) => (List<object>)v;
            var g = new SeaGrid { Step = (int)Num(o["step"]), W = (int)Num(o["w"]), H = (int)Num(o["h"]) };
            g.Water = new byte[g.N];
            g.Pass = new ushort[g.N];
            int i = 0;
            byte cur = 0;
            foreach (var r in Arr(o["runs"]))
            {
                int n = (int)Num(r);
                for (int k = 0; k < n && i < g.N; k++) g.Water[i++] = cur;
                cur = (byte)(1 - cur);
            }
            int idx = 0;
            foreach (var po in Arr(o["passages"]))
            {
                var d = (Dictionary<string, object>)po;
                var p = new Passage { Name = (string)d["name"], Year = (int)Num(d["year"]), Month = (int)Num(d["month"]), Prov = (int)Num(d["prov"]) };
                p.Cells = Arr(d["cells"]).Select(c => (int)Num(c)).ToList();
                g.Passages.Add(p);
                idx++;
                foreach (int c in p.Cells) if (g.Water[c] == 0 || !p.Canal) g.Pass[c] = (ushort)idx;
            }
            g.ProvCell = Arr(o["provCell"]).Select(c => (int)Num(c)).ToArray();
            g.ProvCoast = Arr(o["provCoast"]).Select(c => (float)Num(c)).ToArray();
            return g;
        }

        public string Describe()
        {
            var sb = new StringBuilder();
            sb.Append($"sea grid {W}x{H} (step {Step}): {Water.Count(b => b == 1)} water cells; ");
            foreach (var p in Passages) sb.Append($"{p.Name} ({p.Cells.Count} cells, prov {p.Prov}); ");
            return sb.ToString();
        }
    }
}
