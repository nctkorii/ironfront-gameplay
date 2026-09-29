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
            if (cmd == "sim") return SimRun(args);
            if (cmd == "art") return ArtPreview(args);
            if (cmd == "geo") return GeoBuild();
            if (cmd == "webtest") return WebTest.Run(Root);
            if (cmd == "webmodels") return WebModels.Build(Root);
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

        static string ElevationFile => Path.Combine(Root, "IronFront/Assets/IronFront/Resources/Geo/world_elevation.bytes");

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
            Directory.CreateDirectory(Path.GetDirectoryName(ElevationFile));
            File.WriteAllBytes(ElevationFile, outBytes);
            Console.WriteLine($"elevation {W}×{H}, {mn:0} m to {mx:0} m -> {ElevationFile} ({outBytes.Length / 1024} KB)");
            Console.WriteLine($"check: Everest {e.Sample(86.925, 27.988):0} m, Mont Blanc {e.Sample(6.865, 45.833):0} m, Dead Sea {e.Sample(35.5, 31.5):0} m, Challenger Deep {e.Sample(142.2, 11.35):0} m");
            return 0;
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

        static readonly string[] Majors = { "GBR", "FRA", "GER", "AUH", "RUS", "ITA", "OTT", "USA", "JAP", "CHI" };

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
            var sw = Stopwatch.StartNew();
            var g = Setup.NewGame(map, player);
            Console.WriteLine($"setup {sw.ElapsedMilliseconds} ms, {g.Roads.Count} road links ({g.Roads.Count(e => e.Rail > 0)} railway), {g.Units.Count} divisions");
            Report(g);
            sw.Restart();
            int lastYear = 1900, turns = 0;
            GameLog.Added += (gs, e) =>
            {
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
