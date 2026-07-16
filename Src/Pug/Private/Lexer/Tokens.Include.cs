/********************************************************************************
* Tokens.Include.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : KeywordValueToken
    {
        public static TokenizationSuccess? TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "include", out string value, out int tokenEnd) || value.Length is 0)
                return null;

            return new TokenizationSuccess
            (
                new IncludeToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
