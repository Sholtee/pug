/********************************************************************************
* Tokens.AndAttributes.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents the <c>&amp;attributes</c> token that expands an object into element attributes.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo")&attributes(new Dictionary<string, object?> { ["attr-2"] = "bar" })]]></code></example>
    internal sealed record AndAttributesToken : ExpressionToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            const string c_attributes = "&attributes(";

            if (!source.Read(0, c_attributes.Length).Equals(c_attributes, StringComparison.Ordinal))
                return false;

            tokens.Add
            (
                new AndAttributesToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Expression = ReadExpression(source, c_attributes.Length, ')', out int tokenEnd),
                    End = source.Consume(tokenEnd),
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline("&attributes(");
            writer.WriteInline(Expression.ToFullString());
            writer.WriteInline(")");
        }
    }
}
