/********************************************************************************
* RpcMethods.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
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
        public const string Ping = "ping";

        public const string CreateCompiler = "compiler.create";

        public const string CompileFile = "compiler.compileFile";

        public const string Render = "compilation.render";

        public const string ReleaseCompiler = "compiler.release";

        public const string ReleaseCompilation = "compilation.release";
    }

    internal sealed record PingParams;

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

    internal sealed record CompileFileParams(long Handle, [property: Required] string Path) : HandleParams(Handle);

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
