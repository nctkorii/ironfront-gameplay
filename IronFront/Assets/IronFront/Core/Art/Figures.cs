using System;
using System.Collections.Generic;

namespace IronFront.Core.Art
{
    public enum Stance { Advance, March, Aim, Kneel, Stand, Ride, Load }

    /// <summary>
    /// Human figures built on a posed skeleton (metres, facing +Z, feet on y = 0). Proportions follow an
    /// adult man of 1.72 m: head 1/7.5 of stature, shoulders 0.40 m wide, legs 0.9 m.
    /// </summary>
    public static class Figures
    {
        public sealed class Pose
        {
            public V3 Pelvis, Chest, Neck, Head;
            public V3 HipL, KneeL, AnkleL, ToeL, HipR, KneeR, AnkleR, ToeR;
            public V3 ShoulderL, ElbowL, WristL, ShoulderR, ElbowR, WristR;
            public float Lean;           // forward lean of the torso, degrees
            public float Turn;           // torso yaw
            public V3 RifleButt, RifleDir; // where the rifle sits and which way it points
            public bool RifleSlung;
            /// <summary>The rifle is placed from the hands: right hand on the grip, left hand on the fore-end.</summary>
            public bool GripHands;
        }

        static V3 P(float x, float y, float z) => new V3(x, y, z);

