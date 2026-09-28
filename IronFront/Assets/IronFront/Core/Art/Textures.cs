using System;

namespace IronFront.Core.Art
{
    /// <summary>An RGBA8 image (row 0 = bottom, like Unity's LoadRawTextureData).</summary>
    public sealed class Tex
    {
        public readonly int W, H;
        public readonly byte[] Rgba;
        public Tex(int w, int h) { W = w; H = h; Rgba = new byte[w * h * 4]; }

        public void Set(int x, int y, C4 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (y * W + x) * 4;
            Rgba[i] = B(c.R); Rgba[i + 1] = B(c.G); Rgba[i + 2] = B(c.B); Rgba[i + 3] = B(c.A);
        }

        public C4 Get(int x, int y)
        {
            x = Math.Max(0, Math.Min(W - 1, x)); y = Math.Max(0, Math.Min(H - 1, y));
            int i = (y * W + x) * 4;
            return new C4(Rgba[i] / 255f, Rgba[i + 1] / 255f, Rgba[i + 2] / 255f, Rgba[i + 3] / 255f);
        }

        /// <summary>Alpha-blend a colour over the pixel.</summary>
        public void Blend(int x, int y, C4 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || c.A <= 0) return;
            var d = Get(x, y);
            float a = c.A + d.A * (1 - c.A);
            if (a <= 0) return;
            Set(x, y, new C4((c.R * c.A + d.R * d.A * (1 - c.A)) / a, (c.G * c.A + d.G * d.A * (1 - c.A)) / a, (c.B * c.A + d.B * d.A * (1 - c.A)) / a, a));
        }

        /// <summary>Bilinear sample with UV in 0..1.</summary>
        public C4 Sample(float u, float v)
        {
            float x = u * W - 0.5f, y = v * H - 0.5f;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            var a = Get(x0, y0); var b = Get(x0 + 1, y0); var c = Get(x0, y0 + 1); var d = Get(x0 + 1, y0 + 1);
            return C4.Lerp(C4.Lerp(a, b, fx), C4.Lerp(c, d, fx), fy);
        }

