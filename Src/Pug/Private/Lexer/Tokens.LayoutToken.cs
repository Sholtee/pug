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
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            if (LineIndentation.TryRead(state, out LineIndentation lineIndentation))
            {
                if (NewlineToken.TryTokenize(state, tokens, lineIndentation))
                    return true;

                if (IndentToken.TryTokenize(state, tokens, lineIndentation))
                    return true;

                if (OutdentToken.TryTokenize(state, tokens, lineIndentation))
                    return true;
            }

            return false;
        }

        public static IReadOnlyList<string> ExpectedTokenNames { get; } = [typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name];
    }
}
