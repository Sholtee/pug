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
