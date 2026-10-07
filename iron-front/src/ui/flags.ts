// Procedural flags from a tiny spec language (see data/nations.ts).

export function drawFlag(ctx: CanvasRenderingContext2D, spec: string, w: number, h: number) {
  const [kind, argStr = ''] = spec.includes(':') ? [spec.slice(0, spec.indexOf(':')), spec.slice(spec.indexOf(':') + 1)] : [spec, ''];
  const c = argStr.split(',').filter(Boolean);
  const rect = (x: number, y: number, rw: number, rh: number, col: string) => {
    ctx.fillStyle = col;
    ctx.fillRect(x, y, rw, rh);
  };
  const star = (cx: number, cy: number, r: number, col: string, points = 5) => {
    ctx.fillStyle = col;
    ctx.beginPath();
    for (let i = 0; i < points * 2; i++) {
      const a = (Math.PI / points) * i - Math.PI / 2;
      const rr = i % 2 ? r * 0.42 : r;
      ctx.lineTo(cx + Math.cos(a) * rr, cy + Math.sin(a) * rr);
    }
    ctx.closePath();
    ctx.fill();
  };
  ctx.save();
  switch (kind) {
    case 'h': {
      const n = c.length;
      c.forEach((col, i) => rect(0, (h * i) / n, w, h / n + 1, col));
      break;
    }
    case 'h3':
      rect(0, 0, w, h, c[0]);
      rect(0, h * 0.25, w, h * 0.5, c[1]);
      rect(0, h * 0.75, w, h * 0.25, c[2]);
      break;
    case 'h2':
      rect(0, 0, w, h * 0.5, c[0]);
      rect(0, h * 0.5, w, h * 0.25, c[1]);
      rect(0, h * 0.75, w, h * 0.25 + 1, c[2]);
      break;
    case 'v': {
      const n = c.length;
      c.forEach((col, i) => rect((w * i) / n, 0, w / n + 1, h, col));
      break;
    }
    case 'vs':
      rect(0, 0, w * 0.4, h, c[0]);
      rect(w * 0.4, 0, w * 0.6, h, c[1]);
      ctx.fillStyle = '#f6c700';
      ctx.beginPath();
      ctx.arc(w * 0.4, h / 2, h * 0.22, 0, Math.PI * 2);
      ctx.fill();
      break;
    case 'plain':
      rect(0, 0, w, h, c[0]);
      break;
    case 'cross':
      rect(0, 0, w, h, c[0]);
      rect(w * 0.42, h * 0.18, w * 0.16, h * 0.64, c[1]);
      rect(w * 0.26, h * 0.4, w * 0.48, h * 0.2, c[1]);
      break;
    case 'nordic':
      rect(0, 0, w, h, c[0]);
      rect(w * 0.28, 0, w * 0.16, h, c[1]);
      rect(0, h * 0.4, w, h * 0.2, c[1]);
      if (c[2]) {
        rect(w * 0.32, 0, w * 0.08, h, c[2]);
        rect(0, h * 0.45, w, h * 0.1, c[2]);
      }
      break;
    case 'disc':
      rect(0, 0, w, h, c[0]);
      ctx.fillStyle = c[1];
      ctx.beginPath();
      ctx.arc(w / 2, h / 2, h * 0.3, 0, Math.PI * 2);
      ctx.fill();
      break;
    case 'crescent':
      rect(0, 0, w, h, c[0]);
      ctx.fillStyle = c[1];
      ctx.beginPath();
      ctx.arc(w * 0.42, h / 2, h * 0.28, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = c[0];
      ctx.beginPath();
      ctx.arc(w * 0.48, h / 2, h * 0.23, 0, Math.PI * 2);
      ctx.fill();
      star(w * 0.62, h / 2, h * 0.12, c[1]);
      break;
    case 'union': {
      rect(0, 0, w, h, '#1f3f95');
      ctx.strokeStyle = '#f4f4f4';
      ctx.lineWidth = h * 0.2;
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.lineTo(w, h);
      ctx.moveTo(w, 0);
      ctx.lineTo(0, h);
      ctx.stroke();
      ctx.strokeStyle = '#d8283a';
      ctx.lineWidth = h * 0.07;
      ctx.stroke();
      rect(w * 0.42, 0, w * 0.16, h, '#f4f4f4');
      rect(0, h * 0.36, w, h * 0.28, '#f4f4f4');
      rect(w * 0.45, 0, w * 0.1, h, '#d8283a');
      rect(0, h * 0.41, w, h * 0.18, '#d8283a');
      break;
    }
    case 'usa':
      for (let i = 0; i < 13; i++) rect(0, (h * i) / 13, w, h / 13 + 1, i % 2 ? '#f4f4f4' : '#c8283a');
      rect(0, 0, w * 0.42, h * (7 / 13), '#2b3a82');
      for (let r = 0; r < 4; r++) for (let k = 0; k < 5; k++) star(w * 0.05 + k * w * 0.08, h * 0.07 + r * h * 0.12, h * 0.035, '#f4f4f4');
      break;
    case 'dragon':
      rect(0, 0, w, h, '#f2c230');
      ctx.strokeStyle = '#2c4fa0';
      ctx.lineWidth = h * 0.08;
      ctx.beginPath();
      ctx.moveTo(w * 0.15, h * 0.7);
      ctx.bezierCurveTo(w * 0.3, h * 0.2, w * 0.5, h * 0.9, w * 0.7, h * 0.35);
      ctx.stroke();
      ctx.fillStyle = '#d8283a';
      ctx.beginPath();
      ctx.arc(w * 0.12, h * 0.22, h * 0.1, 0, Math.PI * 2);
      ctx.fill();
      break;
    case 'greece':
      for (let i = 0; i < 9; i++) rect(0, (h * i) / 9, w, h / 9 + 1, i % 2 ? '#f4f4f4' : '#1f5fb0');
      rect(0, 0, w * 0.37, h * (5 / 9), '#1f5fb0');
      rect(w * 0.15, 0, w * 0.07, h * (5 / 9), '#f4f4f4');
      rect(0, h * (2 / 9), w * 0.37, h / 9, '#f4f4f4');
      break;
    case 'czech':
      rect(0, 0, w, h / 2, '#f4f4f4');
      rect(0, h / 2, w, h / 2, '#d7141a');
      ctx.fillStyle = '#11457e';
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.lineTo(w * 0.5, h / 2);
      ctx.lineTo(0, h);
      ctx.fill();
      break;
    case 'chile':
      rect(0, 0, w, h / 2, '#f4f4f4');
      rect(0, h / 2, w, h / 2, '#d52b1e');
      rect(0, 0, w * 0.33, h / 2, '#0039a6');
      star(w * 0.165, h * 0.25, h * 0.14, '#f4f4f4');
      break;
    case 'brazil':
      rect(0, 0, w, h, '#009c3b');
      ctx.fillStyle = '#ffdf00';
      ctx.beginPath();
      ctx.moveTo(w * 0.5, h * 0.1);
      ctx.lineTo(w * 0.92, h * 0.5);
      ctx.lineTo(w * 0.5, h * 0.9);
      ctx.lineTo(w * 0.08, h * 0.5);
      ctx.fill();
      ctx.fillStyle = '#002776';
      ctx.beginPath();
      ctx.arc(w / 2, h / 2, h * 0.22, 0, Math.PI * 2);
      ctx.fill();
      break;
    case 'liberia':
      for (let i = 0; i < 11; i++) rect(0, (h * i) / 11, w, h / 11 + 1, i % 2 ? '#f4f4f4' : '#bf0a30');
      rect(0, 0, w * 0.35, h * (5 / 11), '#002868');
      star(w * 0.175, h * 0.23, h * 0.14, '#f4f4f4');
      break;
    case 'transvaal':
      rect(0, 0, w, h / 3, '#d8283a');
      rect(0, h / 3, w, h / 3, '#f4f4f4');
      rect(0, (2 * h) / 3, w, h / 3, '#1f3f95');
      rect(0, 0, w * 0.3, h, '#138a3a');
      break;
    case 'roc': {
      // Blue Sky, White Sun and a Wholly Red Earth
      rect(0, 0, w, h, '#d8283a');
      rect(0, 0, w * 0.5, h * 0.5, '#1f3f95');
      const cx = w * 0.25, cy = h * 0.25, r = h * 0.19;
      ctx.fillStyle = '#f4f4f4';
      ctx.beginPath();
      for (let i = 0; i < 24; i++) {
        const a = (Math.PI / 12) * i - Math.PI / 2;
        const rr = i % 2 ? r * 0.62 : r;
        ctx.lineTo(cx + Math.cos(a) * rr, cy + Math.sin(a) * rr);
      }
      ctx.closePath();
      ctx.fill();
      ctx.fillStyle = '#1f3f95';
      ctx.beginPath();
      ctx.arc(cx, cy, r * 0.5, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#f4f4f4';
      ctx.beginPath();
      ctx.arc(cx, cy, r * 0.42, 0, Math.PI * 2);
      ctx.fill();
      break;
    }
    case 'star':
      // a field with a large star in the hoist corner (the Communist banner)
      rect(0, 0, w, h, c[0]);
      star(w * 0.2, h * 0.3, h * 0.2, c[1]);
      break;
    case 'cstar':
      rect(0, 0, w, h, c[0]);
      star(w / 2, h / 2, h * 0.32, c[1]);
      break;
    case 'nko':
      rect(0, 0, w, h, '#024fa2');
      rect(0, h * 0.17, w, h * 0.66, '#f4f4f4');
      rect(0, h * 0.21, w, h * 0.58, '#ed1c27');
      ctx.fillStyle = '#f4f4f4';
      ctx.beginPath();
      ctx.arc(w * 0.34, h / 2, h * 0.2, 0, Math.PI * 2);
      ctx.fill();
      star(w * 0.34, h / 2, h * 0.19, '#ed1c27');
      break;
    case 'manchukuo':
      // yellow, with the four colours in the canton
      rect(0, 0, w, h, '#f3c522');
      rect(0, 0, w / 3, h / 8, '#d8283a');
      rect(0, h / 8, w / 3, h / 8, '#1f3f95');
      rect(0, h / 4, w / 3, h / 8, '#f4f4f4');
      rect(0, (h * 3) / 8, w / 3, h / 8, '#161616');
      break;
    case 'korea': {
      rect(0, 0, w, h, '#f4f4f4');
      const cx = w / 2, cy = h / 2, r = h * 0.24;
      ctx.fillStyle = '#c60c30';
      ctx.beginPath();
      ctx.arc(cx, cy, r, Math.PI * 0.85, Math.PI * 1.85);
      ctx.fill();
      ctx.fillStyle = '#003478';
      ctx.beginPath();
      ctx.arc(cx, cy, r, Math.PI * 1.85, Math.PI * 2.85);
      ctx.fill();
      // the four trigrams
      ctx.fillStyle = '#161616';
      for (const [tx, ty, rot] of [[0.18, 0.2, 0.6], [0.82, 0.8, 0.6], [0.82, 0.2, -0.6], [0.18, 0.8, -0.6]]) {
        ctx.save();
        ctx.translate(w * tx, h * ty);
        ctx.rotate(rot);
        for (let k = -1; k <= 1; k++) ctx.fillRect(-h * 0.08, k * h * 0.05 - h * 0.015, h * 0.16, h * 0.03);
        ctx.restore();
      }
      break;
    }
    case 'tibet': {
      // rays of red and blue from a white snow mountain, the sun rising over it
      rect(0, 0, w, h, '#1f3f95');
      const ox = w / 2, oy = h * 0.62;
      for (let i = 0; i < 12; i++) {
        if (i % 2) continue;
        const a0 = (Math.PI * 2 * i) / 12, a1 = (Math.PI * 2 * (i + 1)) / 12;
        ctx.fillStyle = '#d8283a';
        ctx.beginPath();
        ctx.moveTo(ox, oy);
        ctx.lineTo(ox + Math.cos(a0) * w, oy + Math.sin(a0) * w);
        ctx.lineTo(ox + Math.cos(a1) * w, oy + Math.sin(a1) * w);
        ctx.fill();
      }
      ctx.fillStyle = '#f3c522';
      ctx.beginPath();
      ctx.arc(ox, oy, h * 0.16, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#f4f4f4';
      ctx.beginPath();
      ctx.moveTo(w * 0.12, h);
      ctx.lineTo(w / 2, h * 0.55);
      ctx.lineTo(w * 0.88, h);
      ctx.fill();
      break;
    }
    case 'phi':
      rect(0, 0, w, h / 2, '#0038a8');
      rect(0, h / 2, w, h / 2, '#ce1126');
      ctx.fillStyle = '#f4f4f4';
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.lineTo(w * 0.43, h / 2);
      ctx.lineTo(0, h);
      ctx.fill();
      ctx.fillStyle = '#fcd116';
      ctx.beginPath();
      ctx.arc(w * 0.15, h / 2, h * 0.1, 0, Math.PI * 2);
      ctx.fill();
      break;
    default:
      rect(0, 0, w, h, '#888');
  }
  ctx.restore();
}

const cache = new Map<string, string>();
export function flagURL(spec: string, w = 60, h = 40): string {
  const key = `${spec}|${w}x${h}`;
  let url = cache.get(key);
  if (url) return url;
  const cv = document.createElement('canvas');
  cv.width = w;
  cv.height = h;
  drawFlag(cv.getContext('2d')!, spec, w, h);
  url = cv.toDataURL();
  cache.set(key, url);
  return url;
}

export function flagCanvas(spec: string, w = 96, h = 64): HTMLCanvasElement {
  const cv = document.createElement('canvas');
  cv.width = w;
  cv.height = h;
  drawFlag(cv.getContext('2d')!, spec, w, h);
  return cv;
}
