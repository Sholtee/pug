/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : KeywordValueToken
    {
        private const string c_keyword = "doctype";

        public static TokenizationResult TryTokenize(LexerState state, out DoctypeToken token)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out KeywordValue value))
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            token = new DoctypeToken
            {
                Value = value.Text,  // empty values are allowed
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(value.TokenEnd)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_keyword);

            if (Value.Length > 0)
            {
                output.Write(" ");
                output.Write(Value);
            }
        }
    }
}
