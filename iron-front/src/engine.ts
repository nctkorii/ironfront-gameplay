// Bridge to the game engine, which runs in a Web Worker (see engine.worker.ts). Every call is JSON in, JSON out,
// answered asynchronously in the order it was made.

export class EngineError extends Error {
  constructor(message: string, public data?: unknown) {
    super(message);
  }
}

export interface CallResult<T> {
  ok: boolean;
  error?: string;
  data: T;
}

let worker: Worker | null = null;
let nextId = 1;
const waiting = new Map<number, { resolve: (v: any) => void; reject: (e: any) => void; method: string }>();
/** Milliseconds the engine spent on the last call of each method (for the performance overlay). */
export const engineMs: Record<string, number> = {};
let busy = 0;

/** Calls still waiting for an answer. */
export const engineBusy = () => busy;

export async function startEngine(): Promise<void> {
  if (worker) return;
  worker = new Worker(new URL('./engine.worker.ts', import.meta.url), { type: 'module' });
  worker.onmessage = (e: MessageEvent<{ id: number; data?: any; error?: string; ms?: number }>) => {
    const w = waiting.get(e.data.id);
    if (!w) return;
    waiting.delete(e.data.id);
    busy--;
    if (e.data.ms != null) engineMs[w.method] = e.data.ms;
    if (e.data.error) w.reject(new EngineError(e.data.error));
    else w.resolve(e.data.data);
  };
  worker.onerror = (e) => console.error('engine worker', e);
  await post('__start', {}, new URL('./', document.baseURI).href);
}

function post(method: string, args: object, base?: string): Promise<any> {
  if (!worker) return Promise.reject(new EngineError('The engine is not running.'));
  const id = nextId++;
  busy++;
  return new Promise((resolve, reject) => {
    waiting.set(id, { resolve, reject, method });
    worker!.postMessage({ id, method, args: JSON.stringify(args), base });
  });
}

/** A call whose failure is part of the answer (an order refused, with the reason). */
export async function tryCall<T>(method: string, args: object = {}): Promise<CallResult<T>> {
  const res = (await post(method, args)) as CallResult<T>;
  if (!res.ok && res.error && /Exception|Error:/.test(res.error)) console.error(`engine.${method}`, res.error);
  return res;
}

/** A call that must succeed. */
export async function call<T>(method: string, args: object = {}): Promise<T> {
  const res = await tryCall<T>(method, args);
  if (!res.ok) throw new EngineError(res.error ?? `${method} failed`, res.data);
  return res.data;
}
