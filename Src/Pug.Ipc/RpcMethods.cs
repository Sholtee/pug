/********************************************************************************
* RpcMethods.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/

using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Text.Json.Nodes;

namespace Pug.Ipc
{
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
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Path.IsPathFullyQualified(WorkingDirectory))
                yield return new ValidationResult(Resources.AbsoluteWorkingDirectoryRequired, [nameof(WorkingDirectory)]);
        }
    }

    internal record CompilerParams([property: Required] string CompilerHandle);

    internal sealed record CompileFileParams(string CompilerHandle, [property: Required] string Path) : CompilerParams(CompilerHandle);

    internal record CompilationParams([property: Required] string CompilationHandle);

    internal sealed record RenderParams(string CompilationHandle) : CompilationParams(CompilationHandle)
    {
        public JsonObject Data { get; init; } = [];
    }

    internal sealed record CreateCompilerResult(string CompilerHandle);

    internal sealed record CompileFileResult(string? CompilationHandle, IReadOnlyList<RpcDiagnostic> Diagnostics);

    internal sealed record RpcDiagnostic
    (
        string Code,
        string Message,
        string Severity,
        RpcLocation? Location,
        RpcDocument? Document
    );

    internal sealed record RpcLocation(int Line, int Column);

    internal sealed record RpcDocument(string Name, string? FilePath);

    internal sealed record RenderResult(string Html);
}
