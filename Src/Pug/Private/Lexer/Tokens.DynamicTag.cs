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

            tokens.Add
            (
                new DynamicTagToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Expression = ReadExpression(source, 2, '}', out int tokenEnd),
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("#{");
            writer.WriteInline(Expression.ToFullString());
            writer.WriteInline("}");
        }
    }
}