        public static Pose Posed(Stance s)
        {
            switch (s)
            {
                case Stance.Advance:
                    // striding forward, leaning into the step, rifle at the port with fixed bayonet
                    return new Pose
                    {
                        Pelvis = P(0, 0.93f, 0), Chest = P(0, 1.25f, 0.06f), Neck = P(0, 1.47f, 0.10f), Head = P(0, 1.60f, 0.13f),
                        HipR = P(0.095f, 0.92f, 0.02f), KneeR = P(0.105f, 0.53f, 0.20f), AnkleR = P(0.105f, 0.09f, 0.18f), ToeR = P(0.105f, 0.03f, 0.33f),
                        HipL = P(-0.095f, 0.92f, -0.02f), KneeL = P(-0.10f, 0.50f, -0.10f), AnkleL = P(-0.10f, 0.14f, -0.36f), ToeL = P(-0.10f, 0.02f, -0.25f),
                        ShoulderR = P(0.19f, 1.42f, 0.07f), ElbowR = P(0.25f, 1.16f, 0.02f), WristR = P(0.17f, 1.01f, 0.16f),
                        ShoulderL = P(-0.19f, 1.42f, 0.09f), ElbowL = P(-0.23f, 1.20f, 0.24f), WristL = P(-0.08f, 1.20f, 0.42f),
                        Lean = 10, GripHands = true,
                    };
                case Stance.March:
                    // route march, rifle slung over the right shoulder
                    return new Pose
                    {
                        Pelvis = P(0, 0.95f, 0), Chest = P(0, 1.26f, 0.02f), Neck = P(0, 1.48f, 0.03f), Head = P(0, 1.61f, 0.04f),
                        HipR = P(0.095f, 0.93f, 0), KneeR = P(0.10f, 0.52f, 0.12f), AnkleR = P(0.10f, 0.08f, 0.10f), ToeR = P(0.10f, 0.03f, 0.25f),
                        HipL = P(-0.095f, 0.93f, 0), KneeL = P(-0.10f, 0.51f, -0.04f), AnkleL = P(-0.10f, 0.11f, -0.22f), ToeL = P(-0.10f, 0.02f, -0.10f),
                        ShoulderR = P(0.19f, 1.43f, 0.02f), ElbowR = P(0.22f, 1.20f, -0.02f), WristR = P(0.20f, 1.30f, 0.04f),
                        ShoulderL = P(-0.19f, 1.43f, 0.02f), ElbowL = P(-0.23f, 1.16f, -0.06f), WristL = P(-0.22f, 0.93f, -0.10f),
                        Lean = 3, RifleButt = P(0.21f, 1.22f, 0.16f), RifleDir = P(0.02f, 0.72f, -0.7f), RifleSlung = false,
                    };
                case Stance.Aim:
                    // standing, firing: rifle to the right shoulder, cheek on the stock
                    return new Pose
                    {
                        Pelvis = P(0, 0.95f, 0), Chest = P(0.02f, 1.26f, 0.03f), Neck = P(0.03f, 1.48f, 0.05f), Head = P(0.05f, 1.60f, 0.08f),
                        HipR = P(0.10f, 0.93f, -0.03f), KneeR = P(0.13f, 0.51f, -0.08f), AnkleR = P(0.16f, 0.08f, -0.14f), ToeR = P(0.24f, 0.03f, -0.04f),
                        HipL = P(-0.10f, 0.93f, 0.03f), KneeL = P(-0.13f, 0.51f, 0.12f), AnkleL = P(-0.15f, 0.08f, 0.18f), ToeL = P(-0.13f, 0.03f, 0.33f),
                        ShoulderR = P(0.18f, 1.43f, 0.0f), ElbowR = P(0.31f, 1.34f, 0.10f), WristR = P(0.12f, 1.37f, 0.22f),
                        ShoulderL = P(-0.18f, 1.43f, 0.08f), ElbowL = P(-0.13f, 1.25f, 0.34f), WristL = P(0.02f, 1.37f, 0.52f),
                        Lean = 4, Turn = -18, GripHands = true,
                    };
                case Stance.Kneel:
                    // kneeling, firing
                    return new Pose
                    {
                        Pelvis = P(0, 0.56f, -0.06f), Chest = P(0.02f, 0.88f, 0.0f), Neck = P(0.03f, 1.10f, 0.03f), Head = P(0.05f, 1.22f, 0.06f),
                        HipR = P(0.10f, 0.55f, -0.08f), KneeR = P(0.12f, 0.08f, -0.02f), AnkleR = P(0.12f, 0.10f, -0.45f), ToeR = P(0.12f, 0.02f, -0.52f),
                        HipL = P(-0.10f, 0.55f, -0.04f), KneeL = P(-0.12f, 0.50f, 0.36f), AnkleL = P(-0.12f, 0.08f, 0.30f), ToeL = P(-0.12f, 0.03f, 0.45f),
                        ShoulderR = P(0.18f, 1.05f, -0.02f), ElbowR = P(0.31f, 0.96f, 0.08f), WristR = P(0.12f, 0.99f, 0.20f),
                        ShoulderL = P(-0.18f, 1.05f, 0.06f), ElbowL = P(-0.13f, 0.84f, 0.32f), WristL = P(0.02f, 0.99f, 0.50f),
                        Lean = 6, Turn = -15, GripHands = true,
                    };
                case Stance.Load:
                    // crouching gunner handing a shell forward
                    return new Pose
                    {
                        Pelvis = P(0, 0.62f, -0.05f), Chest = P(0, 0.93f, 0.08f), Neck = P(0, 1.13f, 0.16f), Head = P(0, 1.25f, 0.2f),
                        HipR = P(0.10f, 0.61f, -0.05f), KneeR = P(0.13f, 0.35f, 0.25f), AnkleR = P(0.13f, 0.08f, 0.10f), ToeR = P(0.13f, 0.03f, 0.25f),
                        HipL = P(-0.10f, 0.61f, -0.05f), KneeL = P(-0.13f, 0.30f, -0.05f), AnkleL = P(-0.12f, 0.12f, -0.35f), ToeL = P(-0.12f, 0.02f, -0.28f),
                        ShoulderR = P(0.18f, 1.10f, 0.14f), ElbowR = P(0.22f, 0.92f, 0.30f), WristR = P(0.10f, 0.92f, 0.48f),
                        ShoulderL = P(-0.18f, 1.10f, 0.14f), ElbowL = P(-0.22f, 0.92f, 0.30f), WristL = P(-0.10f, 0.92f, 0.48f),
                        Lean = 25, RifleSlung = true,
                    };
                case Stance.Ride:
                    // seated in the saddle (hips at the origin + saddle height handled by the caller)
                    return new Pose
                    {
                        Pelvis = P(0, 0.93f, 0), Chest = P(0, 1.25f, 0.02f), Neck = P(0, 1.47f, 0.04f), Head = P(0, 1.60f, 0.05f),
                        HipR = P(0.11f, 0.92f, 0.02f), KneeR = P(0.21f, 0.72f, 0.36f), AnkleR = P(0.19f, 0.34f, 0.26f), ToeR = P(0.19f, 0.30f, 0.40f),
                        HipL = P(-0.11f, 0.92f, 0.02f), KneeL = P(-0.21f, 0.72f, 0.36f), AnkleL = P(-0.19f, 0.34f, 0.26f), ToeL = P(-0.19f, 0.30f, 0.40f),
                        ShoulderR = P(0.19f, 1.42f, 0.04f), ElbowR = P(0.24f, 1.18f, 0.12f), WristR = P(0.20f, 1.08f, 0.34f),
                        ShoulderL = P(-0.19f, 1.42f, 0.04f), ElbowL = P(-0.24f, 1.18f, 0.12f), WristL = P(-0.10f, 1.10f, 0.36f),
                        Lean = 2, RifleSlung = true,
                    };
                default:
                    return new Pose
                    {
                        Pelvis = P(0, 0.95f, 0), Chest = P(0, 1.26f, 0), Neck = P(0, 1.48f, 0.01f), Head = P(0, 1.61f, 0.02f),
                        HipR = P(0.095f, 0.93f, 0), KneeR = P(0.10f, 0.51f, 0.02f), AnkleR = P(0.10f, 0.08f, 0), ToeR = P(0.12f, 0.03f, 0.15f),
                        HipL = P(-0.095f, 0.93f, 0), KneeL = P(-0.10f, 0.51f, 0.02f), AnkleL = P(-0.10f, 0.08f, 0), ToeL = P(-0.12f, 0.03f, 0.15f),
                        ShoulderR = P(0.19f, 1.43f, 0), ElbowR = P(0.22f, 1.16f, -0.02f), WristR = P(0.22f, 0.92f, 0.02f),
                        ShoulderL = P(-0.19f, 1.43f, 0), ElbowL = P(-0.22f, 1.16f, -0.02f), WristL = P(-0.22f, 0.92f, 0.02f),
                        RifleButt = P(0.26f, 0.02f, 0.05f), RifleDir = P(0, 1, 0.04f),
                    };
            }
        }

