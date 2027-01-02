/********************************************************************************
* Tokens.Eos.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents the <c>eos</c> token emitted at the end of the source.
    /// </summary>
    /// <example><code><![CDATA[p Done]]></code></example>
    internal sealed record EosToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not -1)
                return TokenizationResult.NoMatch;

            OutdentToken.CloseTo(state, tokens, targetIndent: 0);

            tokens.Add
            (
                new EosToken
                {
                    SourceSpan = new SourceSpan(source.Document, source.Location, source.Location)
                }
            );

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
        }
    }
}
