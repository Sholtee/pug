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
    internal readonly struct RpcRequest
    {
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true
        };

        [JsonPropertyName("jsonrpc")]
        public string? Version { get; init; }

        [JsonPropertyName("method")]
        public string Method { get; init; }

        [DisallowNull, JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("params")]
        public JsonElement Parameters { get; init; }

        public static bool TryRead(JsonElement root, out RpcRequest request)
        {
            try
            {
                if (root.Deserialize<RpcRequest>(s_jsonOptions) is { Version: "2.0", Method: not null } envelope)
                {
                    request = envelope;
                    return true;
                }
            }
            catch (JsonException)
            {
            }

            request = default;
            return false;
        }
    }
}
