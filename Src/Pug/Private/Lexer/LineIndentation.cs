/********************************************************************************
* LineIndentation.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Describes a physical line break and the indentation prefix after it.
    /// </summary>
    internal readonly record struct LineIndentation(int LineBreakLength, int Indents, char? IndentCharacter)
    {
        public const string InlineWhitespaceCharacters = " \t";

        public int PrefixLength { get; } = LineBreakLength + Indents;

        public static bool TryRead(LexerState state, out LineIndentation indentation) => TryRead(state, 0, out indentation);

        public static bool TryRead(LexerState state, int offset, out LineIndentation indentation)
        {
            SourceReader source = state.Source;

            int lineBreakLength = source.GetLineBreakLength(offset);

            if (lineBreakLength is 0)
            {
                indentation = default;
                return false;
            }

            int indents = source.Skip(offset + lineBreakLength, InlineWhitespaceCharacters);

            // Whitespace on a blank line is not structural indentation.
            if (source.IsEndOfLine(offset + lineBreakLength + indents))
            {
                indentation = new LineIndentation(lineBreakLength, indents, null);
                return true;
            }

            char? indentCharacter = state.Indentation.IndentCharacter;

            if (indents > 0)
            {
                char observedIndentCharacter = (char) source.Peek(offset + lineBreakLength);

                indentCharacter ??= observedIndentCharacter;

                int matchingIndents = source.Skip(offset + lineBreakLength, stackalloc[] { indentCharacter.Value });

                if (observedIndentCharacter != indentCharacter || matchingIndents != indents)
                    throw new LexerException
                    (
                        Resources.IndentToken_MixedIndentation,
                        source.GetLocation(offset + lineBreakLength + (observedIndentCharacter == indentCharacter ? matchingIndents : 0))
                    );
            }

            indentation = new LineIndentation(lineBreakLength, indents, indentCharacter);
            return true;
        }
    }
}
