using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    public enum TreeKind { Spruce, Pine, Oak, Birch, Poplar, Palm, Acacia, Rainforest, Shrub, Larch }

    /// <summary>A tree in two parts: opaque wood (vertex-coloured) and alpha-tested foliage cards using <see cref="Textures.FoliageAtlas"/>.</summary>
    public sealed class TreeMesh
    {
        public readonly MeshData Wood = new MeshData();
        public readonly MeshData Leaves = new MeshData();
        public int TriangleCount => Wood.TriangleCount + Leaves.TriangleCount;
    }

    /// <summary>
    /// Procedural trees at real scale (metres). Wood is geometry; crowns are clouds of textured leaf cards whose
    /// normals point away from the crown centre (soft, volumetric shading), with a dark core that stops the crown
    /// looking transparent from a distance.
    /// </summary>
    public static class Trees
    {
        static V3 P(float x, float y, float z) => new V3(x, y, z);

        sealed class R
        {
            int _s;
            public R(int seed) { _s = seed * 7919 + 17; }
            public float F() { _s = unchecked(_s * 1103515245 + 12345); return ((_s >> 8) & 0xffff) / 65535f; }
            public float F(float a, float b) => a + (b - a) * F();
        }

        const int Broad = 0, Small = 1, Needle = 2, FrondTile = 3;

        public static TreeMesh Make(TreeKind kind, int seed)
        {
            var t = new TreeMesh();
            var r = new R(seed);
            switch (kind)
            {
                case TreeKind.Spruce: Conifer(t, r, 20 + r.F() * 10, 0.12f, C4.Hex("3a5a32"), false); break;
                case TreeKind.Larch: Conifer(t, r, 18 + r.F() * 8, 0.2f, C4.Hex("7a8a44"), true); break;
                case TreeKind.Pine: Pine(t, r); break;
                case TreeKind.Oak: Broadleaf(t, r, 17 + r.F() * 6, 0.66f, 0.6f, C4.Hex("5a7a3a"), C4.Hex("4a3b2c"), 26, Broad); break;
                case TreeKind.Birch: Broadleaf(t, r, 15 + r.F() * 5, 0.55f, 0.28f, C4.Hex("7a9a46"), C4.Hex("d8d4c8"), 16, Small, birch: true); break;
                case TreeKind.Poplar: Poplar(t, r); break;
                case TreeKind.Palm: Palm(t, r); break;
                case TreeKind.Acacia: Acacia(t, r); break;
                case TreeKind.Rainforest: Broadleaf(t, r, 34 + r.F() * 10, 0.42f, 0.42f, C4.Hex("4a6a32"), C4.Hex("7a6a54"), 30, Broad, tall: true); break;
                case TreeKind.Shrub: Shrub(t, r); break;
            }
            return t;
        }

        // ------------------------------------------------------------------ primitives

        static void Trunk(MeshData m, V3 a, V3 b, float r0, float r1, C4 bark, int seg = 7)
        {
            int start = m.VertexCount;
            Shapes.Limb(m, Xf.Identity, a, b, r0, r1, seg, bark);
            Shapes.Displace(m, start, r0 * 0.12f, 3f / Math.Max(0.05f, r0), (int)(a.X * 100 + b.Z * 7));
        }

        /// <summary>Shade by position in the crown: darker deep inside and underneath, brighter on top.</summary>
        static C4 CrownShade(C4 col, V3 p, V3 centre, V3 radii, float noise)
        {
            var d = p - centre;
            float nx = d.X / radii.X, ny = d.Y / radii.Y, nz = d.Z / radii.Z;
            float outward = Math.Min(1, (float)Math.Sqrt(nx * nx + ny * ny + nz * nz));
            float up = Math.Max(0, Math.Min(1, 0.5f + ny * 0.5f));
            float s = 0.45f + 0.35f * outward + 0.28f * up + 0.15f * (noise - 0.5f);
            return C4.Lerp(col, C4.Hex("9aa845"), 0.15f * up * noise).Shade(s);
        }

        static V3 CrownNormal(V3 p, V3 centre, V3 radii, V3 cardN)
        {
            var d = p - centre;
            var n = new V3(d.X / (radii.X * radii.X), d.Y / (radii.Y * radii.Y), d.Z / (radii.Z * radii.Z)).Normalized;
            return (n * 0.8f + cardN * 0.2f + V3.Up * 0.15f).Normalized;
        }

        /// <summary>A flat quad centred at c spanning axes u (width) and v (height), mapped to an atlas tile.</summary>
        static void Card(MeshData m, V3 c, V3 u, V3 v, int tile, C4 col, V3 centre, V3 radii, float noise)
        {
            var (u0, v0, u1, v1) = Textures.Tile(tile);
            var cn = V3.Cross(u, v).Normalized;
            V3[] pts = { c - u - v, c + u - v, c + u + v, c - u + v };
            (float, float)[] uvs = { (u0, v0), (u1, v0), (u1, v1), (u0, v1) };
            int b = m.VertexCount;
            for (int i = 0; i < 4; i++)
                m.Add(pts[i], CrownNormal(pts[i], centre, radii, cn), CrownShade(col, pts[i], centre, radii, noise), uvs[i].Item1, uvs[i].Item2);
            m.Triangle(b, b + 3, b + 2);
            m.Triangle(b, b + 2, b + 1);
        }

        /// <summary>A branch card from `root` outwards along `dir` (length len, half-width w), drooping at the tip; the texture's twig runs along it.</summary>
        static void Spray(MeshData m, V3 root, V3 dir, float len, float w, float droop, int tile, C4 col, V3 centre, V3 radii, float noise)
        {
            var (u0, v0, u1, v1) = Textures.Tile(tile);
            dir = dir.Normalized;
            var side = V3.Cross(V3.Up, dir);
            if (side.Length < 1e-3f) side = V3.Right;
            side = side.Normalized * w;
            var mid = root + dir * (len * 0.5f) + P(0, -droop * 0.25f, 0);
            var tip = root + dir * len + P(0, -droop, 0);
            V3[] rows = { root, mid, tip };
            float[] us = { u0, (u0 + u1) / 2, u1 };
            int b = m.VertexCount;
            var cn = V3.Cross(dir, side).Normalized;
            if (cn.Y < 0) cn = -cn;
            for (int i = 0; i < 3; i++)
            {
                var sw = side * (i == 0 ? 0.35f : 1f);
                foreach (var (p, vv) in new[] { (rows[i] - sw, v0), (rows[i] + sw, v1) })
                    m.Add(p, CrownNormal(p, centre, radii, cn), CrownShade(col, p, centre, radii, noise), us[i], vv);
            }
            for (int i = 0; i < 2; i++)
            {
                int a = b + i * 2, c = a + 2;
                m.Triangle(a, c, c + 1);
                m.Triangle(a, c + 1, a + 1);
            }
        }

        static void Core(MeshData m, V3 centre, V3 radii, C4 col, int seed)
        {
            int start = m.VertexCount;
            Shapes.Ellipsoid(m, Xf.At(centre), radii.X, radii.Y, radii.Z, 8, 6, col.Shade(0.42f));
            Shapes.Displace(m, start, Math.Min(radii.X, radii.Y) * 0.2f, 1.2f / Math.Max(0.5f, radii.X), seed);
        }

        // ------------------------------------------------------------------ species

        static void Conifer(TreeMesh t, R r, float height, float clearTrunk, C4 needles, bool larch)
        {
            var bark = C4.Hex(larch ? "6a4a36" : "4a3a2c");
            float trunkR = height * 0.018f;
            Trunk(t.Wood, P(0, 0, 0), P(0, height, 0), trunkR, trunkR * 0.15f, bark);
            float baseY = height * clearTrunk, span = height - baseY;
            float maxR = height * (larch ? 0.2f : 0.19f);
            var centre = P(0, baseY + span * 0.35f, 0);
            var radii = new V3(maxR, span * 0.6f, maxR);
            // dark inner cone so the crown is dense from afar
            Shapes.Lathe(t.Wood, Xf.At(0, baseY + span * 0.05f, 0), new List<(float, float)> { (maxR * 0.55f, 0), (maxR * 0.35f, span * 0.45f), (0.05f, span * 0.95f) }, 8, needles.Shade(0.35f));
            int levels = larch ? 11 : 16;
            for (int i = 0; i < levels; i++)
            {
                float f = i / (float)levels;
                float y = baseY + span * f * 0.94f;
                float rad = maxR * (1 - f) * (0.85f + r.F() * 0.3f) + 0.4f;
                int branches = larch ? 5 : 7;
                for (int k = 0; k < branches; k++)
                {
                    float a = k / (float)branches * 6.283f + r.F() * 0.8f + i * 0.9f;
                    var dir = P((float)Math.Cos(a), larch ? 0.05f : -0.08f, (float)Math.Sin(a));
                    Spray(t.Leaves, P(0, y, 0), dir, rad * 1.05f, rad * 0.32f + 0.25f, rad * (larch ? 0.12f : 0.32f), Needle, needles, centre, radii, r.F());
                }
            }
            // leader at the top
            Spray(t.Leaves, P(0, height * 0.9f, 0), P(0.05f, 1, 0), height * 0.1f, 0.35f, 0, Needle, needles, centre, radii, 0.8f);
        }

        static void Pine(TreeMesh t, R r)
        {
            // Scots pine: tall bare trunk (orange-brown above), irregular flat-topped crown of needle clumps
            float h = 20 + r.F() * 8;
            var lean = P(r.F(-1, 1), 0, r.F(-1, 1)) * 0.6f;
            Trunk(t.Wood, P(0, 0, 0), P(0, h * 0.55f, 0) + lean * 0.5f, 0.3f, 0.2f, C4.Hex("5a4332"));
            Trunk(t.Wood, P(0, h * 0.55f, 0) + lean * 0.5f, P(0, h * 0.97f, 0) + lean, 0.2f, 0.05f, C4.Hex("9a6440"));
            var centre = P(0, h * 0.83f, 0) + lean;
            var radii = new V3(h * 0.2f, h * 0.1f, h * 0.2f);
            Core(t.Wood, centre, radii * 0.6f, C4.Hex("3a5230"), 3);
            for (int i = 0; i < 10; i++)
            {
                float a = r.F() * 6.283f, d = r.F(0.2f, 1) * radii.X;
                var at = centre + P((float)Math.Cos(a) * d, r.F(-0.5f, 0.6f) * radii.Y, (float)Math.Sin(a) * d);
                var from = centre - P(0, radii.Y * 1.3f, 0) + (at - centre) * 0.15f;
                Trunk(t.Wood, from, at, 0.09f, 0.035f, C4.Hex("8a5a3a"), 5);
                for (int k = 0; k < 6; k++)
                {
                    float b = r.F() * 6.283f;
                    Spray(t.Leaves, at, P((float)Math.Cos(b), r.F(-0.2f, 0.5f), (float)Math.Sin(b)), r.F(1.4f, 2.2f), 0.7f, 0.2f, Needle, C4.Hex("4a6a3a"), centre, radii, r.F());
                }
            }
        }

        static void Broadleaf(TreeMesh t, R r, float height, float crownFrac, float widthFrac, C4 leaf, C4 bark, int tips, int tile, bool birch = false, bool tall = false)
        {
            float trunkTop = height * (1 - crownFrac);
            float trunkR = birch ? 0.15f : tall ? 0.65f : height * 0.03f;
            var lean = P(r.F(-1, 1), 0, r.F(-1, 1)) * (birch ? 0.8f : 0.4f);
            Trunk(t.Wood, P(0, 0, 0), P(0, trunkTop, 0) + lean, trunkR, trunkR * 0.7f, bark, birch ? 6 : 9);
            if (tall)
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.26f + r.F() * 0.5f;
                    Shapes.Limb(t.Wood, Xf.Identity, P((float)Math.Cos(a) * 1.6f, 0.1f, (float)Math.Sin(a) * 1.6f), P(0, 4.0f, 0), 0.22f, 0.4f, 5, bark);
                }
            var fork = P(0, trunkTop, 0) + lean;
            var centre = P(0, trunkTop + height * crownFrac * 0.52f, 0) + lean;
            var radii = new V3(height * widthFrac * 0.5f, height * crownFrac * 0.5f, height * widthFrac * 0.5f);
            Core(t.Wood, centre, radii * 0.72f, leaf, 5);
            // scaffold limbs and twig clusters on the outer shell of the crown
            for (int i = 0; i < tips; i++)
            {
                // sample the upper and outer part of an ellipsoid shell
                var d = P(r.F(-1, 1), r.F(-0.55f, 1), r.F(-1, 1));
                if (d.Length < 0.2f) d = P(0.5f, 0.5f, 0);
                d = d.Normalized * r.F(0.62f, 1.0f);
                var tip = centre + P(d.X * radii.X, d.Y * radii.Y, d.Z * radii.Z);
                if (i < 9)
                {
                    var mid = V3.Lerp(fork, tip, 0.5f) + P(0, height * 0.04f, 0);
                    Trunk(t.Wood, fork, mid, trunkR * 0.5f, trunkR * 0.28f, bark, 5);
                    Trunk(t.Wood, mid, tip, trunkR * 0.28f, trunkR * 0.08f, bark, 5);
                }
                float size = Math.Max(radii.X, radii.Y) * (birch ? 0.30f : 0.36f) * r.F(0.8f, 1.15f);
                int cards = 3;
                for (int k = 0; k < cards; k++)
                {
                    // cards roughly facing outwards, randomly rolled
                    var outN = (tip - centre).Normalized;
                    var rnd = P(r.F(-1, 1), r.F(-1, 1), r.F(-1, 1));
                    var u = V3.Cross(outN, rnd).Normalized;
                    var v = V3.Cross(outN, u).Normalized;
                    if (birch) v = (v * 0.4f - V3.Up * 0.8f).Normalized; // weeping twigs
                    Card(t.Leaves, tip + outN * (size * 0.15f * k), u * size, v * size, tile, leaf, centre, radii, r.F());
                }
            }
            if (birch)
                for (int i = 0; i < 7; i++)
                {
                    float y = r.F(0.5f, trunkTop);
                    Shapes.Box(t.Wood, Xf.Identity, P(0, y, 0) + lean * (y / trunkTop), P(trunkR * 2.1f, 0.07f, trunkR * 1.4f), C4.Hex("2a2622"), 0, r.F() * 180, 0);
                }
        }

        static void Poplar(TreeMesh t, R r)
        {
            // Lombardy poplar, the tree lining the roads of France and Flanders: a tall narrow column
            float h = 24 + r.F() * 8;
            var leaf = C4.Hex("5f7f3a");
            Trunk(t.Wood, P(0, 0, 0), P(0, h * 0.95f, 0), 0.32f, 0.05f, C4.Hex("5c5448"));
            var centre = P(0, h * 0.55f, 0);
            var radii = new V3(h * 0.1f, h * 0.45f, h * 0.1f);
            Core(t.Wood, centre, radii * 0.8f, leaf, 9);
            for (int i = 0; i < 34; i++)
            {
                float f = r.F();
                float y = h * (0.12f + 0.84f * f);
                float rad = radii.X * (float)Math.Sin(Math.PI * (0.1f + 0.9f * f)) + 0.4f;
                float a = r.F() * 6.283f;
                var at = P((float)Math.Cos(a) * rad * 0.8f, y, (float)Math.Sin(a) * rad * 0.8f);
                var outN = P((float)Math.Cos(a), 0.3f, (float)Math.Sin(a)).Normalized;
                var u = V3.Cross(outN, V3.Up).Normalized;
                Card(t.Leaves, at, u * rad * 0.9f, V3.Up * rad * 1.4f, Broad, leaf, centre, radii, r.F());
            }
        }

        static void Palm(TreeMesh t, R r)
        {
            float h = 12 + r.F() * 8;
            var bark = C4.Hex("7a6a52");
            var dir = P(r.F(-1, 1), 0, r.F(-1, 1)).Normalized;
            V3 prev = P(0, 0, 0);
            int segs = 8;
            for (int i = 1; i <= segs; i++)
            {
                float f = i / (float)segs;
                var p = P(0, h * f, 0) + dir * (h * 0.18f * f * f);
                Shapes.Limb(t.Wood, Xf.Identity, prev, p, 0.25f - 0.08f * f, 0.23f - 0.08f * f, 7, bark.Shade(i % 2 == 0 ? 1 : 0.86f));
                prev = p;
            }
            var crown = prev;
            Shapes.Ellipsoid(t.Wood, Xf.At(crown), 0.4f, 0.45f, 0.4f, 7, 5, C4.Hex("5a5238"));
            var radii = new V3(4, 2, 4);
            int fronds = 13;
            for (int i = 0; i < fronds; i++)
            {
                float a = i / (float)fronds * 6.283f + r.F() * 0.3f;
                var outDir = P((float)Math.Cos(a), r.F(0.1f, 0.8f), (float)Math.Sin(a));
                Spray(t.Leaves, crown, outDir, r.F(4.2f, 5.6f), 1.2f, r.F(1.5f, 2.6f), FrondTile, C4.Hex("5c7a34"), crown, radii, r.F());
            }
        }

        static void Acacia(TreeMesh t, R r)
        {
            // umbrella thorn of the savanna: forked trunk, a wide flat canopy
            float h = 7 + r.F() * 4;
            var bark = C4.Hex("4e4034");
            var fork = P(r.F(-0.5f, 0.5f), h * 0.45f, r.F(-0.5f, 0.5f));
            Trunk(t.Wood, P(0, 0, 0), fork, 0.25f, 0.16f, bark);
            var centre = P(0, h * 0.86f, 0);
            float cw = h * 0.8f;
            var radii = new V3(cw, h * 0.12f, cw);
            Core(t.Wood, centre, new V3(cw * 0.7f, h * 0.07f, cw * 0.7f), C4.Hex("5b6a30"), 11);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * 6.283f + r.F() * 0.4f, d = r.F(0.3f, 0.8f) * cw;
                var tip = centre + P((float)Math.Cos(a) * d, r.F(-0.1f, 0.1f) * h, (float)Math.Sin(a) * d);
                Trunk(t.Wood, fork, tip - P(0, 0.4f, 0), 0.1f, 0.04f, bark, 5);
            }
            for (int i = 0; i < 26; i++)
            {
                float a = r.F() * 6.283f, d = (float)Math.Sqrt(r.F()) * cw;
                var at = centre + P((float)Math.Cos(a) * d, r.F(-0.5f, 0.6f) * radii.Y, (float)Math.Sin(a) * d);
                var u = P((float)Math.Cos(a + 1.3f), 0, (float)Math.Sin(a + 1.3f));
                var v = V3.Cross(V3.Up, u).Normalized * 0.95f + V3.Up * r.F(-0.25f, 0.25f);
                Card(t.Leaves, at, u * cw * 0.3f, v * cw * 0.3f, Small, C4.Hex("7a8a40"), centre, radii, r.F());
            }
        }

        static void Shrub(TreeMesh t, R r)
        {
            var centre = P(0, 0.9f, 0);
            var radii = new V3(1.4f, 0.9f, 1.4f);
            Core(t.Wood, centre, radii * 0.75f, C4.Hex("5a6a36"), 13);
            for (int i = 0; i < 12; i++)
            {
                var d = P(r.F(-1, 1), r.F(-0.3f, 1), r.F(-1, 1)).Normalized;
                var at = centre + P(d.X * radii.X, d.Y * radii.Y, d.Z * radii.Z) * 0.8f;
                var u = V3.Cross(d, P(r.F(-1, 1), 1, r.F(-1, 1))).Normalized;
                var v = V3.Cross(d, u).Normalized;
                Card(t.Leaves, at, u * 0.8f, v * 0.8f, Broad, C4.Hex("5a6a36"), centre, radii, r.F());
            }
        }
    }
}
