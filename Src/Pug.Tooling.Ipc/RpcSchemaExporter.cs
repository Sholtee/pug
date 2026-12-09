/********************************************************************************
* RpcSchemaExporter.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Pug.Tooling.Ipc
{
    /// <summary>Exports the host's JSON contracts for the SDK build.</summary>
    internal static class RpcSchemaExporter
    {
        #region Private
        [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json inspects this type to generate the schema.")]
        [method: ExcludeFromCodeCoverage(Justification = "The schema exporter reflects on this constructor without invoking it.")]
        private sealed record Call<TParams, TResult>(TParams Params, TResult Result) where TParams : class where TResult : class;

        [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json inspects this type to generate the schema.")]
        [method: ExcludeFromCodeCoverage(Justification = "The schema exporter reflects on this constructor without invoking it.")]
        private sealed record RpcMethodsSchema
        (
            [property: JsonPropertyName(RpcMethods.Ping)] Call<PingParams, string> Ping,
            [property: JsonPropertyName(RpcMethods.CreateCompiler)] Call<CreateCompilerParams, CreateCompilerResult> Create,
            [property: JsonPropertyName(RpcMethods.CompileFile)] Call<CompileFileParams, CompileFileResult> Compile,
            [property: JsonPropertyName(RpcMethods.Render)] Call<RenderParams, RenderResult> Render,
            [property: JsonPropertyName(RpcMethods.ReleaseHandle)] Call<HandleParams, DBNull> Release
        );

        /// <summary>Exports the method map and its wire envelope definitions as one schema.</summary>
        private static string SerializeSchema()
        {
            JsonSerializerOptions options = new(Program.JsonOptions);
            JsonSchemaExporterOptions schemaOptions = new()
            {
                // The method map and envelopes are objects. Explicitly nullable members still allow null.
                TreatNullObliviousAsNonNullable = true,
                TransformSchemaNode = RefineSchema
            };
            JsonNode
                methods = options.GetJsonSchemaAsNode(typeof(RpcMethodsSchema), schemaOptions),
                request = GetEnvelope<RpcRequest>(out JsonObject requestFields),
                success = GetEnvelope<RpcSuccessReply<object?>>(out JsonObject successFields),
                failure = GetEnvelope<RpcErrorReply>(out JsonObject failureFields),
                details = failureFields["error"]!;

            // The nullable ID getter represents omission. The setter rejects null, and dispatch accepts named params.
            requestFields["id"] = new JsonObject { ["type"] = "string" };
            requestFields["params"] = new JsonObject { ["type"] = "object" };

            // Explicitly forbid the opposite outcome so the generated union also rejects mixed replies.
            successFields["error"] = false;
            failureFields["result"] = false;
            failureFields["error"] = new JsonObject { ["$ref"] = $"#/$defs/{nameof(RpcErrorDetails)}" };

            methods["$defs"] = new JsonObject
            {
                [nameof(RpcRequest)] = request,
                ["RpcReply"] = new JsonObject { ["oneOf"] = new JsonArray(success, failure) },
                [nameof(RpcErrorDetails)] = details
            };
            return methods.ToJsonString();

            JsonNode GetEnvelope<T>(out JsonObject fields)
            {
                JsonNode envelope = options.GetJsonSchemaAsNode(typeof(T), schemaOptions);
                fields = envelope["properties"]!.AsObject();
                fields["jsonrpc"] = new JsonObject { ["const"] = RpcRequest.ProtocolVersion };
                return envelope;
            }
        }

        /// <summary>Applies the host's output guarantees to the serializer's input-oriented schema.</summary>
        private static JsonNode RefineSchema(JsonSchemaExporterContext context, JsonNode schema)
        {
            // handle.release uses DBNull to describe its JSON null result.
            if (context.TypeInfo.Type == typeof(DBNull))
                return new JsonObject { ["type"] = "null" };

            if (context.TypeInfo.Type == typeof(RenderResult))
            {
                // oneOf allows exactly one render outcome, either inline html or the file's outputPath.
                JsonObject renderProperties = schema["properties"]!.AsObject();
                JsonArray alternatives = [];
                foreach ((string name, JsonNode? value) in renderProperties)
                {
                    // The host omits null fields, so the selected field has a non-null type and no null default.
                    JsonObject payload = value!.AsObject();
                    if (payload["type"] is JsonArray types)
                    {
                        types.Remove
                        (
                            types.FirstOrDefault(type => (string?) type == "null")
                        );
                    }
                    if (payload["default"] is null)
                        payload.Remove("default");

                    // A false schema forbids each sibling field and generates an optional never property in TypeScript.
                    JsonObject fields = new();
                    foreach ((string key, _) in renderProperties)
                        fields[key] = key == name ? payload.DeepClone() : JsonValue.Create(false);

                    alternatives.Add
                    (
                        new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = fields,
                            ["required"] = new JsonArray(name),
                            ["additionalProperties"] = false
                        }
                    );
                }

                return new JsonObject { ["oneOf"] = alternatives };
            }

            // Require the fields the host always writes in results. Defaulted request fields stay optional.
            if
            (
                // For a diagnostic in the compile result, the path is
                // ["properties", "compiler.compileFile", "properties", "result", "properties", "diagnostics", "items"]
                context.Path is ["properties", _, "properties", "result", ..] &&
                schema is JsonObject output &&
                output["properties"] is JsonObject properties
            )
            {
                Type type = Nullable.GetUnderlyingType(context.TypeInfo.Type) ?? context.TypeInfo.Type;
                JsonArray required = [];

                foreach (JsonPropertyInfo property in context.TypeInfo.Options.GetTypeInfo(type).Properties)
                    if (property is { Get: not null, ShouldSerialize: null } && properties.ContainsKey(property.Name))
                        required.Add(property.Name);

                output["required"] = required;
            }

            return schema;
        }
        #endregion

        public static string SerializedSchema => field ??= SerializeSchema();

        public static void Export(string path) => File.WriteAllText(path, SerializedSchema);
    }
}
