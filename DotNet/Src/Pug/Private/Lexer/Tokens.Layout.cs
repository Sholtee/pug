/********************************************************************************
* Tokens.Layout.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Dispatches indentation-sensitive layout tokenization.
    /// </summary>
    /// <remarks>
    /// Line-end handling registers this dispatcher instead of the concrete layout tokens,
    /// so line indentation is read once before selecting newline, indent, or outdent.
    /// </remarks>
    internal abstract record LayoutToken : Token
    {
        /// <summary>
        /// Skips whitespace on a blank first line, leaving the line break or end of source for its usual rule.
        /// </summary>
        public static TokenizationResult TrySkipBlankFirstLine(LexerState state, IList<Token> _)
        {
            SourceReader source = state.Source;

            if (source.Location is not (1, 1))
                return TokenizationResult.NoMatch;

            int whitespace = source.Skip(0, LineIndentation.InlineWhitespaceCharacters);

            if (whitespace is 0 || !source.IsEndOfLine(whitespace))
                return TokenizationResult.NoMatch;

            source.Consume(whitespace);
            return TokenizationResult.Matched;
        }

        public static TokenizationResult TryTokenize(LexerState state, IList<Token> tokens)
        {
            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation lineIndentation);

            if (result is not TokenizationResult.Matched)
                return result;

            if (NewlineToken.TryTokenize(state, lineIndentation, out NewlineToken newline) is TokenizationResult.Matched)
            {
                tokens.Add(newline);
                return TokenizationResult.Matched;
            }

            if (IndentToken.TryTokenize(state, lineIndentation, out IndentToken indent) is TokenizationResult.Matched)
            {
                tokens.Add(indent);
                return TokenizationResult.Matched;
            }

            return OutdentToken.TryTokenize(state, tokens, lineIndentation);
        }

        public static IReadOnlyList<string> ExpectedTokenNames { get; } = [typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name];
    }

    /// <summary>
    /// Represents a transition to an absolute indentation width.
    /// </summary>
    internal abstract record IndentationToken : LayoutToken
    {
        /// <summary>
        /// Gets the absolute indentation width after the transition.
        /// </summary>
        public required int Width { get; init; }

        public sealed override void WriteTo(ITextOutput output)
        {
        }
    }
}
