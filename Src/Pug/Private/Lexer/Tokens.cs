/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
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
        /// Gets the source document containing the token, if known.
        /// </summary>
        public required SourceDocument? Document { get; init; }

        /// <summary>
        /// Gets the inclusive source location where the token begins.
        /// </summary>
        public required SourceLocation Start { get; init; }

        /// <summary>
        /// Gets the exclusive source location where the token ends.
        /// </summary>
        public required SourceLocation End { get; init; }

        /// <summary>
        /// Writes this token to a canonical Pug template.
        /// </summary>
        /// <param name="writer">The template writer that owns the stream state.</param>
        public abstract void WriteTo(TemplateTokenWriter writer);
    }
}
