/********************************************************************************
* LayoutTokenizer.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Tokenizes indentation-sensitive layout in default lexer mode.
    /// </summary>
    /// <remarks>
    /// Default mode uses this dispatcher instead of registering the layout tokens directly,
    /// so the line indentation is read once before selecting newline, indent, or outdent.
    /// </remarks>
    internal abstract record LayoutToken : Token
    {
        public static TokenizationResult TryTokenize(LexerState state)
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

            return TokenizationFailure.Instance;
        }

        public static IReadOnlyList<string> ExpectedTokenNames { get; } = [typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name];
    }
}
