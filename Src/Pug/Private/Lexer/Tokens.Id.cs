/********************************************************************************
* Tokens.Id.cs                                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>id</c> token emitted by id shorthand.
    /// </summary>
    /// <example><code><![CDATA[a#main-link]]></code></example>
    internal sealed record IdToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '#')
                return TokenizationFailure.Instance;

            int nameLength = source.Skip(1, NameCharacters);
            if (nameLength is 0)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new IdToken
                {
                    Start = source.Location,
                    Value = source.Read(1, nameLength).ToString(),
                    End = source.Consume(nameLength + 1)
                }
            );
        }
    }
}
