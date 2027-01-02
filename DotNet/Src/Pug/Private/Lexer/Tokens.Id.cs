/********************************************************************************
* Tokens.Id.cs                                                                  *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>id</c> token emitted by id shorthand.
    /// </summary>
    /// <example><code><![CDATA[a#main-link]]></code></example>
    internal sealed record IdToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state, out IdToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (source.Peek(0) is not '#')
                return TokenizationResult.NoMatch;

            int nameLength = source.Skip(1, c_nameCharacters);
            if (nameLength is 0)
                return TokenizationResult.NoMatch;

            token = new IdToken
            {
                Value = source.Read(1, nameLength).ToString(),
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Location,
                    source.Consume(nameLength + 1)
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("#");
            output.Write(Value);
        }
    }
}
