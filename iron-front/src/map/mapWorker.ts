// Web Worker: builds the province map off the main thread.
import topology from 'world-atlas/countries-50m.json';
import type { Topology } from 'topojson-specification';
import { generateMap } from './generate';
import { PROVINCES } from '../data/provinces';

self.onmessage = () => {
  const map = generateMap(
    topology as unknown as Topology,
    PROVINCES.map((p) => ({ lon: p.lon, lat: p.lat })),
    (stage) => self.postMessage({ type: 'progress', stage }),
  );
  const transfer: Transferable[] = [map.ids.buffer, map.renderIds.buffer, map.land.buffer, map.coast.buffer];
  for (const b of map.borders) transfer.push(b.pts.buffer);
  (self as unknown as Worker).postMessage({ type: 'done', map }, transfer);
};
