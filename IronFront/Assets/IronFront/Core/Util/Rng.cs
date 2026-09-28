namespace IronFront.Core.Util
{
    /// <summary>Deterministic mulberry32 generator. The state lives in the game state so saves replay identically.</summary>
    public static class Rng
    {
        public static double Next(ref int state)
        {
            unchecked
            {
                int a = state + 0x6d2b79f5;
                state = a;
                uint t = (uint)a;
                t = (t ^ (t >> 15)) * (1u | (uint)a);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>Stateless hash of two ints into [0,1).</summary>
        public static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 2147483647;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                h ^= (int)((uint)h >> 16);
                return (uint)h / 4294967296.0;
            }
        }
    }

    /// <summary>Small seeded generator for one-off procedural work (not saved).</summary>
    public sealed class Random32
    {
        int _state;
        public Random32(int seed) { _state = seed; }
        public double Next() => Rng.Next(ref _state);
        public double Range(double a, double b) => a + (b - a) * Next();
        public int Int(int max) => (int)(Next() * max);
    }
}
