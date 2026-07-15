/********************************************************************************
* Tokens.Case.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>case</c> token that starts a switch-style selection.
    /// </summary>
    /// <example><code><![CDATA[case role]]></code></example>
    internal sealed record CaseToken : KeywordValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordExpression(source, "case", out string value, out int tokenEnd))
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new CaseToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
