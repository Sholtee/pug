/********************************************************************************
* Tokens.RenderedValueToken.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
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
