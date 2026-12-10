/********************************************************************************
* Tokens.AttributeItem.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Base type for an escaped or unescaped item in an attribute list.
    /// </summary>
    internal closed record AttributeItemToken : RenderedValueToken
    {
        /// <summary>
        /// Checks the character after an attribute expression and reports a lexer error if the boundary is invalid.
        /// </summary>
        protected static bool ValidateExpressionBoundary(LexerState state, int offset)
        {
            SourceReader source = state.Source;
            int next = source.Peek(offset);

            // The surrounding lexer mode checks for a missing closing parenthesis at end of source.
            if (next is -1 or ')' or ',' || c_whitespaceCharacters.IndexOf((char) next) >= 0)
                return true;

            state.Diagnostics.AddLexerError
            (
                DiagnosticCode.InvalidExpression,
                Resources.ValueToken_InvalidExpression,
                source.GetLocation(offset),
                source.Document
            );

            return false;
        }

        /// <summary>
        /// Gets the offset after optional trailing whitespace and a comma, and peeks at the next item's first character.
        /// </summary>
        protected static int GetTrailingOffset(SourceReader source, int itemEnd, out char? followingItemStart)
        {
            int
                offset = itemEnd + source.Skip(itemEnd, c_whitespaceCharacters),
                next = source.Peek(offset);

            if (next is ',')
            {
                offset++;
                // Whitespace after the comma belongs to the next token.
                next = source.Peek(offset + source.Skip(offset, c_whitespaceCharacters));
            }

            followingItemStart = next is -1 or ')' ? null : (char) next;
            return offset;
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
        /// Gets whether a comma is needed to keep C# from reading the next item's bang as a null-forgiving operator.
        /// </summary>
        public bool RequiresCommaAfterValue { get; init; }
    }
}
