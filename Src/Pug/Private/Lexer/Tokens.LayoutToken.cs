/********************************************************************************
* Tokens.LayoutToken.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Dispatches indentation-sensitive layout tokenization.
    /// </summary>
    /// <remarks>
    /// Line-end handling registers this dispatcher instead of the concrete layout tokens,
    /// so line indentation is read once before selecting newline, indent, or outdent.
    /// </remarks>
    internal abstract record LayoutToken : Token
    {
        public static TokenizationSuccess? TryTokenize(LexerState state)
        {
            if (LineIndentation.TryRead(state, out LineIndentation lineIndentation))
            {
                if (NewlineToken.TryTokenize(state, lineIndentation) is TokenizationSuccess newLine)
                    return newLine;

                if (IndentToken.TryTokenize(state, lineIndentation) is TokenizationSuccess indent)
                    return indent;

                if (OutdentToken.TryTokenize(state, lineIndentation) is TokenizationSuccess outdent)
                    return outdent;
            }

            return null;
        }

        public static IReadOnlyList<string> ExpectedTokenNames { get; } = [typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name];
    }
}
