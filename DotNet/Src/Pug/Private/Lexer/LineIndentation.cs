/********************************************************************************
* LineIndentation.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Describes a physical line break and the indentation prefix after it.
    /// </summary>
    /// <param name="LineBreakLength">The length of the physical line break, in characters.</param>
    /// <param name="Indents">The number of inline whitespace characters following the line break.</param>
    /// <param name="IndentCharacter">
    /// The active indentation character, or <see langword="null"/> when the line does not establish structural indentation.
    /// </param>
    internal readonly record struct LineIndentation(int LineBreakLength, int Indents, char? IndentCharacter)
    {
        /// <summary>
        /// Contains the characters recognized as inline whitespace while reading indentation.
        /// </summary>
        public const string InlineWhitespaceCharacters = " \t";

        /// <summary>
        /// Gets the combined length of the physical line break and its following inline whitespace.
        /// </summary>
        public int PrefixLength { get; } = LineBreakLength + Indents;

        /// <summary>
        /// Attempts to inspect a physical line break and its indentation prefix at the current source position without consuming it.
        /// </summary>
        /// <remarks>
        /// Invalid indentation is reported through <paramref name="state"/>. A newly observed indentation character is returned through
        /// <paramref name="indentation"/> so the caller can commit it after successful tokenization.
        /// </remarks>
        /// <param name="state">The lexer state whose source and active indentation character are inspected.</param>
        /// <param name="indentation">
        /// When this method returns <see cref="TokenizationResult.Matched"/>, contains the inspected line indentation; otherwise, the default value.
        /// </param>
        /// <returns>
        /// <see cref="TokenizationResult.Matched"/> for a valid line break and indentation,
        /// <see cref="TokenizationResult.NoMatch"/> when no line break starts here, or
        /// <see cref="TokenizationResult.Error"/> after reporting invalid indentation.
        /// </returns>
        public static TokenizationResult TryRead(LexerState state, out LineIndentation indentation) => TryRead(state, 0, out indentation);

        /// <summary>
        /// Attempts to inspect a physical line break and its indentation prefix at a source offset without consuming it.
        /// </summary>
        /// <remarks>
        /// Invalid indentation is reported through <paramref name="state"/>. A newly observed indentation character is returned through
        /// <paramref name="indentation"/> so the caller can commit it after successful tokenization.
        /// </remarks>
        /// <param name="state">The lexer state whose source and active indentation character are inspected.</param>
        /// <param name="offset">The zero-based offset from the current source position.</param>
        /// <param name="indentation">
        /// When this method returns <see cref="TokenizationResult.Matched"/>, contains the inspected line indentation; otherwise, the default value.
        /// </param>
        /// <returns>
        /// <see cref="TokenizationResult.Matched"/> for a valid line break and indentation at <paramref name="offset"/>,
        /// <see cref="TokenizationResult.NoMatch"/> when no line break starts there, or
        /// <see cref="TokenizationResult.Error"/> after reporting invalid indentation.
        /// </returns>
        public static TokenizationResult TryRead(LexerState state, int offset, out LineIndentation indentation)
        {
            SourceReader source = state.Source;

            int lineBreakLength = source.GetLineBreakLength(offset);

            if (lineBreakLength is 0)
            {
                indentation = default;
                return TokenizationResult.NoMatch;
            }

            int indents = source.Skip(offset + lineBreakLength, InlineWhitespaceCharacters);

            // Whitespace on a blank line is not structural indentation.
            if (source.IsEndOfLine(offset + lineBreakLength + indents))
            {
                indentation = new LineIndentation(lineBreakLength, indents, null);
                return TokenizationResult.Matched;
            }

            char? indentCharacter = state.Indentation.IndentCharacter;

            if (indents > 0)
            {
                indentCharacter ??= (char) source.Peek(offset + lineBreakLength);

                int matchingIndents = source.Skip(offset + lineBreakLength, stackalloc[] { indentCharacter.Value });

                if (matchingIndents != indents)
                {
                    state.Diagnostics.AddLexerError
                    (
                        DiagnosticCode.MixedIndentation,
                        Resources.IndentToken_MixedIndentation,
                        source.GetLocation(offset + lineBreakLength + matchingIndents),
                        source.Document
                    );
                    indentation = default;
                    return TokenizationResult.Error;
                }
            }

            indentation = new LineIndentation(lineBreakLength, indents, indentCharacter);
            return TokenizationResult.Matched;
        }
    }
}
