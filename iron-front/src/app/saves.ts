// Campaign saves: gzipped JSON in IndexedDB (a save is a megabyte or more of JSON — too much for localStorage's
// few megabytes once it has grown), with localStorage as the fallback where IndexedDB is unavailable.

const DB_NAME = 'iron-front';
const STORE = 'saves';

let dbp: Promise<IDBDatabase> | null = null;

function db(): Promise<IDBDatabase> {
  if (dbp) return dbp;
  dbp = new Promise((resolve, reject) => {
    const req = indexedDB.open(DB_NAME, 1);
    req.onupgradeneeded = () => req.result.createObjectStore(STORE);
    req.onsuccess = () => resolve(req.result);
    req.onerror = () => reject(req.error);
  });
  return dbp;
}

async function gzip(text: string): Promise<Blob> {
  const stream = new Blob([text]).stream().pipeThrough(new CompressionStream('gzip'));
  return new Response(stream).blob();
}

async function gunzip(blob: Blob): Promise<string> {
  const stream = blob.stream().pipeThrough(new DecompressionStream('gzip'));
  return new Response(stream).text();
}

function tx<T>(mode: IDBTransactionMode, f: (s: IDBObjectStore) => IDBRequest<T>): Promise<T> {
  return db().then(
    (d) =>
      new Promise<T>((resolve, reject) => {
        const t = d.transaction(STORE, mode);
        const r = f(t.objectStore(STORE));
        r.onsuccess = () => resolve(r.result);
        r.onerror = () => reject(r.error);
      }),
  );
}

/** Store a save under a key (compressed). Returns its compressed size in bytes. */
export async function putSave(key: string, json: string): Promise<number> {
  try {
    const blob = await gzip(json);
    await tx('readwrite', (s) => s.put(blob, key));
    try {
      localStorage.removeItem(key);
    } catch {
      /* ignore */
    }
    return blob.size;
  } catch (e) {
    // no IndexedDB (private windows in some browsers): fall back to localStorage
    localStorage.setItem(key, json);
    return json.length;
  }
}

export async function getSave(key: string): Promise<string | null> {
  try {
    const blob = await tx<Blob | undefined>('readonly', (s) => s.get(key) as IDBRequest<Blob | undefined>);
    if (blob) return await gunzip(blob);
  } catch {
    /* fall through to localStorage */
  }
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}
