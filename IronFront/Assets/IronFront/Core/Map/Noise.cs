using System;
using IronFront.Core.Util;

namespace IronFront.Core.Map
{
    /// <summary>Lattice value/gradient noise used for province borders and procedural terrain.</summary>
    public static class Noise
    {
        public static double Value(double x, double y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            double fx = x - xi, fy = y - yi;
            double sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
            double a = Rng.Hash(xi, yi, seed), b = Rng.Hash(xi + 1, yi, seed);
            double c = Rng.Hash(xi, yi + 1, seed), d = Rng.Hash(xi + 1, yi + 1, seed);
            return a + (b - a) * sx + (c - a) * sy + (a - b - c + d) * sx * sy;
        }

        static double Grad(int ix, int iy, int seed, double dx, double dy)
        {
            double ang = Rng.Hash(ix, iy, seed) * Math.PI * 2;
            return Math.Cos(ang) * dx + Math.Sin(ang) * dy;
        }

        /// <summary>Perlin-style gradient noise in roughly [-0.7, 0.7].</summary>
        public static double Gradient(double x, double y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            double fx = x - xi, fy = y - yi;
            double u = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            double v = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            double n00 = Grad(xi, yi, seed, fx, fy);
            double n10 = Grad(xi + 1, yi, seed, fx - 1, fy);
            double n01 = Grad(xi, yi + 1, seed, fx, fy - 1);
            double n11 = Grad(xi + 1, yi + 1, seed, fx - 1, fy - 1);
            double nx0 = n00 + (n10 - n00) * u;
            double nx1 = n01 + (n11 - n01) * u;
            return nx0 + (nx1 - nx0) * v;
        }

        /// <summary>Fractal sum of gradient noise, roughly in [-1, 1].</summary>
        public static double Fbm(double x, double y, int seed, int octaves = 4, double lacunarity = 2.03, double gain = 0.5)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Gradient(x, y, seed + i * 131);
                norm += amp;
                x *= lacunarity;
                y *= lacunarity;
                amp *= gain;
            }
            return sum / norm * 1.4;
        }

        /// <summary>Ridged multifractal in [0, 1]: sharp crests like real mountain ranges.</summary>
        public static double Ridged(double x, double y, int seed, int octaves = 5)
        {
            double sum = 0, amp = 0.5, weight = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                double n = 1 - Math.Abs(Gradient(x, y, seed + i * 71) * 1.4);
                n *= n;
                n *= weight;
                weight = Math.Min(1, Math.Max(0, n * 2));
                sum += n * amp;
                norm += amp;
                x *= 2.1;
                y *= 2.1;
                amp *= 0.5;
            }
            return sum / norm;
        }

        public static double SmoothStep(double a, double b, double x)
        {
            double t = Math.Min(1, Math.Max(0, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }
    }
}
