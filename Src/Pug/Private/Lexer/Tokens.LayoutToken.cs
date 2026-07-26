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
        public static bool TryTokenize(LexerState state, IList<Token> tokens) =>
            LineIndentation.TryRead(state, out LineIndentation lineIndentation) &&
            (
                NewlineToken.TryTokenize(state, tokens, lineIndentation) ||
                IndentToken.TryTokenize(state, tokens, lineIndentation)  ||
                OutdentToken.TryTokenize(state, tokens, lineIndentation)
            );

        public static IReadOnlyList<string> ExpectedTokenNames { get; } = [typeof(IndentToken).Name, typeof(NewlineToken).Name, typeof(OutdentToken).Name];
    }
}
