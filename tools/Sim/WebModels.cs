using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using IronFront.Core.Art;
using IronFront.Core.Data;

namespace IronFront.Tools
{
    /// <summary>
    /// Bakes the procedural models for the web game into one file (iron-front/public/data/models.bin.gz): every
    /// nation's soldiers and cavalry in each period's uniform, its field guns, tanks and lorries, and the trees, plus the
    /// foliage atlas (foliage.png). The browser looks models up by <see cref="ModelKeys"/>.
    /// Format: "IFMDL02", count, then per entry: key, kind (0 mesh, 1 alias → key); a mesh has vertex count, index count,
    /// positions (f32×3), normals (i8×4), colours (u8×4, sRGB), uvs (u16×2), indices (u32).
    /// </summary>
    public static class WebModels
    {
        public static int Build(string root)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var meshes = new Dictionary<string, MeshData>();
            foreach (var n in NationData.All)
                foreach (int year in ModelKeys.Eras)
                {
                    string sk = ModelKeys.Soldier(n.Tag, year);
                    if (!meshes.ContainsKey(sk + "#0"))
                    {
                        var u = Uniform.For(n.Tag, year);
                        meshes[sk + "#0"] = Figures.Soldier(u, Stance.March, 1);
                        meshes[sk + "#1"] = Figures.Soldier(u, Stance.Advance, 2);
                        meshes[sk + "#2"] = Figures.Soldier(u, Stance.March, 5);
                        meshes[ModelKeys.Rider(n.Tag, year)] = Horses.Cavalryman(u, 3);
                    }
                    string fam = ModelKeys.Gun(n.Tag, year).Split(':')[1];
                    string ft = ModelKeys.FamilyTag(fam);
                    string gk = ModelKeys.Gun(n.Tag, year), tk = ModelKeys.Tank(n.Tag, year), lk = ModelKeys.Lorry(n.Tag, year);
                    if (!meshes.ContainsKey(gk)) meshes[gk] = Vehicles.FieldGun(ft, year);
                    if (!meshes.ContainsKey(tk)) meshes[tk] = Vehicles.Tank(ft, year);
                    if (!meshes.ContainsKey(lk)) meshes[lk] = Vehicles.Lorry(ft, year);
                }
            // trees: wood as geometry, crowns thinned to a third of their leaf cards for the map
            foreach (TreeKind kind in Enum.GetValues(typeof(TreeKind)))
                for (int v = 0; v < 2; v++)
                {
                    var t = Trees.Make(kind, 11 + v * 7 + (int)kind);
                    meshes[$"tree:{kind}:{v}:wood"] = t.Wood;
                    meshes[$"tree:{kind}:{v}:leaves"] = Thin(t.Leaves, 0.35f, v + 3);
                }

