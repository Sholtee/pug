/********************************************************************************
* LexerState.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using Microsoft.CodeAnalysis.CSharp;

namespace Pug.Lexer
{
    using CodeAnalysis;

    /// <summary>
    /// Holds state, diagnostics, and C# parsing options for one lexer run.
    /// </summary>
    internal sealed class LexerState
    (
        SourceReader source,
        DiagnosticBag diagnostics,
        IStringBuilderPool stringBuilderPool,
        int indentationOffset = 0,
        CSharpParseOptions? parseOptions = null
    )
    {
        /// <summary>
        /// Gets the shared pool for temporary tokenizer buffers.
        /// </summary>
        public IStringBuilderPool StringBuilderPool { get; } = stringBuilderPool;

        /// <summary>
        /// Gets the diagnostics collected during this compilation.
        /// </summary>
        public DiagnosticBag Diagnostics { get; } = diagnostics;

        /// <summary>
        /// Gets the source being tokenized.
        /// </summary>
        public SourceReader Source { get; } = source;

        /// <summary>
        /// Gets the options used to parse embedded C# during this lexer run.
        /// </summary>
        public CSharpParseOptions ParseOptions { get; } = parseOptions ?? CSharpParseOptions.Latest;

        /// <summary>
        /// Gets the indentation width added to structural indentation tokens.
        /// </summary>
        public int IndentationOffset { get; } = indentationOffset;

        /// <summary>
        /// Gets indentation-specific state for the current lexer run.
        /// </summary>
        public IndentationContext Indentation { get; } = new();
    }
}
