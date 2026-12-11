# Pug.NET Node.js SDK

Compile a Pug.NET file once and render it with different JSON objects from Node.js. Each client owns a local IPC host and uses one connection for all its compilers and compilations. Use trusted templates and filter providers because their C# runs with the host's permissions.

## Build and run

The SDK requires Node.js 22.13.0 or later. For builds, use Node.js 24 as in CI. The build runs ESLint, which excludes Node.js 23.

From the repository root, build the SDK with the .NET 11 SDK, PowerShell, and npm.

```console
dotnet build Node/Src/Pug.NodeSdk/Pug.NodeSdk.esproj --configuration Debug --verbosity normal
```

The portable bundle is written to `BIN/<Configuration>/Pug.NodeSdk/`. Use the same directory on Windows, Linux, and macOS. Running it also requires the .NET 11 runtime, with `dotnet` on the application’s `PATH`.

Copy the entire output directory into your application as `pug-sdk/`. Keep its `package.json` so Node.js treats the SDK’s `.js` files as ES modules even in a CommonJS application. Save this template as `views/greeting.pug`.

```pug
p Hello, #{JsonData.name}!
```

Run this ES module from the application directory.

```js
import { createClient } from "./pug-sdk/index.js";

const client = await createClient();
try {
  const compiler = await client.createCompiler();
  const greeting = await compiler.compileFile("views/greeting.pug");
  const [ada, lin] = await Promise.all([
    greeting.render({ name: "Ada" }),
    greeting.render({ name: "Lin" }),
  ]);
  console.log(ada, lin); // <p>Hello, Ada!</p> <p>Hello, Lin!</p>
} finally {
  await client.close();
}
```

## API

TypeScript applications use the same `./pug-sdk/index.js` import. The adjacent `index.d.ts` supplies types and editor completion. Named types include `Client`, `Compiler`, `Compilation`, `Diagnostic`, `ClientOptions`, `CompilerOptions`, and `RenderOptions`. The npm dependencies are used only when building and testing the SDK.

- `createClient({ pipeNameSuffix, hostCommand })` generates a unique suffix by default and launches `dotnet` with the adjacent `host/Pug.Tooling.Ipc.dll`. To use a different host, pass an argument array such as `["dotnet", "/absolute/path/Pug.Tooling.Ipc.dll"]`. The client appends the suffix and connects to the endpoint the host announces. If startup fails, the promise rejects with the launch error or the host's exit status and stderr.
- `client.createCompiler({ workingDirectory, languageVersion, filterProviders })` creates an independently configured compiler. Its directory defaults to `process.cwd()` at the time of this call. Supply an absolute path to choose a different directory.
- `compiler.compileFile(path)` resolves relative paths against the compiler's directory. Success returns a reusable compilation whose `diagnostics` array includes any warnings. On failure, `CompilationError.message` is `Template compilation failed`. Its `diagnostics` array contains every diagnostic, including source locations when available.
- `compilation.render(data, options)` returns the HTML string. Omit `data` to render with an empty JSON object. Set `options.prettyPrint` for indentation. Set `options.outputPath` to write the rendered file and receive its absolute path.
- `compiler.release()` and `compilation.release()` retire individual handles. Previously compiled templates remain usable after compiler release. An RPC failure throws the exported `RpcError`, which retains the host's numeric `code` and structured `data`.
- `client.close()` stops accepting requests, lets outstanding replies finish while connected, closes the connection, and waits for the owned host to exit. Unexpected disconnection rejects pending calls. Closing also releases any remaining handles.

All options are optional. See the [IPC host guide](../../../DotNet/Src/Pug.Tooling.Ipc/README.md) for filter settings, diagnostic fields, frame limits, and error codes.

## Tests

The test project excludes Node.js 23 and 25 because Vitest 5 does not support them. This also applies when building the full solution.

From the repository root, run `./Scripts/Run-Tests.ps1 -Platform Node` to build the SDK, run its tests, and collect coverage. Add `-Filter 'framing'` to select test files whose paths contain `framing`. Results and the HTML coverage report are written under `Artifacts/Tests`.

To build and run Vitest directly, use the following commands.

```console
dotnet build Node/Tests/Pug.NodeSdk.Tests/Pug.NodeSdk.Tests.esproj --configuration Debug
npm --prefix Node/Tests/Pug.NodeSdk.Tests test
```

Add `-- --coverage` to the npm test command to write SDK coverage to `Artifacts/Tests/Pug.NodeSdk.Tests.Coverage.xml`. For the combined .NET and SDK coverage report, run `./Scripts/Run-Tests.ps1` from the repository root.