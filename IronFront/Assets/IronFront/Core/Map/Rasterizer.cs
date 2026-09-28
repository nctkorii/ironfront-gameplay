using System;
using System.Collections.Generic;

namespace IronFront.Core.Map
{
    /// <summary>Exact scanline polygon fill (even-odd, pixel-centre sampling) — no anti-aliasing to corrupt ids.</summary>
    public static class Rasterizer
    {
        public static void FillPolygon(List<double[]> rings, int width, int height, byte[] outBuf, byte value)
        {
            int edgeCount = 0;
            foreach (var r in rings) edgeCount += r.Length / 2;
            var x0 = new double[edgeCount];
            var y0 = new double[edgeCount];
            var dxdy = new double[edgeCount];
            var rowStart = new int[edgeCount];
            var rowEnd = new int[edgeCount];
            int n = 0;
            int minRow = int.MaxValue, maxRow = int.MinValue;
            foreach (var r in rings)
            {
                int len = r.Length / 2;
                for (int i = 0; i < len; i++)
                {
                    int j = (i + 1) % len;
                    double ax = r[i * 2], ay = r[i * 2 + 1], bx = r[j * 2], by = r[j * 2 + 1];
                    if (ay == by) continue;
                    if (ay > by)
                    {
                        (ax, bx) = (bx, ax);
                        (ay, by) = (by, ay);
                    }
                    int rs = (int)Math.Ceiling(ay - 0.5);
                    int re = (int)Math.Ceiling(by - 0.5) - 1;
                    if (re < rs) continue;
                    x0[n] = ax;
                    y0[n] = ay;
                    dxdy[n] = (bx - ax) / (by - ay);
                    rowStart[n] = rs;
                    rowEnd[n] = re;
                    if (rs < minRow) minRow = rs;
                    if (re > maxRow) maxRow = re;
                    n++;
                }
            }
            if (n == 0) return;
            int r0 = Math.Max(0, minRow), r1 = Math.Min(height - 1, maxRow);
            if (r1 < r0) return;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => rowStart[a].CompareTo(rowStart[b]));
            var active = new List<int>();
            var xs = new List<double>();
            int next = 0;
            for (int row = r0; row <= r1; row++)
            {
                while (next < n && rowStart[order[next]] <= row) active.Add(order[next++]);
                active.RemoveAll(e => rowEnd[e] < row);
                double yc = row + 0.5;
                xs.Clear();
                foreach (int e in active) xs.Add(x0[e] + (yc - y0[e]) * dxdy[e]);
                xs.Sort();
                int b = row * width;
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int xa = (int)Math.Ceiling(xs[k] - 0.5);
                    int xb = (int)Math.Ceiling(xs[k + 1] - 0.5) - 1;
                    if (xa < 0) xa = 0;
                    if (xb > width - 1) xb = width - 1;
                    for (int x = xa; x <= xb; x++) outBuf[b + x] = value;
                }
            }
        }
    }
}
