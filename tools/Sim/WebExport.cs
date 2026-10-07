using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using IronFront.Core.Map;
using IronFront.Core.Util;

namespace IronFront.Tools
{
    /// <summary>
    /// Bakes the generated map into the files the web build loads (so the browser never runs the generator):
    /// map.bin.gz (province rasters, coast field, relief) and meta.json.gz (province geometry, borders, rivers).
    /// </summary>
    public static class WebExport
    {
        public const string Magic = "IFMAP02";

        /// <summary>Painted land colours (RGB, heightmap resolution), added by the caller.</summary>
        public static byte[] Paint;

        /// <summary>River polylines in map pixels, added by the caller (Natural Earth centrelines).</summary>
        public static List<object> Rivers;

        /// <summary>Surveyed road routes between neighbouring provinces, added by the caller.</summary>
        public static List<(int a, int b, float[] pts)> Routes;

        /// <summary>The sea-lane grid (canals, straits, harbours) and the road links that cross major rivers.</summary>
        public static SeaGrid Sea;
        public static List<(int a, int b)> RiverCrossings;

        public static void Write(MapData map, string dir)
        {
            Directory.CreateDirectory(dir);
            WriteRasters(map, Path.Combine(dir, "map.bin.gz"));
            WriteMeta(map, Path.Combine(dir, "meta.json.gz"));
        }

