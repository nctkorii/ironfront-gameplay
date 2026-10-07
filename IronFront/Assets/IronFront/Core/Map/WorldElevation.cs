using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace IronFront.Core.Map
{
    /// <summary>
    /// Real elevation (NOAA ETOPO 2022 surface) in whole metres: positive on land (ice surface in Greenland and
    /// Antarctica), negative on the sea floor. A grid round the whole Earth wraps in longitude; a regional one clamps.
    /// </summary>
    public sealed class WorldElevation
    {
        const string Magic = "IFELEV1";
        public int W, H;           // 4320 × 2160 for the world at 5′
        public double Lon0, Lat0;  // centre of cell (0, 0): westernmost column, southernmost row
        public double Step;        // degrees per cell
        public short[] Z;          // row 0 = south

        /// <summary>Bilinear sample in metres.</summary>
        public float Sample(double lon, double lat)
        {
            double fx = (lon - Lon0) / Step, fy = (lat - Lat0) / Step;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            float tx = (float)(fx - x0), ty = (float)(fy - y0);
            bool global = W * Step >= 359.99;
            float At(int x, int y)
            {
                x = global ? ((x % W) + W) % W : Math.Max(0, Math.Min(W - 1, x));
                y = Math.Max(0, Math.Min(H - 1, y));
                return Z[y * W + x];
            }
            float a = At(x0, y0), b = At(x0 + 1, y0), c = At(x0, y0 + 1), d = At(x0 + 1, y0 + 1);
            return (a + (b - a) * tx) * (1 - ty) + (c + (d - c) * tx) * ty;
        }

        public byte[] Save()
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);
            bw.Write(Encoding.ASCII.GetBytes(Magic));
            bw.Write(W); bw.Write(H); bw.Write(Lon0); bw.Write(Lat0); bw.Write(Step);
            var raw = new byte[Z.Length * 2];
            Buffer.BlockCopy(Z, 0, raw, 0, raw.Length);
            using var comp = new MemoryStream();
            using (var ds = new DeflateStream(comp, CompressionLevel.Optimal, true)) ds.Write(raw, 0, raw.Length);
            bw.Write(raw.Length);
            bw.Write((int)comp.Length);
            bw.Write(comp.GetBuffer(), 0, (int)comp.Length);
            bw.Flush();
            return ms.ToArray();
        }

        public static WorldElevation Load(byte[] data)
        {
            using var ms = new MemoryStream(data);
            using var br = new BinaryReader(ms);
            if (Encoding.ASCII.GetString(br.ReadBytes(Magic.Length)) != Magic) throw new InvalidDataException("Not an Iron Front elevation file");
            var e = new WorldElevation { W = br.ReadInt32(), H = br.ReadInt32(), Lon0 = br.ReadDouble(), Lat0 = br.ReadDouble(), Step = br.ReadDouble() };
            int rawLen = br.ReadInt32(), compLen = br.ReadInt32();
            var raw = new byte[rawLen];
            using (var ds = new DeflateStream(new MemoryStream(br.ReadBytes(compLen)), CompressionMode.Decompress))
            {
                int off = 0;
                while (off < rawLen) { int n = ds.Read(raw, off, rawLen - off); if (n <= 0) break; off += n; }
            }
            e.Z = new short[e.W * e.H];
            Buffer.BlockCopy(raw, 0, e.Z, 0, rawLen);
            return e;
        }
    }
}
