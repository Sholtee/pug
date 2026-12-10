/********************************************************************************
* Tokens.AttributeSpread.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an escaped or unescaped object expansion inside an attribute list.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo" {...dynamicAttrs} !{...trustedAttrs})]]></code></example>
    internal sealed record AttributeSpreadToken : AttributeItemToken
    {
        private const string c_prefix = "{...";

        public static TokenizationResult TryTokenize(LexerState state, out AttributeSpreadToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int leadingWhitespace = source.Skip(0, c_whitespaceCharacters);
            bool mustEscape = source.Peek(leadingWhitespace) is not '!';
            int prefixStart = mustEscape ? leadingWhitespace : leadingWhitespace + 1;

            if (!source.Read(prefixStart, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            int expressionStart = prefixStart + c_prefix.Length;
            expressionStart += source.Skip(expressionStart, c_inlineWhitespaceCharacters);

            if
            (
                !TryReadExpression(state, expressionStart, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int expressionEnd) ||
                !ValidateExpressionBoundary(state, expressionEnd)
            )
                return TokenizationResult.Error;

            int trailingOffset = GetTrailingOffset(source, expressionEnd, out char? followingItemStart);

            token = new AttributeSpreadToken
            {
                HasFollowingItem = followingItemStart.HasValue,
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

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(MustEscape ? c_prefix : "!" + c_prefix);
            output.Write(Expression.Syntax.ToFullString());
            output.Write("}");

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
