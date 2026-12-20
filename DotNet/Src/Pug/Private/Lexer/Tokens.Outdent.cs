/********************************************************************************
* Tokens.Outdent.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents an <c>outdent</c> token emitted when a nested block ends.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One\np Outside]]></code></example>
    internal sealed record OutdentToken : IndentationToken
    {
        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        // The concrete token is reached through the shared layout dispatcher, not registered separately.
        public static TokenizationResult TryTokenize(LexerState state, IList<Token> tokens, LineIndentation lineIndentation)
        {
            IndentationContext indentation = state.Indentation;

            if (indentation.CurrentIndent <= lineIndentation.Indents)
                return TokenizationResult.NoMatch;

            if (!indentation.ContainsIndent(lineIndentation.Indents))
            {
                (int lowerIndent, int upperIndent) = indentation.GetIndentBounds(lineIndentation.Indents);

                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InconsistentIndentation,
                    string.Format
                    (
                        Resources.Culture,
                        Resources.IndentToken_InconsistentIndentation,
                        lowerIndent,
                        upperIndent
                    ),
                    state.Source.GetLocation(lineIndentation.PrefixLength),
                    state.Source.Document
                );
                return TokenizationResult.Error;
            }

            indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            for (int outdentLine = state.Source.Consume(lineIndentation.PrefixLength).Line; indentation.CurrentIndent > lineIndentation.Indents; indentation.PopIndent())
            {
                // Emit before popping so the span marks the indentation column being closed.
                tokens.Add
                (
                    new OutdentToken
                    {
                        SourceSpan = new
                        (
                            state.Source.Document,
                            new SourceLocation(outdentLine, indentation.CurrentIndent),
                            new SourceLocation(outdentLine, indentation.CurrentIndent + 1)
                        ),
                        Width = state.IndentationOffset + indentation.NextIndent
                    }
                );
            }

            return TokenizationResult.Matched;
        }
    }
}
