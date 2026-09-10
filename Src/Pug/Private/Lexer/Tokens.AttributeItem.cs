/********************************************************************************
* Tokens.AttributeItem.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Base type for an escaped or unescaped item in an attribute list.
    /// </summary>
    internal abstract record AttributeItemToken : Token
    {
        /// <summary>
        /// Gets the offset after optional trailing whitespace and a comma separator.
        /// </summary>
        protected static int GetTrailingOffset(SourceReader source, int itemEnd)
        {
            int result = itemEnd + source.Skip(itemEnd, c_whitespaceCharacters);

            // "," is allowed (but optional) after attributes
            if (source.Peek(result) is ',')
                result++;

            return result;
        }

        /// <summary>
        /// Gets a value indicating whether a trailing separator is followed by non-closing content.
        /// </summary>
        /// <remarks>
        /// The following content has not yet been tokenized, so a value of <see langword="true" />
        /// does not guarantee that it forms another valid attribute item.
        /// </remarks>
        public required bool HasFollowingItem { get; init; }

        /// <summary>
        /// Gets a value indicating whether the rendered value must be HTML-escaped.
        /// </summary>
        public bool MustEscape { get; init; }
    }
}
