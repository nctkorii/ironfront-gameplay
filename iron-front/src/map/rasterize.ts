// Exact scanline polygon fill (even-odd, pixel-centre sampling). Used instead of
// canvas fills so there is no anti-aliasing to corrupt integer region ids.

export type Ring = ArrayLike<number>; // flat [x0, y0, x1, y1, ...] in pixel space

export function fillPolygon(
  rings: Ring[],
  width: number,
  height: number,
  out: Uint8Array | Uint16Array,
  value: number,
): void {
  let edgeCount = 0;
  for (const r of rings) edgeCount += r.length / 2;
  const x0 = new Float64Array(edgeCount);
  const y0 = new Float64Array(edgeCount);
  const dxdy = new Float64Array(edgeCount);
  const rowStart = new Int32Array(edgeCount);
  const rowEnd = new Int32Array(edgeCount);
  let n = 0;
  let minRow = Infinity;
  let maxRow = -Infinity;
  for (const r of rings) {
    const len = r.length / 2;
    for (let i = 0; i < len; i++) {
      const j = (i + 1) % len;
      let ax = r[i * 2], ay = r[i * 2 + 1];
      let bx = r[j * 2], by = r[j * 2 + 1];
      if (ay === by) continue;
      if (ay > by) {
        const tx = ax; ax = bx; bx = tx;
        const ty = ay; ay = by; by = ty;
      }
      // rows whose centre (y + 0.5) lies in [ay, by)
      const rs = Math.ceil(ay - 0.5);
      const re = Math.ceil(by - 0.5) - 1;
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
  if (n === 0) return;
  const r0 = Math.max(0, minRow);
  const r1 = Math.min(height - 1, maxRow);
  if (r1 < r0) return;

  // bucket edges by first row
  const order = new Int32Array(n);
  for (let i = 0; i < n; i++) order[i] = i;
  order.sort((a, b) => rowStart[a] - rowStart[b]);

  const active: number[] = [];
  const xs: number[] = [];
  let next = 0;
  for (let row = r0; row <= r1; row++) {
    while (next < n && rowStart[order[next]] <= row) {
      active.push(order[next]);
      next++;
    }
    // drop finished edges
    let w = 0;
    for (let k = 0; k < active.length; k++) {
      const e = active[k];
      if (rowEnd[e] >= row) active[w++] = e;
    }
    active.length = w;
    const yc = row + 0.5;
    xs.length = 0;
    for (let k = 0; k < active.length; k++) {
      const e = active[k];
      xs.push(x0[e] + (yc - y0[e]) * dxdy[e]);
    }
    xs.sort((a, b) => a - b);
    const base = row * width;
    for (let k = 0; k + 1 < xs.length; k += 2) {
      let xa = Math.ceil(xs[k] - 0.5);
      let xb = Math.ceil(xs[k + 1] - 0.5) - 1;
      if (xa < 0) xa = 0;
      if (xb > width - 1) xb = width - 1;
      for (let x = xa; x <= xb; x++) out[base + x] = value;
    }
  }
}
