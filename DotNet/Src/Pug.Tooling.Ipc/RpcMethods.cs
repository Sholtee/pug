/********************************************************************************
* RpcMethods.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
* Description: Defines RPC method names, parameters and results.                *
********************************************************************************/
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Pug.Tooling.Ipc
{
    using Compilation;
    using Properties;

    /// <summary>Case-sensitive wire names of the host methods.</summary>
    internal static class RpcMethods
    {
        public const string
            Ping = "ping",
            CreateCompiler = "compiler.create",
            CompileFile = "compiler.compileFile",
            Render = "compilation.render",
            ReleaseHandle = "handle.release";
    }

    [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json constructs this request record during RPC dispatch.")]
    internal sealed record PingParams;

    [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json constructs this request record during RPC dispatch.")]
    internal sealed record CreateCompilerParams([property: Required] string WorkingDirectory) : IValidatableObject
    {
        public string LanguageVersion { get; init; } = CompilationOptions.Default.LanguageVersion;

        public string[] FilterProviders { get; init; } = [];

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Path.IsPathFullyQualified(WorkingDirectory))
                yield return new ValidationResult(Resources.AbsoluteWorkingDirectoryRequired, [nameof(WorkingDirectory)]);
        }
    }

    internal record HandleParams([property: Range(1d, long.MaxValue)] long Handle);

    [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json constructs this request record during RPC dispatch.")]
    internal sealed record CompileFileParams(long Handle, [property: Required] string Path) : HandleParams(Handle);

    [SuppressMessage("Performance", "CA1812", Justification = "System.Text.Json constructs this request record during RPC dispatch.")]
    internal sealed record RenderParams(long Handle) : HandleParams(Handle)
    {
        public JsonObject Data { get; init; } = [];

        public bool PrettyPrint { get; init; }

        [MinLength(1)]
        public string? OutputPath { get; init; }
    }

    internal sealed record CreateCompilerResult(long CompilerHandle);

    internal sealed record CompileFileResult(long? CompilationHandle, IReadOnlyList<Diagnostic> Diagnostics);

    internal sealed record RenderResult
    (
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Html,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OutputPath = null
    );
}
