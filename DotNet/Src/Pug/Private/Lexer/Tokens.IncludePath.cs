/********************************************************************************
* Tokens.IncludePath.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Captures the whitespace-separated file path following a filtered include's name or arguments.
    /// </summary>
    internal sealed record IncludePathToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out IncludePathToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int whitespace = source.Skip(0, c_inlineWhitespaceCharacters);
            if (whitespace is 0)
                return TokenizationResult.NoMatch;

            ReadOnlySpan<char> path = source.ReadUntil(whitespace, c_lineBreakCharacters);
            string value = path.TrimEnd().ToString();
            if (value.Length is 0)
                return TokenizationResult.NoMatch;

            token = new IncludePathToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Consume(whitespace),
                    source.Consume(path.Length)
                ),
                Value = value
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(" ");
            output.Write(Value);
        }
    }
}
