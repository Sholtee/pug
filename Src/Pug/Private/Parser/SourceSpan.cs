/********************************************************************************
* SourceSpan.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Parser
{
    using Lexer;

    /// <summary>
    /// Identifies the PUG source that introduced an intermediate node.
    /// </summary>
    internal readonly record struct SourceSpan(SourceDocument? Document, SourceLocation Start, SourceLocation End)
    {
        /// <summary>
        /// Creates a source span from a lexer token.
        /// </summary>
        public static SourceSpan From(Token token) => new(token.Document, token.Start, token.End);
    }
}
