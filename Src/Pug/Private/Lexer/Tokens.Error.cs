/********************************************************************************
* Tokens.Error.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Threading;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents a source region skipped while recovering from a lexer error.
    /// </summary>
    internal sealed record ErrorToken : Token
    {
        /// <summary>
        /// Skips damaged source and nested content until a known statement boundary or end of source.
        /// </summary>
        /// <param name="state">The active lexer state.</param>
        /// <param name="errorStart">The source location saved before the failed rule ran.</param>
        /// <param name="recoveryIndent">The indentation width saved before the failed rule ran.</param>
        /// <param name="diagnosticStart">The diagnostic count saved before the failed rule ran.</param>
        /// <param name="cancellationToken">The token used to cancel recovery.</param>
        /// <remarks>
        /// A boundary's line break remains unread so the normal layout rules can handle it.
        /// Skipped text is consumed incrementally and is represented only by its source span.
        /// </remarks>
        public static ErrorToken RecoverToStatementBoundary
        (
            LexerState state,
            SourceLocation errorStart,
            int recoveryIndent,
            int diagnosticStart,
            CancellationToken cancellationToken
        )
        {
            SourceReader source = state.Source;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                ReadOnlySpan<char> line = source.ReadUntil(0, c_lineBreakCharacters);

                // Capture this before Consume, which may compact the reader's buffer and invalidate line.
                bool continued = line.Length > 0 && line[^1] is '`';

                source.Consume(line.Length);

                if (source.Peek(0) is -1)
                    break;

                int lineBreakLength = source.GetLineBreakLength();
                if (lineBreakLength is 0)
                {
                    // A lone CR is unsupported, but recovery must make progress past it.
                    source.Consume(1);
                    continue;
                }

                int indents = source.Skip(lineBreakLength, c_inlineWhitespaceCharacters);

                if
                (
                    // A trailing backtick keeps the next line within the damaged statement.
                    !continued &&
                    // Blank lines do not establish a new statement boundary.
                    !source.IsEndOfLine(lineBreakLength + indents) &&
                    // Resume at a sibling or ancestor; deeper content belongs to the damaged region.
                    indents <= recoveryIndent &&
                    // An outdent must return to an indentation level already established by the lexer.
                    state.Indentation.ContainsIndent(indents) &&
                    // Indentation must match the established style, or use one whitespace character.
                    HasConsistentIndentation(state, lineBreakLength, indents)
                )
                    break;

                source.Consume(lineBreakLength);
            }

            return new ErrorToken
            {
                Diagnostics = state.Diagnostics.ToReadOnlyList(diagnosticStart),
                SourceSpan = new(source.Document, errorStart, source.Location)
            };

            static bool HasConsistentIndentation(LexerState state, int offset, int indents)
            {
                if (indents is 0)
                    return true;

                char indentCharacter = state.Indentation.IndentCharacter ?? (char) state.Source.Peek(offset);
                return state.Source.Skip(offset, stackalloc[] { indentCharacter }) == indents;
            }
        }

        /// <summary>
        /// Writes a visible <c>__ERROR__</c> marker for the malformed region skipped during recovery.
        /// </summary>
        /// <param name="output">The text output to write to.</param>
        public override void WriteTo(ITextOutput output) => output.Write("__ERROR__");
    }
}
