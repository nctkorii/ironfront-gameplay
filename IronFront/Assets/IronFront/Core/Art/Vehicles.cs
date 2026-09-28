using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    /// <summary>Field guns, tanks and lorries built to real dimensions (metres, facing +Z).</summary>
    public static class Vehicles
    {
        static V3 P(float x, float y, float z) => new V3(x, y, z);

        /// <summary>Paint schemes by nation and period.</summary>
        public static C4 Paint(string tag, int year)
        {
            switch (tag)
            {
                case "GER": return year < 1916 ? C4.Hex("6b6d5a") : year < 1940 ? C4.Hex("5f6352") : year < 1943 ? C4.Hex("55595a") : C4.Hex("b49a62");
                case "FRA": return year < 1935 ? C4.Hex("6a7478") : C4.Hex("6d6a48");
                case "GBR": return year < 1935 ? C4.Hex("6b5c3c") : C4.Hex("565a3c");
                case "USA": return C4.Hex("545238");
                case "RUS": return C4.Hex("4c5a38");
                case "JAP": return C4.Hex("6c6440");
                case "ITA": return C4.Hex("8a7e5a");
                default: return C4.Hex("5d5f48");
            }
        }

        static readonly C4 Rubber = C4.Hex("1f1e1c"), TrackC = C4.Hex("3a3834"), Iron = C4.Hex("2e2f31"), Wood = C4.Hex("6b4a2e"), Canvas = C4.Hex("7a7556");

        // ------------------------------------------------------------------ field gun

        /// <summary>
        /// A quick-firing field gun (French 75, German 7.7 cm FK 96, British 18-pdr) with shield and box trail, or from
        /// 1935 a split-trail howitzer. Crew added by the caller.
        /// </summary>
        public static MeshData FieldGun(string tag, int year)
        {
            var m = new MeshData();
            var paint = tag == "FRA" && year < 1935 ? C4.Hex("6d7a80") : Paint(tag, year);
            bool modern = year >= 1935;
            float wheelR = modern ? 0.55f : 0.66f;
            float track = modern ? 1.7f : 1.52f;
            var axle = P(0, wheelR, 0);
            // wheels: wooden spoked before the 1930s, steel discs with rubber tyres after
            for (int i = -1; i <= 1; i += 2)
            {
                var at = Xf.At(axle + P(track / 2 * i, 0, 0));
                if (modern)
                {
                    Shapes.Cylinder(m, at.Rotated(0, 0, 90).Then(Xf.At(0, -0.09f, 0)), wheelR, wheelR, 0.18f, 22, Rubber);
                    Shapes.Cylinder(m, at.Rotated(0, 0, 90).Then(Xf.At(0, -0.1f, 0)), wheelR * 0.72f, wheelR * 0.72f, 0.2f, 18, paint);
                }
                else Shapes.Wheel(m, at, wheelR, 0.075f, 12, Wood, Iron);
            }
            Shapes.Cylinder(m, Xf.At(axle + P(-track / 2, 0, 0)).Rotated(0, 0, -90), 0.05f, 0.05f, track, 10, Iron);
            // shield: a bent steel plate with a gap for the barrel
            float sh = modern ? 1.05f : 1.20f;
            var shield = new List<(float x, float y)> { (-0.80f, 0), (0.80f, 0), (0.80f, sh), (0.12f, sh), (0.12f, sh * 0.62f), (-0.12f, sh * 0.62f), (-0.12f, sh), (-0.80f, sh) };
            Shapes.Extrude(m, Xf.At(0, wheelR - 0.12f, 0.12f).Rotated(-10, 0, 0), shield, 0.012f, paint);
            // lower apron below the axle
            Shapes.Box(m, Xf.Identity, P(0, wheelR - 0.33f, 0.10f), P(1.2f, 0.34f, 0.012f), paint, 8);
            // cradle, recoil cylinders and barrel
            float barrelLen = modern ? 2.9f : 2.7f, cal = modern ? 0.105f : 0.075f;
            var bx = Xf.At(0, wheelR + 0.26f, -0.55f).Rotated(-8, 0, 0);
            Shapes.Box(m, bx, P(0, -0.09f, 0.75f), P(0.2f, 0.16f, 1.6f), paint.Shade(0.95f));
            Shapes.Cylinder(m, bx.Then(Xf.At(0, 0, 0).Rotated(90, 0, 0)), cal * 1.2f, cal * 0.85f, barrelLen, 14, Iron);
            Shapes.Cylinder(m, bx.Then(Xf.At(0, 0, barrelLen - 0.05f).Rotated(90, 0, 0)), cal * 0.95f, cal * 0.95f, 0.08f, 14, Iron);
            Shapes.Box(m, bx, P(0, 0.0f, -0.12f), P(0.24f, 0.24f, 0.3f), Iron); // breech
            // trail(s) to the spade on the ground
            if (modern)
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    var a = P(0.12f * i, wheelR - 0.05f, -0.2f); var b = P(1.0f * i, 0.1f, -2.8f);
                    Shapes.Limb(m, Xf.Identity, a, b, 0.09f, 0.07f, 8, paint);
                    Shapes.Box(m, Xf.Identity, b + P(0, -0.05f, -0.05f), P(0.35f, 0.3f, 0.04f), paint, 20);
                }
            }
            else
            {
                Shapes.Limb(m, Xf.Identity, P(0, wheelR - 0.05f, -0.2f), P(0, 0.12f, -2.6f), 0.11f, 0.08f, 8, paint);
                Shapes.Box(m, Xf.Identity, P(0, 0.08f, -2.68f), P(0.42f, 0.3f, 0.05f), paint, 25);
                Shapes.Limb(m, Xf.Identity, P(0.12f, 0.35f, -2.45f), P(0.28f, 0.42f, -2.2f), 0.02f, 0.02f, 6, Wood); // handspike
            }
            // ammunition boxes
            Shapes.Box(m, Xf.Identity, P(-1.3f, 0.15f, -0.9f), P(0.5f, 0.3f, 0.35f), Wood.Shade(1.1f), 0, 20, 0);
            Shapes.Box(m, Xf.Identity, P(-1.25f, 0.42f, -0.85f), P(0.45f, 0.24f, 0.32f), Wood, 0, 12, 0);
            m.BakeGroundOcclusion(1.4f, 0.3f);
            return m;
        }

        // ------------------------------------------------------------------ tanks

        /// <summary>Tank appropriate to nation and year: Mark IV / A7V / Renault FT in the Great War, a medium tank later.</summary>
        public static MeshData Tank(string tag, int year)
        {
            var m = new MeshData();
            var paint = Paint(tag, year);
            if (year < 1925)
            {
                if (tag == "GER") A7V(m, paint);
                else if (tag == "GBR" || tag == "USA") MarkIV(m, paint);
                else RenaultFT(m, paint);
            }
            else if (tag == "RUS") T34(m, paint);
            else if (tag == "USA" || tag == "GBR") Sherman(m, paint);
            else PanzerIV(m, paint, year);
            m.BakeGroundOcclusion(2.5f, 0.35f);
            return m;
        }

        /// <summary>Track run seen from the side: a rounded loop extruded to the track width.</summary>
        static void TrackRun(MeshData m, Xf xf, float length, float height, float width, float frontRise, float rearRise)
        {
            var loop = new List<(float x, float y)>();
            int n = 8;
            float r = height / 2;
            // rear idler arc (at −length/2) and front sprocket arc (at +length/2), raised ends
            for (int i = 0; i <= n; i++)
            {
                float a = (float)(Math.PI / 2 + Math.PI * i / n);
                loop.Add((-length / 2 + r + (float)Math.Cos(a) * r, r + rearRise + (float)Math.Sin(a) * r));
            }
            for (int i = 0; i <= n; i++)
            {
                float a = (float)(-Math.PI / 2 + Math.PI * i / n);
                loop.Add((length / 2 - r + (float)Math.Cos(a) * r, r + frontRise + (float)Math.Sin(a) * r));
            }
            Shapes.Extrude(m, xf.Rotated(0, -90, 0), loop, width, TrackC);
        }

        static void RoadWheels(MeshData m, Xf side, float x, float from, float to, int count, float radius, C4 c)
        {
            for (int i = 0; i < count; i++)
            {
                float z = from + (to - from) * i / Math.Max(1, count - 1);
                Shapes.Cylinder(m, side.Then(Xf.At(x, radius, z).Rotated(0, 0, 90)), radius, radius, 0.08f, 14, c);
                Shapes.Cylinder(m, side.Then(Xf.At(x + (x > 0 ? 0.081f : -0.001f), radius, z).Rotated(0, 0, 90)), radius * 0.35f, radius * 0.35f, 0.02f, 10, Iron);
            }
        }

        static void MarkIV(MeshData m, C4 paint)
        {
            // rhomboid side frames carrying the tracks all the way round, the hull between them, gun sponsons
            float L = 8.05f, H = 2.49f, W = 3.2f;
            var rhomb = new List<(float x, float y)> { (-L / 2, 0.55f), (-L / 2 + 0.9f, 0), (L / 2 - 1.8f, 0), (L / 2, 1.2f), (L / 2 - 0.35f, H), (-L / 2 + 0.6f, H * 0.78f), (-L / 2, 1.3f) };
            for (int i = -1; i <= 1; i += 2)
            {
                Shapes.Extrude(m, Xf.At((W / 2 - 0.3f) * i, 0, 0).Rotated(0, -90, 0), rhomb, 0.62f, TrackC);
                Shapes.Extrude(m, Xf.At((W / 2 - 0.62f) * i, 0.08f, 0).Rotated(0, -90, 0), Inset(rhomb, 0.14f), 0.05f, paint);
                // sponson with a 6-pounder
                Shapes.Box(m, Xf.Identity, P((W / 2 + 0.18f) * i, 1.25f, 0.1f), P(0.5f, 0.9f, 1.6f), paint);
                Shapes.Cylinder(m, Xf.At((W / 2 + 0.3f) * i, 1.35f, 0.7f).Rotated(90, 0, 0), 0.05f, 0.045f, 1.3f, 10, Iron);
            }
            Shapes.Box(m, Xf.Identity, P(0, 1.3f, -0.4f), P(W - 1.2f, 1.9f, 5.6f), paint);
            Shapes.Box(m, Xf.Identity, P(0, 2.1f, 2.3f), P(1.1f, 0.6f, 0.9f), paint); // driver's cab
            Shapes.Cylinder(m, Xf.At(0, 2.2f, -1.6f), 0.14f, 0.1f, 0.7f, 8, Iron); // exhaust
            Shapes.Box(m, Xf.Identity, P(0, 2.28f, -3.2f), P(2.6f, 0.25f, 0.6f), Wood); // unditching beam
        }

        static List<(float x, float y)> Inset(List<(float x, float y)> poly, float d)
        {
            float cx = 0, cy = 0;
            foreach (var p in poly) { cx += p.x; cy += p.y; }
            cx /= poly.Count; cy /= poly.Count;
            var o = new List<(float x, float y)>();
            foreach (var p in poly)
            {
                float dx = p.x - cx, dy = p.y - cy, l = (float)Math.Sqrt(dx * dx + dy * dy);
                o.Add((p.x - dx / l * d * 3, p.y - dy / l * d));
            }
            return o;
        }

        static void A7V(MeshData m, C4 paint)
        {
            // a steel box on a Holt tractor chassis: 7.3 × 3.1 × 3.3 m
            for (int i = -1; i <= 1; i += 2)
            {
                TrackRun(m, Xf.At(1.15f * i, 0, 0), 5.2f, 0.7f, 0.5f, 0.1f, 0.1f);
            }
            var hull = new List<(float x, float y)> { (-3.65f, 0.9f), (-3.2f, 0.45f), (3.1f, 0.45f), (3.65f, 1.0f), (3.4f, 2.6f), (-3.4f, 2.6f), (-3.65f, 1.6f) };
            Shapes.Extrude(m, Xf.At(0, 0, 0).Rotated(0, -90, 0), hull, 3.05f, paint);
            Shapes.Box(m, Xf.Identity, P(0, 2.9f, 0.3f), P(1.6f, 0.6f, 1.6f), paint); // commander's cupola
            Shapes.Cylinder(m, Xf.At(0, 1.55f, 3.5f).Rotated(90, 0, 0), 0.08f, 0.07f, 0.8f, 10, Iron); // 5.7 cm gun
            for (int i = -1; i <= 1; i += 2)
                for (int k = 0; k < 3; k++)
                    Shapes.Cylinder(m, Xf.At(1.55f * i, 1.7f, -2.2f + k * 1.6f).Rotated(0, 0, -90 * i), 0.035f, 0.03f, 0.45f, 8, Iron);
        }

        static void RenaultFT(MeshData m, C4 paint)
        {
            // the first modern tank: 5.0 × 1.74 × 2.14 m, fully rotating turret
            for (int i = -1; i <= 1; i += 2)
            {
                var run = new List<(float x, float y)> { (-2.5f, 0.55f), (-2.2f, 0.05f), (1.4f, 0.05f), (2.5f, 0.9f), (2.2f, 1.25f), (-2.4f, 0.95f) };
                Shapes.Extrude(m, Xf.At(0.62f * i, 0, 0).Rotated(0, -90, 0), run, 0.34f, TrackC);
            }
            Shapes.Box(m, Xf.Identity, P(0, 0.95f, -0.25f), P(0.9f, 0.8f, 3.2f), paint);
            Shapes.Box(m, Xf.Identity, P(0, 1.1f, 1.35f), P(0.9f, 0.55f, 0.5f), paint, -25);
            Shapes.Lathe(m, Xf.At(0, 1.35f, 0.3f), new List<(float, float)> { (0.46f, 0), (0.44f, 0.5f), (0.36f, 0.62f), (0.0f, 0.66f) }, 8, paint, false);
            Shapes.Cylinder(m, Xf.At(0, 1.62f, 0.6f).Rotated(90, 0, 0), 0.05f, 0.04f, 0.45f, 8, Iron);
            Shapes.Box(m, Xf.Identity, P(0, 0.55f, -2.4f), P(0.9f, 0.3f, 0.6f), paint, 30); // tail skid
        }

        static void PanzerIV(MeshData m, C4 paint, int year)
        {
            // 5.9 × 2.9 × 2.7 m, eight road-wheel pairs, 7.5 cm gun (long after 1942)
            for (int i = -1; i <= 1; i += 2)
            {
                TrackRun(m, Xf.At(1.2f * i, 0, 0), 5.4f, 0.72f, 0.4f, 0.28f, 0.2f);
                RoadWheels(m, Xf.Identity, 1.22f * i + (i > 0 ? 0.2f : -0.28f), -2.0f, 1.9f, 8, 0.23f, paint.Shade(0.9f));
                Shapes.Box(m, Xf.Identity, P(1.25f * i, 1.18f, 0), P(0.5f, 0.05f, 5.6f), paint); // track guard
            }
            var hull = new List<(float x, float y)> { (-2.9f, 0.6f), (2.6f, 0.6f), (2.95f, 0.95f), (2.75f, 1.35f), (-2.9f, 1.35f) };
            Shapes.Extrude(m, Xf.At(0, 0, 0).Rotated(0, -90, 0), hull, 2.0f, paint);
            Shapes.Box(m, Xf.Identity, P(0, 1.62f, 0.1f), P(2.9f, 0.55f, 3.9f), paint); // superstructure
            Shapes.Box(m, Xf.Identity, P(-0.45f, 1.62f, 2.05f), P(1.3f, 0.5f, 0.1f), paint.Shade(0.95f));
            var turret = new List<(float x, float y)> { (-1.25f, 0), (1.1f, 0), (1.25f, 0.2f), (1.0f, 0.75f), (-1.25f, 0.75f) };
            Shapes.Extrude(m, Xf.At(0, 1.9f, -0.1f).Rotated(0, -90, 0), turret, 1.75f, paint);
            Shapes.Lathe(m, Xf.At(0, 2.65f, -0.9f), new List<(float, float)> { (0.32f, 0), (0.32f, 0.2f), (0.25f, 0.24f), (0f, 0.25f) }, 12, paint);
            float gun = year >= 1942 ? 3.2f : 1.6f;
            Shapes.Box(m, Xf.Identity, P(0, 2.25f, 1.2f), P(0.5f, 0.4f, 0.3f), paint);
            Shapes.Cylinder(m, Xf.At(0, 2.25f, 1.3f).Rotated(90, 0, 0), 0.07f, 0.06f, gun, 12, paint.Shade(0.9f));
            if (year >= 1942) Shapes.Cylinder(m, Xf.At(0, 2.25f, 1.3f + gun).Rotated(90, 0, 0), 0.09f, 0.09f, 0.25f, 12, Iron); // muzzle brake
            // spare track links on the glacis
            Shapes.Box(m, Xf.Identity, P(0, 1.0f, 2.85f), P(1.6f, 0.08f, 0.25f), TrackC, -50);
        }

        static void T34(MeshData m, C4 paint)
        {
            // sloped armour: 6.7 × 3.0 × 2.45 m, five large Christie road wheels a side
            for (int i = -1; i <= 1; i += 2)
            {
                TrackRun(m, Xf.At(1.25f * i, 0, 0), 5.9f, 0.9f, 0.5f, 0.15f, 0.15f);
                RoadWheels(m, Xf.Identity, 1.25f * i + (i > 0 ? 0.26f : -0.34f), -2.3f, 2.3f, 5, 0.41f, paint.Shade(0.9f));
            }
            var hull = new List<(float x, float y)> { (-3.1f, 0.55f), (2.4f, 0.55f), (3.35f, 1.15f), (2.2f, 1.55f), (-2.9f, 1.55f), (-3.2f, 1.1f) };
            Shapes.Extrude(m, Xf.At(0, 0, 0).Rotated(0, -90, 0), hull, 2.1f, paint);
            // sloped side armour over the tracks
            for (int i = -1; i <= 1; i += 2) Shapes.Box(m, Xf.Identity, P(1.32f * i, 1.28f, -0.25f), P(0.06f, 0.62f, 5.6f), paint, 0, 0, 38 * i);
            Shapes.Lathe(m, Xf.At(0, 1.55f, 0.4f), new List<(float, float)> { (0.95f, 0), (0.9f, 0.35f), (0.7f, 0.68f), (0.0f, 0.72f) }, 8, paint, false, 1.0f, 1.25f);
            Shapes.Cylinder(m, Xf.At(0, 1.95f, 1.35f).Rotated(90, 0, 0), 0.075f, 0.065f, 2.4f, 12, paint.Shade(0.9f));
            for (int i = -1; i <= 1; i += 2) Shapes.Cylinder(m, Xf.At(0.7f * i, 1.45f, -2.3f).Rotated(90, 0, 0), 0.18f, 0.18f, 0.6f, 10, Iron); // fuel drums
        }

        static void Sherman(MeshData m, C4 paint)
        {
            // M4: tall hull, cast rounded turret, VVSS bogies: 5.8 × 2.6 × 2.7 m
            for (int i = -1; i <= 1; i += 2)
            {
                TrackRun(m, Xf.At(1.15f * i, 0, 0), 5.4f, 0.75f, 0.42f, 0.35f, 0.25f);
                RoadWheels(m, Xf.Identity, 1.15f * i + (i > 0 ? 0.22f : -0.3f), -1.9f, 1.7f, 6, 0.26f, paint.Shade(0.9f));
                for (int k = 0; k < 3; k++) Shapes.Box(m, Xf.Identity, P(1.3f * i + (i > 0 ? 0.12f : -0.12f), 0.45f, -1.72f + k * 1.72f), P(0.12f, 0.35f, 0.55f), paint);
            }
            var hull = new List<(float x, float y)> { (-2.9f, 0.75f), (2.2f, 0.75f), (2.95f, 1.25f), (2.3f, 2.0f), (-2.9f, 2.0f) };
            Shapes.Extrude(m, Xf.At(0, 0, 0).Rotated(0, -90, 0), hull, 2.6f, paint);
            Shapes.Ellipsoid(m, Xf.At(0, 2.1f, 0.0f), 0.95f, 0.55f, 1.1f, 16, 8, paint);
            Shapes.Box(m, Xf.Identity, P(0, 2.35f, 1.0f), P(0.75f, 0.45f, 0.35f), paint);
            Shapes.Cylinder(m, Xf.At(0, 2.35f, 1.1f).Rotated(90, 0, 0), 0.065f, 0.055f, 2.2f, 12, paint.Shade(0.9f));
            Shapes.Lathe(m, Xf.At(0.35f, 2.55f, -0.3f), new List<(float, float)> { (0.25f, 0), (0.25f, 0.18f), (0f, 0.2f) }, 10, paint);
            // white star
            Shapes.Box(m, Xf.Identity, P(1.31f, 1.4f, 0.2f), P(0.02f, 0.5f, 0.5f), C4.Hex("d8d6cc"));
        }

        // ------------------------------------------------------------------ lorry

        /// <summary>A 3-ton army lorry (Opel Blitz, GMC, ZiS-5, Bedford) with canvas tilt.</summary>
        public static MeshData Lorry(string tag, int year)
        {
            var m = new MeshData();
            var paint = Paint(tag, year);
            bool sixWheel = tag == "USA";
            float wr = 0.46f;
            // chassis rails
            for (int i = -1; i <= 1; i += 2) Shapes.Box(m, Xf.Identity, P(0.45f * i, 0.72f, -0.3f), P(0.1f, 0.18f, 6.0f), Iron);
            // wheels with rubber tyres and hubs
            var axles = sixWheel ? new[] { 2.1f, -1.5f, -2.6f } : new[] { 2.1f, -1.9f };
            foreach (float z in axles)
                for (int i = -1; i <= 1; i += 2)
                {
                    Shapes.Cylinder(m, Xf.At(0.95f * i + (i > 0 ? -0.14f : 0.14f), wr, z).Rotated(0, 0, -90 * i), wr, wr, 0.28f, 18, Rubber);
                    Shapes.Cylinder(m, Xf.At(0.95f * i + (i > 0 ? 0.14f : -0.14f), wr, z).Rotated(0, 0, -90 * i), wr * 0.45f, wr * 0.45f, 0.02f, 12, paint);
                }
            // bonnet, radiator, mudguards, cab
            Shapes.Box(m, Xf.Identity, P(0, 1.18f, 2.25f), P(1.05f, 0.75f, 1.4f), paint);
            Shapes.Box(m, Xf.Identity, P(0, 1.18f, 2.97f), P(0.95f, 0.8f, 0.06f), Iron);
            for (int i = -1; i <= 1; i += 2) Shapes.Ellipsoid(m, Xf.At(0.95f * i, 0.95f, 2.1f), 0.2f, 0.12f, 0.6f, 10, 5, paint);
            Shapes.Box(m, Xf.Identity, P(0, 1.55f, 1.05f), P(2.0f, 1.45f, 1.1f), paint);
            Shapes.Box(m, Xf.Identity, P(0, 2.05f, 1.62f), P(1.8f, 0.45f, 0.04f), C4.Hex("202428")); // windscreen
            // cargo bed and canvas tilt
            Shapes.Box(m, Xf.Identity, P(0, 1.05f, -1.4f), P(2.2f, 0.12f, 3.8f), Wood);
            for (int i = -1; i <= 1; i += 2) Shapes.Box(m, Xf.Identity, P(1.08f * i, 1.35f, -1.4f), P(0.05f, 0.5f, 3.8f), Wood.Shade(0.9f));
            var arch = new List<(float x, float y)>();
            for (int k = 0; k <= 8; k++) { float a = (float)(Math.PI * k / 8); arch.Add(((float)Math.Cos(a) * 1.1f, 1.1f + (float)Math.Sin(a) * 0.9f)); }
            Shapes.Extrude(m, Xf.At(0, 0, -1.4f), arch, 3.8f, Canvas);
            m.BakeGroundOcclusion(2.2f, 0.3f);
            return m;
        }
    }
}
