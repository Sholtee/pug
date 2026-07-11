/********************************************************************************
* Tokens.Extends.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>extends</c> token for template inheritance.
    /// </summary>
    /// <example><code><![CDATA[extends layout.pug]]></code></example>
    internal sealed record ExtendsToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, "extends", out string value, out int tokenEnd) || value.Length is 0)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new ExtendsToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
