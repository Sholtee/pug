/********************************************************************************
* Tokens.Indent.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>indent</c> token emitted when a nested block begins.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One]]></code></example>
    internal sealed record IndentToken : LayoutToken
    {
        public required int Value { get; init; }

        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        // The concrete token is reached through the shared layout dispatcher, not registered separately.
        public static TokenizationSuccess? TryTokenize(LexerState state, LineIndentation lineIndentation)
        {
            if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
                return null;

            state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;
            state.Indentation.PushIndent(lineIndentation.Indents);

            int line = state.Source.Location.Line + 1;

            return new TokenizationSuccess
            (
                new IndentToken
                {
                    Start = new Location(line, 1),
                    End = state.Source.Consume(lineIndentation.PrefixLength),
                    Value = lineIndentation.Indents
                }
            );
        }
    }
}
