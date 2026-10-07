// The world map baked by the tools (`npm run map` → tools/Sim webmap): province rasters, the coast field,
// real elevation and painted land colours (map.bin.gz), and province geometry, borders and rivers (meta.json.gz).
// The map is a Miller projection; a world map wraps east–west, a regional one (East Asia) does not (meta.wraps).

export interface GeoProvince {
  id: number;
  seedX: number;
  seedY: number;
  area: number;
  cx: number;
  cy: number;
  poleX: number;
  poleY: number;
  minX: number;
  minY: number;
  maxX: number;
  maxY: number;
  coastal: boolean;
  neighbors: number[];
  straits: number[];
  samples: number[];
  meanHeight: number;
}

export interface Border {
  a: number;
  b: number;
  pts: Float32Array;
}

export interface River {
  name: string;
  rank: number;
  pts: Float32Array;
}

export interface MapData {
  width: number;
  height: number;
  ids: Uint16Array;
  renderIds: Uint16Array;
  coast: Uint8Array;
  coastW: number;
  coastH: number;
  /** Heightmap in metres (half the map's resolution); land ≥ 3 m, sea floor negative. */
  heights: Int16Array;
  heightW: number;
  heightH: number;
  /** Painted land colours, RGB at the heightmap's resolution. */
  paint: Uint8Array;
  provinces: (GeoProvince | null)[];
  borders: Border[];
  rivers: River[];
  /** Surveyed road routes between neighbouring provinces' seats (map px, from the lower id to the higher), by pair key. */
  routes: Map<number, Float32Array>;
  /** The raw metadata JSON, handed to the engine so it can rebuild the province graph. */
  metaJson: string;
}

// ---- the grid ------------------------------------------------------------------------------------

export let MAP_W = 4096;
export let MAP_H = 2900;
export let WORLD_PER_PX = 0.1;
export let WORLD_W = MAP_W * WORLD_PER_PX;
export let WORLD_H = MAP_H * WORLD_PER_PX;
/** Whether the map wraps east–west (a world map) or ends at its frame (a regional map). */
export let WRAPS = true;
/** The map's frame: west and east longitude, top and bottom latitude (Miller cylindrical). */
export let FRAME: [number, number, number, number] = [-180, 180, 80, -58];

function setGrid(w: number, h: number, worldPerPx: number, wraps: boolean, frame?: number[]) {
  WRAPS = wraps;
  if (frame && frame.length === 4) FRAME = [frame[0], frame[1], frame[2], frame[3]];
  MAP_W = w;
  MAP_H = h;
  WORLD_PER_PX = worldPerPx;
  WORLD_W = w * worldPerPx;
  WORLD_H = h * worldPerPx;
}

/** Map pixel → world (x, z); x runs east, z runs south, the map is centred on the origin. */
export function pxToWorld(px: number, py: number): [number, number] {
  return [px * WORLD_PER_PX - WORLD_W / 2, py * WORLD_PER_PX - WORLD_H / 2];
}

/** World (x, z) → map pixel, with x wrapped onto the map (a regional map is clamped to its edges instead). */
export function worldToPx(x: number, z: number): [number, number] {
  let px = (x + WORLD_W / 2) / WORLD_PER_PX;
  px = WRAPS ? ((px % MAP_W) + MAP_W) % MAP_W : Math.min(MAP_W - 0.001, Math.max(0, px));
  return [px, (z + WORLD_H / 2) / WORLD_PER_PX];
}

/** Wrap a world x into [-W/2, W/2) (unchanged on a regional map). */
export function wrapX(x: number) {
  if (!WRAPS) return x;
  return ((((x + WORLD_W / 2) % WORLD_W) + WORLD_W) % WORLD_W) - WORLD_W / 2;
}

/** The copy of world x nearest to `ref` (so objects follow the camera across the date line). */
export function nearestCopy(x: number, ref: number) {
  if (!WRAPS) return x;
  return x + Math.round((ref - x) / WORLD_W) * WORLD_W;
}

/** A map pixel column brought onto the map: wrapped round a world map, clamped to a regional map's edges. */
export function colPx(px: number) {
  return WRAPS ? ((px % MAP_W) + MAP_W) % MAP_W : Math.min(MAP_W - 0.001, Math.max(0, px));
}

/** The horizontal offsets the world is drawn at: west, centre and east on a wrapping map, once on a regional one. */
export const copies = () => (WRAPS ? [-WORLD_W, 0, WORLD_W] : [0]);

// ---- geography ----------------------------------------------------------------------------------------

