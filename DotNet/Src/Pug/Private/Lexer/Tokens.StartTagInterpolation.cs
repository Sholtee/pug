/********************************************************************************
* Tokens.StartTagInterpolation.cs                                               *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>#[</c> token that opens an inline tag interpolation.
    /// </summary>
    /// <example><code><![CDATA[p This is #[strong important].]]></code></example>
    internal sealed record StartTagInterpolationToken : Token
    {
        private const string c_prefix = "#[";

        public static TokenizationResult TryTokenize(LexerState state, out StartTagInterpolationToken token)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.OrdinalIgnoreCase))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new StartTagInterpolationToken
            {
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(c_prefix.Length)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output) => output.Write(c_prefix);
    }
}
