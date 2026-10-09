using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using IronFront.Core.Data;
using IronFront.Core.Map;
using IronFront.Core.Sim;
using IronFront.Core.Util;

namespace IronFront.Tools
{
    public static class Program
    {
        static string Root => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

        public static int Main(string[] args)
        {
            string cmd = args.Length > 0 ? args[0] : "map";
            if (cmd == "map") return MapCheck(args);
            if (cmd == "fleetvis")
            {
                // which rule shows each foreign fleet to a player at the start (tools/Sim fleetvis USA)
                var map = LoadMap(); PrepareGeo(map);
                var g = Setup.NewGame(map, args[1]);
                foreach (var f in g.Fleets.Values.Where(f => args.Length > 2 && f.Owner == args[2])) Console.WriteLine($"  own: {f.Name} at {g.Provinces[f.Base].Name}");
                foreach (var f in g.Fleets.Values.Where(f => f.Owner != args[1]))
                {
                    if (!Intel.CanSeeFleet(g, args[1], f)) continue;
                    var (hx, hy) = SeaLanes.Harbour(g, f.Base);
                    Console.WriteLine($"{f.Owner} {f.Name} at {f.X:0},{f.Y:0} base {g.Provinces[f.Base].Name} (harbour dist {SeaLanes.Dist(f.X, f.Y, hx, hy):0} km, cityvis {Intel.CityVis(g, args[1], f.Base)}, shares {Intel.SharesWith(g, f.Owner, args[1])})");
                }
                return 0;
            }
            if (cmd == "sim") return SimRun(args);
            if (cmd == "art") return ArtPreview(args);
            if (cmd == "geo") return GeoBuild();
            if (cmd == "geoasia") return GeoAsia();
            if (cmd == "webtest") return WebTest.Run(Root);
            if (cmd == "armytest") return ArmyTest.Run(Root);
            if (cmd == "plantest") return PlanTest.Run(Root);
            if (cmd == "combattest") { var cm = LoadMap(); PrepareGeo(cm); return CombatTest.Run(() => Setup.NewGame(cm, "CHI", 1900)); }
            if (cmd == "i18n") return I18nDump.Run(Root);
            if (cmd == "webmodels") return WebModels.Build(Root);
            if (cmd == "seadebug")
            {
                var map = LoadMap();
                var grid = SeaGrid.FromMap(map);
                for (int k = 1; k + 1 < args.Length; k += 2)
                {
                    double lat = double.Parse(args[k], System.Globalization.CultureInfo.InvariantCulture), lon = double.Parse(args[k + 1], System.Globalization.CultureInfo.InvariantCulture);
                    Projection.Project(lon, lat, out double x, out double y);
                    int c0 = grid.CellAt(x, y);
                    Console.WriteLine($"around {lat},{lon} (cell {grid.X(c0)},{grid.Y(c0)}):");
                    for (int dy = -7; dy <= 7; dy++)
                    {
                        var sb = new System.Text.StringBuilder("  ");
                        for (int dx = -12; dx <= 12; dx++)
                        {
                            int cy = grid.Y(c0) + dy, cx = (grid.X(c0) + dx + grid.W) % grid.W;
                            if (cy < 0 || cy >= grid.H) { sb.Append(' '); continue; }
                            int c = cy * grid.W + cx;
                            char ch = grid.Pass[c] != 0 ? (grid.Water[c] != 0 ? 'S' : 'C') : grid.Water[c] != 0 ? '~' : '#';
                            if (dx == 0 && dy == 0) ch = ch == '#' ? 'X' : '@';
                            sb.Append(ch);
                        }
                        Console.WriteLine(sb.ToString());
                    }
                }
                if (args.Length >= 5)
                {
                    SeaLanes.Init(grid);
                    var gs = new GameState { Date = new GameDate(1915, 1), Provinces = new Province[1], Nations = new System.Collections.Generic.Dictionary<string, Nation>() };
                    double la = double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture), lo = double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
                    double lb = double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture), lob = double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture);
                    Projection.Project(lo, la, out double ax, out double ay);
                    Projection.Project(lob, lb, out double bx, out double by);
                    int ca = grid.NearestWater(ax, ay, 4), cb = grid.NearestWater(bx, by, 4);
                    var course = SeaLanes.Course(gs, null, ca, cb);
                    Console.WriteLine($"course {grid.X(ca)},{grid.Y(ca)} -> {grid.X(cb)},{grid.Y(cb)}: {(course == null ? "none" : Math.Round(SeaLanes.Length(course)) + " km, " + course.Length / 2 + " points")}");
                }
                return 0;
            }
            if (cmd == "webmap")
            {
                // bake the world map for the web game (the browser never runs the generator)
                var map = LoadMap();
                WebExport.Rivers = WorldRivers.Load(Path.Combine(Root, "tools/data/raw/ne_10m_rivers_lake_centerlines.geojson"));
                var defs = ProvinceData.All;
                var psw = Stopwatch.StartNew();
                WebExport.Paint = WorldPaint.Paint(map, id => defs[id - 1].Terrain);
                Console.WriteLine($"  painted in {psw.ElapsedMilliseconds} ms");
                psw.Restart();
                WebExport.Routes = RouteBaker.Bake(map);
                Console.WriteLine($"  surveyed {WebExport.Routes.Count} road routes in {psw.ElapsedMilliseconds} ms ({WebExport.Routes.Average(r => r.pts.Length / 2.0):0.0} points each)");
                var wetRoutes = WebExport.Routes.Where(r => !map.Provinces[r.a].Straits.Contains(r.b) && !RouteBaker.Dry(map, Enumerable.Range(0, r.pts.Length / 2).Select(k => (r.pts[k * 2], r.pts[k * 2 + 1])).ToList())).ToList();
                Console.WriteLine($"  {wetRoutes.Count} land road routes still touch open water ({wetRoutes.Count(r => r.pts.Length == 4)} straight fallbacks), besides {WebExport.Routes.Count(r => map.Provinces[r.a].Straits.Contains(r.b))} ferry crossings");
                foreach (var r in wetRoutes.Take(12))
                {
                    RouteBaker.Dry(map, Enumerable.Range(0, r.pts.Length / 2).Select(k => (r.pts[k * 2], r.pts[k * 2 + 1])).ToList());
                    var w = RouteBaker.LastWet;
                    Console.WriteLine($"    {ProvinceData.All[r.a - 1].Name} – {ProvinceData.All[r.b - 1].Name} ({r.pts.Length / 2} pts): wet at {w.x:0.0},{w.y:0.0} seg {w.seg}/{w.n}; ends {r.pts[0]:0.0},{r.pts[1]:0.0} → {r.pts[^2]:0.0},{r.pts[^1]:0.0}");
                }
                psw.Restart();
                WebExport.Sea = SeaGrid.FromMap(map);
                Console.WriteLine($"  {WebExport.Sea.Describe()} ({psw.ElapsedMilliseconds} ms)");
                WebExport.RiverCrossings = RiverCross.Find(map, WebExport.Rivers, WebExport.Routes);
                Console.WriteLine($"  {WebExport.RiverCrossings.Count} road links cross a major river");
                SeaCheck(map, WebExport.Sea);
                {
                    // preview of the paint with simple hill shading (tools/out/paint.png)
                    int HW = map.HeightW, HH = map.HeightH;
                    var img = new byte[HW * HH * 4];
                    for (int i = 0; i < HW * HH; i++)
                    {
                        int x = i % HW, y = i / HW;
                        bool sea = map.Land[Math.Min(map.Height - 1, y * 2) * map.Width + x * 2] == 0;
                        float hh = map.Heights[i], hl = map.Heights[y * HW + Math.Max(0, x - 1)], hu = map.Heights[Math.Max(0, y - 1) * HW + x];
                        float shade = sea ? 1 : Math.Clamp(1 + ((hh - hl) + (hh - hu)) / 900f, 0.6f, 1.35f);
                        for (int c = 0; c < 3; c++) img[i * 4 + c] = sea ? (byte)(c == 2 ? 84 : c == 1 ? 62 : 30) : (byte)Math.Clamp(WebExport.Paint[i * 3 + c] * shade, 0, 255);
                        img[i * 4 + 3] = 255;
                    }
                    Directory.CreateDirectory(Path.Combine(Root, "tools/out"));
                    Png.Write(Path.Combine(Root, "tools/out/paint.png"), HW, HH, img);
                }
                var dir = Path.Combine(Root, "iron-front/public/data");
                WebExport.Write(map, dir);
                Console.WriteLine($"  {WebExport.Rivers.Count} river lines");
                foreach (var f in Directory.GetFiles(dir)) Console.WriteLine($"  {Path.GetFileName(f)}: {new FileInfo(f).Length / 1024} KB");
                return 0;
            }
            Console.WriteLine("usage: sim map | sim [endYear] [player]");
            return 1;
        }

        static string WorldElevationFile => Path.Combine(Root, "IronFront/Assets/IronFront/Resources/Geo/world_elevation.bytes");
        static string AsiaElevationFile => Path.Combine(Root, "IronFront/Assets/IronFront/Resources/Geo/eastasia_elevation.bytes");
        /// <summary>The elevation the map is raised from: the regional grid when it has been built (tools/Sim geoasia).</summary>
        static string ElevationFile => File.Exists(AsiaElevationFile) ? AsiaElevationFile : WorldElevationFile;

        /// <summary>
        /// The regional elevation for the East Asia map at 2 arc-minutes (≈ 3.7 km, a little finer than a map pixel):
        /// ETOPO 2022 at 1′ for 70°E–150°E, 5°N–58°N (tools/data/raw/etopo_eastasia_60s.dods, averaged 2×2), the 5′ world
        /// grid elsewhere in the frame.
        /// </summary>
        static int GeoAsia()
        {
            var world = WorldElevation.Load(File.ReadAllBytes(WorldElevationFile));
            var bytes = File.ReadAllBytes(Path.Combine(Root, "tools/data/raw/etopo_eastasia_60s.dods"));
            var marker = System.Text.Encoding.ASCII.GetBytes("\nData:\n");
            int start = -1;
            for (int i = 0; i < Math.Min(bytes.Length, 4096) - marker.Length && start < 0; i++)
            {
                bool ok = true;
                for (int k = 0; k < marker.Length && ok; k++) ok = bytes[i + k] == marker[k];
                if (ok) start = i + marker.Length;
            }
            if (start < 0) throw new InvalidDataException("No DAP data marker");
            int BE32(int o) => (bytes[o] << 24) | (bytes[o + 1] << 16) | (bytes[o + 2] << 8) | bytes[o + 3];
            double BE64(int o) { long v = 0; for (int k = 0; k < 8; k++) v = (v << 8) | bytes[o + k]; return BitConverter.Int64BitsToDouble(v); }
            const int SW = 4800, SH = 3180;
            if (BE32(start) != SW * SH) throw new InvalidDataException($"Unexpected cell count {BE32(start)}");
            int zOff = start + 8;
            int latOff = zOff + SW * SH * 4 + 8, lonOff = latOff + SH * 8 + 8;
            double lat0 = BE64(latOff), latN = BE64(latOff + (SH - 1) * 8), lon0 = BE64(lonOff), lonN = BE64(lonOff + (SW - 1) * 8);
            Console.WriteLine($"source grid {SW}×{SH}: lat {lat0:0.000}..{latN:0.000}, lon {lon0:0.000}..{lonN:0.000}");
            double sstep = (lonN - lon0) / (SW - 1);
            float Src(int x, int y) => BitConverter.Int32BitsToSingle(BE32(zOff + (y * SW + x) * 4));
            float FromSource(double lon, double lat)
            {
                // 2×2 average of the 1′ cells around the point (rows may run north to south or south to north)
                double fx = (lon - lon0) / sstep, fy = (lat - lat0) / ((latN - lat0) / (SH - 1));
                int x = (int)Math.Floor(fx), y = (int)Math.Floor(fy);
                if (x < 0 || y < 0 || x + 1 >= SW || y + 1 >= SH) return float.NaN;
                return (Src(x, y) + Src(x + 1, y) + Src(x, y + 1) + Src(x + 1, y + 1)) / 4;
            }
            const double Step = 2 / 60.0;
            double LonA = Projection.LonWest - 1, LatA = Projection.LatBottom - 1;
            int W = (int)Math.Round((Projection.LonEast - Projection.LonWest + 2) / Step) + 1;
            int H = (int)Math.Round((Projection.LatTop - Projection.LatBottom + 2) / Step) + 1;
            var z = new short[W * H];
            int fine = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double lon = LonA + x * Step, lat = LatA + y * Step;
                    float v = FromSource(lon, lat);
                    if (float.IsNaN(v)) v = world.Sample(lon, lat); else fine++;
                    z[y * W + x] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v)));
                }
            var e = new WorldElevation { W = W, H = H, Step = Step, Lon0 = LonA, Lat0 = LatA, Z = z };
            var outBytes = e.Save();
            File.WriteAllBytes(AsiaElevationFile, outBytes);
            Console.WriteLine($"elevation {W}×{H} at 2′ ({fine * 100 / z.Length}% from the 1′ grid) -> {AsiaElevationFile} ({outBytes.Length / 1024} KB)");
            Console.WriteLine($"check: Everest {e.Sample(86.925, 27.988):0} m, Fuji {e.Sample(138.727, 35.361):0} m, Taishan {e.Sample(117.10, 36.25):0} m, Turfan Depression {e.Sample(89.3, 42.6):0} m, Mariana Trench {e.Sample(142.2, 11.35):0} m");
            return 0;
        }

        /// <summary>Converts the raw ETOPO download (tools/data/raw/etopo_world_5m.dods) into the game's compact elevation file.</summary>
        static int GeoBuild()
        {
            var bytes = File.ReadAllBytes(Path.Combine(Root, "tools/data/raw/etopo_world_5m.dods"));
            var marker = System.Text.Encoding.ASCII.GetBytes("\nData:\n");
            int start = -1;
            for (int i = 0; i < Math.Min(bytes.Length, 4096) - marker.Length && start < 0; i++)
            {
                bool ok = true;
                for (int k = 0; k < marker.Length && ok; k++) ok = bytes[i + k] == marker[k];
                if (ok) start = i + marker.Length;
            }
            if (start < 0) throw new InvalidDataException("No DAP data marker");
            int BE32(int o) => (bytes[o] << 24) | (bytes[o + 1] << 16) | (bytes[o + 2] << 8) | bytes[o + 3];
            int count = BE32(start);
            const int W = 4320, H = 2160;
            if (count != W * H) throw new InvalidDataException($"Unexpected cell count {count}");
            var z = new short[count];
            int off = start + 8;
            float mn = float.MaxValue, mx = float.MinValue;
            for (int i = 0; i < count; i++, off += 4)
            {
                float v = BitConverter.Int32BitsToSingle(BE32(off));
                mn = Math.Min(mn, v); mx = Math.Max(mx, v);
                z[i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(v)));
            }
            // the extract took every 5th cell from index 2 of the 1-arc-minute grid, whose cell centres lie on half minutes
            var e = new WorldElevation { W = W, H = H, Step = 5 / 60.0, Lon0 = -180 + 2.5 / 60.0, Lat0 = -90 + 2.5 / 60.0, Z = z };
            var outBytes = e.Save();
            Directory.CreateDirectory(Path.GetDirectoryName(WorldElevationFile));
            File.WriteAllBytes(WorldElevationFile, outBytes);
            Console.WriteLine($"elevation {W}×{H}, {mn:0} m to {mx:0} m -> {WorldElevationFile} ({outBytes.Length / 1024} KB)");
            Console.WriteLine($"check: Everest {e.Sample(86.925, 27.988):0} m, Mont Blanc {e.Sample(6.865, 45.833):0} m, Dead Sea {e.Sample(35.5, 31.5):0} m, Challenger Deep {e.Sample(142.2, 11.35):0} m");
            return 0;
        }

        /// <summary>Sea lanes and river crossings for the native simulation (the web build loads them from the baked metadata).</summary>
        static void PrepareGeo(MapData map)
        {
            SeaLanes.Init(SeaGrid.FromMap(map));
            var rivers = WorldRivers.Load(Path.Combine(Root, "tools/data/raw/ne_10m_rivers_lake_centerlines.geojson"));
            Roads.RiverPairs = new System.Collections.Generic.HashSet<int>(RiverCross.Find(map, rivers, RiverCross.SeatLinks(map)).Select(p => MapData.PairKey(p.a, p.b)));
        }

        /// <summary>Sailing distances on some historical routes (the canals and straits must be open).</summary>
        static void SeaCheck(MapData map, SeaGrid grid)
        {
            SeaLanes.Init(grid);
            var g = new GameState { Date = new GameDate(1915, 1), Provinces = new Province[map.Provinces.Length], Nations = new System.Collections.Generic.Dictionary<string, Nation>() };
            var defs = ProvinceData.All;
            g.Provinces[0] = new Province { Name = "", Owner = "", Controller = "" };
            for (int i = 1; i < map.Provinces.Length; i++) g.Provinces[i] = new Province { Id = i, Name = defs[i - 1].Name, Owner = defs[i - 1].Owner, Controller = defs[i - 1].Owner };
            Setup.AttachGeometry(g, map);
            int P(string n) => Array.FindIndex(g.Provinces, p => p != null && p.Name == n);
            // harbours cut off from the open sea (a bay whose mouth is narrower than a sea cell)
            {
                var seen = new bool[grid.N];
                int start = Enumerable.Range(0, grid.N).Where(c => grid.Water[c] != 0).OrderBy(c => Math.Abs(grid.X(c) - grid.W * 3 / 4) + Math.Abs(grid.Y(c) - grid.H * 3 / 4)).First();
                var q = new System.Collections.Generic.Queue<int>();
                q.Enqueue(start); seen[start] = true;
                while (q.Count > 0)
                {
                    int c = q.Dequeue(), cx = grid.X(c), cy = grid.Y(c);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = cx + dx, ny = cy + dy;
                            if (nx < 0 || ny < 0 || nx >= grid.W || ny >= grid.H) continue;
                            int n = ny * grid.W + nx;
                            if (!seen[n] && (grid.Water[n] != 0 || grid.Pass[n] != 0)) { seen[n] = true; q.Enqueue(n); }
                        }
                }
                var cut = Enumerable.Range(1, map.Provinces.Length - 1).Where(pid => grid.ProvCell[pid] >= 0 && !seen[grid.ProvCell[pid]]).Select(pid => defs[pid - 1].Name).ToList();
                Console.WriteLine($"  {cut.Count} harbours cut off from the open sea: {string.Join(", ", cut.Take(40))}");
            }
            foreach (var (a, b) in new[] { ("Tokyo", "Port Arthur"), ("Nagasaki", "Shanghai"), ("Osaka", "Fusan"), ("Hiroshima", "Tientsin"), ("Vladivostok", "Port Arthur"), ("Hong Kong", "Singapore"), ("Manila", "Hong Kong"), ("Calcutta", "Singapore"), ("Bombay", "Colombo"), ("Batavia", "Surabaya"), ("Canton", "Haiphong"), ("Saigon", "Bangkok"), ("Tsingtao", "Shanghai"), ("Takao", "Manila") })
            {
                int pa = P(a), pb = P(b);
                if (pa <= 0 || pb <= 0) { Console.WriteLine($"  sea check: {a} or {b} not found"); continue; }
                var sw = Stopwatch.StartNew();
                double km = Military.SeaKm(g, pa, pb);
                Console.WriteLine($"  sea lane {a} → {b}: {(km < 0 ? "none" : Math.Round(km) + " km")} ({sw.ElapsedMilliseconds} ms)");
            }
        }

        static MapData LoadMap()
        {
            if (File.Exists(ElevationFile) && MapGenerator.Elevation == null) MapGenerator.Elevation = WorldElevation.Load(File.ReadAllBytes(ElevationFile));
            var json = File.ReadAllText(Path.Combine(Root, "IronFront/Assets/IronFront/Resources/countries50m.json"));
            var countries = TopoJson.DecodeCountries(json);
            var seeds = ProvinceData.All.Select(p => new SeedPoint(p.Lon, p.Lat, p.Terrain)).ToArray();
            var sw = Stopwatch.StartNew();
            var map = MapGenerator.Generate(countries, seeds, s => Console.WriteLine("  " + s));
            Console.WriteLine($"generated in {sw.ElapsedMilliseconds} ms: " + string.Join(", ", map.Timings.Select(kv => $"{kv.Key}={kv.Value}")));
            return map;
        }

        static readonly string[] Majors = { "CHI", "KMT", "CCP", "JAP", "RUS", "GBR", "FRA", "USA", "FNG", "MAN" };

        static void Report(GameState g)
        {
            Console.WriteLine($"== {Fmt.DateLong(g.Date.Y, g.Date.M)} — turn {g.Turn}, {g.Units.Count} divisions, {g.Wars.Count} wars: {string.Join("; ", g.Wars.Select(w => w.Name + " (" + string.Join(",", w.Attackers) + " v " + string.Join(",", w.Defenders) + ")"))}");
            Console.WriteLine($"   {"",-4} {"GDP/yr",9} {"Rev/mo",9} {"Army/mo",9} {"Net/mo",9} {"Treasury",9} {"Debt",9} {"Div",4} {"Men",8} {"Mpow",8} {"Price",7} {"Stab",4} {"WE",3} {"Gov",-22} {"Fac",4} BB");
            foreach (var t in Majors)
            {
                var n = g.Nations[t];
                if (!n.Alive) { Console.WriteLine($"   {t} (gone)"); continue; }
                var a = n.Last;
                int fac = g.Provinces.Where(p => p != null && p.Owner == t).Sum(p => p.Ind);
                Console.WriteLine($"   {t,-4} {Fmt.Money(a.Gdp),9} {Fmt.Money(a.Revenue),9} {Fmt.Money(a.Army),9} {Fmt.Money(a.Net),9} {Fmt.Money(n.Treasury),9} {Fmt.Money(n.Debt),9} {Q.DivisionCount(g, t),4} {Fmt.People(Q.MenUnderArms(g, t)),8} {Fmt.People(n.Manpower),8} {n.PriceLevel,7:0.##} {n.Stability,4:0} {n.WarExhaustion,3:0} {n.Gov,-22} {fac,4} {n.Navy[0]}");
            }
        }

        static int SimRun(string[] args)
        {
            int endYear = args.Length > 1 ? int.Parse(args[1]) : 1946;
            string player = args.Length > 2 ? args[2] : null;
            var map = LoadMap();
            PrepareGeo(map);
            var sw = Stopwatch.StartNew();
            var g = Setup.NewGame(map, player, int.TryParse(Environment.GetEnvironmentVariable("SIM_SEED"), out int seed) ? seed : 1900);
            Console.WriteLine($"setup {sw.ElapsedMilliseconds} ms, {g.Roads.Count} road links ({g.Roads.Count(e => e.Rail > 0)} railway), {g.Units.Count} divisions");
            Report(g);
            sw.Restart();
            int lastYear = 1900, turns = 0;
            bool verbose = Environment.GetEnvironmentVariable("SIM_VERBOSE") == "1";
            bool logAll = Environment.GetEnvironmentVariable("SIM_LOGALL") == "1";  // every log line (for the translations)
            GameLog.Added += (gs, e) =>
            {
                if (logAll) { Console.WriteLine($"   {Fmt.Date(e.Date.Y, e.Date.M)}  {e.Text}"); return; }
                if (verbose && (e.Kind == LogKind.Battle || e.Kind == LogKind.War || e.Kind == LogKind.Good || e.Kind == LogKind.Bad)) { Console.WriteLine($"   {Fmt.Date(e.Date.Y, e.Date.M)}  {e.Text}"); return; }
                if (e.Kind == LogKind.Event || e.Kind == LogKind.Diplo || e.Text.Contains("declares war") || e.Text.Contains("capitulat") || e.Text.Contains("peace") || e.Text.Contains("annexed") || e.Text.Contains("independence"))
                    Console.WriteLine($"   {Fmt.Date(e.Date.Y, e.Date.M)}  {e.Text}");
            };
            long worst = 0;
            while (!g.IsOver && g.Date.Y < endYear)
            {
                // auto-resolve anything the player would decide
                foreach (var p in g.Pending.ToList()) Turns.ResolvePending(g, p.Id, 0);
                var t0 = sw.ElapsedMilliseconds;
                Turns.EndTurn(g);
                worst = Math.Max(worst, sw.ElapsedMilliseconds - t0);
                turns++;
                g.Pending.RemoveAll(p => p.Kind == PendingKind.Notice);
                // SIM_EVENTS=long_march,yanan: whether each event has fired, and its trigger for each candidate nation
                foreach (var ev in (Environment.GetEnvironmentVariable("SIM_EVENTS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (Events.ById.TryGetValue(ev, out var ed))
                    {
                        var who = ed.WhoFn != null ? ed.WhoFn(g) : ed.Who ?? new string[0];
                        string state = string.Join(" ", who.Select(w => $"{w}:{(g.Nations.TryGetValue(w, out var wn) && wn.Alive ? (ed.Trigger == null ? "yes" : ed.Trigger(g, w) ? "TRUE" : "false") : "dead")}"));
                        Console.WriteLine($"   {Fmt.Date(g.Date.Y, g.Date.M)}  [{ev}] fired={g.FiredEvents.ContainsKey(ev)} {state}");
                    }
                // SIM_PROV=Peking,Nanking: who owns and holds each province, month by month
                foreach (var pn in (Environment.GetEnvironmentVariable("SIM_PROV") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var pp = g.Provinces.FirstOrDefault(x => x != null && x.Name == pn);
                    if (pp != null) Console.WriteLine($"   {Fmt.Date(g.Date.Y, g.Date.M)}  [{pn}] owner {pp.Owner} · controller {pp.Controller}");
                }
                // SIM_TRACE=TRA,ORA: a line a month on each nation's morale, losses and occupation
                foreach (var tt in (Environment.GetEnvironmentVariable("SIM_TRACE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (g.Nations.TryGetValue(tt, out var tn) && tn.Alive)
                        Console.WriteLine($"   {Fmt.Date(g.Date.Y, g.Date.M)}  [{tt}] war support {tn.WarSupport:0} (target {tn.Last.WarSupportTarget:0}) · stability {tn.Stability:0} (target {tn.Last.StabilityTarget:0}) · exhaustion {tn.WarExhaustion:0} · occupied {Negotiation.OccupiedShare(g, tt):P0} · divisions {g.Units.Values.Count(u => u.Owner == tt)}{UnitStats(g, tt)}");
                if (Environment.GetEnvironmentVariable("SIM_ECON") == "1" && g.Date.M == 1 && (g.Date.Y == 1900 || g.Date.Y == 1914 || g.Date.Y == 1925 || g.Date.Y == 1938))
                    foreach (var tt in new[] { "GBR", "FRA", "GER", "RUS", "ITA", "JAP" })
                    {
                        var ps = g.Provinces.Where(p => p != null && p.Owner == tt).ToList();
                        var core = ps.Where(p => p.Cores.Contains(tt)).ToList();
                        var mm = ModsCalc.Get(g, tt);
                        double popGdp(Province p) => p.Pop * Economy.PerCapita(p.Dev) * (1 + mm.Gdp) * Roads.Connectivity(g, p) * p.Prod;
                        Console.WriteLine($"   ECON {g.Date.Y} {tt}: core pop {core.Sum(p => p.Pop) / 1e6:0.0}M dev {core.Sum(p => p.Dev * p.Pop) / Math.Max(1, core.Sum(p => p.Pop)):0.0} popGDP {core.Sum(p => popGdp(p)) / 1e9:0.0}B ind {core.Sum(p => p.Ind)} ({core.Sum(p => p.Ind) * History.FactoryOutput / 1e9:0.0}B) conn {core.Average(p => Roads.Connectivity(g, p)):0.00} prod {core.Average(p => p.Prod):0.00} | colonies pop {ps.Where(p => p.Colony).Sum(p => p.Pop) / 1e6:0}M gdp {ps.Where(p => !p.Cores.Contains(tt)).Sum(p => p.GdpReal) / 1e9:0.0}B | modGdp {mm.Gdp:0.00} tax {g.Nations[tt].TaxShare:0.00} cpi {Economy.Cpi(g):0.00}");
                    }
                var front = Environment.GetEnvironmentVariable("SIM_FRONT");
                if (front != null && (g.Date.Y * 12 + g.Date.M) % 3 == 0 && g.Date.Y >= 1939 && g.Date.Y <= 1941 && g.Nations[front].Alive)
                {
                    var lv = Supply.Levels(g, front);
                    foreach (var grp in g.Units.Values.Where(u => u.Owner == front && u.Transit == null).GroupBy(u => u.Prov).OrderByDescending(x => x.Count()).Take(14))
                    {
                        var pr = g.Provinces[grp.Key];
                        var foes = pr.Neighbors.Where(x => Q.AtWar(g, front, g.Provinces[x].Controller) || Q.HostileUnitsIn(g, front, x).Count > 0).Select(x => $"{g.Provinces[x].Name}({g.Provinces[x].Controller}:{Q.HostileUnitsIn(g, front, x).Count})");
                        Console.WriteLine($"     {pr.Name,-16} {pr.Controller} n={grp.Count(),2} lim={Military.StackLimit(g, pr),2} sup={lv[grp.Key]:0.00} str={grp.Average(u => u.Str):0} org={grp.Average(u => u.Org):0} path={grp.Count(u => u.Path.Count > 0)} | {string.Join(" ", foes)}");
                    }
                }
                if (g.Date.Y != lastYear && (g.Date.Y % 2 == 0 || g.Date.Y >= 1914 && g.Date.Y <= 1919))
                {
                    lastYear = g.Date.Y;
                    Report(g);
                }
                if (g.Date.Y == 1910 && g.Date.M <= 3 && g.GetFlag("save_tested") == 0)
                {
                    g.Flags["save_tested"] = 1;
                    var json = SaveGame.Write(g);
                    var g2 = SaveGame.Read(json, map);
                    var json2 = SaveGame.Write(g2);
                    Console.WriteLine($"   save round-trip: {json.Length / 1024} KB, identical = {json == json2}");
                }
            }
            Console.WriteLine($"{turns} turns in {sw.ElapsedMilliseconds} ms (worst turn {worst} ms). {g.GameOverReason}");
            Report(g);
            return 0;
        }

        static string UnitStats(GameState g, string tag)
        {
            var us = g.Units.Values.Where(u => u.Owner == tag).ToList();
            if (us.Count == 0) return "";
            int starving = us.Count(u => u.Supply < 0.3), abroad = us.Count(u => g.Provinces[u.Prov].Owner != tag);
            double pp = g.Nations[tag].Last.Pp, prod = g.Nations[tag].Production.Count;
            var nn = g.Nations[tag];
            return $" · str {us.Average(u => u.Str):0} · org {us.Average(u => u.Org):0} · supply {us.Average(u => u.Supply) * 100:0}% ({starving} starving) · abroad {abroad} · queue {prod} · manpower {nn.Manpower / 1000:0}k · treasury {nn.Treasury / 1e6:0}M · build: {Economy.CanBuild(g, tag, "inf") ?? "ok"} · {nn.Law(LawCategory.Conscription)} (pp {nn.Pp:0}; service: {Politics.CanChangeLaw(g, tag, "service") ?? "ok"}) · price {nn.PriceLevel:0.00}";
        }

        static int ArtPreview(string[] args)
        {
            string what = args.Length > 1 ? args[1] : "soldiers";
            Directory.CreateDirectory(Path.Combine(Root, "tools/out"));
            var sw = Stopwatch.StartNew();
            var pv = new Preview(1400, 700);
            int tris = 0;
            void Put(IronFront.Core.Art.MeshData m, float x, float z = 0, float yaw = 0)
            {
                pv.Add(m, IronFront.Core.Art.Xf.At(x, 0, z).Rotated(0, yaw, 0));
                tris += m.TriangleCount;
            }
            if (what == "soldiers")
            {
                var cast = new (string tag, int year, IronFront.Core.Art.Stance st)[]
                {
                    ("GER", 1905, IronFront.Core.Art.Stance.March), ("GER", 1914, IronFront.Core.Art.Stance.Advance), ("FRA", 1914, IronFront.Core.Art.Stance.Advance),
                    ("GBR", 1916, IronFront.Core.Art.Stance.Aim), ("RUS", 1915, IronFront.Core.Art.Stance.Kneel), ("GER", 1917, IronFront.Core.Art.Stance.Advance),
                    ("FRA", 1917, IronFront.Core.Art.Stance.Stand), ("USA", 1943, IronFront.Core.Art.Stance.Advance), ("JAP", 1938, IronFront.Core.Art.Stance.Aim),
                    ("RUS", 1942, IronFront.Core.Art.Stance.Advance),
                };
                for (int i = 0; i < cast.Length; i++)
                {
                    var u = IronFront.Core.Art.Uniform.For(cast[i].tag, cast[i].year);
                    var fig = IronFront.Core.Art.Figures.Soldier(u, cast[i].st, i);
                    float x = (i - (cast.Length - 1) / 2f) * 0.9f;
                    Put(fig, x, 0, 200);      // front three-quarter view
                    Put(fig, x, 2.2f, 270);   // profile, facing left
                }
                pv.Eye = new IronFront.Core.Art.V3(-1.5f, 2.3f, -7.5f);
                pv.Target = new IronFront.Core.Art.V3(0, 0.9f, 1.0f);
                pv.Fov = 44;
            }
            if (what == "vehicles" || what == "trees")
            {
                var items = new System.Collections.Generic.List<(string name, IronFront.Core.Art.MeshData m)>();
                var leaves = new System.Collections.Generic.Dictionary<int, IronFront.Core.Art.MeshData>();
                var atlas = IronFront.Core.Art.Textures.FoliageAtlas();
                if (what == "vehicles")
                {
                    items.Add(("GER cavalry 1914", IronFront.Core.Art.Horses.Cavalryman(IronFront.Core.Art.Uniform.For("GER", 1914), 1)));
                    items.Add(("RUS cavalry 1914", IronFront.Core.Art.Horses.Cavalryman(IronFront.Core.Art.Uniform.For("RUS", 1914), 2)));
                    items.Add(("French 75 (1914)", IronFront.Core.Art.Vehicles.FieldGun("FRA", 1914)));
                    items.Add(("leFH 18 (1940)", IronFront.Core.Art.Vehicles.FieldGun("GER", 1940)));
                    items.Add(("Mark IV (1917)", IronFront.Core.Art.Vehicles.Tank("GBR", 1917)));
                    items.Add(("A7V (1918)", IronFront.Core.Art.Vehicles.Tank("GER", 1918)));
                    items.Add(("Renault FT (1918)", IronFront.Core.Art.Vehicles.Tank("FRA", 1918)));
                    items.Add(("Panzer IV (1943)", IronFront.Core.Art.Vehicles.Tank("GER", 1943)));
                    items.Add(("T-34 (1942)", IronFront.Core.Art.Vehicles.Tank("RUS", 1942)));
                    items.Add(("M4 Sherman (1943)", IronFront.Core.Art.Vehicles.Tank("USA", 1943)));
                    items.Add(("Opel Blitz (1940)", IronFront.Core.Art.Vehicles.Lorry("GER", 1940)));
                    items.Add(("GMC (1943)", IronFront.Core.Art.Vehicles.Lorry("USA", 1943)));
                }
                else
                {
                    foreach (var kind in (IronFront.Core.Art.TreeKind[])Enum.GetValues(typeof(IronFront.Core.Art.TreeKind)))
                    {
                        var tm = IronFront.Core.Art.Trees.Make(kind, 7);
                        leaves[items.Count] = tm.Leaves;
                        var both = new IronFront.Core.Art.MeshData();
                        both.Append(tm.Wood); both.Append(tm.Leaves); // for framing
                        items.Add((kind.ToString(), tm.Wood));
                        tris += tm.Leaves.TriangleCount;
                    }
                    var ap = new byte[atlas.W * atlas.H * 4];
                    for (int y = 0; y < atlas.H; y++) Array.Copy(atlas.Rgba, y * atlas.W * 4, ap, (atlas.H - 1 - y) * atlas.W * 4, atlas.W * 4);
                    Png.Write(Path.Combine(Root, "tools/out/foliage_atlas.png"), atlas.W, atlas.H, ap);
                }
                int cols = 4, tw = 420, th = 300;
                int rows = (items.Count + cols - 1) / cols;
                var canvas = new byte[cols * tw * rows * th * 4];
                for (int k = 0; k < items.Count; k++)
                {
                    var tile = new Preview(tw, th);
                    tile.Add(items[k].m, IronFront.Core.Art.Xf.Identity.Rotated(0, 215, 0));
                    tris += items[k].m.TriangleCount;
                    var framing = new IronFront.Core.Art.MeshData();
                    framing.Append(items[k].m);
                    if (leaves.TryGetValue(k, out var lv)) { tile.AddTextured(lv, IronFront.Core.Art.Xf.Identity.Rotated(0, 215, 0), atlas); framing.Append(lv); }
                    var (mn, mx) = framing.Bounds();
                    var centre = (mn + mx) * 0.5f;
                    float radius = (mx - mn).Length * 0.5f;
                    tile.Target = new IronFront.Core.Art.V3(0, centre.Y * 0.8f, 0);
                    tile.Fov = 35;
                    float dist = radius / (float)Math.Tan(tile.Fov * Math.PI / 360) * 1.05f;
                    tile.Eye = tile.Target + new IronFront.Core.Art.V3(-0.35f, 0.42f, -0.84f).Normalized * dist;
                    tile.Render();
                    var px = tile.Pixels();
                    int cx = k % cols, cy = k / cols;
                    for (int y = 0; y < th; y++)
                        Array.Copy(px, y * tw * 4, canvas, ((cy * th + y) * cols * tw + cx * tw) * 4, tw * 4);
                }
                var f2 = Path.Combine(Root, $"tools/out/art_{what}.png");
                Png.Write(f2, cols * tw, rows * th, canvas);
                Console.WriteLine($"{what}: {items.Count} models, {tris:N0} triangles, {sw.ElapsedMilliseconds} ms -> {f2}");
                return 0;
            }
            pv.Render();
            var file = Path.Combine(Root, $"tools/out/art_{what}.png");
            Png.Write(file, 1400, 700, pv.Pixels());
            Console.WriteLine($"{what}: {tris:N0} triangles, rendered in {sw.ElapsedMilliseconds} ms -> {file}");
            return 0;
        }

        static int MapCheck(string[] args)
        {
            var map = LoadMap();
            Console.WriteLine($"{map.Provinces.Length - 1} provinces, {map.Borders.Count} borders, warnings: {map.Warnings.Count}");
            foreach (var w in map.Warnings) Console.WriteLine("WARN " + w);
            Directory.CreateDirectory(Path.Combine(Root, "tools/out"));
            // political preview (half size)
            int W = map.Width, H = map.Height, ow = W / 2, oh = H / 2;
            var img = new byte[ow * oh * 4];
            var defs = ProvinceData.All;
            var colors = defs.Select(d => Hex(NationData.ByTag.TryGetValue(d.Owner, out var n) ? n.Color : "#ff00ff")).ToArray();
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    int i = y * 2 * W + x * 2, o = (y * ow + x) * 4;
                    int id = map.Ids[i];
                    float h = map.SampleHeight(x * 2, y * 2);
                    byte r, g, b;
                    if (map.Land[i] == 0) { r = 28; g = (byte)Math.Max(20, 70 + h / 60); b = (byte)Math.Max(40, 110 + h / 40); }
                    else
                    {
                        var c = id > 0 ? colors[id - 1] : new byte[] { 150, 145, 130 };
                        float shade = 0.75f + Math.Min(0.5f, h / 4000f);
                        r = (byte)Math.Min(255, c[0] * shade); g = (byte)Math.Min(255, c[1] * shade); b = (byte)Math.Min(255, c[2] * shade);
                    }
                    img[o] = r; img[o + 1] = g; img[o + 2] = b; img[o + 3] = 255;
                }
            Png.Write(Path.Combine(Root, "tools/out/political.png"), ow, oh, img);
            // relief preview
            var rel = new byte[map.HeightW * map.HeightH * 4];
            for (int i = 0; i < map.HeightW * map.HeightH; i++)
            {
                float h = map.Heights[i];
                byte v;
                if (h < 0) { rel[i * 4] = 20; rel[i * 4 + 1] = (byte)Math.Max(30, 90 + h / 50); rel[i * 4 + 2] = (byte)Math.Max(60, 150 + h / 30); }
                else
                {
                    v = (byte)Math.Min(255, 60 + h / 16);
                    rel[i * 4] = v; rel[i * 4 + 1] = (byte)Math.Min(255, v + 20); rel[i * 4 + 2] = (byte)(v * 0.8);
                }
                rel[i * 4 + 3] = 255;
            }
            Png.Write(Path.Combine(Root, "tools/out/relief.png"), map.HeightW, map.HeightH, rel);
            Console.WriteLine("max height " + map.Heights.Max() + " min " + map.Heights.Min());
            return 0;
        }

        static byte[] Hex(string h) => new[] { Convert.ToByte(h.Substring(1, 2), 16), Convert.ToByte(h.Substring(3, 2), 16), Convert.ToByte(h.Substring(5, 2), 16) };
    }
}
