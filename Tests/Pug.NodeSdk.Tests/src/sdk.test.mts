/********************************************************************************
* sdk.test.mts                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
import assert from "node:assert/strict";
import { dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { afterEach, beforeAll, beforeEach, describe, expect, test, vi, type Mock } from "vitest";
import { importModule } from "./bundle.mjs";

import type * as Transport from "../../../Src/Pug.NodeSdk/src/connection.mjs";
import type * as SDK from "../../../Src/Pug.NodeSdk/src/index.mjs";

describe("Node SDK", () => {
  const
    directory: string = dirname(fileURLToPath(import.meta.url)),
    warning: SDK.Diagnostic = { severity: "warning", code: "CS0168", message: "Unused variable", location: { line: 2, column: 5 }, document: null };

  let
    sdk: typeof SDK,
    transport: typeof Transport,
    request: Mock<Transport.Connection["request"]>,
    close: Mock<Transport.Connection["close"]>,
    client: SDK.Client;

  beforeAll(async () => {
    transport = await importModule("connection.mjs");
    sdk = await importModule("index.mjs");
  });

  beforeEach(async () => {
    request = vi.fn<Transport.Connection["request"]>();
    close = vi.fn<Transport.Connection["close"]>().mockResolvedValue(undefined);
    vi.spyOn(transport, "connectHost").mockResolvedValue({ request, close });
    client = await sdk.createClient();
  });

  afterEach(() => vi.restoreAllMocks());

  test("should use the current working directory at compiler creation time", async ({ onTestFinished }) => {
    const original: string = process.cwd();
    onTestFinished(() => process.chdir(original));
    process.chdir(directory);
    await createCompiler();
    expect(request).toHaveBeenCalledWith("compiler.create", { workingDirectory: directory });
  });

  test("should forward explicit compiler options to the host", async () => {
    const settings: SDK.CompilerOptions = { workingDirectory: directory, languageVersion: "12.0", filterProviders: ["filters.dll, Filters"] };
    request.mockResolvedValueOnce({ compilerHandle: 1 });
    await client.createCompiler(settings);
    expect(request).toHaveBeenCalledWith("compiler.create", settings);
  });

  test("should propagate the connection error when compiler creation fails", async () => {
    const error: Error = new Error("Request failed");
    request.mockRejectedValueOnce(error);
    await expect(client.createCompiler()).rejects.toBe(error);
  });

  test("should expose warnings on a successful compilation", async () => {
    const compiler: SDK.Compiler = await createCompiler();
    request.mockResolvedValueOnce({ compilationHandle: 2, diagnostics: [warning] });
    const greeting: SDK.Compilation = await compiler.compileFile("greeting.pug");
    expect(request).toHaveBeenLastCalledWith("compiler.compileFile", { handle: 1, path: "greeting.pug" });
    assert.deepEqual(greeting.diagnostics, [warning]);
  });

  test("should include all host diagnostics in a compilation error", async () => {
    const
      error: SDK.Diagnostic = { severity: "error", code: "CS0103", message: "Unknown name", location: null, document: { name: "greeting.pug", filePath: null } },
      compiler: SDK.Compiler = await createCompiler();
    request.mockResolvedValueOnce({ compilationHandle: null, diagnostics: [warning, error] });
    await assert.rejects(compiler.compileFile("greeting.pug"), {
      constructor: sdk.CompilationError, message: "Template compilation failed", diagnostics: [warning, error],
    });
  });

  test("should return the host's HTML for the supplied render data", async () => {
    const greeting: SDK.Compilation = await compileGreeting();
    request.mockResolvedValueOnce({ html: "" });
    assert.equal(await greeting.render({ name: "Zoë" }), "");
    expect(request).toHaveBeenLastCalledWith("compilation.render", { handle: 2, data: { name: "Zoë" } });
  });

  test("should propagate RPC error details when rendering fails", async () => {
    const greeting: SDK.Compilation = await compileGreeting();
    request.mockRejectedValueOnce(new sdk.RpcError({ code: -32001, message: "Unknown handle", data: { handle: 2 } }));
    await assert.rejects(greeting.render(), { constructor: sdk.RpcError, code: -32001, message: "Unknown handle", data: { handle: 2 } });
  });

  test("should return the resolved destination when rendering to a file", async () => {
    const
      options: SDK.RenderOptions = { prettyPrint: true, outputPath: "out.html" },
      greeting: SDK.Compilation = await compileGreeting();
    request.mockResolvedValueOnce({ outputPath: "/site/out.html" });
    assert.equal(await greeting.render(undefined, options), "/site/out.html");
    expect(request).toHaveBeenLastCalledWith("compilation.render", { handle: 2, ...options });
  });

  test("should release the compiler handle", async () => {
    const compiler: SDK.Compiler = await createCompiler();
    request.mockResolvedValueOnce(null);
    assert.equal(await compiler.release(), null);
    expect(request).toHaveBeenLastCalledWith("handle.release", { handle: 1 });
  });

  test("should release the compilation handle", async () => {
    const greeting: SDK.Compilation = await compileGreeting();
    request.mockResolvedValueOnce(null);
    assert.equal(await greeting.release(), null);
    expect(request).toHaveBeenLastCalledWith("handle.release", { handle: 2 });
  });

  test("should close the connection when the client closes", async () => {
    await client.close();
    expect(close).toHaveBeenCalledOnce();
  });

  async function createCompiler(): Promise<SDK.Compiler> {
    request.mockResolvedValueOnce({ compilerHandle: 1 });
    return client.createCompiler();
  }

  async function compileGreeting(): Promise<SDK.Compilation> {
    const compiler: SDK.Compiler = await createCompiler();
    request.mockResolvedValueOnce({ compilationHandle: 2, diagnostics: [] });
    return compiler.compileFile("greeting.pug");
  }
});
