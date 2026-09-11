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
        public IReadOnlyList<Diagnostic> Errors { get; }
    }
}
