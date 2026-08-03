/********************************************************************************
* Tokens.Newline.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>newline</c> token separating sibling Pug statements.
    /// </summary>
    /// <example><code><![CDATA[p First\np Second]]></code></example>
    internal sealed record NewlineToken : LayoutToken
    {
        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        public static bool TryTokenize(LexerState state, IList<Token> tokens, LineIndentation lineIndentation)
        {
            bool blankLine = state.Source.IsEndOfLine(lineIndentation.PrefixLength);

            if (!blankLine && lineIndentation.Indents != state.Indentation.CurrentIndent)
                return false;

            if (!blankLine)
                state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            int line = state.Source.Consume(lineIndentation.PrefixLength).Line;

            tokens.Add
            (
                new NewlineToken
                {
                    Document = state.Source.Document,
                    Start = new SourceLocation(line, 1),
                    End = new SourceLocation(line, blankLine ? 1 : state.Indentation.CurrentIndent + 1)
                }
            );

            return true;
        }

        // Provides a single-state entry point for focused tokenization.
        public new static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            if (!LineIndentation.TryRead(state, out LineIndentation lineIndentation))
                return false;

            return TryTokenize(state, tokens, lineIndentation);
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteNewline();
    }
}
