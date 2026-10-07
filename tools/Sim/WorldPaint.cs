using System;
using IronFront.Core.Map;

namespace IronFront.Tools
{
    /// <summary>
    /// Paints the physical colour of the whole world's land at heightmap resolution (RGB bytes, row 0 = north):
    /// farmland and meadow, forest and taiga, jungle, steppe, desert sand and gravel, tundra, bare rock on steep
    /// slopes and snow and ice on high ranges and at the poles. Terrain types come per province and are blended
    /// across a few kilometres (with a warped edge) so province outlines never show; latitude and real elevation
    /// do the rest. Scenery only: the rules never read it.
    /// </summary>
    public static class WorldPaint
    {
        struct C { public float R, G, B; public C(float r, float g, float b) { R = r; G = g; B = b; } }
        static C Rgb(int r, int g, int b) => new C(r / 255f, g / 255f, b / 255f);
        static C Lerp(C a, C b, float t) => new C(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

        static readonly C Farm = Rgb(128, 140, 84), Meadow = Rgb(104, 134, 72), DryFarm = Rgb(160, 150, 104);
        static readonly C Forest = Rgb(52, 84, 46), Taiga = Rgb(46, 70, 50), Jungle = Rgb(38, 82, 38);
        static readonly C Hills = Rgb(120, 124, 82), DryHills = Rgb(150, 134, 96);
        static readonly C Rock = Rgb(118, 108, 96), Alpine = Rgb(132, 124, 104), Scree = Rgb(110, 104, 98);
        static readonly C Sand = Rgb(214, 186, 132), Gravel = Rgb(170, 150, 118), Steppe = Rgb(160, 154, 100), Savanna = Rgb(168, 150, 90);
        static readonly C Marsh = Rgb(80, 108, 78), Tundra = Rgb(136, 136, 112), Snow = Rgb(240, 242, 245), Ice = Rgb(226, 234, 242);

        static float Smooth(float e0, float e1, float x)
        {
            float t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0)));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Base colour for a terrain letter at a latitude (absolute value used for climate belts).</summary>
        static C Base(char t, double lat, double lon)
        {
            float a = (float)Math.Abs(lat);
            float tropic = Smooth(24, 14, a), boreal = Smooth(52, 60, a), dry = 0;
            // the great dry belts: Sahara–Arabia–Iran, Central Asia, the American southwest, Australia's interior
            if (a > 14 && a < 35 && lon > -20 && lon < 75) dry = Smooth(14, 20, a) * (1 - Smooth(30, 36, a));
            if (lat > 36 && lat < 50 && lon > 50 && lon < 110) dry = Math.Max(dry, 0.7f);
            if (lat > 25 && lat < 40 && lon > -120 && lon < -100) dry = Math.Max(dry, 0.7f);
            if (lat < -18 && lat > -32 && lon > 118 && lon < 145) dry = Math.Max(dry, 0.8f);
            switch (t)
            {
                case 'P': return Lerp(Lerp(Lerp(Farm, Meadow, tropic), DryFarm, dry * 0.8f), Lerp(Meadow, Taiga, 0.35f), boreal * 0.6f);
                case 'F': return Lerp(Lerp(Forest, Taiga, boreal), Jungle, tropic * 0.6f);
                case 'J': return Jungle;
                case 'H': return Lerp(Lerp(Hills, DryHills, dry), Lerp(Hills, Taiga, 0.5f), boreal * 0.5f);
                case 'M': return Lerp(Rock, Lerp(Rock, Forest, 0.35f), (1 - dry) * 0.6f);
                case 'D': return Lerp(Gravel, Sand, 0.55f + 0.3f * tropic);
                case 'S': return Marsh;
                case 'T': return Tundra;
            }
            return Wild(lat, lon);
        }

