// Bridge to the game engine: the Iron Front C# core compiled to WebAssembly (tools/Web), served from /engine.
// Every call is synchronous JSON in, JSON out.

interface Exports {
  Api: { Call(method: string, args: string): string };
}

let api: Exports['Api'] | null = null;

export class EngineError extends Error {
  constructor(message: string, public data?: unknown) {
    super(message);
  }
}

export async function startEngine(): Promise<void> {
  if (api) return;
  const url = new URL('engine/_framework/dotnet.js', document.baseURI).href;
  const { dotnet } = await import(/* @vite-ignore */ url);
  const runtime = await dotnet.withDiagnosticTracing(false).create();
  const exports: Exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  api = exports.Api;
}

export interface CallResult<T> {
  ok: boolean;
  error?: string;
  data: T;
}

/** A call whose failure is part of the answer (an order refused, with the reason). */
export function tryCall<T>(method: string, args: object = {}): CallResult<T> {
  if (!api) throw new EngineError('The engine is not running.');
  const res = JSON.parse(api.Call(method, JSON.stringify(args))) as CallResult<T>;
  if (!res.ok && res.error && /Exception|Error:/.test(res.error)) console.error(`engine.${method}`, res.error);
  return res;
}

/** A call that must succeed. */
export function call<T>(method: string, args: object = {}): T {
  const res = tryCall<T>(method, args);
  if (!res.ok) throw new EngineError(res.error ?? `${method} failed`, res.data);
  return res.data;
}
