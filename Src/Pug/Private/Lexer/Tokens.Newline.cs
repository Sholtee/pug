/********************************************************************************
* Tokens.Newline.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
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
        public static bool TryTokenize(LexerState state, LineIndentation lineIndentation, out NewlineToken token)
        {
            token = null!;
            bool blankLine = state.Source.IsEndOfLine(lineIndentation.PrefixLength);

            if (!blankLine && lineIndentation.Indents != state.Indentation.CurrentIndent)
                return false;

            if (!blankLine)
                state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            int line = state.Source.Consume(lineIndentation.PrefixLength).Line;

            token = new NewlineToken
            {
                SourceSpan = new
                (
                    state.Source.Document,
                    new SourceLocation(line, 1),
                    new SourceLocation(line, blankLine ? 1 : state.Indentation.CurrentIndent + 1)
                )
            };

            return true;
        }

        // Provides a single-state entry point for focused tokenization.
        public static bool TryTokenize(LexerState state, out NewlineToken token)
        {
            token = null!;
            if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                return false;

            return TryTokenize(state, lineIndentation, out token);
        }

        public override void WriteTo(ITextOutput output) => output.WriteLine();
    }
}