        static byte B(float v) => (byte)Math.Max(0, Math.Min(255, v * 255 + 0.5f));
    }

    /// <summary>
    /// Procedural textures (no downloaded art). The foliage atlas holds four 256² tiles:
    /// broadleaf spray, small-leaf (birch) spray, conifer needle spray and a palm frond.
    /// </summary>
    public static class Textures
    {
        public const int AtlasTile = 256;

        /// <summary>UV rectangle of an atlas tile: 0 broadleaf, 1 small leaves, 2 needles, 3 frond.</summary>
        public static (float u0, float v0, float u1, float v1) Tile(int i) => ((i % 2) * 0.5f, (i / 2) * 0.5f, (i % 2) * 0.5f + 0.5f, (i / 2) * 0.5f + 0.5f);

        static uint _h;
        static float Rnd() { _h = _h * 1664525u + 1013904223u; return (_h >> 8) / 16777216f; }

        public static Tex FoliageAtlas(int seed = 1)
        {
            _h = (uint)seed * 2654435761u + 1;
            var t = new Tex(AtlasTile * 2, AtlasTile * 2);
            LeafSpray(t, 0, 0, 170, 7.5f, 5.0f, C4.Hex("3f5a2a"));
            LeafSpray(t, AtlasTile, 0, 260, 5.0f, 3.6f, C4.Hex("5f7a36"));
            NeedleSpray(t, 0, AtlasTile, C4.Hex("2c4127"));
            Frond(t, AtlasTile, AtlasTile, C4.Hex("4c6a2a"));
            return t;
        }

        /// <summary>A twig bearing many overlapping leaves, fading out towards the tile edge.</summary>
        static void LeafSpray(Tex t, int ox, int oy, int leaves, float len, float wid, C4 baseCol)
        {
            int S = AtlasTile;
            float cx = S / 2f, cy = S / 2f;
            // twigs radiating from the centre
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * 6.283f + Rnd() * 0.5f;
                float l = S * (0.3f + Rnd() * 0.15f);
                for (float s = 0; s < l; s += 0.5f)
                {
                    int x = (int)(cx + Math.Cos(a) * s), y = (int)(cy + Math.Sin(a) * s);
                    t.Blend(ox + x, oy + y, new C4(0.28f, 0.22f, 0.16f, 1));
                }
            }
            for (int i = 0; i < leaves; i++)
            {
                // leaves cluster towards the centre but reach the edge
                float r = (float)Math.Sqrt(Rnd()) * S * 0.44f, a = Rnd() * 6.283f;
                float x = cx + (float)Math.Cos(a) * r, y = cy + (float)Math.Sin(a) * r;
                float ang = a + (Rnd() - 0.5f) * 1.2f;
                float L = len * (0.8f + Rnd() * 0.5f) * S / 64f, Wd = wid * (0.8f + Rnd() * 0.4f) * S / 64f;
                float shade = 0.7f + Rnd() * 0.5f;
                var col = C4.Lerp(baseCol, C4.Hex("8b9a3c"), Rnd() * 0.3f).Shade(shade);
                Leaf(t, ox, oy, x, y, ang, L, Wd, col);
            }
        }

        static void Leaf(Tex t, int ox, int oy, float x, float y, float ang, float L, float W, C4 col)
        {
            float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
            int r = (int)Math.Ceiling(Math.Max(L, W)) + 1;
            for (int j = -r; j <= r; j++)
                for (int i = -r; i <= r; i++)
                {
                    float lx = i * c + j * s, ly = -i * s + j * c; // leaf space: lx along the midrib
                    float u = lx / L;
                    if (u < -1 || u > 1) continue;
                    float half = W * (float)Math.Sqrt(Math.Max(0, 1 - u * u)) * (u > 0 ? 1 - u * 0.35f : 1); // pointed tip
                    float d = Math.Abs(ly) - half;
                    if (d > 1) continue;
                    float a = Math.Max(0, Math.Min(1, 1 - d));
                    // midrib and a soft light-to-dark gradient across the blade
                    float vein = Math.Abs(ly) < 0.6f ? 0.85f : 1;
                    float side = 0.9f + 0.2f * (ly / Math.Max(0.5f, half));
                    var px = col.Shade(vein * side);
                    px.A = a;
                    int X = ox + (int)(x + i), Y = oy + (int)(y + j);
                    if (X - ox < 1 || Y - oy < 1 || X - ox >= AtlasTile - 1 || Y - oy >= AtlasTile - 1) continue;
                    t.Blend(X, Y, px);
                }
        }

        static void NeedleSpray(Tex t, int ox, int oy, C4 baseCol)
        {
            // a flat spruce branch: a main twig along the tile with side shoots, all covered in short needles
            int S = AtlasTile;
            void Twig(float x0, float y0, float ang, float len, int depth)
            {
                float c = (float)Math.Cos(ang), s = (float)Math.Sin(ang);
                for (float d = 0; d < len; d += 1.2f)
                {
                    float x = x0 + c * d, y = y0 + s * d;
                    t.Blend(ox + (int)x, oy + (int)y, new C4(0.3f, 0.24f, 0.18f, 1));
                    // needles on both sides, angled forward
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float na = ang + side * (0.9f + Rnd() * 0.3f);
                        float nl = 5 + Rnd() * 4;
                        var col = baseCol.Shade(0.75f + Rnd() * 0.5f);
                        for (float q = 0; q < nl; q += 0.6f)
                        {
                            int nx = (int)(x + Math.Cos(na) * q), ny = (int)(y + Math.Sin(na) * q);
                            if (nx < 1 || ny < 1 || nx >= S - 1 || ny >= S - 1) continue;
                            t.Blend(ox + nx, oy + ny, new C4(col.R, col.G, col.B, 0.9f));
                        }
                    }
                    if (depth < 2 && Rnd() < 0.06f)
                        Twig(x, y, ang + (Rnd() < 0.5f ? -1 : 1) * (0.6f + Rnd() * 0.3f), len * 0.45f, depth + 1);
                }
            }
            Twig(4, S / 2f, 0, S - 16, 0);
        }

        static void Frond(Tex t, int ox, int oy, C4 baseCol)
        {
            // palm frond: a rib along the tile with long drooping leaflets
            int S = AtlasTile;
            for (float x = 4; x < S - 6; x += 0.6f)
            {
                float y = S / 2f;
                t.Blend(ox + (int)x, oy + (int)y, new C4(0.45f, 0.42f, 0.25f, 1));
                t.Blend(ox + (int)x, oy + (int)y + 1, new C4(0.45f, 0.42f, 0.25f, 1));
            }
            for (float x = 10; x < S - 12; x += 3.2f)
            {
                float f = x / S;
                float len = S * 0.45f * (float)Math.Sin(Math.PI * Math.Min(1, f * 1.05f)) + 4;
                for (int side = -1; side <= 1; side += 2)
                {
                    float ang = side * (1.1f + Rnd() * 0.15f) - 0.25f * side;
                    var col = baseCol.Shade(0.75f + Rnd() * 0.45f);
                    for (float q = 0; q < len; q += 0.6f)
                    {
                        float w = 1.6f * (1 - q / len) + 0.5f;
                        float px = x + (float)Math.Cos(ang) * q * 0.35f + q * 0.35f, py = S / 2f + (float)Math.Sin(ang) * q;
                        for (float k = -w; k <= w; k += 0.7f)
                        {
                            int X = (int)(px + k * 0.4f), Y = (int)(py);
                            if (X < 1 || Y < 1 || X >= S - 1 || Y >= S - 1) continue;
                            t.Blend(ox + X, oy + Y, new C4(col.R, col.G, col.B, 0.95f));
                        }
                    }
                }
            }
        }
    }
}
