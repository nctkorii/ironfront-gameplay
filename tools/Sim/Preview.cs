using System;
using System.Collections.Generic;
using IronFront.Core.Art;

namespace IronFront.Tools
{
    /// <summary>
    /// A small software rasteriser for previewing generated meshes headlessly: z-buffer, per-pixel lighting with a
    /// sun, sky and ground bounce, shadow mapping and 2× supersampling. Uses Unity's conventions (left-handed, Y up).
    /// </summary>
    public sealed class Preview
    {
        readonly int W, H, SS;
        readonly float[] _r, _g, _b, _z;
        public V3 Eye = new V3(3, 2.2f, -4), Target = new V3(0, 0.8f, 0);
        public float Fov = 30;
        public V3 Sun = new V3(-0.45f, -0.8f, 0.4f);
        public C4 SkyTop = C4.Hex("9fb8cf"), SkyBottom = C4.Hex("e6e2d6");
        public C4 Ground = C4.Hex("7d7a5c");
        public bool DrawGround = true;
        public float GroundY = 0;

        public Preview(int w, int h, int ss = 2)
        {
            W = w; H = h; SS = ss;
            int n = w * ss * h * ss;
            _r = new float[n]; _g = new float[n]; _b = new float[n]; _z = new float[n];
        }

        struct Tri
        {
            public V3 A, B, C, Na, Nb, Nc; public C4 Ca, Cb, Cc; public bool NoShadow, TwoSided;
            public (float u, float v) Ua, Ub, Uc; public Tex Tex;
        }

        readonly List<Tri> _tris = new List<Tri>();

        public void Add(MeshData m, Xf xf) => Add(m, xf, false);

        /// <summary>Alpha-tested, double-sided foliage using a texture.</summary>
        public void AddTextured(MeshData m, Xf xf, Tex tex) => Add(m, xf, false, tex, true);

        void Add(MeshData m, Xf xf, bool noShadow, Tex tex = null, bool twoSided = false)
        {
            for (int i = 0; i < m.Tri.Count; i += 3)
            {
                int a = m.Tri[i], b = m.Tri[i + 1], c = m.Tri[i + 2];
                bool flip = xf.Scl.X * xf.Scl.Y * xf.Scl.Z < 0;
                if (flip) (b, c) = (c, b);
                _tris.Add(new Tri
                {
                    A = xf.Point(m.Pos[a]), B = xf.Point(m.Pos[b]), C = xf.Point(m.Pos[c]),
                    Na = xf.Normal(m.Nrm[a]), Nb = xf.Normal(m.Nrm[b]), Nc = xf.Normal(m.Nrm[c]),
                    Ca = m.Col[a], Cb = m.Col[b], Cc = m.Col[c], NoShadow = noShadow,
                    Ua = m.Uv[a], Ub = m.Uv[b], Uc = m.Uv[c], Tex = tex, TwoSided = twoSided,
                });
            }
        }

        public void Add(MeshData m) => Add(m, Xf.Identity);

        // ---- shadow map (orthographic from the sun) ----
        const int SM = 1024;
        float[] _shadow;
        V3 _lr, _lu, _lf;
        float _lminX, _lminY, _lscale, _lminZ;

        void BuildShadowMap()
        {
            _lf = Sun.Normalized;
            _lr = V3.Cross(Math.Abs(_lf.Y) > 0.99f ? V3.Fwd : V3.Up, _lf).Normalized;
            _lu = V3.Cross(_lf, _lr);
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue, minZ = float.MaxValue;
            foreach (var t in _tris)
                if (!t.NoShadow)
                foreach (var p in new[] { t.A, t.B, t.C })
                {
                    float x = V3.Dot(p, _lr), y = V3.Dot(p, _lu), z = V3.Dot(p, _lf);
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); minZ = Math.Min(minZ, z);
                }
            float pad = 0.05f * Math.Max(maxX - minX, maxY - minY);
            _lminX = minX - pad; _lminY = minY - pad; _lminZ = minZ;
            _lscale = (SM - 1) / Math.Max(1e-4f, Math.Max(maxX - minX, maxY - minY) + 2 * pad);
            _shadow = new float[SM * SM];
            for (int i = 0; i < _shadow.Length; i++) _shadow[i] = float.MaxValue;
            foreach (var t in _tris)
            {
                if (t.NoShadow) continue;
                V3 L(V3 p) => new V3((V3.Dot(p, _lr) - _lminX) * _lscale, (V3.Dot(p, _lu) - _lminY) * _lscale, V3.Dot(p, _lf));
                var a = L(t.A); var b = L(t.B); var c = L(t.C);
                RasterDepth(a, b, c, t);
            }
        }

