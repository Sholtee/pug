/********************************************************************************
* SourceLocation.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Runtime.CompilerServices;

namespace Pug
{
    /// <summary>
    /// Identifies a one-based position in a Pug source document.
    /// </summary>
    /// <param name="Line">The one-based line number.</param>
    /// <param name="Column">The one-based column number.</param>
    public readonly record struct SourceLocation(int Line, int Column)
    {
        /// <summary>
        /// Returns the position after the supplied text. Only LF and CRLF start a new line.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal SourceLocation Advance(ReadOnlySpan<char> text)
        {
            int
                line = Line,
                column = Column;

            for (int nextLineBreak; (nextLineBreak = text.IndexOf('\n')) is not -1;)
            {
                line++;
                column = 1;
                text = text[(nextLineBreak + 1)..];
            }

            return new SourceLocation(line, column + text.Length);
        }
    }
}