        static void WriteRasters(MapData map, string file)
        {
            int W = map.Width, H = map.Height, RW = map.HeightW, RH = map.HeightH;
            using var fs = File.Create(file);
            using var gz = new GZipStream(fs, CompressionLevel.Optimal);
            using var bw = new BinaryWriter(gz);
            bw.Write(System.Text.Encoding.ASCII.GetBytes(Magic));
            // relief at half the heightmap's resolution (linearly filtered on the GPU)
            int SW = RW / 2, SH = RH / 2;
            bw.Write(W); bw.Write(H); bw.Write(SW); bw.Write(SH);
            var bytes = new byte[W * H * 2];
            Buffer.BlockCopy(map.Ids, 0, bytes, 0, bytes.Length);
            bw.Write(bytes);
            Buffer.BlockCopy(map.RenderIds, 0, bytes, 0, bytes.Length);
            bw.Write(bytes);
            // the coast field is smooth and linearly filtered: half resolution is plenty
            int CW = W / 2, CH = H / 2;
            bw.Write(CW); bw.Write(CH);
            var coast = new byte[CW * CH * 2];
            for (int y = 0; y < CH; y++)
                for (int x = 0; x < CW; x++)
                    for (int c = 0; c < 2; c++)
                    {
                        int sum = 0;
                        for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++) sum += map.Coast[((y * 2 + dy) * W + x * 2 + dx) * 2 + c];
                        coast[(y * CW + x) * 2 + c] = (byte)((sum + 2) / 4);
                    }
            bw.Write(coast);
            bw.Write(Relief(map, 2));
            // full heightmap in whole metres (land and sea floor) for the 3D terrain
            bw.Write(map.HeightW); bw.Write(map.HeightH);
            var hb = new byte[map.HeightW * map.HeightH * 2];
            for (int i = 0; i < map.Heights.Length; i++)
            {
                short v = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Math.Round(map.Heights[i])));
                hb[i * 2] = (byte)(v & 0xff); hb[i * 2 + 1] = (byte)((v >> 8) & 0xff);
            }
            bw.Write(hb);
            // painted land colours (RGB) at the same resolution
            bw.Write(Paint);
        }

        /// <summary>
        /// Two bytes per heightmap texel: hill shading lit from the north-west (128 = flat) and altitude
        /// (land: 0–255 over 0–6,400 m; sea: 0).
        /// </summary>
        static byte[] Relief(MapData map, int step)
        {
            int FW = map.HeightW, FH = map.HeightH;
            int RW = FW / step, RH = FH / step;
            // box-filter the heights down first
            var h = new float[RW * RH];
            for (int y = 0; y < RH; y++)
                for (int x = 0; x < RW; x++)
                {
                    float s = 0;
                    for (int dy = 0; dy < step; dy++) for (int dx = 0; dx < step; dx++) s += map.Heights[(y * step + dy) * FW + x * step + dx];
                    h[y * RW + x] = s / (step * step);
                }
            var o = new byte[RW * RH * 2];
            // texel size in metres (the map is ~1.8 km per pixel); exaggerate the relief so hills read at map scale
            float cell = 1780f * step * map.Width / FW, exag = 6f;
            var sun = Norm(-0.55f, -0.55f, 0.63f);
            for (int y = 0; y < RH; y++)
                for (int x = 0; x < RW; x++)
                {
                    float H0(int xx, int yy) => Math.Max(0, h[Math.Clamp(yy, 0, RH - 1) * RW + Math.Clamp(xx, 0, RW - 1)]);
                    float dx = (H0(x + 1, y) - H0(x - 1, y)) / (2 * cell) * exag;
                    float dy = (H0(x, y + 1) - H0(x, y - 1)) / (2 * cell) * exag;
                    var n = Norm(-dx, -dy, 1);
                    float lit = n.x * sun.x + n.y * sun.y + n.z * sun.z;
                    float flat = sun.z;
                    int shade = (int)Math.Round(128 + (lit - flat) * 220);
                    int i = y * RW + x;
                    o[i * 2] = (byte)Math.Clamp(shade, 0, 255);
                    o[i * 2 + 1] = (byte)Math.Clamp((int)(Math.Max(0, h[i]) / 25f), 0, 255);
                }
            return o;
        }

        static (float x, float y, float z) Norm(float x, float y, float z)
        {
            float l = (float)Math.Sqrt(x * x + y * y + z * z);
            return (x / l, y / l, z / l);
        }

        static List<object> Nums(IEnumerable<float> v, int decimals = 1) => v.Select(f => (object)Math.Round((double)f, decimals)).ToList();
        static List<object> Ints(IEnumerable<int> v) => v.Select(i => (object)i).ToList();

        static void WriteMeta(MapData map, string file)
        {
            var provs = new List<object> { null };
            for (int i = 1; i < map.Provinces.Length; i++)
            {
                var p = map.Provinces[i];
                provs.Add(new Dictionary<string, object>
                {
                    ["id"] = p.Id, ["seedX"] = Math.Round(p.SeedX, 1), ["seedY"] = Math.Round(p.SeedY, 1), ["area"] = p.Area,
                    ["cx"] = Math.Round(p.Cx, 1), ["cy"] = Math.Round(p.Cy, 1), ["poleX"] = Math.Round(p.PoleX, 1), ["poleY"] = Math.Round(p.PoleY, 1),
                    ["minX"] = p.MinX, ["minY"] = p.MinY, ["maxX"] = p.MaxX, ["maxY"] = p.MaxY, ["coastal"] = p.Coastal,
                    ["waterBodies"] = Ints(p.WaterBodies), ["neighbors"] = Ints(p.Neighbors), ["straits"] = Ints(p.Straits),
                    ["samples"] = Nums(p.Samples), ["meanHeight"] = Math.Round(p.MeanHeight, 0),
                });
            }
            var borders = map.Borders.Select(b => (object)new Dictionary<string, object> { ["a"] = b.A, ["b"] = b.B, ["pts"] = Nums(b.Pts) }).ToList();
            var meta = new Dictionary<string, object>
            {
                ["width"] = map.Width, ["height"] = map.Height, ["worldPerPx"] = (double)Projection.WorldPerPx, ["oceanBody"] = map.OceanBody,
                ["wraps"] = Projection.Wraps,
                ["frame"] = new List<object> { Projection.LonWest, Projection.LonEast, Projection.LatTop, Projection.LatBottom },
                ["provinces"] = provs, ["borders"] = borders, ["rivers"] = Rivers ?? new List<object>(),
                ["routes"] = (Routes ?? new List<(int, int, float[])>()).Select(r => (object)new List<object> { r.a, r.b }.Concat(Nums(r.pts)).ToList()).ToList(),
                ["sea"] = Sea?.Encode(),
                ["riverCross"] = (RiverCrossings ?? new List<(int, int)>()).Select(r => (object)new List<object> { r.a, r.b }).ToList(),
            };
            using var fs = File.Create(file);
            using var gz = new GZipStream(fs, CompressionLevel.Optimal);
            using var sw = new StreamWriter(gz);
            sw.Write(Json.Write(meta));
        }
    }
}
