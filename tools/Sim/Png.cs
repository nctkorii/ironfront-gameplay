using System;
using System.IO;
using System.IO.Compression;

namespace IronFront.Tools
{
    /// <summary>Minimal RGBA PNG writer for debug previews.</summary>
    public static class Png
    {
        static readonly uint[] Crc = MakeCrc();
        static uint[] MakeCrc()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        static void Chunk(Stream s, string type, byte[] data)
        {
            var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); s.Write(len, 0, 4);
            var td = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) td[i] = (byte)type[i];
            Array.Copy(data, 0, td, 4, data.Length);
            s.Write(td, 0, td.Length);
            uint c = 0xffffffff;
            foreach (var b in td) c = Crc[(c ^ b) & 0xff] ^ (c >> 8);
            var crc = BitConverter.GetBytes(c ^ 0xffffffff); Array.Reverse(crc); s.Write(crc, 0, 4);
        }

        public static void Write(string path, int w, int h, byte[] rgba)
        {
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, CompressionLevel.Fastest, true))
            {
                for (int y = 0; y < h; y++)
                {
                    z.WriteByte(0);
                    z.Write(rgba, y * w * 4, w * 4);
                }
            }
            using var f = File.Create(path);
            f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var ihdr = new byte[13];
            var wb = BitConverter.GetBytes(w); Array.Reverse(wb); Array.Copy(wb, 0, ihdr, 0, 4);
            var hb = BitConverter.GetBytes(h); Array.Reverse(hb); Array.Copy(hb, 0, ihdr, 4, 4);
            ihdr[8] = 8; ihdr[9] = 6;
            Chunk(f, "IHDR", ihdr);
            Chunk(f, "IDAT", ms.ToArray());
            Chunk(f, "IEND", new byte[0]);
        }
    }
}
