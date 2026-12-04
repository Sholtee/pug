# Pug IPC host

The IPC host is designed for local tools, such as editor extensions, that want to compile Pug templates and render HTML without loading the Pug .NET library into their own process.

The host serves one local client over a duplex named pipe using JSON-RPC 2.0. On Unix, the endpoint is a Unix domain socket.

## Start and connect

Run from the repository root with the .NET 10 SDK.

```console
dotnet run --project Src/Pug.Ipc -- editor-1
```

The single positional argument is a unique, nonempty endpoint suffix. It accepts ASCII letters, digits, hyphens, underscores, and periods. Use `--help` in place of the suffix for usage.

Wait for `READY <endpoint>` on stdout, then connect to the printed address as the same OS user. For `editor-1`, the Windows address is `\\.\pipe\pug-editor-1`. On Unix, the socket is `pug-editor-1.sock` in the host's temporary directory. Reuse the connection for successive calls. Closing it between frames stops the host with exit code `0`. An occupied endpoint or a connection failure produces a message on stderr and exit code `1`.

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

The [protocol definitions](RpcMethods.cs) also name `compiler.create`, `compiler.compileFile`, `compiler.release`, `compilation.render`, and `compilation.release`. The current executable returns `-32601` for all five.

## RPC errors

Error replies carry `error.code`, `error.message`, and `error.data`. Parse and invalid-request errors use `id: null`. Other errors echo the request ID.

| Code | Meaning |
| --- | --- |
| `-32700` | Parse error. The body contains invalid UTF-8, malformed JSON, or duplicate object properties. |
| `-32600` | Invalid request. Examples include a batch, a missing method, the wrong JSON-RPC version, or a numeric or null ID. |
| `-32601` | Method not found. The host has no handler for that name. |
| `-32602` | Invalid params. Pass an object with the fields the method accepts. `error.data` lists each issue with a `path` and `message`. |
| `-32603` | Internal error. The method handler failed unexpectedly. |
| `-32001` | Unknown handle. A handler could not resolve a compiler or compilation handle. The built-in `ping` method takes no handles. |
