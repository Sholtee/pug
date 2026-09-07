/********************************************************************************
* CompilationException.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

namespace Pug.Exceptions
{
    using Properties;

    /// <summary>
    /// Represents a failure to compile generated C# code.
    /// </summary>
    public sealed class CompilationException : InvalidOperationException
    {
        internal CompilationException(IEnumerable<Diagnostic> diagnostics) : base(Resources.Compiler_CompilationFailed) => Errors =
        [
            ..diagnostics.Where(static diagnostic => diagnostic.Severity is DiagnosticSeverity.Error)
        ];

        /// <summary>
        /// Gets the compiler errors that caused the failure.
        /// </summary>
        /// <remarks>
        /// Diagnostics inside rendered C# expressions introduced by <c>=</c> or <c>!=</c>
        /// expose the original template positions through <see cref="Location.GetMappedLineSpan"/>.
        /// Roslyn line and column numbers are zero-based. Other constructs are not mapped by this proof of concept.
        /// </remarks>
        /// <example>
        /// <code>
        /// var mapped = exception.Errors[0].Location.GetMappedLineSpan();
        /// var location = new SourceLocation(mapped.StartLinePosition.Line + 1, mapped.StartLinePosition.Character + 1);
        /// </code>
        /// </example>
        public IReadOnlyList<Diagnostic> Errors { get; }
    }
}
