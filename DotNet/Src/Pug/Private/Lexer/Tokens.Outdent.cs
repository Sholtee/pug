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

            state.Source.Consume(lineIndentation.PrefixLength);

            CloseTo(state, tokens, lineIndentation.Indents);

            return TokenizationResult.Matched;
        }

        /// <summary>
        /// Closes all levels above the target indentation at the current source position.
        /// </summary>
        public static void CloseTo(LexerState state, IList<Token> tokens, int targetIndent)
        {
            SourceReader source = state.Source;

            for (IndentationContext indentation = state.Indentation; indentation.CurrentIndent > targetIndent; indentation.PopIndent())
                tokens.Add
                (
                    new OutdentToken
                    {
                        SourceSpan = new SourceSpan(source.Document, source.Location, source.Location),
                        Width = state.IndentationOffset + indentation.NextIndent
                    }
                );
        }
    }
}
