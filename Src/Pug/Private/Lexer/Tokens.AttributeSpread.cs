/********************************************************************************
* Tokens.AttributeSpread.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an escaped or unescaped object expansion inside an attribute list.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo" {...dynamicAttrs} {!...trustedAttrs})]]></code></example>
    internal sealed record AttributeSpreadToken : AttributeItemToken
    {
        private const string c_operator = "...";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                operatorStart = leadingWhitespace + 1;

            if (source.Peek(leadingWhitespace) is not '{')
                return false;

            bool mustEscape = true;
            if (source.Peek(operatorStart) is '!')
            {
                mustEscape = false;
                operatorStart++;
            }

            if (!source.Read(operatorStart, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return false;

            int expressionStart = operatorStart + c_operator.Length;
            expressionStart += source.Skip(expressionStart, c_whitespaceCharacters);

            ExpressionSyntax expression = ReadExpression(source, expressionStart, '}', out int expressionEnd);

            int next = source.Peek(expressionEnd);
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(expressionEnd), source.Document);

            int trailingOffset = GetTrailingOffset(source, expressionEnd);

            tokens.Add
            (
                new AttributeSpreadToken
                {
                    Document = source.Document,
                    HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                    Start = source.Consume(leadingWhitespace),
                    End = source.Consume(expressionEnd - leadingWhitespace),
                    Expression = expression,
                    MustEscape = mustEscape
                }
            );

            source.Consume(trailingOffset - expressionEnd);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? "{..." : "{!...");
            output.Write(Expression.ToFullString());
            output.Write("}");

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
