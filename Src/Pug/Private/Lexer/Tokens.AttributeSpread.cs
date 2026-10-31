/********************************************************************************
* Tokens.AttributeSpread.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents an escaped or unescaped object expansion inside an attribute list.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo" {...dynamicAttrs} {!...trustedAttrs})]]></code></example>
    internal sealed record AttributeSpreadToken : AttributeItemToken
    {
        private const string c_operator = "...";

        public static TokenizationResult TryTokenize(LexerState state, out AttributeSpreadToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                operatorStart = leadingWhitespace + 1;

            if (source.Peek(leadingWhitespace) is not '{')
                return TokenizationResult.NoMatch;

            bool mustEscape = source.Peek(operatorStart) is not '!';
            if (!mustEscape)
                operatorStart++;  // skip the !

            if (!source.Read(operatorStart, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            int expressionStart = operatorStart + c_operator.Length;
            expressionStart += source.Skip(expressionStart, c_inlineWhitespaceCharacters);

            if (!TryReadExpression(state, expressionStart, '}', out CSharpSyntax<ExpressionSyntax>? expression, out int expressionEnd))
                return TokenizationResult.Error;

            int next = source.Peek(expressionEnd);
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(expressionEnd),
                    source.Document
                );
                return TokenizationResult.Error;
            }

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

            return TokenizationResult.Matched;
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
