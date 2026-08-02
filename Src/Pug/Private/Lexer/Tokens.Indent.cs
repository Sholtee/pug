/********************************************************************************
* Tokens.Indent.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>indent</c> token emitted when a nested block begins.
    /// </summary>
    /// <example><code><![CDATA[ul\n  li One]]></code></example>
    internal sealed record IndentToken : LayoutToken
    {
        /// <summary>
        /// Gets the absolute indentation width, measured in indentation characters from the start of the line, that identifies the newly opened block.
        /// </summary>
        public required int Width { get; init; }

        // LayoutToken.TryTokenize calls this overload with the line indentation it read.
        // The concrete token is reached through the shared layout dispatcher, not registered separately.
        public static bool TryTokenize(LexerState state, IList<Token> tokens, LineIndentation lineIndentation)
        {
            if (lineIndentation.Indents <= state.Indentation.CurrentIndent)
                return false;

            state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;
            state.Indentation.PushIndent(lineIndentation.Indents);

            tokens.Add
            (
                new IndentToken
                {
                    Document = state.Source.Document,
                    Start = new SourceLocation(state.Source.Location.Line + 1, 1),
                    End = state.Source.Consume(lineIndentation.PrefixLength),
                    Width = state.IndentationOffset + lineIndentation.Indents
                }
            );

            return true;
        }
    }
}
