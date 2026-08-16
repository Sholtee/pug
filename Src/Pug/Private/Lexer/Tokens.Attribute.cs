/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents an <c>attribute</c> token for a single attribute name and its C# value expression.
    /// </summary>
    /// <example><code><![CDATA[input(type="checkbox" checked)]]></code></example>
    internal sealed record AttributeToken : RenderedValueToken
    {
        #region Private
        private static bool TryReadName(SourceReader source, ref int offset, out string name)
        {
            // ')' closes the attributes list and ',' separates attributes; neither can start a name.
            ReadOnlySpan<char> value = source.ReadUntil(offset, "),!=" + c_whitespaceCharacters);

            if (value.IsEmpty)
            {
                name = string.Empty;
                return false;
            }

            name = value.ToString();
            offset += value.Length;
            return true;
        }

        private static bool TryReadValue(SourceReader source, ref int offset, out ExpressionSyntax expression, out bool mustEscape)
        {
            int offsetAfterName = offset + source.Skip(offset, c_whitespaceCharacters);

            switch (source.Peek(offsetAfterName))
            {
                case '=':
                    mustEscape = true;
                    offsetAfterName++;
                    break;

                case '!' when source.Peek(offsetAfterName + 1) is '=':
                    mustEscape = false;
                    offsetAfterName += 2;
                    break;

                default:
                    expression = null!;
                    mustEscape = false;
                    return false;
            }

            expression = ReadExpression
            (
                source,
                offsetAfterName + source.Skip(offsetAfterName, c_whitespaceCharacters),
                out offset
            );

            int next = source.Peek(offset);

            // End of source is a valid boundary for the expression itself. The surrounding lexer mode
            // remains responsible for requiring EndAttributesToken, so an unclosed attribute list still fails.
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(offset), source.Document);

            return true;
        }
        #endregion

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets a value indicating whether a trailing separator is followed by non-closing content.
        /// </summary>
        /// <remarks>
        /// The following content has not yet been tokenized, so a value of <see langword="true" />
        /// does not guarantee that it forms another valid attribute.
        /// </remarks>
        public required bool HasFollowingItem { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name))
                return false;

            if (!TryReadValue(source, ref offset, out ExpressionSyntax expression, out bool mustEscape))
            {
                expression = SyntaxFactory.LiteralExpression
                (
                    SyntaxKind.StringLiteralExpression,
                    SyntaxFactory.Literal(name)
                );
                mustEscape = false;
            }

            int trailingOffset = offset + source.Skip(offset, c_whitespaceCharacters);

            // "," is allowed (but optional) after attributes
            if (source.Peek(trailingOffset) is ',')
                trailingOffset++;

            tokens.Add
            (
                new AttributeToken
                {
                    Document = source.Document,
                    HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                    Start = source.Consume(leadingWhitespace),
                    End = source.Consume(offset - leadingWhitespace),
                    Name = name,
                    Expression = expression,
                    MustEscape = mustEscape
                }
            );

            source.Consume(trailingOffset - offset);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(Name);
            output.Write(MustEscape ? "=" : "!=");
            output.Write(Expression.ToFullString());

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
