/********************************************************************************
* Tokens.Include.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : KeywordValueToken
    {
        private const string c_keyword = "include";

        public static TokenizationResult TryTokenize(LexerState state, out IncludeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out KeywordValue value))
                return TokenizationResult.NoMatch;

            if (!ValidateKeywordValue(state, c_keyword, value))
                return TokenizationResult.Error;

            token = new IncludeToken
            {
                Value = value.Text,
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
            output.Write($"{c_keyword} ");
            output.Write(Value);
        }
    }
}
