/********************************************************************************
* Tokens.RenderedValueToken.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Base type for value tokens that may write their value to the rendered output.
    /// </summary>
    internal abstract record RenderedValueToken : ExpressionToken
    {
        /// <summary>
        /// Gets the original C# token span when source mapping is supported for this rendered value.
        /// </summary>
        internal SourceSpan? ExpressionSource { get; init; }

        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public bool MustEscape { get; init; }
    }
}
