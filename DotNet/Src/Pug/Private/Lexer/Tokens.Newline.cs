/********************************************************************************
* Tokens.Newline.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>newline</c> token separating sibling Pug statements.
    /// </summary>
    /// <example><code><![CDATA[p First\np Second]]></code></example>
    internal sealed record NewlineToken : LayoutToken
    {
        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        public static TokenizationResult TryTokenize(LexerState state, LineIndentation lineIndentation, out NewlineToken token)
        {
            bool blankLine = state.Source.IsEndOfLine(lineIndentation.PrefixLength);

            if (!blankLine && lineIndentation.Indents != state.Indentation.CurrentIndent)
            {
                token = null!;
                return TokenizationResult.NoMatch;
            }

            if (!blankLine)
                state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            int line = state.Source.Consume(lineIndentation.PrefixLength).Line;

            token = new NewlineToken
            {
                SourceSpan = new SourceSpan
                (
                    state.Source.Document,
                    new SourceLocation(line, 1),
                    new SourceLocation(line, blankLine ? 1 : state.Indentation.CurrentIndent + 1)
                )
            };

            return TokenizationResult.Matched;
        }

        // Provides a single-state entry point for focused tokenization.
        public static TokenizationResult TryTokenize(LexerState state, out NewlineToken token)
        {
            token = null!;
            TokenizationResult result = LineIndentation.TryRead(state, out LineIndentation lineIndentation);

            if (result is not TokenizationResult.Matched)
                return result;

            return TryTokenize(state, lineIndentation, out token);
        }

        public override void WriteTo(ITextOutput output) => output.WriteLine();
    }
}
