/********************************************************************************
* Tokens.AttributeSpread.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents an escaped or unescaped object expansion inside an attribute list.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo" {...dynamicAttrs} {!...trustedAttrs})]]></code></example>
    internal sealed record AttributeSpreadToken : AttributeItemToken
    {
        private const string c_operator = "...";

        /// <summary>
        /// Gets the C# spread expression and its original source span.
        /// </summary>
        public required CSharpSyntax<ExpressionSyntax> Expression { get; init; }

        public static bool TryTokenize(LexerState state, out AttributeSpreadToken token)
        {
            token = null!;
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

            CSharpSyntax<ExpressionSyntax> expression = ExpressionReader.Read(source, expressionStart, '}', out int expressionEnd);

            int next = source.Peek(expressionEnd);
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(expressionEnd), source.Document);

            int trailingOffset = GetTrailingOffset(source, expressionEnd);

            token = new AttributeSpreadToken
            {
                HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                SourceSpan = new
                (
                    source.Document,
                    source.Consume(leadingWhitespace),
                    source.Consume(expressionEnd - leadingWhitespace)
                ),
                Expression = expression,
                MustEscape = mustEscape
            };

            source.Consume(trailingOffset - expressionEnd);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? "{..." : "{!...");
            output.Write(Expression.Syntax.ToFullString());
            output.Write("}");

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
