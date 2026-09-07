/********************************************************************************
* Tokens.Outdent.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents an <c>outdent</c> token emitted when a nested block ends.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One\np Outside]]></code></example>
    internal sealed record OutdentToken : IndentationToken
    {
        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        // The concrete token is reached through the shared layout dispatcher, not registered separately.
        public static bool TryTokenize(LexerState state, IList<Token> tokens, LineIndentation lineIndentation)
        {
            IndentationContext indentation = state.Indentation;

            if (indentation.CurrentIndent <= lineIndentation.Indents)
                return false;

            indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            for (int outdentLine = state.Source.Consume(lineIndentation.PrefixLength).Line; indentation.CurrentIndent > lineIndentation.Indents; indentation.PopIndent())
            {
                if (indentation.NextIndent < lineIndentation.Indents)
                    throw new SourceException
                    (
                        string.Format
                        (
                            Resources.Culture,
                            Resources.IndentToken_InconsistentIndentation,
                            indentation.NextIndent,
                            indentation.CurrentIndent
                        ),
                        state.Source.Location,
                        state.Source.Document
                    );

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

            return true;
        }
    }
}