        /// <summary>Land outside any province.</summary>
        static C Wild(double lat, double lon)
        {
            float a = (float)Math.Abs(lat);
            var c = Lerp(Lerp(Savanna, Jungle, Smooth(16, 6, a)), Steppe, Smooth(18, 30, a));
            c = Lerp(c, Taiga, Smooth(48, 56, a));
            return Lerp(c, Tundra, Smooth(62, 70, a));
        }

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + s * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
            }
        }

        static float Value(float x, float y, int s)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(x0, y0, s), b = Hash(x0 + 1, y0, s), c = Hash(x0, y0 + 1, s), d = Hash(x0 + 1, y0 + 1, s);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        static float Fbm(float x, float y, int s)
        {
            float v = 0, amp = 0.5f;
            for (int i = 0; i < 4; i++) { v += amp * Value(x, y, s + i * 17); x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
            return v;
        }

        /// <summary>RGB bytes at heightmap resolution; `terrainOf` gives a province's terrain letter.</summary>
        public static byte[] Paint(MapData map, Func<int, char> terrainOf)
        {
            int HW = map.HeightW, HH = map.HeightH, W = map.Width, H = map.Height;
            int sc = W / HW;
            // 1. base colours on a coarse grid, blurred: soft transitions between provinces
            int q = 4, QW = (HW + q - 1) / q, QH = (HH + q - 1) / q;
            var qc = new C[QW * QH];
            var has = new bool[QW * QH];
            for (int y = 0; y < QH; y++)
                for (int x = 0; x < QW; x++)
                {
                    float r = 0, g = 0, b = 0; int n = 0;
                    for (int dy = 0; dy < q; dy++)
                        for (int dx = 0; dx < q; dx++)
                        {
                            int px = Math.Min(W - 1, (x * q + dx) * sc), py = Math.Min(H - 1, (y * q + dy) * sc);
                            int i = py * W + px;
                            if (map.Land[i] == 0) continue;
                            int id = map.Ids[i];
                            Projection.Unproject(px, py, out double lon, out double lat);
                            var c = Base(id > 0 ? terrainOf(id) : '?', lat, lon);
                            r += c.R; g += c.G; b += c.B; n++;
                        }
                    int o = y * QW + x;
                    if (n > 0) { qc[o] = new C(r / n, g / n, b / n); has[o] = true; }
                }
            // spread land colours into the sea so the coast never bleeds sea-grey
            for (int pass = 0; pass < 6; pass++)
            {
                var next = (C[])qc.Clone(); var nh = (bool[])has.Clone();
                for (int y = 0; y < QH; y++)
                    for (int x = 0; x < QW; x++)
                    {
                        if (has[y * QW + x]) continue;
                        float r = 0, g = 0, b = 0; int n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = Projection.Wraps ? (x + dx + QW) % QW : Math.Max(0, Math.Min(QW - 1, x + dx)), yy = y + dy;
                                if (yy < 0 || yy >= QH || !has[yy * QW + xx]) continue;
                                var c = qc[yy * QW + xx]; r += c.R; g += c.G; b += c.B; n++;
                            }
                        if (n > 0) { next[y * QW + x] = new C(r / n, g / n, b / n); nh[y * QW + x] = true; }
                    }
                qc = next; has = nh;
            }
            for (int i = 0; i < qc.Length; i++) if (!has[i]) qc[i] = Steppe;
            for (int k = 0; k < 4; k++) qc = Blur(qc, QW, QH);

            // 2. per texel: the blended base, then height, slope, snow and noise
            var outp = new byte[HW * HH * 3];
            float cellM = 2 * (float)(40075000.0 * (Projection.LonEast - Projection.LonWest) / 360 / Projection.W); // metres per heightmap texel at the equator
            for (int y = 0; y < HH; y++)
            {
                int py = Math.Min(H - 1, y * sc);
                Projection.Unproject(0, py, out _, out double lat);
                float a = (float)Math.Abs(lat);
                float cosLat = (float)Math.Cos(lat * Math.PI / 180);
                // snowline: ~5,200 m in the tropics, falling to sea level near 70°
                float snowLine = a < 25 ? 5200 : 5200 - (a - 25) * 92; // ~1,100 m at 70°, sea level near 80°
                for (int x = 0; x < HW; x++)
                {
                    int px = x * sc;
                    float h = map.Heights[y * HW + x];
                    float wx = (Fbm(px / 150f, py / 150f, 41) - 0.5f) * 7f, wy = (Fbm(px / 150f, py / 150f, 57) - 0.5f) * 7f;
                    float fx = (x + 0.5f) / q - 0.5f + wx, fy = (y + 0.5f) / q - 0.5f + wy;
                    int x0 = (int)Math.Floor(fx), y0 = Math.Max(0, Math.Min(QH - 1, (int)Math.Floor(fy)));
                    int x1 = x0 + 1, y1 = Math.Min(QH - 1, y0 + 1);
                    float tx = fx - x0, ty = Math.Max(0, Math.Min(1, fy - y0));
                    x0 = ((x0 % QW) + QW) % QW; x1 = ((x1 % QW) + QW) % QW;
                    var c = Lerp(Lerp(qc[y0 * QW + x0], qc[y0 * QW + x1], tx), Lerp(qc[y1 * QW + x0], qc[y1 * QW + x1], tx), ty);

                    float hl = map.Heights[y * HW + (Projection.Wraps ? (x + HW - 1) % HW : Math.Max(0, x - 1))], hr = map.Heights[y * HW + (Projection.Wraps ? (x + 1) % HW : Math.Min(HW - 1, x + 1))];
                    float hu = map.Heights[Math.Max(0, y - 1) * HW + x], hd = map.Heights[Math.Min(HH - 1, y + 1) * HW + x];
                    float cell = cellM * Math.Max(0.2f, cosLat);
                    float slope = (float)Math.Sqrt((hr - hl) * (hr - hl) + (hd - hu) * (hd - hu)) / (2 * cell);

                    c = Lerp(c, Alpine, Smooth(1800, 3400, h) * 0.5f);
                    c = Lerp(c, Scree, Smooth(3600, 4800, h) * 0.5f);
                    c = Lerp(c, Rock, Smooth(0.025f, 0.09f, slope) * 0.7f);
                    float n1 = Fbm(px / 60f, py / 60f, 3), n2 = Value(px / 9f, py / 9f, 9), n3 = Value(px / 3f, py / 3f, 21);
                    float k = 0.87f + 0.2f * n1 + 0.07f * n2 + 0.04f * n3;
                    c = new C(c.R * k, c.G * k, c.B * (k * 0.97f + 0.03f));
                    float snow = Smooth(snowLine - 500, snowLine + 350, h + (n2 - 0.5f) * 500) * (1 - Smooth(0.1f, 0.3f, slope) * 0.5f);
                    // the ice sheets of Greenland and the high Arctic
                    if (a > 60 && h > 1200) snow = Math.Max(snow, Smooth(1200, 1800, h));
                    c = Lerp(c, a > 60 ? Ice : Snow, snow);

                    int o = (y * HW + x) * 3;
                    outp[o] = B(c.R); outp[o + 1] = B(c.G); outp[o + 2] = B(c.B);
                }
            }
            return outp;
        }

        static C[] Blur(C[] src, int w, int h)
        {
            var o = new C[src.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = (x + dx + w) % w, yy = Math.Max(0, Math.Min(h - 1, y + dy));
                            float wt = dx == 0 && dy == 0 ? 2 : 1;
                            var c = src[yy * w + xx];
                            r += c.R * wt; g += c.G * wt; b += c.B * wt; n += wt;
                        }
                    o[y * w + x] = new C(r / n, g / n, b / n);
                }
            return o;
        }

        static byte B(float v) => (byte)Math.Max(0, Math.Min(255, v * 255 + 0.5f));
    }
}
