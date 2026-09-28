using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    /// <summary>Small arms and headgear, modelled to real dimensions (metres).</summary>
    public static class Weapons
    {
        public static readonly C4 Walnut = C4.Hex("5a3a22"), Beech = C4.Hex("7a5634"), Steel = C4.Hex("2b2d30"), Brass = C4.Hex("9a7a3a"), Blade = C4.Hex("8a8e94");

        /// <summary>
        /// A bolt-action rifle lying along +Z (muzzle forward), butt at the origin, bore axis at y = 0.
        /// Lengths: Gewehr 98 1.25 m, SMLE 1.13 m, Lebel 1.30 m, Mosin 1.30 m, Arisaka 1.28 m, Springfield 1.10 m.
        /// </summary>
        public static void Rifle(MeshData m, Xf xf, Longarm type, bool bayonet)
        {
            float len = type switch
            {
                Longarm.LeeEnfield => 1.13f, Longarm.Springfield => 1.10f, Longarm.Lebel => 1.30f, Longarm.Mosin => 1.30f,
                Longarm.Arisaka => 1.28f, Longarm.Carcano => 1.29f, Longarm.Mannlicher => 1.27f, _ => 1.25f,
            };
            var wood = type == Longarm.Mosin || type == Longarm.Lebel ? Beech : Walnut;
            // stock: butt, wrist, fore-end — profile in the (z, y) plane, extruded 4 cm across
            float fore = len * (type == Longarm.LeeEnfield ? 0.93f : 0.82f); // how far the wood runs toward the muzzle
            var stock = new List<(float x, float y)>
            {
                (0.00f, -0.035f), (0.00f, -0.135f), (0.03f, -0.14f), (0.30f, -0.055f), (0.36f, -0.05f),
                (0.40f, -0.035f), (fore, -0.022f), (fore, 0.012f), (0.42f, 0.014f), (0.30f, 0.004f), (0.25f, -0.006f), (0.06f, -0.01f), (0.00f, -0.01f),
            };
            // extrusion is in XY; rotate so the profile's x runs along +Z
            Shapes.Extrude(m, xf.Rotated(0, -90, 0), stock, 0.042f, wood);
            // barrel and muzzle
            Shapes.Cylinder(m, xf.Then(Xf.At(0, 0.006f, 0.30f).Rotated(90, 0, 0)), 0.011f, 0.008f, len - 0.30f, 8, Steel);
            // receiver and bolt
            Shapes.Box(m, xf, new V3(0, 0.016f, 0.43f), new V3(0.03f, 0.03f, 0.16f), Steel);
            Shapes.Cylinder(m, xf.Then(Xf.At(0.015f, 0.022f, 0.39f).Rotated(0, 0, -90)), 0.004f, 0.004f, 0.05f, 6, Steel);
            Shapes.Ellipsoid(m, xf.Then(Xf.At(0.066f, 0.022f, 0.39f)), 0.009f, 0.009f, 0.009f, 6, 4, Steel);
            // magazine well / trigger guard
            Shapes.Box(m, xf, new V3(0, -0.05f, 0.42f), new V3(0.02f, 0.05f, type == Longarm.LeeEnfield ? 0.08f : 0.06f), Steel);
            // barrel bands
            foreach (float z in new[] { fore - 0.04f, fore - 0.30f }) Shapes.Box(m, xf, new V3(0, -0.004f, z), new V3(0.046f, 0.046f, 0.018f), Steel);
            if (bayonet)
            {
                float bl = type == Longarm.Lebel ? 0.52f : type == Longarm.Mosin ? 0.43f : type == Longarm.Arisaka ? 0.40f : 0.38f;
                Shapes.Box(m, xf, new V3(0, -0.012f, len - 0.02f), new V3(0.02f, 0.025f, 0.05f), Steel);
                if (type == Longarm.Mosin || type == Longarm.Lebel)
                    Shapes.Cylinder(m, xf.Then(Xf.At(0, -0.02f, len).Rotated(90, 0, 0)), 0.006f, 0.001f, bl, 4, Blade, false);
                else
                    Shapes.Box(m, xf, new V3(0, -0.022f, len + bl / 2), new V3(0.004f, 0.024f, bl), Blade);
            }
        }

        /// <summary>Headgear centred on the top of the skull (origin = head centre, radius ≈ 0.1 m).</summary>
        public static void Hat(MeshData m, Xf head, Uniform u)
        {
            var c = u.HelmetC;
            switch (u.Head)
            {
                case Headgear.Stahlhelm:
                {
                    // M1916/M35: deep bowl, flared skirt over the ears and neck
                    var prof = new List<(float, float)> { (0.160f, -0.075f), (0.145f, -0.055f), (0.128f, -0.030f), (0.126f, 0.010f), (0.118f, 0.050f), (0.098f, 0.090f), (0.060f, 0.118f), (0.000f, 0.128f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.02f, -0.005f)), prof, 18, c, true, 1.0f, 1.12f);
                    break;
                }
                case Headgear.Brodie:
                {
                    // Mk I "soup bowl": shallow crown and a wide flat brim
                    var prof = new List<(float, float)> { (0.185f, 0.035f), (0.175f, 0.045f), (0.110f, 0.050f), (0.105f, 0.080f), (0.085f, 0.115f), (0.045f, 0.130f), (0.000f, 0.134f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.005f, 0.005f)), prof, 18, c, true, 0.95f, 1.08f);
                    break;
                }
                case Headgear.Adrian:
                {
                    var prof = new List<(float, float)> { (0.150f, 0.010f), (0.150f, 0.022f), (0.112f, 0.030f), (0.110f, 0.070f), (0.090f, 0.105f), (0.050f, 0.125f), (0.000f, 0.130f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.01f, 0)), prof, 18, c, true, 0.9f, 1.15f);
                    // the crest (comb)
                    Shapes.Box(m, head, new V3(0, 0.145f, 0), new V3(0.012f, 0.03f, 0.2f), c.Shade(0.92f));
                    break;
                }
                case Headgear.M1:
                case Headgear.SSh40:
                case Headgear.Type90:
                {
                    var prof = new List<(float, float)> { (0.145f, -0.030f), (0.140f, -0.022f), (0.126f, 0.010f), (0.120f, 0.050f), (0.100f, 0.090f), (0.060f, 0.118f), (0.000f, 0.126f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.02f, 0)), prof, 18, c, true, 1.0f, u.Head == Headgear.M1 ? 1.1f : 1.05f);
                    break;
                }
                case Headgear.Pickelhaube:
                {
                    var prof = new List<(float, float)> { (0.118f, 0.00f), (0.120f, 0.05f), (0.108f, 0.10f), (0.075f, 0.14f), (0.03f, 0.155f), (0.0f, 0.158f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.005f, 0)), prof, 16, c, true, 0.95f, 1.1f);
                    // visors front and back, the brass spike and the eagle plate
                    Shapes.Box(m, head, new V3(0, 0.01f, 0.125f), new V3(0.19f, 0.01f, 0.07f), c, -12);
                    Shapes.Box(m, head, new V3(0, 0.02f, -0.13f), new V3(0.18f, 0.01f, 0.06f), c, 20);
                    Shapes.Cylinder(m, head.Then(Xf.At(0, 0.15f, 0)), 0.018f, 0.002f, 0.07f, 8, Brass);
                    Shapes.Box(m, head, new V3(0, 0.07f, 0.118f), new V3(0.06f, 0.07f, 0.01f), Brass, -15);
                    break;
                }
                case Headgear.Kepi:
                {
                    // tall, forward-tilted cylinder (red top, blue band) with a leather peak
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.05f, 0.01f).Rotated(-12, 0, 0)), new List<(float, float)> { (0.108f, 0), (0.100f, 0.10f), (0.094f, 0.105f), (0.0f, 0.105f) }, 14, c);
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.05f, 0.01f).Rotated(-12, 0, 0)), new List<(float, float)> { (0.111f, 0), (0.109f, 0.035f), (0f, 0.035f) }, 14, u.TrimC);
                    Shapes.Box(m, head, new V3(0, 0.05f, 0.12f), new V3(0.16f, 0.008f, 0.06f), C4.Hex("1a1715"), -10);
                    break;
                }
                case Headgear.PeakedCap:
                case Headgear.FieldCap:
                {
                    bool peak = u.Head == Headgear.PeakedCap;
                    var prof = peak
                        ? new List<(float, float)> { (0.108f, 0.0f), (0.108f, 0.04f), (0.128f, 0.075f), (0.126f, 0.085f), (0.0f, 0.09f) }
                        : new List<(float, float)> { (0.108f, 0.0f), (0.110f, 0.045f), (0.104f, 0.07f), (0.0f, 0.075f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.055f, 0).Rotated(-6, 0, 0)), prof, 14, c);
                    Shapes.Box(m, head, new V3(0, 0.058f, 0.115f), new V3(0.15f, 0.008f, 0.06f), peak ? C4.Hex("1a1715") : c.Shade(0.85f), -18);
                    break;
                }
                case Headgear.Slouch:
                {
                    var prof = new List<(float, float)> { (0.21f, 0.03f), (0.20f, 0.04f), (0.11f, 0.045f), (0.10f, 0.12f), (0.07f, 0.15f), (0.0f, 0.155f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.02f, 0)), prof, 16, c);
                    break;
                }
                case Headgear.Pith:
                {
                    var prof = new List<(float, float)> { (0.17f, -0.02f), (0.16f, 0.0f), (0.118f, 0.03f), (0.112f, 0.09f), (0.08f, 0.14f), (0.0f, 0.16f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.02f, -0.01f)), prof, 16, c, true, 0.95f, 1.2f);
                    break;
                }
                case Headgear.Kabalak:
                {
                    // Enver Pasha's wrapped cloth helmet
                    var prof = new List<(float, float)> { (0.118f, 0.0f), (0.122f, 0.05f), (0.110f, 0.10f), (0.07f, 0.13f), (0.0f, 0.135f) };
                    Shapes.Lathe(m, head.Then(Xf.At(0, 0.02f, 0)), prof, 14, c, true, 1.0f, 1.12f);
                    for (int i = 0; i < 3; i++)
                        Shapes.Lathe(m, head.Then(Xf.At(0, 0.035f + i * 0.03f, 0).Rotated(0, 0, 4 - i * 4)), new List<(float, float)> { (0.124f - i * 0.006f, 0), (0.126f - i * 0.006f, 0.012f), (0.118f - i * 0.006f, 0.02f) }, 14, c.Shade(0.9f));
                    break;
                }
                case Headgear.Fez:
                    Shapes.Cylinder(m, head.Then(Xf.At(0, 0.06f, 0)), 0.1f, 0.08f, 0.12f, 14, C4.Hex("9a1f22"));
                    break;
            }
        }
    }
}
