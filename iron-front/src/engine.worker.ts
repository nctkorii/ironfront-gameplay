/// <reference lib="webworker" />
// The game engine (the Iron Front C# core compiled to WebAssembly) runs here, off the main thread, so the map keeps
// drawing at full speed while days are simulated. Messages: { id, method, args } in; { id, data } or { id, error } out.

interface Api {
  Call(method: string, args: string): string;
}

let api: Api | null = null;
let ready: Promise<void> | null = null;

async function start(base: string) {
  const { dotnet } = await import(/* @vite-ignore */ base + 'engine/_framework/dotnet.js');
  const runtime = await dotnet.withDiagnosticTracing(false).create();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  api = exports.Api as Api;
}

self.onmessage = async (e: MessageEvent<{ id: number; method: string; args: string; base?: string }>) => {
  const { id, method, args, base } = e.data;
  try {
    if (method === '__start') {
      ready ??= start(base!);
      await ready;
      self.postMessage({ id, data: { ok: true, data: null } });
      return;
    }
    if (ready) await ready;
    if (!api) throw new Error('The engine is not running.');
    const t0 = performance.now();
    const json = api.Call(method, args);
    const data = JSON.parse(json);
    self.postMessage({ id, data, ms: performance.now() - t0 });
  } catch (err: any) {
    self.postMessage({ id, error: String(err?.message ?? err) });
  }
};
