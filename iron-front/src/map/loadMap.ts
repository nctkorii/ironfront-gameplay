import type { MapData } from './generate';

export function loadMap(onProgress: (stage: string) => void): Promise<MapData> {
  return new Promise((resolve, reject) => {
    const worker = new Worker(new URL('./mapWorker.ts', import.meta.url), { type: 'module' });
    worker.onmessage = (e) => {
      if (e.data.type === 'progress') onProgress(e.data.stage);
      else if (e.data.type === 'done') {
        worker.terminate();
        resolve(e.data.map as MapData);
      }
    };
    worker.onerror = (e) => reject(e);
    worker.postMessage({});
  });
}
