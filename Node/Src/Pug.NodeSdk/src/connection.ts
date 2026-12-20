/********************************************************************************
* connection.ts                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Starts the IPC host and matches RPC replies to pending requests. *
********************************************************************************/
import { spawn, type ChildProcess, type ChildProcessByStdio } from "node:child_process";
import { once } from "node:events";
import { createConnection, type Socket } from "node:net";
import { createInterface, type Interface } from "node:readline";
import type { Readable } from "node:stream";
import { encodeRequest, readReplies } from "./framing.js";
import type { RpcErrorDetails, RpcMethods, RpcReply, RpcRequest } from "./rpc.js";

export interface Connection {
  request<M extends keyof RpcMethods>(method: M, params: RpcMethods[M]["params"]): Promise<RpcMethods[M]["result"]>;
  close(): Promise<void>;
}

export class RpcError extends Error {
  readonly code: number;
  readonly data: unknown;

  constructor({ code, message, data }: RpcErrorDetails) {
    super(message);
    this.name = "RpcError";
    this.code = code;
    this.data = data;
  }
}

export async function connectHost(hostCommand: readonly string[], suffix: string): Promise<Connection> {
  if (!Array.isArray(hostCommand) || !hostCommand.length)
    throw new TypeError("hostCommand must contain an executable and its optional arguments.");

  const
    [executable, ...args]: readonly string[] = hostCommand,
    // Ignore stdin because requests use the socket. Pipe stdout for the READY line and stderr for diagnostics.
    child: ChildProcessByStdio<null, Readable, Readable> = spawn(executable, [...args, suffix], { stdio: ["ignore", "pipe", "pipe"], windowsHide: true });
  let stderr: string = "";
  child.stderr.setEncoding("utf8").on("data", chunk => {
    // Keep the last 8,192 UTF-16 code units so exit errors include recent diagnostics without retaining the full log.
    stderr = (stderr + chunk).slice(-8192);
  });
  const
    completed: Promise<void> = new Promise((resolve, reject) => {
      child.once("error", reject);
      child.once("close", (code, signal) => {
        if (code === 0)
          resolve();
        else
          reject(new Error(`IPC host exited (${signal ?? `code ${code}`}). ${stderr.trim()}`.trimEnd()));
      });
    }),
    exited: Promise<never> = completed.then(() => { throw new Error("IPC host exited."); }),
    lines: Interface = createInterface({ input: child.stdout, crlfDelay: Infinity });
  let socket: Socket | undefined;
  try {
    const
      // Wait for the first line or throw on host exit
      [line]: string[] = await Promise.race([once(lines, "line"), exited]),
      endpoint: string | undefined = /^READY (?<endpoint>.+)$/s.exec(line)?.groups?.endpoint;
    if (!endpoint)
      throw new Error(`Unexpected IPC host readiness line: ${line}`);

    socket = createConnection(endpoint);
    await Promise.race([once(socket, "connect"), exited]);
    return openSession(socket, child, completed, exited);
  } catch (error) {
    socket?.destroy();
    child.kill();
    await completed.catch(() => {});
    throw error;
  } finally {
    // Only the READY line is needed. Keep draining stdout so a full pipe cannot block the host.
    lines.close();
    child.stdout.resume();
  }
}

interface PendingCall {
  resolve(value: unknown): void;
  reject(error: Error): void;
}

function isDefined<T>(value: T | undefined): value is T {
  return value !== undefined;
}

function openSession(socket: Socket, child: ChildProcess, completed: Promise<void>, exited: Promise<never>): Connection {
  const pending: Map<string, PendingCall> = new Map();
  let
    nextId: bigint = 0n,
    closed: Error | undefined;

  receive().catch(error => {
    if (!closed || pending.size > 0) {
      disconnect(error);
      child.kill();
    }
  });

  exited.catch(disconnect);

  return {
    async request<M extends keyof RpcMethods>(method: M, params: RpcMethods[M]["params"]) {
      if (closed)
        throw closed;

      const
        envelope: RpcRequest & { id: string } = { jsonrpc: "2.0", id: String(++nextId), method, params },
        frame: string = encodeRequest(envelope);

      // The reply ID associates a decoded JSON result with the originating method.
      return new Promise<unknown>((resolve, reject) => {
        socket.write(frame);
        pending.set(envelope.id, { resolve, reject });
      }) as Promise<RpcMethods[M]["result"]>;
    },

    close() {
      if (!closed) {
        closed = new Error("IPC client is closed.");
        if (pending.size === 0)
          socket.destroy();
      }
      return completed;
    },
  };

  // Reject all pending requests and close the socket when the host exits or the connection fails.
  function disconnect(error: Error) {
    closed ??= error;
    for (const { reject } of pending.values())
      reject(error);
    pending.clear();
    socket.destroy();
  }

  // Listen for replies until the connection closes, even when no requests are pending.
  // Match replies by request ID. After close() is called, keep reading until all pending calls settle.
  async function receive() {
    for await (const reply of readReplies(socket)) {
      const { id, error, result }: RpcReply = reply ?? {};
      let call: PendingCall | undefined;
      // A reply must match a pending request and contain exactly one of result or error.
      // JSON cannot encode undefined, and null is a valid result.
      if (id === null || !(call = pending.get(id)) || isDefined(error) === isDefined(result))
        throw new Error("Invalid or unmatched IPC reply.");

      if (isDefined(error))
        call.reject(new RpcError(error));
      else
        call.resolve(result);
      pending.delete(id);
      if (closed && pending.size === 0)
        return; // Leaving the socket iterator closes both sides of the pipe.
    }
    disconnect(new Error("IPC host disconnected."));
  }
}
