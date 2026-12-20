/********************************************************************************
* Tokens.RenderedValue.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Base type for value tokens that may write their value to the rendered output.
    /// </summary>
    internal abstract record RenderedValueToken : ExpressionToken
    {
        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public bool MustEscape { get; init; }
    }
}
