/********************************************************************************
* LineIndentation.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Describes a physical line break and the indentation prefix after it.
    /// </summary>
    internal readonly record struct LineIndentation(int LineBreakLength, int Indents, char? IndentCharacter)
    {
        public int PrefixLength { get; } = LineBreakLength + Indents;

        public static bool TryRead(LexerState state, out LineIndentation indentation)
        {
            SourceReader source = state.Source;

            int lineBreakLength = source.Peek(0) switch
            {
                '\n' => 1,
                '\r' when source.Peek(1) == '\n' => 2,
                _ => -1
            };

            if (lineBreakLength is -1)
            {
                indentation = default;
                return false;
            }

            int indents = source.Skip(lineBreakLength, " \t");
            char? indentCharacter = state.Indentation.IndentCharacter;

            if (indents > 0)
            {
                char observedIndentCharacter = (char) source.Peek(lineBreakLength);

                indentCharacter ??= observedIndentCharacter;

                if (observedIndentCharacter != indentCharacter || source.Skip(lineBreakLength, stackalloc[] { indentCharacter.Value }) != indents)
                    throw new InvalidOperationException(Resources.IndentToken_MixedIndentation);
            }

            indentation = new LineIndentation(lineBreakLength, indents, indentCharacter);
            return true;
        }
    }
}
