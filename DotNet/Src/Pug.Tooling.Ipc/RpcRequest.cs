/********************************************************************************
* RpcRequest.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pug.Tooling.Ipc
{
    /// <summary>A validated request envelope with parameters left for the registered handler to bind.</summary>
    [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json constructs this request envelope during RPC dispatch.")]
    internal sealed record RpcRequest
    {
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true
        };

        public const string ProtocolVersion = "2.0";

        [JsonPropertyName("jsonrpc")]
        public required string Version { get; init; }

        [JsonPropertyName("method")]
        public required string Method { get; init; }

        // An omitted id leaves Id null. The host ignores these notifications without invoking a handler or sending a reply.
        // DisallowNull rejects an explicit JSON null during deserialization.
        [DisallowNull, JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("params")]
        public JsonElement Parameters { get; init; }

        public static bool TryRead(JsonElement root, [NotNullWhen(true)] out RpcRequest? request)
        {
            try
            {
                if (root.Deserialize<RpcRequest>(s_jsonOptions) is { Version: ProtocolVersion } envelope)
                {
                    request = envelope;
                    return true;
                }
            }
            catch (JsonException)
            {
            }

            request = null;
            return false;
        }
    }
}
