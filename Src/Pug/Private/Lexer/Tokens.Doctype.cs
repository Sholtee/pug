/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "doctype", out string value, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new DoctypeToken
                {
                    Start = source.Location,
                    Value = value,  // empty values are allowed
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
