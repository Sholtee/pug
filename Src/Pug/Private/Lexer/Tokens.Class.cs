/********************************************************************************
* Tokens.Class.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>class</c> token emitted by dot class shorthand.
    /// </summary>
    /// <example><code><![CDATA[a.button]]></code></example>
    internal sealed record ClassToken : ValueToken
    {
        private const string
            SignificantNameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_",
            InsignificantNameCharacters = "0123456789-",
            NameCharacters = SignificantNameCharacters + InsignificantNameCharacters;

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '.')
                return TokenizationFailure.Instance;

            int nameLength = source.Skip(1, NameCharacters);
            if (nameLength is 0)
                return TokenizationFailure.Instance;

            if (source.Skip(1, InsignificantNameCharacters) == nameLength)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new ClassToken
                {
                    Start = source.Location,
                    Value = source.Read(1, nameLength).ToString(),
                    End = source.Consume(nameLength + 1)
                }
            );
        }
    }
}
