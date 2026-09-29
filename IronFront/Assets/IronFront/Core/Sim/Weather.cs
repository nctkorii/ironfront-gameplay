using System;
using IronFront.Core.Util;

namespace IronFront.Core.Sim
{
    public enum Wx : byte { Clear, Overcast, Rain, Storm, Snow, Blizzard, Mud, Heat, Monsoon, Fog }

    /// <summary>
    /// Light-weight weather: fronts drift across a coarse grid every few days, shaped by latitude, season and terrain —
    /// winter snow and blizzards on the steppe, the spring and autumn mud of eastern Europe, the monsoon over southern
    /// Asia, desert heat. Deterministic (the same world always has the same weather), computed once a day.
    /// It slows marches, blunts attacks, grounds aircraft and scatters convoys.
    /// </summary>
    public static class Weather
    {
        public static readonly string[] Names = { "Clear", "Overcast", "Rain", "Storm", "Snow", "Blizzard", "Mud", "Heat", "Monsoon", "Fog" };

        /// <summary>Refresh every province's weather for today.</summary>
        public static void Update(GameState g)
        {
            for (int i = 1; i < g.Provinces.Length; i++)
            {
                var p = g.Provinces[i];
                p.Wx = (byte)At(g, p.Lat, p.Lon, p.Terrain);
            }
        }

        static double Noise(double lat, double lon, int k, int seed)
        {
            const double cell = 7;
            double x = (lon + 180) / cell, y = (lat + 90) / cell;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            double fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int wrap = (int)(360 / cell);
            double H(int xx, int yy) => Rng.Hash(((xx % wrap) + wrap) % wrap + k * 131, yy, seed);
            double a = H(x0, y0), b = H(x0 + 1, y0), c = H(x0, y0 + 1), d = H(x0 + 1, y0 + 1);
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        /// <summary>The weather at a place today (terrain 'W' for open sea).</summary>
        public static Wx At(GameState g, double lat, double lon, char terrain)
        {
            int day = g.Day;
            // fronts: blend two 3-day patterns, drifting east
            int k = day / 3;
            double f = (day % 3) / 3.0;
            double drift = day * 0.9;
            double wet = Noise(lat, lon - drift, k, g.Seed) * (1 - f) + Noise(lat, lon - drift, k + 1, g.Seed) * f;
            double cold = Noise(lat, lon - drift * 0.5, k, g.Seed + 7) * 0.5 + 0.5 * Noise(lat, lon - drift * 0.5, k + 1, g.Seed + 7);
            int m = g.Date.M;
            bool north = lat >= 0;
            // months of winter in each hemisphere: 0 (summer) .. 1 (deep winter)
            int wm = north ? m : (m + 6 - 1) % 12 + 1;
            double winter = wm == 12 || wm == 1 || wm == 2 ? 1 : wm == 11 || wm == 3 ? 0.55 : wm == 10 || wm == 4 ? 0.2 : 0;
            double alat = Math.Abs(lat);
            // continental interiors are colder than coasts (a rough stand-in for distance from the sea)
            bool continental = north && lon > 15 && lon < 135 && lat > 42;
            double chill = winter * Math.Max(0, Math.Min(1, (alat - 30) / 25)) + (continental ? winter * 0.25 : 0) + (terrain == 'M' ? 0.25 : 0) + (terrain == 'T' ? 0.35 : 0);
            // the rasputitsa: thaw and autumn rains turn the unpaved roads of eastern Europe and Russia to mud
            bool mudSeason = north && lat > 44 && lat < 66 && lon > 14 && lon < 65 && (m == 3 || m == 4 || m == 10 || m == 11);
            bool monsoon = north && lat > 5 && lat < 30 && lon > 68 && lon < 125 && m >= 6 && m <= 9;
            bool desert = terrain == 'D';
            if (monsoon && wet > 0.45) return wet > 0.8 ? Wx.Storm : Wx.Monsoon;
            if (desert) return m >= 5 && m <= 9 && north || !north && (m <= 3 || m >= 11) ? (wet > 0.7 ? Wx.Clear : Wx.Heat) : Wx.Clear;
            if (chill > 0.75 && wet > 0.55) return wet > 0.82 && chill > 0.95 ? Wx.Blizzard : Wx.Snow;
            if (mudSeason && wet > 0.5) return Wx.Mud;
            if (chill > 0.4 && wet > 0.72) return Wx.Snow;
            if (wet > 0.86) return Wx.Storm;
            if (wet > 0.66) return Wx.Rain;
            if (wet > 0.52) return cold > 0.75 && terrain != 'W' ? Wx.Fog : Wx.Overcast;
            return Wx.Clear;
        }

        /// <summary>Marching speed (unpaved routes suffer most in the mud).</summary>
        public static double Move(Wx w, bool paved) => w switch
        {
            Wx.Rain => 0.85,
            Wx.Storm => 0.7,
            Wx.Snow => 0.7,
            Wx.Blizzard => 0.45,
            Wx.Mud => paved ? 0.8 : 0.45,
            Wx.Heat => 0.85,
            Wx.Monsoon => paved ? 0.8 : 0.55,
            _ => 1,
        };

        /// <summary>Attack strength.</summary>
        public static double Attack(Wx w) => w switch
        {
            Wx.Rain => 0.9,
            Wx.Storm => 0.8,
            Wx.Snow => 0.85,
            Wx.Blizzard => 0.7,
            Wx.Mud => 0.8,
            Wx.Heat => 0.9,
            Wx.Monsoon => 0.8,
            Wx.Fog => 0.9,
            _ => 1,
        };

        /// <summary>Share of air sorties that can fly.</summary>
        public static double Air(Wx w) => w switch
        {
            Wx.Overcast => 0.8,
            Wx.Rain => 0.5,
            Wx.Storm => 0,
            Wx.Snow => 0.3,
            Wx.Blizzard => 0,
            Wx.Monsoon => 0.3,
            Wx.Fog => 0.2,
            _ => 1,
        };

        /// <summary>At sea: storms scatter convoys and hide them from raiders.</summary>
        public static double Sea(Wx w) => w == Wx.Storm ? 0.5 : w == Wx.Blizzard ? 0.5 : w == Wx.Fog ? 0.6 : w == Wx.Rain || w == Wx.Snow ? 0.85 : 1;

        public static Wx AtSea(GameState g, float x, float y)
        {
            Map.Projection.Unproject(x, y, out double lon, out double lat);
            return At(g, lat, lon, 'W');
        }
    }
}
