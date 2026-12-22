# Pug.NET IPC host

The IPC host is designed for local tools, such as editor extensions, that want to compile Pug templates and render HTML without loading the Pug.NET library into their own process.

The host serves one local client over a duplex named pipe using JSON-RPC 2.0. On Unix, the endpoint is a Unix domain socket.

## Start and connect

Run from the repository root with the .NET 11 SDK installed.

```console
dotnet run --project DotNet/Src/Pug.Tooling.Ipc -- editor-1
```

The single positional argument is a unique, nonempty endpoint suffix. It accepts ASCII letters, digits, hyphens, underscores, and periods. Use `--help` in place of the suffix for usage.

Wait for `READY <endpoint>` on stdout, then connect to the printed address as the same OS user. For `editor-1`, the Windows address is `\\.\pipe\pug-editor-1`. On Unix, the socket is `pug-editor-1.sock` in the host's temporary directory. Reuse the connection for successive or overlapping calls. Replies can arrive out of order. Match each one by its request ID. After receiving all replies, close the connection to stop the host with exit code `0`. An occupied endpoint or a connection failure produces a message on stderr and exit code `1`.

## Export the wire schema

Run the host with `--export-schema <path>` to write the RPC request and result types as JSON Schema and exit. The Node.js SDK build uses this file to generate its TypeScript wire declarations.

```console
dotnet run --project DotNet/Src/Pug.Tooling.Ipc -- --export-schema RpcMethods.json
```

## Send a request

Prefix each UTF-8 JSON body with the ASCII header `Content-Length: <bytes>\r\n\r\n`. Count only the body bytes. The header limit is 128 bytes including the terminator, and the body limit is 16 MiB. A malformed header or truncated frame ends the connection. A JSON error in a complete frame allows the next request to proceed.

This `ping` request and its reply each have a 42-byte body. Each `\r\n` shown represents an actual CRLF pair on the wire.

```text
Content-Length: 42\r\n\r\n{"jsonrpc":"2.0","id":"1","method":"ping"}
Content-Length: 42\r\n\r\n{"jsonrpc":"2.0","id":"1","result":"pong"}
```

Send one object per frame with `jsonrpc` set to `"2.0"`, a string `method`, and a string `id` to receive a reply with that ID. The host ignores notifications (requests that omit `id`). It rejects batch arrays and unknown request fields. Method and field names are case-sensitive. Omitted `params` defaults to `{}`.

## Methods

`ping` checks that the host is responding. Omit `params` or pass `{}`. The result is the string `"pong"`.

### Create a compiler

`compiler.create` requires an absolute `workingDirectory`. Optional settings include `languageVersion` (the C# version, default `"latest"`) and `filterProviders` (default `[]`). Templates receive their model through `JsonData` and use the standard C# accessibility rules. Each compiler keeps its own settings.

`filterProviders` accepts the same `"assembly path, fully qualified type name"` strings as the CLI. Relative assembly paths resolve against the compiler's working directory. The host loads each selected `IFilterProvider` once for that compiler. Its filters may be invoked by concurrent renders. Use trusted providers and templates because both run with the host's permissions. [Writing and deploying a filter provider](../../../Docs/pugc.md#load-a-filter-provider)

The following examples show JSON bodies without framing headers. Use the handles returned by your host. Handles are positive 64-bit integers scoped to the connection. Request IDs are strings.

```jsonl
{"jsonrpc":"2.0","id":"1","method":"compiler.create","params":{"workingDirectory":"/srv/site","languageVersion":"12.0","filterProviders":["filters/TextFilters.dll, TextFilters"]}}
{"jsonrpc":"2.0","id":"1","result":{"compilerHandle":1}}
```

### Compile a file

Pass the compiler handle as `handle`. A relative entry path resolves against the compiler's working directory. Includes and layouts resolve relative to the file that references them. Create a fresh compiler if the contents of an include or layout change.

```jsonl
{"jsonrpc":"2.0","id":"2","method":"compiler.compileFile","params":{"handle":1,"path":"views/greeting.pug"}}
{"jsonrpc":"2.0","id":"2","result":{"compilationHandle":2,"diagnostics":[]}}
```

Successful compilations retain a reusable JSON renderer. Failed compilations return `compilationHandle: null`. Both return diagnostics in reporting order, including warnings. Each diagnostic has a `code`, `message`, lowercase `severity`, an optional one-based `location` (line and column), and an optional `document` (name and file path when available).

### Render HTML or write a file

`compilation.render` takes the compilation handle as `handle`. Supply a JSON object in `data`, or omit it to use `{}`. Set `prettyPrint` to `true` for indentation. It defaults to `false` on each call.

```jsonl
{"jsonrpc":"2.0","id":"3","method":"compilation.render","params":{"handle":2,"data":{"name":"Ada"}}}
{"jsonrpc":"2.0","id":"3","result":{"html":"<p>Hello, Ada!</p>"}}
{"jsonrpc":"2.0","id":"4","method":"compilation.render","params":{"handle":2,"data":{"name":"Lin"},"prettyPrint":true,"outputPath":"dist/greeting.html"}}
{"jsonrpc":"2.0","id":"4","result":{"outputPath":"/srv/site/dist/greeting.html"}}
```

With `outputPath`, the host buffers the rendered UTF-8 bytes in memory, then creates any missing parent directories and writes the file. If the renderer fails or throws on cancellation, existing output stays intact. Once the renderer returns successfully, the host writes the completed output even if cancellation has been requested. Overwriting a file preserves its access permissions. New files use the same permission defaults as the CLI.

Relative destinations use the owning compiler's working directory. The reply contains the absolute destination path, so file output can exceed the IPC frame limit.

### Release a handle

Call `handle.release` with the compiler or compilation handle you have finished using. Releasing a compiler leaves its compilation handles available for rendering. Closing the connection releases all remaining handles.

```jsonl
{"jsonrpc":"2.0","id":"5","method":"handle.release","params":{"handle":1}}
{"jsonrpc":"2.0","id":"5","result":null}
{"jsonrpc":"2.0","id":"6","method":"handle.release","params":{"handle":2}}
{"jsonrpc":"2.0","id":"6","result":null}
```

## RPC errors

Error replies carry `error.code`, `error.message`, and `error.data`. Parse and invalid-request errors use `id: null`. Other errors echo the request ID.

| Code | Meaning |
| --- | --- |
| `-32700` | Parse error. The body contains invalid UTF-8, malformed JSON, or duplicate object properties. |
| `-32600` | Invalid request. Examples include a batch, a missing method, the wrong JSON-RPC version, or a numeric or null ID. |
| `-32601` | Method not found. The host has no handler for that name. |
| `-32602` | Invalid params. Pass an object with the fields the method accepts. `error.data` lists each issue with a `path` and `message`. |
| `-32603` | Internal error. The method handler failed unexpectedly. |
| `-32001` | Unknown handle. The supplied handle is unknown to this connection. |
