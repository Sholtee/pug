/********************************************************************************
* Tokens.Indent.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>indent</c> token emitted when a nested block begins.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One]]></code></example>
    internal sealed record IndentToken : IndentationToken
    {
        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        // The concrete token is reached through the shared layout dispatcher, not registered separately.
        public static TokenizationResult TryTokenize(LexerState state, LineIndentation lineIndentation, out IndentToken token)
        {
            if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;
            state.Indentation.PushIndent(lineIndentation.Indents);

            token = new IndentToken
            {
                SourceSpan = new SourceSpan
                (
                    state.Source.Document,
                    new SourceLocation(state.Source.Location.Line + 1, 1),
                    state.Source.Consume(lineIndentation.PrefixLength)
                ),
                Width = state.IndentationOffset + lineIndentation.Indents
            };

            return TokenizationResult.Matched;
        }
    }
}