        void RasterDepth(V3 a, V3 b, V3 c, Tri t)
        {
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(SM - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)))), y1 = Math.Min(SM - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
            float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            if (Math.Abs(area) < 1e-9f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                    float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                    float w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                    float z = w0 * a.Z + w1 * b.Z + w2 * c.Z;
                    int i = y * SM + x;
                    if (z >= _shadow[i]) continue;
                    if (t.Tex != null && t.Tex.Sample(w0 * t.Ua.u + w1 * t.Ub.u + w2 * t.Uc.u, w0 * t.Ua.v + w1 * t.Ub.v + w2 * t.Uc.v).A < 0.5f) continue;
                    _shadow[i] = z;
                }
        }

        float ShadowAt(V3 p, V3 n)
        {
            var q = p + n * 0.01f;
            float x = (V3.Dot(q, _lr) - _lminX) * _lscale, y = (V3.Dot(q, _lu) - _lminY) * _lscale, z = V3.Dot(q, _lf);
            float lit = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int ix = (int)x + dx, iy = (int)y + dy;
                    if (ix < 0 || iy < 0 || ix >= SM || iy >= SM) { lit += 1; continue; }
                    lit += z - 0.015f <= _shadow[iy * SM + ix] ? 1 : 0;
                }
            return lit / 9;
        }

        public void Render()
        {
            if (DrawGround) AddGround();
            BuildShadowMap();
            int w = W * SS, h = H * SS;
            // sky gradient background
            for (int y = 0; y < h; y++)
            {
                var c = C4.Lerp(SkyTop, SkyBottom, y / (float)h);
                for (int x = 0; x < w; x++) { int i = y * w + x; _r[i] = c.R; _g[i] = c.G; _b[i] = c.B; _z[i] = float.MaxValue; }
            }
            var f = (Target - Eye).Normalized;
            var r = V3.Cross(V3.Up, f).Normalized;
            var u = V3.Cross(f, r);
            float focal = h / 2f / (float)Math.Tan(Fov * Math.PI / 360);
            var sun = -Sun.Normalized;
            foreach (var t in _tris)
            {
                // back-face culling: outward normal must face the eye
                var gn = V3.Cross(t.B - t.A, t.C - t.A);
                bool back = V3.Dot(gn, Eye - t.A) <= 0;
                if (back && !t.TwoSided) continue;
                V3 P(V3 p)
                {
                    var d = p - Eye;
                    float z = V3.Dot(d, f);
                    return new V3(w / 2f + V3.Dot(d, r) / z * focal, h / 2f - V3.Dot(d, u) / z * focal, z);
                }
                var a = P(t.A); var b = P(t.B); var c = P(t.C);
                if (a.Z < 0.05f || b.Z < 0.05f || c.Z < 0.05f) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X)))), x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, Math.Min(b.Y, c.Y)))), y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(a.Y, Math.Max(b.Y, c.Y))));
                float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                if (Math.Abs(area) < 1e-9f) continue;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w0 = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                        float w1 = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                        float w2 = 1 - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        // perspective-correct interpolation
                        float iz = w0 / a.Z + w1 / b.Z + w2 / c.Z;
                        float z = 1 / iz;
                        int i = y * w + x;
                        if (z >= _z[i]) continue;
                        float q0 = w0 / a.Z * z, q1 = w1 / b.Z * z, q2 = w2 / c.Z * z;
                        var pos = t.A * q0 + t.B * q1 + t.C * q2;
                        var nrm = (t.Na * q0 + t.Nb * q1 + t.Nc * q2).Normalized;
                        var col = new C4(t.Ca.R * q0 + t.Cb.R * q1 + t.Cc.R * q2, t.Ca.G * q0 + t.Cb.G * q1 + t.Cc.G * q2, t.Ca.B * q0 + t.Cb.B * q1 + t.Cc.B * q2);
                        if (t.Tex != null)
                        {
                            var tc = t.Tex.Sample(t.Ua.u * q0 + t.Ub.u * q1 + t.Uc.u * q2, t.Ua.v * q0 + t.Ub.v * q1 + t.Uc.v * q2);
                            if (tc.A < 0.5f) continue;
                            // the texture carries the leaf detail; vertex colour carries the crown's light and tint
                            col = new C4(col.R * tc.R * 2.2f, col.G * tc.G * 2.2f, col.B * tc.B * 2.2f);
                        }
                        float ndl = Math.Max(0, V3.Dot(nrm, sun));
                        float sh = ndl > 0 ? ShadowAt(pos, nrm) : 0;
                        float sky = 0.5f + 0.5f * nrm.Y;
                        var view = (Eye - pos).Normalized;
                        var half = (sun + view).Normalized;
                        float spec = (float)Math.Pow(Math.Max(0, V3.Dot(nrm, half)), 24) * 0.12f * sh;
                        float lr = col.R * (1.15f * ndl * sh * 1.0f + 0.32f * sky + 0.10f) + spec;
                        float lg = col.G * (1.15f * ndl * sh * 0.97f + 0.34f * sky + 0.09f) + spec;
                        float lb = col.B * (1.15f * ndl * sh * 0.9f + 0.40f * sky + 0.08f) + spec;
                        // light haze with distance
                        float fog = Math.Min(0.5f, Math.Max(0, (z - 40) / 400));
                        _r[i] = lr + (SkyBottom.R - lr) * fog; _g[i] = lg + (SkyBottom.G - lg) * fog; _b[i] = lb + (SkyBottom.B - lb) * fog;
                        _z[i] = z;
                    }
            }
        }

        void AddGround()
        {
            // a grid of small quads so that tiles behind the camera can simply be skipped
            var g = new MeshData();
            float cell = 0.5f;
            int n = 80;
            for (int j = -n; j < n; j++)
                for (int i = -n; i < n; i++)
                {
                    float x0 = i * cell + Target.X, z0 = j * cell + Target.Z;
                    C4 Col(float x, float z) => Ground.Shade(0.94f + 0.12f * Shapes.Noise3(x * 0.35f, 0, z * 0.35f, 3));
                    int a = g.Add(new V3(x0, GroundY, z0), V3.Up, Col(x0, z0));
                    int b = g.Add(new V3(x0 + cell, GroundY, z0), V3.Up, Col(x0 + cell, z0));
                    int cc = g.Add(new V3(x0 + cell, GroundY, z0 + cell), V3.Up, Col(x0 + cell, z0 + cell));
                    int d = g.Add(new V3(x0, GroundY, z0 + cell), V3.Up, Col(x0, z0 + cell));
                    g.Triangle(a, d, cc);
                    g.Triangle(a, cc, b);
                }
            Add(g, Xf.Identity, true);
        }

        /// <summary>Downsample and gamma-encode into RGBA bytes.</summary>
        public byte[] Pixels()
        {
            var o = new byte[W * H * 4];
            int w = W * SS;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                        {
                            int i = (y * SS + sy) * w + x * SS + sx;
                            r += _r[i]; g += _g[i]; b += _b[i];
                        }
                    float k = 1f / (SS * SS);
                    byte E(float v) => (byte)Math.Max(0, Math.Min(255, Math.Pow(Math.Max(0, v * k) / (1 + v * k * 0.15f), 1 / 1.1) * 255));
                    int j = (y * W + x) * 4;
                    o[j] = E(r); o[j + 1] = E(g); o[j + 2] = E(b); o[j + 3] = 255;
                }
            return o;
        }
    }
}
