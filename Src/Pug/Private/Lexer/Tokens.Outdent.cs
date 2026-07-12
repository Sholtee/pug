/********************************************************************************
* Tokens.Outdent.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an <c>outdent</c> token emitted when a nested block ends.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One\np Outside]]></code></example>
    internal sealed record OutdentToken : LayoutToken
    {
        // Called only by LayoutToken.TryTokenize after it has read the shared line indentation.
        // OutdentToken is not registered directly because it has no standalone lexer modes.
        public static TokenizationResult TryTokenize(LexerState state, LineIndentation lineIndentation)
        {
            IndentationContext indentation = state.Indentation;

            if (indentation.CurrentIndent <= lineIndentation.Indents)
                return TokenizationFailure.Instance;

            indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

            return new TokenizationSuccess
            (
                GetTokens()
            );

            IEnumerable<Token> GetTokens()
            {
                for (int outdentLine = state.Source.Consume(lineIndentation.PrefixLength).Line; indentation.CurrentIndent > lineIndentation.Indents; indentation.PopIndent())
                {
                    if (indentation.NextIndent < lineIndentation.Indents)
                        throw new InvalidOperationException
                        (
                            string.Format
                            (
                                Resources.Culture,
                                Resources.IndentToken_InconsistentIndentation,
                                indentation.NextIndent,
                                indentation.CurrentIndent
                            )
                        );

                    // Emit before popping so the span marks the indentation column being closed.
                    yield return new OutdentToken
                    {
                        Start = new Location(outdentLine, indentation.CurrentIndent),
                        End = new Location(outdentLine, indentation.CurrentIndent + 1)
                    };
                }
            }
        }
    }
}
