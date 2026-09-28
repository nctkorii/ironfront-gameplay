using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    /// <summary>
    /// Primitive generators. Every shape is emitted into a target mesh through a transform. Triangle winding is
    /// such that Cross(b − a, c − a) points outwards (Unity's front-face convention).
    /// </summary>
    public static class Shapes
    {
        const float Pi = (float)Math.PI;

        static MeshData Finish(MeshData into, MeshData part, Xf xf, bool smooth = true)
        {
            if (smooth) part.RecalculateNormals();
            into.Append(part, xf);
            return into;
        }

        /// <summary>Axis-aligned unit cube (−0.5..0.5) with flat faces.</summary>
        public static void Box(MeshData m, Xf xf, C4 col)
        {
            var part = new MeshData();
            void Face(V3 n, V3 u, V3 v)
            {
                var c = n * 0.5f;
                int a = part.Add(c - u * 0.5f - v * 0.5f, n, col);
                int b = part.Add(c + u * 0.5f - v * 0.5f, n, col);
                int d = part.Add(c + u * 0.5f + v * 0.5f, n, col);
                int e = part.Add(c - u * 0.5f + v * 0.5f, n, col);
                // faces are passed with Cross(u, v) = −n, which makes (a, e, d) and (a, d, b) face outwards
                part.Triangle(a, e, d);
                part.Triangle(a, d, b);
            }
            Face(V3.Right, V3.Fwd, V3.Up);
            Face(-V3.Right, V3.Up, V3.Fwd);
            Face(V3.Up, V3.Right, V3.Fwd);
            Face(-V3.Up, V3.Fwd, V3.Right);
            Face(V3.Fwd, V3.Up, V3.Right);
            Face(-V3.Fwd, V3.Right, V3.Up);
            m.Append(part, xf);
        }

        /// <summary>Box from centre and full size (convenience).</summary>
        public static void Box(MeshData m, Xf parent, V3 centre, V3 size, C4 col, float rx = 0, float ry = 0, float rz = 0) =>
            Box(m, parent.Then(Xf.At(centre).Rotated(rx, ry, rz).Scaled(size.X, size.Y, size.Z)), col);

        /// <summary>
        /// Surface of revolution around +Y. Profile points are (radius, y) from bottom to top; a radius of 0 closes the end.
        /// </summary>
        public static void Lathe(MeshData m, Xf xf, IList<(float r, float y)> profile, int segments, C4 col, bool smooth = true, float squashX = 1, float squashZ = 1)
        {
            var part = new MeshData();
            int rings = profile.Count;
            for (int i = 0; i < rings; i++)
            {
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * 2 * Pi;
                    float x = (float)Math.Cos(a) * profile[i].r * squashX, z = (float)Math.Sin(a) * profile[i].r * squashZ;
                    part.Add(new V3(x, profile[i].y, z), V3.Up, col);
                }
            }
            int W = segments + 1;
            for (int i = 0; i < rings - 1; i++)
                for (int s = 0; s < segments; s++)
                {
                    int a = i * W + s, b = a + 1, c = a + W, d = c + 1;
                    // going up the profile and around the axis (counter-clockwise from above) gives outward faces with this order
                    part.Triangle(a, c, b);
                    part.Triangle(b, c, d);
                }
            // flat caps for open ends
            if (profile[0].r > 1e-5f) Cap(part, 0, W, segments, profile[0].y, false, col);
            if (profile[rings - 1].r > 1e-5f) Cap(part, (rings - 1) * W, W, segments, profile[rings - 1].y, true, col);
            Finish(m, part, xf, smooth);
        }

        static void Cap(MeshData part, int start, int W, int segments, float y, bool top, C4 col)
        {
            int centre = part.Add(new V3(0, y, 0), top ? V3.Up : -V3.Up, col);
            int first = part.VertexCount;
            for (int s = 0; s <= segments; s++) part.Add(part.Pos[start + s], top ? V3.Up : -V3.Up, col);
            for (int s = 0; s < segments; s++)
            {
                if (top) part.Triangle(centre, first + s + 1, first + s);
                else part.Triangle(centre, first + s, first + s + 1);
            }
        }

        /// <summary>Tapered cylinder along +Y from 0 to h.</summary>
        public static void Cylinder(MeshData m, Xf xf, float r0, float r1, float h, int segments, C4 col, bool smooth = true) =>
            Lathe(m, xf, new[] { (r0, 0f), (r1, h) }, segments, col, smooth);

        /// <summary>Ellipsoid with radii (rx, ry, rz) centred on the transform.</summary>
        public static void Ellipsoid(MeshData m, Xf xf, float rx, float ry, float rz, int segments, int rings, C4 col)
        {
            var prof = new List<(float, float)>();
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings * Pi; // 0 = bottom
                prof.Add(((float)Math.Sin(t), -(float)Math.Cos(t)));
            }
            Lathe(m, xf.Scaled(rx, ry, rz), prof, segments, col);
        }

        /// <summary>A limb (tapered capsule) between two points.</summary>
        public static void Limb(MeshData m, Xf parent, V3 a, V3 b, float ra, float rb, int segments, C4 col, float squash = 1)
        {
            var d = b - a;
            float len = d.Length;
            if (len < 1e-5f) return;
            // hemispherical ends centred on a and b so that joints blend
            var prof = new List<(float, float)>();
            int capRings = 3;
            for (int i = 0; i <= capRings; i++)
            {
                float t = i / (float)capRings * Pi / 2;
                prof.Add(((float)Math.Sin(t) * ra, -(float)Math.Cos(t) * ra));
            }
            for (int i = 0; i <= capRings; i++)
            {
                float t = Pi / 2 + i / (float)capRings * Pi / 2;
                prof.Add(((float)Math.Sin(t) * rb, len - (float)Math.Cos(t) * rb));
            }
            var xf = parent.Then(new Xf { Pos = a, Rot = Rot.FromUp(d), Scl = V3.One });
            Lathe(m, xf, prof, segments, col, true, squash, 1);
        }

        /// <summary>Extrude a simple polygon (x, y) along Z from −depth/2 to +depth/2.</summary>
        public static void Extrude(MeshData m, Xf xf, IList<(float x, float y)> poly, float depth, C4 col)
        {
            var part = new MeshData();
            int n = poly.Count;
            float area = 0;
            for (int i = 0; i < n; i++) { var p = poly[i]; var q = poly[(i + 1) % n]; area += p.x * q.y - q.x * p.y; }
            var pts = new List<(float x, float y)>(poly);
            if (area < 0) pts.Reverse(); // make counter-clockwise
            float hz = depth / 2;
            var tris = EarClip(pts);
            // front (+Z) and back (−Z) caps
            int f0 = part.VertexCount;
            foreach (var p in pts) part.Add(new V3(p.x, p.y, hz), V3.Fwd, col);
            int b0 = part.VertexCount;
            foreach (var p in pts) part.Add(new V3(p.x, p.y, -hz), -V3.Fwd, col);
            for (int i = 0; i < tris.Count; i += 3)
            {
                // CCW in XY seen from +Z: Cross gives −Z in left-handed terms → reverse for the +Z face
                part.Triangle(f0 + tris[i], f0 + tris[i + 2], f0 + tris[i + 1]);
                part.Triangle(b0 + tris[i], b0 + tris[i + 1], b0 + tris[i + 2]);
            }
            // sides
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i]; var q = pts[(i + 1) % pts.Count];
                var edge = new V3(q.x - p.x, q.y - p.y, 0);
                var nrm = new V3(edge.Y, -edge.X, 0).Normalized;
                int a = part.Add(new V3(p.x, p.y, hz), nrm, col);
                int b = part.Add(new V3(q.x, q.y, hz), nrm, col);
                int c = part.Add(new V3(q.x, q.y, -hz), nrm, col);
                int d = part.Add(new V3(p.x, p.y, -hz), nrm, col);
                part.Triangle(a, b, c);
                part.Triangle(a, c, d);
            }
            FixWinding(part);
            m.Append(part, xf);
        }

        /// <summary>Make every triangle's geometric normal agree with its stored vertex normals.</summary>
        static void FixWinding(MeshData part)
        {
            for (int i = 0; i < part.Tri.Count; i += 3)
            {
                int a = part.Tri[i], b = part.Tri[i + 1], c = part.Tri[i + 2];
                var n = V3.Cross(part.Pos[b] - part.Pos[a], part.Pos[c] - part.Pos[a]);
                if (V3.Dot(n, part.Nrm[a]) < 0) { part.Tri[i + 1] = c; part.Tri[i + 2] = b; }
            }
        }

        static List<int> EarClip(List<(float x, float y)> pts)
        {
            var idx = new List<int>();
            for (int i = 0; i < pts.Count; i++) idx.Add(i);
            var res = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    var a = pts[ia]; var b = pts[ib]; var c = pts[ic];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (cross <= 1e-9f) continue; // reflex
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (InTri(pts[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(ia); res.Add(ib); res.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res;
        }

        static bool InTri((float x, float y) p, (float x, float y) a, (float x, float y) b, (float x, float y) c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        /// <summary>A spoked wooden wheel (artillery, wagons) in the YZ plane, axle along X.</summary>
        public static void Wheel(MeshData m, Xf xf, float radius, float width, int spokes, C4 wood, C4 iron)
        {
            int seg = 20;
            // tyre and felloe: a short thick ring
            var ring = new List<(float, float)> { (radius * 0.86f, -width / 2), (radius, -width / 2), (radius, width / 2), (radius * 0.86f, width / 2), (radius * 0.86f, -width / 2) };
            RingLathe(m, xf.Rotated(0, 0, 90), ring, seg, iron, wood);
            // hub
            Cylinder(m, xf.Rotated(0, 0, 90).Then(Xf.At(0, -width * 0.9f, 0)), radius * 0.16f, radius * 0.13f, width * 1.8f, 10, wood);
            // spokes
            for (int i = 0; i < spokes; i++)
            {
                float a = i / (float)spokes * 360;
                var sx = xf.Rotated(a, 0, 0);
                Box(m, sx, new V3(0, radius * 0.5f, 0), new V3(width * 0.35f, radius * 0.72f, width * 0.35f), wood);
            }
        }

        static void RingLathe(MeshData m, Xf xf, List<(float r, float y)> prof, int seg, C4 outer, C4 inner)
        {
            var part = new MeshData();
            int W = seg + 1;
            for (int i = 0; i < prof.Count; i++)
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * 2 * Pi;
                    var col = prof[i].r > prof[0].r * 1.05f ? outer : inner;
                    part.Add(new V3((float)Math.Cos(a) * prof[i].r, prof[i].y, (float)Math.Sin(a) * prof[i].r), V3.Up, col);
                }
            for (int i = 0; i < prof.Count - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = i * W + s, b = a + 1, c = a + W, d = c + 1;
                    part.Triangle(a, c, b);
                    part.Triangle(b, c, d);
                }
            part.RecalculateNormals();
            m.Append(part, xf);
        }

        /// <summary>Displace vertices along their normals with smooth 3-D noise (bark, foliage, rocks).</summary>
        public static void Displace(MeshData m, int from, float amount, float freq, int seed)
        {
            for (int i = from; i < m.VertexCount; i++)
            {
                var p = m.Pos[i];
                float n = Noise3(p.X * freq, p.Y * freq, p.Z * freq, seed) * 2 - 1;
                m.Pos[i] = p + m.Nrm[i] * (n * amount);
            }
        }

        public static float Noise3(float x, float y, float z, int seed)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y), z0 = (int)Math.Floor(z);
            float fx = x - x0, fy = y - y0, fz = z - z0;
            float S(float t) => t * t * (3 - 2 * t);
            float H(int i, int j, int k)
            {
                unchecked
                {
                    uint h = (uint)(i * 374761393 + j * 668265263 + k * 1274126177 + seed * 144665);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
                }
            }
            float L(float a, float b, float t) => a + (b - a) * t;
            float sx = S(fx), sy = S(fy), sz = S(fz);
            return L(L(L(H(x0, y0, z0), H(x0 + 1, y0, z0), sx), L(H(x0, y0 + 1, z0), H(x0 + 1, y0 + 1, z0), sx), sy),
                     L(L(H(x0, y0, z0 + 1), H(x0 + 1, y0, z0 + 1), sx), L(H(x0, y0 + 1, z0 + 1), H(x0 + 1, y0 + 1, z0 + 1), sx), sy), sz);
        }
    }
}
