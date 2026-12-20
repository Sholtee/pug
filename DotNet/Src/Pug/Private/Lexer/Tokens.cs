/********************************************************************************
* Tokens.cs                                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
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
        /// Writes this token to a canonical Pug template.
        /// </summary>
        /// <param name="output">The text output to write to.</param>
        public abstract void WriteTo(ITextOutput output);
    }
}