        static readonly C4[] Skins = { C4.Hex("d2a47e"), C4.Hex("c89670"), C4.Hex("b98760"), C4.Hex("dcb08c") };

        /// <summary>A soldier in the given uniform and stance. `seed` varies skin tone and small details.</summary>
        public static MeshData Soldier(Uniform u, Stance stance, int seed = 0, bool withRifle = true, bool bayonet = true)
        {
            var m = new MeshData();
            var pose = Posed(stance);
            Build(m, Xf.Identity, pose, u, seed, withRifle, bayonet);
            m.BakeGroundOcclusion(1.7f, 0.25f);
            return m;
        }

        public static void Build(MeshData m, Xf root, Pose p, Uniform u, int seed, bool withRifle, bool bayonet)
        {
            var skin = Skins[Math.Abs(seed) % Skins.Length];
            var coat = u.CoatC; var trousers = u.TrousersC; var legs = u.LeggingsC; var boots = u.BootsC; var web = u.WebbingC;
            int seg = 10;

            // ---- legs: boots, puttees/leggings, thighs
            foreach (var (hip, knee, ankle, toe) in new[] { (p.HipL, p.KneeL, p.AnkleL, p.ToeL), (p.HipR, p.KneeR, p.AnkleR, p.ToeR) })
            {
                // boot: an ellipsoid from heel to toe
                var foot = toe - ankle;
                var mid = ankle + foot * 0.45f + new V3(0, -0.02f, 0);
                var footRot = Rot.FromUp(foot.Normalized);
                Shapes.Ellipsoid(m, root.Then(new Xf { Pos = mid, Rot = Rot.Mul(footRot, Rot.Euler(0, 0, 0)), Scl = V3.One }), 0.052f, Math.Max(0.12f, foot.Length * 0.62f), 0.045f, 8, 6, boots);
                Shapes.Limb(m, root, ankle, ankle + new V3(0, 0.07f, 0) + (knee - ankle) * 0.05f, 0.048f, 0.050f, seg, boots);
                // shin: puttees (wound strips, slightly ridged) or tall boots
                bool tallBoots = !u.Puttees;
                Shapes.Limb(m, root, ankle + (knee - ankle) * 0.1f, knee, 0.050f, 0.058f, seg, tallBoots ? boots : legs);
                if (u.Puttees)
                    for (int i = 1; i < 5; i++)
                    {
                        var at = V3.Lerp(ankle, knee, 0.12f + i * 0.17f);
                        Shapes.Limb(m, root, at, at + (knee - ankle).Normalized * 0.012f, 0.056f, 0.056f, seg, legs.Shade(0.88f));
                    }
                // thigh (breeches flare a little)
                Shapes.Limb(m, root, knee, hip, 0.062f, 0.085f, seg, trousers, 1.0f);
            }

            // ---- pelvis and torso, leaning forward about the pelvis
            var lean = Rot.Mul(Rot.Euler(0, p.Turn, 0), Rot.Euler(p.Lean * 0.4f, 0, 0));
            var torsoXf = root.Then(new Xf { Pos = p.Pelvis, Rot = lean, Scl = V3.One });
            Shapes.Ellipsoid(m, torsoXf.Then(Xf.At(0, 0, 0)), 0.165f, 0.11f, 0.115f, seg + 2, 6, trousers);
            float torsoLen = (p.Neck - p.Pelvis).Length;
            var torsoDir = (p.Neck - p.Pelvis) / torsoLen;
            var tx = root.Then(new Xf { Pos = p.Pelvis, Rot = Rot.Mul(Rot.FromUp(torsoDir), Rot.Euler(0, p.Turn, 0)), Scl = V3.One });
            // tunic: waist → chest → shoulders, elliptical in section (wider than deep)
            var tunic = new List<(float, float)>
            {
                (0.150f, 0.02f), (0.152f, 0.10f), (0.165f, 0.22f), (0.182f, 0.33f), (0.192f, 0.42f), (0.185f, torsoLen - 0.07f), (0.13f, torsoLen - 0.02f), (0.06f, torsoLen + 0.02f),
            };
            Shapes.Lathe(m, tx, tunic, seg + 4, coat, true, 1.08f, 0.72f);
            // greatcoat skirt to below the knee (French, Russian), or tunic skirt
            if (u.Greatcoat)
            {
                var skirt = new List<(float, float)> { (0.20f, -0.46f), (0.19f, -0.30f), (0.165f, -0.10f), (0.152f, 0.06f) };
                Shapes.Lathe(m, tx, skirt, seg + 4, coat.Shade(0.96f), true, 1.12f, 0.95f);
            }
            else
            {
                var skirt = new List<(float, float)> { (0.172f, -0.10f), (0.165f, -0.03f), (0.152f, 0.06f) };
                Shapes.Lathe(m, tx, skirt, seg + 4, coat, true, 1.05f, 0.8f);
            }
            // belt with ammunition pouches and a bayonet frog
            Shapes.Lathe(m, tx.Then(Xf.At(0, 0.06f, 0)), new List<(float, float)> { (0.158f, 0), (0.158f, 0.045f) }, seg + 4, web, true, 1.08f, 0.75f);
            for (int i = -1; i <= 1; i += 2)
            {
                Shapes.Box(m, tx, new V3(0.075f * i, 0.075f, 0.118f), new V3(0.075f, 0.065f, 0.045f), web);
                Shapes.Box(m, tx, new V3(0.13f * i, 0.075f, 0.085f), new V3(0.05f, 0.06f, 0.045f), web, 0, 30 * i, 0);
            }
            // cross straps
            Shapes.Box(m, tx, new V3(0.07f, 0.28f, 0.117f), new V3(0.03f, 0.40f, 0.012f), web, -2, 0, 12);
            Shapes.Box(m, tx, new V3(-0.07f, 0.28f, 0.117f), new V3(0.03f, 0.40f, 0.012f), web, -2, 0, -12);
            // pack, bedroll and canteen
            if (u.Backpack)
            {
                Shapes.Box(m, tx, new V3(0, 0.30f, -0.17f), new V3(0.30f, 0.30f, 0.12f), web.Shade(1.2f));
                Shapes.Cylinder(m, tx.Then(Xf.At(-0.19f, 0.47f, -0.16f).Rotated(0, 0, -90)), 0.055f, 0.055f, 0.38f, 10, u.CoatC.Shade(0.8f));
            }
            Shapes.Ellipsoid(m, tx.Then(Xf.At(-0.16f, 0.02f, -0.05f)), 0.05f, 0.075f, 0.035f, 8, 5, C4.Hex("55503a"));
            // collar
            Shapes.Lathe(m, tx.Then(Xf.At(0, torsoLen - 0.03f, 0)), new List<(float, float)> { (0.07f, 0), (0.068f, 0.045f) }, 10, u.TrimC);

            // ---- arms
            foreach (var (sh, el, wr, right) in new[] { (p.ShoulderL, p.ElbowL, p.WristL, false), (p.ShoulderR, p.ElbowR, p.WristR, true) })
            {
                Shapes.Ellipsoid(m, root.Then(Xf.At(sh - new V3(sh.X * 0.08f, 0.01f, 0))), 0.058f, 0.05f, 0.055f, 8, 5, coat); // deltoid
                Shapes.Limb(m, root, sh, el, 0.056f, 0.048f, seg, coat);
                Shapes.Limb(m, root, el, wr, 0.047f, 0.040f, seg, coat);
                // cuff and hand
                var dir = (wr - el).Normalized;
                Shapes.Limb(m, root, wr - dir * 0.03f, wr, 0.043f, 0.043f, seg, u.TrimC.Shade(0.95f));
                Shapes.Ellipsoid(m, root.Then(new Xf { Pos = wr + dir * 0.06f, Rot = Rot.FromUp(dir), Scl = V3.One }), 0.032f, 0.055f, 0.022f, 8, 5, skin);
            }

            // ---- neck and head
            Shapes.Limb(m, root, p.Neck - new V3(0, 0.02f, 0), p.Head - new V3(0, 0.07f, 0), 0.052f, 0.048f, seg, skin);
            var headXf = root.Then(new Xf { Pos = p.Head, Rot = Rot.Euler(-(p.Lean * 0.3f), p.Turn * 0.5f, 0), Scl = V3.One });
            Shapes.Ellipsoid(m, headXf, 0.083f, 0.108f, 0.098f, 14, 9, skin);
            // jaw, nose, ears, moustache
            Shapes.Ellipsoid(m, headXf.Then(Xf.At(0, -0.055f, 0.04f)), 0.06f, 0.045f, 0.058f, 10, 6, skin);
            Shapes.Box(m, headXf, new V3(0, -0.005f, 0.098f), new V3(0.022f, 0.045f, 0.03f), skin.Shade(0.97f), -12);
            for (int i = -1; i <= 1; i += 2) Shapes.Ellipsoid(m, headXf.Then(Xf.At(0.085f * i, -0.005f, -0.005f)), 0.014f, 0.03f, 0.02f, 6, 4, skin.Shade(0.95f));
            if ((seed & 3) != 0) Shapes.Box(m, headXf, new V3(0, -0.04f, 0.1f), new V3(0.06f, 0.012f, 0.012f), C4.Hex("3a2a1c"));
            // eyes in shadow of the brim: dark sockets
            for (int i = -1; i <= 1; i += 2) Shapes.Ellipsoid(m, headXf.Then(Xf.At(0.032f * i, 0.018f, 0.086f)), 0.014f, 0.008f, 0.006f, 6, 4, C4.Hex("2a211c"));
            Weapons.Hat(m, headXf, u);

            // ---- rifle
            if (withRifle)
            {
                if (p.RifleSlung || p.RifleDir.Length < 1e-4f)
                {
                    // slung diagonally across the back, muzzle up
                    var sl = tx.Then(Xf.At(0.12f, 0.02f, -0.24f).Rotated(Rot.FromUp(new V3(-0.35f, 1, 0.0f)))).Then(Xf.Identity.Rotated(-90, 0, 0));
                    Weapons.Rifle(m, sl, u.Rifle, false);
                }
                else
                {
                    V3 butt, d;
                    if (p.GripHands)
                    {
                        // palms sit ~6 cm beyond the wrists; the grip is 0.30 m from the butt plate
                        var gripR = p.WristR + (p.WristR - p.ElbowR).Normalized * 0.06f;
                        var gripL = p.WristL + (p.WristL - p.ElbowL).Normalized * 0.06f;
                        d = (gripL - gripR).Normalized;
                        butt = gripR - d * 0.30f + new V3(0, -0.02f, 0);
                    }
                    else { d = p.RifleDir.Normalized; butt = p.RifleButt; }
                    // build a frame whose +Z is the rifle direction and +Y is roughly up
                    var r = Rot.FromUp(d);                   // maps +Y → d
                    var toZ = Rot.Euler(-90, 0, 0);          // maps +Z → +Y
                    var xf = root.Then(new Xf { Pos = butt, Rot = Rot.Mul(r, toZ), Scl = V3.One });
                    Weapons.Rifle(m, xf, u.Rifle, bayonet);
                }
            }
        }
    }
}
