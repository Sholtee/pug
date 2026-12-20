/********************************************************************************
* index.ts                                                                      *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
import { randomUUID } from "node:crypto";
import { fileURLToPath } from "node:url";
import { connectHost, type Connection } from "./connection.js";
import type { RpcMethods } from "./rpc.js";

export { RpcError } from "./connection.js";

type CompileResult = RpcMethods["compiler.compileFile"]["result"];
export type Diagnostic = CompileResult["diagnostics"][number];
export type CompilerOptions = Partial<RpcMethods["compiler.create"]["params"]>;
export type RenderOptions = Pick<RpcMethods["compilation.render"]["params"], "prettyPrint" | "outputPath">;
export type JsonValue = null | boolean | number | string | readonly JsonValue[] | JsonObject;
export type JsonObject = { readonly [key: string]: JsonValue };

export interface ClientOptions {
  pipeNameSuffix?: string;
  /** Executable and optional arguments used to launch the IPC host. */
  hostCommand?: readonly string[];
}

export interface Client {
  createCompiler(options?: CompilerOptions): Promise<Compiler>;
  /** Drain outstanding requests and wait for the owned host to exit. */
  close(): Promise<void>;
}

export interface Compiler {
  /** Compile a template or reject with CompilationError containing its diagnostics. */
  compileFile(path: string): Promise<Compilation>;
  release(): Promise<null>;
}

export interface Compilation {
  readonly diagnostics: Diagnostic[];
  /** Return HTML, or the resolved destination when outputPath is supplied. */
  render(data?: JsonObject, options?: RenderOptions): Promise<string>;
  release(): Promise<null>;
}

const bundledHost: string = fileURLToPath(new URL("./host/Pug.Tooling.Ipc.dll", import.meta.url));

export class CompilationError extends Error {
  readonly diagnostics: Diagnostic[];

  constructor(diagnostics: Diagnostic[]) {
    super("Template compilation failed");
    this.name = "CompilationError";
    this.diagnostics = diagnostics;
  }
}

/** Start a local host and connect a client that owns its lifetime. */
export async function createClient({ pipeNameSuffix = randomUUID(), hostCommand = ["dotnet", bundledHost] }: ClientOptions = {}): Promise<Client> {
  const connection: Connection = await connectHost(hostCommand, pipeNameSuffix);
  return {
    async createCompiler({ workingDirectory = process.cwd(), languageVersion, filterProviders } = {}) {
      const result: RpcMethods["compiler.create"]["result"] = await connection.request("compiler.create", { workingDirectory, languageVersion, filterProviders });
      return compiler(connection, result.compilerHandle);
    },
    close: connection.close,
  };
}

function compiler(connection: Connection, handle: number): Compiler {
  return {
    async compileFile(path) {
      const result: CompileResult = await connection.request("compiler.compileFile", { handle, path });
      return compilation(connection, result);
    },
    release() {
      return connection.request("handle.release", { handle });
    },
  };
}

function compilation(connection: Connection, { compilationHandle: handle, diagnostics }: CompileResult): Compilation {
  if (handle === null)
    throw new CompilationError(diagnostics);

  return {
    diagnostics,
    async render(data, { prettyPrint, outputPath } = {}) {
      const { html, outputPath: resolvedPath }: RpcMethods["compilation.render"]["result"] = await connection.request("compilation.render", { handle, data, prettyPrint, outputPath });
      return html ?? resolvedPath;
    },
    release() {
      return connection.request("handle.release", { handle });
    },
  };
}
