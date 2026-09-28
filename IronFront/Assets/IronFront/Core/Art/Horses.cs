using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    /// <summary>A cavalry horse (≈1.6 m at the withers, facing +Z) with saddle and tack, and its rider.</summary>
    public static class Horses
    {
        static readonly C4[] Coats = { C4.Hex("6b3f22"), C4.Hex("7a4526"), C4.Hex("2a211c"), C4.Hex("8e8780"), C4.Hex("5a3a24") };

        static V3 P(float x, float y, float z) => new V3(x, y, z);

        public static MeshData Horse(int seed, float stride = 0.5f)
        {
            var m = new MeshData();
            Build(m, Xf.Identity, seed, stride);
            m.BakeGroundOcclusion(1.6f, 0.3f);
            return m;
        }

        public static void Build(MeshData m, Xf root, int seed, float stride)
        {
            var coat = Coats[Math.Abs(seed) % Coats.Length];
            var points = coat.Shade(0.55f); // darker lower legs, mane and tail
            var hoof = C4.Hex("2a2622");
            var leather = C4.Hex("3d2717");
            var blanket = C4.Hex("3b4050");
            int seg = 12;

            // body: barrel, chest and hindquarters
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.24f, 0.02f)), 0.27f, 0.31f, 0.70f, seg + 4, 9, coat);
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.26f, 0.50f)), 0.25f, 0.32f, 0.30f, seg, 7, coat);
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.30f, -0.52f)), 0.29f, 0.33f, 0.36f, seg, 7, coat);
            // withers and croup
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.45f, 0.40f)), 0.14f, 0.14f, 0.25f, 10, 6, coat);
            // neck: thick at the shoulders, arched, thinning to the poll
            Shapes.Limb(m, root, P(0, 1.38f, 0.60f), P(0, 1.78f, 0.92f), 0.21f, 0.12f, seg, coat, 0.7f);
            Shapes.Limb(m, root, P(0, 1.78f, 0.92f), P(0, 1.90f, 1.02f), 0.12f, 0.10f, seg, coat, 0.75f);
            // head: forehead to muzzle, angled down
            Shapes.Limb(m, root, P(0, 1.90f, 1.05f), P(0, 1.60f, 1.32f), 0.095f, 0.065f, seg, coat, 0.72f);
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.60f, 1.33f)), 0.062f, 0.07f, 0.075f, 8, 5, coat.Shade(0.8f));
            for (int i = -1; i <= 1; i += 2)
            {
                Shapes.Cylinder(m, root.Then(Xf.At(0.05f * i, 1.97f, 1.00f).Rotated(-15, 0, 18 * -i)), 0.025f, 0.004f, 0.13f, 6, coat);
                Shapes.Ellipsoid(m, root.Then(Xf.At(0.075f * i, 1.84f, 1.14f)), 0.015f, 0.018f, 0.02f, 6, 4, C4.Hex("15110e"));
            }
            // mane along the crest and forelock
            for (int i = 0; i < 7; i++)
            {
                var at = V3.Lerp(P(0, 1.60f, 0.62f), P(0, 1.96f, 1.00f), i / 6f);
                Shapes.Box(m, root, at + P(0, 0.06f, -0.02f), P(0.05f, 0.12f, 0.09f), points, -35 + i * 4);
            }
            // tail
            Shapes.Limb(m, root, P(0, 1.45f, -0.86f), P(0, 1.10f, -1.02f), 0.06f, 0.07f, 8, points);
            Shapes.Limb(m, root, P(0, 1.10f, -1.02f), P(0, 0.62f, -1.02f), 0.07f, 0.035f, 8, points);

            // legs: stride swings one diagonal pair forward (a walk)
            float s = stride * 0.18f;
            Leg(m, root, P(0.14f, 1.12f, 0.52f), s, true, coat, points, hoof);
            Leg(m, root, P(-0.14f, 1.12f, 0.52f), -s, true, coat, points, hoof);
            Leg(m, root, P(0.16f, 1.10f, -0.55f), -s, false, coat, points, hoof);
            Leg(m, root, P(-0.16f, 1.10f, -0.55f), s, false, coat, points, hoof);

            // tack: saddle blanket, saddle, girth, bridle and reins
            Shapes.Box(m, root, P(0, 1.52f, 0.05f), P(0.60f, 0.03f, 0.62f), blanket);
            Shapes.Ellipsoid(m, root.Then(Xf.At(0, 1.56f, 0.06f)), 0.20f, 0.07f, 0.28f, 12, 6, leather);
            Shapes.Box(m, root, P(0, 1.60f, 0.30f), P(0.12f, 0.12f, 0.08f), leather);      // pommel
            Shapes.Box(m, root, P(0, 1.60f, -0.20f), P(0.26f, 0.08f, 0.06f), leather);     // cantle
            Shapes.Lathe(m, root.Then(Xf.At(0, 1.24f, 0.18f).Rotated(90, 0, 0)), new List<(float, float)> { (0.33f, 0), (0.33f, 0.07f) }, 16, leather, true, 0.87f, 1.0f);
            // saddle bags and rolled greatcoat
            for (int i = -1; i <= 1; i += 2) Shapes.Box(m, root, P(0.26f * i, 1.42f, -0.32f), P(0.08f, 0.22f, 0.24f), leather.Shade(1.1f));
            Shapes.Cylinder(m, root.Then(Xf.At(-0.22f, 1.60f, -0.30f).Rotated(0, 0, -90)), 0.06f, 0.06f, 0.44f, 8, C4.Hex("4d4a3a"));
            // bridle
            Shapes.Lathe(m, root.Then(Xf.At(0, 1.68f, 1.23f).Rotated(40, 0, 0)), new List<(float, float)> { (0.075f, 0), (0.075f, 0.02f) }, 10, leather, true, 0.75f, 1f);
            Shapes.Lathe(m, root.Then(Xf.At(0, 1.86f, 1.05f).Rotated(-40, 0, 0)), new List<(float, float)> { (0.1f, 0), (0.1f, 0.02f) }, 10, leather, true, 0.75f, 1f);
            for (int i = -1; i <= 1; i += 2)
                Shapes.Limb(m, root, P(0.06f * i, 1.62f, 1.25f), P(0.10f * i, 1.62f, 0.52f), 0.008f, 0.008f, 4, leather);
        }

        static void Leg(MeshData m, Xf root, V3 top, float swing, bool front, C4 coat, C4 points, C4 hoof)
        {
            int seg = 10;
            // front legs: forearm → knee → cannon → fetlock → hoof; hind legs: gaskin → hock (bends backwards)
            V3 joint1 = front ? top + new V3(0, -0.52f, 0.03f + swing * 0.6f) : top + new V3(0, -0.45f, -0.18f + swing * 0.6f);
            V3 fetlock = new V3(top.X, 0.17f, (front ? top.Z + 0.06f : top.Z - 0.02f) + swing);
            V3 hoofAt = fetlock + new V3(0, -0.12f, 0.07f);
            Shapes.Limb(m, root, top + new V3(0, 0.15f, 0), joint1, front ? 0.10f : 0.12f, 0.055f, seg, coat, 0.8f);
            Shapes.Limb(m, root, joint1, fetlock, 0.048f, 0.04f, seg, points, 0.85f);
            Shapes.Limb(m, root, fetlock, hoofAt, 0.042f, 0.045f, seg, points);
            Shapes.Cylinder(m, root.Then(Xf.At(hoofAt + new V3(0, -0.05f, 0.01f))), 0.058f, 0.05f, 0.07f, 10, hoof);
        }

        /// <summary>Horse and rider (cavalryman with carbine slung and sabre).</summary>
        public static MeshData Cavalryman(Uniform u, int seed, float stride = 0.5f)
        {
            var m = new MeshData();
            Build(m, Xf.Identity, seed, stride);
            // rider: the seated pose has the pelvis at 0.93 m; the saddle seat is at ~1.62 m
            var rider = Xf.At(0, 0.70f, 0.02f);
            Figures.Build(m, rider, Figures.Posed(Stance.Ride), u, seed, true, false);
            // sabre in its scabbard on the left side
            Shapes.Box(m, Xf.Identity, new V3(-0.30f, 1.35f, -0.05f), new V3(0.02f, 0.05f, 0.85f), C4.Hex("3a3a3c"), 18, 0, 0);
            m.BakeGroundOcclusion(2.4f, 0.25f);
            return m;
        }
    }
}
