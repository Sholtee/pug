/********************************************************************************
* IHasDiagnostics.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;

namespace Pug.SourceGeneration
{
    /// <summary>
    /// Exposes a validation diagnostic for an incremental generator input.
    /// </summary>
    /// <remarks>
    /// Generator initialization only registers the pipeline and cannot report
    /// diagnostics. Input transformations store errors here so the source-output
    /// callback can report them.
    /// </remarks>
    internal interface IHasDiagnostics
    {
        /// <summary>Gets whether the input passed validation.</summary>
        bool IsValid { get; }

        /// <summary>Gets the validation diagnostics, or <see langword="null"/> when the input is valid.</summary>
        IReadOnlyCollection<RoslynDiagnostic>? Diagnostics { get; }
    }
}
