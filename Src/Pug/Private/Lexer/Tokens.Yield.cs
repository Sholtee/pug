/********************************************************************************
* Tokens.Yield.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>yield</c> token for yielding a template block.
    /// </summary>
    /// <example><code><![CDATA[yield]]></code></example>
    internal sealed record YieldToken : Token
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            const string c_keyword = "yield";

            if (!source.Read(0, c_keyword.Length).Equals(c_keyword, StringComparison.Ordinal))
                return false;

            int tokenEnd = c_keyword.Length + source.Skip(c_keyword.Length, c_inlineWhitespaceCharacters);
            if (!source.IsEndOfLine(tokenEnd))
                return false;

            tokens.Add
            (
                new YieldToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer) => writer.WriteInline("yield");
    }
}