            var dir = Path.Combine(root, "iron-front/public/data");
            Directory.CreateDirectory(dir);
            // identical meshes (many periods and nations share a vehicle or a uniform) are stored once, the rest as aliases
            var canon = new Dictionary<string, string>();
            var byHash = new Dictionary<string, string>();
            foreach (var kv in meshes)
            {
                string h = Hash(kv.Value);
                if (byHash.TryGetValue(h, out var first)) canon[kv.Key] = first;
                else { byHash[h] = kv.Key; canon[kv.Key] = kv.Key; }
            }
            long verts = 0, tris = 0;
            int unique = 0;
            using (var fs = File.Create(Path.Combine(dir, "models.bin.gz")))
            using (var gz = new GZipStream(fs, CompressionLevel.Optimal))
            using (var bw = new BinaryWriter(gz))
            {
                bw.Write(Encoding.ASCII.GetBytes("IFMDL02"));
                bw.Write(meshes.Count);
                // meshes first, then aliases, so every alias points at something already read
                foreach (var kv in meshes.Where(k => canon[k.Key] == k.Key).Concat(meshes.Where(k => canon[k.Key] != k.Key)))
                {
                    var key = Encoding.UTF8.GetBytes(kv.Key);
                    bw.Write((ushort)key.Length);
                    bw.Write(key);
                    if (canon[kv.Key] != kv.Key)
                    {
                        bw.Write((byte)1);
                        var target = Encoding.UTF8.GetBytes(canon[kv.Key]);
                        bw.Write((ushort)target.Length);
                        bw.Write(target);
                        continue;
                    }
                    bw.Write((byte)0);
                    var m = kv.Value;
                    bw.Write(m.VertexCount);
                    bw.Write(m.Tri.Count);
                    foreach (var p in m.Pos) { bw.Write(p.X); bw.Write(p.Y); bw.Write(p.Z); }
                    foreach (var q in m.Nrm) { bw.Write(S8(q.X)); bw.Write(S8(q.Y)); bw.Write(S8(q.Z)); bw.Write((sbyte)0); }
                    foreach (var c in m.Col) { bw.Write(U8(c.R)); bw.Write(U8(c.G)); bw.Write(U8(c.B)); bw.Write(U8(c.A)); }
                    foreach (var (u, v) in m.Uv) { bw.Write(U16(u)); bw.Write(U16(v)); }
                    foreach (int i in m.Tri) bw.Write(i);
                    verts += m.VertexCount;
                    tris += m.TriangleCount;
                    unique++;
                }
            }
            // the foliage atlas as a PNG (rows written top first, as images are)
            var atlas = Textures.FoliageAtlas();
            var img = new byte[atlas.W * atlas.H * 4];
            for (int y = 0; y < atlas.H; y++) Array.Copy(atlas.Rgba, (atlas.H - 1 - y) * atlas.W * 4, img, y * atlas.W * 4, atlas.W * 4);
            Png.Write(Path.Combine(dir, "foliage.png"), atlas.W, atlas.H, img);
            Console.WriteLine($"models: {meshes.Count} keys, {unique} unique meshes, {verts:N0} vertices, {tris:N0} triangles in {sw.ElapsedMilliseconds} ms -> {new FileInfo(Path.Combine(dir, "models.bin.gz")).Length / 1024} KB");
            return 0;
        }

        static string Hash(MeshData m)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                void Mix(float f) { h = (h ^ (ulong)BitConverter.SingleToInt32Bits(f)) * 1099511628211UL; }
                foreach (var p in m.Pos) { Mix(p.X); Mix(p.Y); Mix(p.Z); }
                foreach (var c in m.Col) { Mix(c.R); Mix(c.G); Mix(c.B); Mix(c.A); }
                return $"{m.VertexCount}:{m.Tri.Count}:{h:x}";
            }
        }

        static sbyte S8(float v) => (sbyte)Math.Max(-127, Math.Min(127, Math.Round(v * 127)));
        static byte U8(float v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));
        static ushort U16(float v) => (ushort)Math.Max(0, Math.Min(65535, Math.Round(v * 65535)));

        /// <summary>Keep a fraction of a crown's leaf cards (each card is an island of vertices) and enlarge the survivors.</summary>
        static MeshData Thin(MeshData m, float keep, int seed)
        {
            int n = m.VertexCount;
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            for (int t = 0; t < m.Tri.Count; t += 3)
            {
                int a = Find(m.Tri[t]), b = Find(m.Tri[t + 1]), c = Find(m.Tri[t + 2]);
                parent[b] = a; parent[Find(c)] = a;
            }
            var islands = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                if (!islands.TryGetValue(r, out var l)) islands[r] = l = new List<int>();
                l.Add(i);
            }
            var rnd = new Random(seed);
            float grow = (float)Math.Sqrt(1 / Math.Max(0.05f, keep));
            var o = new MeshData();
            var map = Enumerable.Repeat(-1, n).ToArray();
            foreach (var kv in islands)
            {
                if (rnd.NextDouble() >= keep) continue;
                var c = V3.Zero;
                foreach (int v in kv.Value) c += m.Pos[v];
                c /= kv.Value.Count;
                foreach (int v in kv.Value) map[v] = o.Add(c + (m.Pos[v] - c) * grow, m.Nrm[v], m.Col[v], m.Uv[v].u, m.Uv[v].v);
            }
            for (int t = 0; t < m.Tri.Count; t += 3)
            {
                int a = map[m.Tri[t]], b = map[m.Tri[t + 1]], c = map[m.Tri[t + 2]];
                if (a >= 0 && b >= 0 && c >= 0) o.Triangle(a, b, c);
            }
            return o;
        }
    }
}
