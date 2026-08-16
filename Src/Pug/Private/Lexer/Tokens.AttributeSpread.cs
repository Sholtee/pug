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
    /// Represents an attribute spread that expands an object into element attributes.
    /// </summary>
    /// <example><code><![CDATA[div#foo(attr-1="foo" @spread(dynamicAttrs))]]></code></example>
    internal sealed record AttributeSpreadToken : ExpressionToken
    {
        private const string c_operator = "@spread(";

        /// <summary>
        /// Gets a value indicating whether a trailing separator is followed by non-closing content.
        /// </summary>
        /// <remarks>
        /// The following content has not yet been tokenized, so a value of <see langword="true" />
        /// does not guarantee that it forms another valid attribute item.
        /// </remarks>
        public required bool HasFollowingItem { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int leadingWhitespace = source.Skip(0, c_whitespaceCharacters);
            if (!source.Read(leadingWhitespace, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return false;

            int expressionStart = leadingWhitespace + c_operator.Length;
            expressionStart += source.Skip(expressionStart, c_whitespaceCharacters);

            ExpressionSyntax expression = ReadExpression(source, expressionStart, ')', out int expressionEnd);

            int next = source.Peek(expressionEnd);
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(expressionEnd), source.Document);

            int trailingOffset = expressionEnd + source.Skip(expressionEnd, c_whitespaceCharacters);

            // "," is allowed (but optional) after attributes
            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            tokens.Add
            (
                new AttributeSpreadToken
                {
                    Document = source.Document,
                    HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                    Start = source.Consume(leadingWhitespace),
                    End = source.Consume(expressionEnd - leadingWhitespace),
                    Expression = expression
                }
            );

            source.Consume(trailingOffset - expressionEnd);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_operator);
            output.Write(Expression.ToFullString());
            output.Write(")");

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