const DEG = Math.PI / 180;
const millerY = (lat: number) => 1.25 * Math.log(Math.tan(Math.PI / 4 + 0.4 * lat * DEG));
/** Map pixels per radian of longitude. */
const pxPerRad = () => MAP_W / ((FRAME[1] - FRAME[0]) * DEG);

/** Longitude and latitude → map pixel. */
export function lonLatToPx(lon: number, lat: number): [number, number] {
  return [((lon - FRAME[0]) / (FRAME[1] - FRAME[0])) * MAP_W, (millerY(FRAME[2]) - millerY(Math.max(-89, Math.min(89, lat)))) * pxPerRad()];
}

/** Latitude of a map row. */
export function latOfPx(py: number) {
  const my = millerY(FRAME[2]) - py / pxPerRad();
  return (Math.atan(Math.exp(my / 1.25)) - Math.PI / 4) / 0.4 / DEG;
}

/** Longitude of a map column. */
export const lonOfPx = (px: number) => FRAME[0] + (px / MAP_W) * (FRAME[1] - FRAME[0]);

/** Kilometres per map pixel along the equator (shrinking with the cosine of the latitude elsewhere). */
export const kmPerPxEquator = () => (40075 * (FRAME[1] - FRAME[0])) / 360 / MAP_W;

/** Key of an unordered pair of provinces. */
export const pairKey = (a: number, b: number) => (a < b ? a * 65536 + b : b * 65536 + a);

// ---- loading ----------------------------------------------------------------------------------------

async function fetchBytes(url: string): Promise<Uint8Array> {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`Could not load ${url} (${res.status})`);
  const buf = new Uint8Array(await res.arrayBuffer());
  // some servers decompress .gz for us; only inflate if the gzip magic is still there
  if (buf[0] === 0x1f && buf[1] === 0x8b) {
    const stream = new Blob([buf]).stream().pipeThrough(new DecompressionStream('gzip'));
    return new Uint8Array(await new Response(stream).arrayBuffer());
  }
  return buf;
}

export async function loadWorld(stage: (s: string) => void): Promise<MapData> {
  const base = new URL('data/', document.baseURI).href;
  stage('Surveying the world');
  const [bin, metaBytes] = await Promise.all([fetchBytes(base + 'map.bin.gz'), fetchBytes(base + 'meta.json.gz')]);
  stage('Charting the frontiers');
  const magic = new TextDecoder().decode(bin.subarray(0, 7));
  if (magic !== 'IFMAP02') throw new Error('Unexpected map data format — run `npm run map`');
  const dv = new DataView(bin.buffer, bin.byteOffset, bin.byteLength);
  let o = 7;
  const i32 = () => {
    const v = dv.getInt32(o, true);
    o += 4;
    return v;
  };
  const W = i32(), H = i32(), RW = i32(), RH = i32();
  const u16 = (n: number) => {
    const a = new Uint16Array(n);
    new Uint8Array(a.buffer).set(bin.subarray(o, o + n * 2));
    o += n * 2;
    return a;
  };
  const ids = u16(W * H);
  const renderIds = u16(W * H);
  const CW = i32(), CH = i32();
  const coast = bin.slice(o, o + CW * CH * 2);
  o += CW * CH * 2;
  o += RW * RH * 2; // the old relief texture (not used by the 3D terrain)
  const HW = i32(), HH = i32();
  const heights = new Int16Array(HW * HH);
  new Uint8Array(heights.buffer).set(bin.subarray(o, o + HW * HH * 2));
  o += HW * HH * 2;
  const paint = bin.slice(o, o + HW * HH * 3);
  const metaJson = new TextDecoder().decode(metaBytes);
  const meta = JSON.parse(metaJson);
  setGrid(W, H, meta.worldPerPx, meta.wraps !== false, meta.frame);
  return {
    width: W,
    height: H,
    ids,
    renderIds,
    coast,
    coastW: CW,
    coastH: CH,
    heights,
    heightW: HW,
    heightH: HH,
    paint,
    provinces: meta.provinces,
    borders: meta.borders.map((b: any) => ({ a: b.a, b: b.b, pts: new Float32Array(b.pts) })),
    rivers: meta.rivers.map((r: any) => ({ name: r.name, rank: r.rank, pts: new Float32Array(r.pts) })),
    routes: new Map<number, Float32Array>((meta.routes ?? []).map((r: number[]) => [pairKey(r[0], r[1]), new Float32Array(r.slice(2))])),
    metaJson,
  };
}
