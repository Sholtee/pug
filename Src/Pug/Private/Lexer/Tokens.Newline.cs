/********************************************************************************
* Tokens.Newline.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>newline</c> token separating sibling Pug statements.
    /// </summary>
    /// <example><code><![CDATA[p First\np Second]]></code></example>
    internal sealed record NewlineToken : LayoutToken
    {
        // LayoutToken.TryTokenize calls this overload in default mode after it has read indentation once.
        public static TokenizationResult TryTokenize(LexerState state, LineIndentation lineIndentation)
        {
            bool blankLine = state.Source.GetLineBreakLength(lineIndentation.PrefixLength) > 0;

            if (!blankLine && lineIndentation.Indents != state.Indentation.CurrentIndent)
                return TokenizationFailure.Instance;

            state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            int line = state.Source.Consume(lineIndentation.PrefixLength).Line;

            return new TokenizationSuccess
            (
                new NewlineToken
                {
                    Start = new Location(line, 1),
                    End = new Location(line, blankLine ? 1 : state.Indentation.CurrentIndent + 1)
                }
            );
        }

        // Non-default modes register NewlineToken directly, so Tokenizer reflects this single-state signature.
        public new static TokenizationResult TryTokenize(LexerState state)
        {
            if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                return TokenizationFailure.Instance;

            return TryTokenize(state, lineIndentation);
        }
    }
}
