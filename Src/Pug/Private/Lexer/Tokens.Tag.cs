/********************************************************************************
* Tokens.Tag.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>tag</c> token for an element name.
    /// </summary>
    /// <example><code><![CDATA[p Hello]]></code></example>
    internal sealed record TagToken : ValueToken
    {
        private const string
            WordCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_",
            NameCharacters = WordCharacters + "-:";

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            int tokenEnd = source.Skip(0, WordCharacters);
            if (tokenEnd is 0)
                return TokenizationFailure.Instance;

            tokenEnd += source.Skip(tokenEnd, NameCharacters);

            while (source.Peek(tokenEnd - 1) is '-' or ':')
                tokenEnd--;

            return new TokenizationSuccess
            (
                new TagToken
                {
                    Start = source.Location,
                    Value = source.Read(0, tokenEnd).ToString(),
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
