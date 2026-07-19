/********************************************************************************
* Tokens.DynamicTag.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an <c>interpolation</c> token for a dynamic tag expression.
    /// </summary>
    /// <example><code><![CDATA[#{tagName} Dynamic tag]]></code></example>
    internal sealed record DynamicTagToken : ExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) is not '#' || source.Peek(1) is not '{')
                return false;

            string value = ReadExpression(source, 2, '}', out int tokenEnd);

            tokens.Add
            (
                new DynamicTagToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
