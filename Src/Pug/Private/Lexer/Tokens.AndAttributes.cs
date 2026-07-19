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

            int
                expressionStart = c_attributes.Length,
                firstNonWhitespace = expressionStart + source.Skip(expressionStart, " \t"),
                tokenEnd;

            string value;
            if (source.Peek(firstNonWhitespace) is ')')
            {
                value = source.Read(expressionStart, firstNonWhitespace - expressionStart).ToString();
                tokenEnd = firstNonWhitespace + 1;
            }
            else
                value = ReadExpression(source, expressionStart, ')', out tokenEnd);

            tokens.Add
            (
                new AndAttributesToken
                {
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd),
                }
            );

            return true;
        }
    }
}
