/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Linq;

namespace Pug.Lexer
{
    /// <summary>
    /// Base type for tokens emitted by the Pug lexer.
    /// </summary>
    internal abstract record Token
    {
        protected const string
            c_inlineWhitespaceCharacters = LineIndentation.InlineWhitespaceCharacters,
            c_lineBreakCharacters = "\r\n",
            c_whitespaceCharacters = c_inlineWhitespaceCharacters + c_lineBreakCharacters,
            c_significantNameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_",
            c_insignificantNameCharacters = "0123456789-",
            c_wordCharacters = c_significantNameCharacters + "0123456789",
            c_nameCharacters = c_significantNameCharacters + c_insignificantNameCharacters;

        /// <summary>
        /// Gets the source range occupied by the token.
        /// </summary>
        public required SourceSpan SourceSpan { get; init; }

        /// <summary>
        /// Gets the diagnostics belonging to this token, excluding diagnostics from its children.
        /// </summary>
        /// <remarks>The collection remains stable after the token is yielded.</remarks>
        public IReadOnlyList<SourceDiagnostic> Diagnostics { get; init; } = [];

        /// <summary>
        /// Gets whether this token contains an error diagnostic.
        /// </summary>
        public bool HasErrors => Diagnostics.Any(static diagnostic => diagnostic.Severity is SourceDiagnosticSeverity.Error);

        /// <summary>
        /// Writes this token to a canonical Pug template.
        /// </summary>
        /// <param name="output">The text output to write to.</param>
        public abstract void WriteTo(ITextOutput output);
    }
}
