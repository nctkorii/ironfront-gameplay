using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    /// <summary>Minimal vector maths so the art generators run outside Unity (tests, previews).</summary>
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static readonly V3 Zero = new V3(0, 0, 0), One = new V3(1, 1, 1), Up = new V3(0, 1, 0), Right = new V3(1, 0, 0), Fwd = new V3(0, 0, 1);
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static V3 operator *(float s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static V3 operator /(V3 a, float s) => new V3(a.X / s, a.Y / s, a.Z / s);
        public static V3 Scale(V3 a, V3 b) => new V3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Normalized { get { float l = Length; return l > 1e-8f ? this / l : Up; } }
        public static V3 Lerp(V3 a, V3 b, float t) => a + (b - a) * t;
        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>Linear colour (0..1).</summary>
    public struct C4
    {
        public float R, G, B, A;
        public C4(float r, float g, float b, float a = 1) { R = r; G = g; B = b; A = a; }
        public static C4 Hex(string hex)
        {
            hex = hex.TrimStart('#');
            float P(int i) => Convert.ToInt32(hex.Substring(i, 2), 16) / 255f;
            return new C4(P(0), P(2), P(4), hex.Length >= 8 ? P(6) : 1);
        }
        public static C4 operator *(C4 c, float s) => new C4(c.R * s, c.G * s, c.B * s, c.A);
        public static C4 Lerp(C4 a, C4 b, float t) => new C4(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
        public C4 Shade(float s) => new C4(Math.Min(1, R * s), Math.Min(1, G * s), Math.Min(1, B * s), A);
    }

    /// <summary>Rotation as a 3×3 matrix (rows), built from Euler angles in degrees (Y, then X, then Z).</summary>
    public struct Rot
    {
        public V3 R0, R1, R2;
        public static readonly Rot Identity = new Rot { R0 = V3.Right, R1 = V3.Up, R2 = V3.Fwd };
        public V3 Apply(V3 v) => new V3(V3.Dot(R0, v), V3.Dot(R1, v), V3.Dot(R2, v));

        public static Rot Mul(Rot a, Rot b)
        {
            // (a * b) v = a (b v)
            var bt0 = new V3(b.R0.X, b.R1.X, b.R2.X);
            var bt1 = new V3(b.R0.Y, b.R1.Y, b.R2.Y);
            var bt2 = new V3(b.R0.Z, b.R1.Z, b.R2.Z);
            return new Rot
            {
                R0 = new V3(V3.Dot(a.R0, bt0), V3.Dot(a.R0, bt1), V3.Dot(a.R0, bt2)),
                R1 = new V3(V3.Dot(a.R1, bt0), V3.Dot(a.R1, bt1), V3.Dot(a.R1, bt2)),
                R2 = new V3(V3.Dot(a.R2, bt0), V3.Dot(a.R2, bt1), V3.Dot(a.R2, bt2)),
            };
        }

        public static Rot AxisAngle(V3 axis, float deg)
        {
            axis = axis.Normalized;
            float a = deg * (float)Math.PI / 180f, c = (float)Math.Cos(a), s = (float)Math.Sin(a), t = 1 - c;
            float x = axis.X, y = axis.Y, z = axis.Z;
            return new Rot
            {
                R0 = new V3(t * x * x + c, t * x * y - s * z, t * x * z + s * y),
                R1 = new V3(t * x * y + s * z, t * y * y + c, t * y * z - s * x),
                R2 = new V3(t * x * z - s * y, t * y * z + s * x, t * z * z + c),
            };
        }

        public static Rot Euler(float x, float y, float z) =>
            Mul(AxisAngle(V3.Up, y), Mul(AxisAngle(V3.Right, x), AxisAngle(V3.Fwd, z)));

        /// <summary>Rotation that maps +Y onto the given direction.</summary>
        public static Rot FromUp(V3 dir)
        {
            dir = dir.Normalized;
            var axis = V3.Cross(V3.Up, dir);
            float d = V3.Dot(V3.Up, dir);
            if (axis.Length < 1e-6f) return d > 0 ? Identity : AxisAngle(V3.Right, 180);
            return AxisAngle(axis, (float)(Math.Acos(Math.Max(-1, Math.Min(1, d))) * 180 / Math.PI));
        }
    }

    /// <summary>Position, rotation and non-uniform scale.</summary>
    public struct Xf
    {
        public V3 Pos, Scl;
        public Rot Rot;
        public static readonly Xf Identity = new Xf { Pos = V3.Zero, Scl = V3.One, Rot = Rot.Identity };
        public static Xf At(float x, float y, float z) => new Xf { Pos = new V3(x, y, z), Scl = V3.One, Rot = Rot.Identity };
        public static Xf At(V3 p) => new Xf { Pos = p, Scl = V3.One, Rot = Rot.Identity };
        public Xf Rotated(float x, float y, float z) { var t = this; t.Rot = Rot.Mul(Rot, Rot.Euler(x, y, z)); return t; }
        public Xf Rotated(Rot r) { var t = this; t.Rot = Rot.Mul(Rot, r); return t; }
        public Xf Scaled(float x, float y, float z) { var t = this; t.Scl = V3.Scale(Scl, new V3(x, y, z)); return t; }
        public Xf Scaled(float s) => Scaled(s, s, s);
        public V3 Point(V3 p) => Pos + Rot.Apply(V3.Scale(p, Scl));
        public V3 Normal(V3 n) => Rot.Apply(new V3(n.X / Scl.X, n.Y / Scl.Y, n.Z / Scl.Z)).Normalized;
        /// <summary>Compose: first apply `inner`, then this.</summary>
        public Xf Then(Xf inner) => new Xf { Pos = Point(inner.Pos), Rot = Rot.Mul(Rot, inner.Rot), Scl = V3.Scale(Scl, inner.Scl) };
    }

    /// <summary>A triangle mesh with per-vertex colours. Engine-agnostic; the Unity layer converts it to a Mesh.</summary>
    public sealed class MeshData
    {
        public readonly List<V3> Pos = new List<V3>();
        public readonly List<V3> Nrm = new List<V3>();
        public readonly List<C4> Col = new List<C4>();
        public readonly List<(float u, float v)> Uv = new List<(float, float)>();
        public readonly List<int> Tri = new List<int>();

        public int VertexCount => Pos.Count;
        public int TriangleCount => Tri.Count / 3;

        public int Add(V3 p, V3 n, C4 c) { Pos.Add(p); Nrm.Add(n); Col.Add(c); Uv.Add((0, 0)); return Pos.Count - 1; }
        public int Add(V3 p, V3 n, C4 c, float u, float v) { Pos.Add(p); Nrm.Add(n); Col.Add(c); Uv.Add((u, v)); return Pos.Count - 1; }
        public void Triangle(int a, int b, int c) { Tri.Add(a); Tri.Add(b); Tri.Add(c); }

        public void Append(MeshData m, Xf xf)
        {
            int o = Pos.Count;
            for (int i = 0; i < m.Pos.Count; i++) { Pos.Add(xf.Point(m.Pos[i])); Nrm.Add(xf.Normal(m.Nrm[i])); Col.Add(m.Col[i]); Uv.Add(m.Uv[i]); }
            bool flip = xf.Scl.X * xf.Scl.Y * xf.Scl.Z < 0;
            for (int i = 0; i < m.Tri.Count; i += 3)
            {
                if (flip) { Tri.Add(m.Tri[i] + o); Tri.Add(m.Tri[i + 2] + o); Tri.Add(m.Tri[i + 1] + o); }
                else { Tri.Add(m.Tri[i] + o); Tri.Add(m.Tri[i + 1] + o); Tri.Add(m.Tri[i + 2] + o); }
            }
        }

        public void Append(MeshData m) => Append(m, Xf.Identity);

        public (V3 min, V3 max) Bounds()
        {
            if (Pos.Count == 0) return (V3.Zero, V3.Zero);
            var mn = Pos[0]; var mx = Pos[0];
            foreach (var p in Pos)
            {
                mn = new V3(Math.Min(mn.X, p.X), Math.Min(mn.Y, p.Y), Math.Min(mn.Z, p.Z));
                mx = new V3(Math.Max(mx.X, p.X), Math.Max(mx.Y, p.Y), Math.Max(mx.Z, p.Z));
            }
            return (mn, mx);
        }

        /// <summary>Recompute smooth normals from the triangles (area-weighted).</summary>
        public void RecalculateNormals()
        {
            var acc = new V3[Pos.Count];
            for (int i = 0; i < Tri.Count; i += 3)
            {
                int a = Tri[i], b = Tri[i + 1], c = Tri[i + 2];
                var n = V3.Cross(Pos[b] - Pos[a], Pos[c] - Pos[a]);
                acc[a] += n; acc[b] += n; acc[c] += n;
            }
            for (int i = 0; i < Pos.Count; i++) Nrm[i] = acc[i].Normalized;
        }

        /// <summary>Multiply vertex colours by an ambient-occlusion-like darkening towards the ground and inside.</summary>
        public void BakeGroundOcclusion(float height, float strength = 0.35f)
        {
            for (int i = 0; i < Pos.Count; i++)
            {
                float t = Math.Max(0, Math.Min(1, Pos[i].Y / Math.Max(1e-4f, height)));
                Col[i] = Col[i].Shade(1 - strength * (1 - t) * (1 - t));
            }
        }
    }
}
