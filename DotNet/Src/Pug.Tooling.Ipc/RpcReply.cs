/********************************************************************************
* RpcReply.cs                                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Defines the success and error replies sent by the RPC host.      *
********************************************************************************/
using System.Text.Json.Serialization;

namespace Pug.Tooling.Ipc
{
    internal sealed record RpcSuccessReply<TResult>
    {
        [JsonPropertyName("jsonrpc")]
        public required string Version { get; init; }

        public required string Id { get; init; }

        public required TResult Result { get; init; }
    }

    internal sealed record RpcErrorReply
    {
        [JsonPropertyName("jsonrpc")]
        public required string Version { get; init; }

        public required string? Id { get; init; }

        public required RpcErrorDetails Error { get; init; }
    }

    internal sealed record RpcErrorDetails
    {
        public required int Code { get; init; }

        public required string Message { get; init; }

        // Keep data optional without a schema default so the SDK accepts any JSON value.
        public object? Data { get; init; }
    }
}
