/********************************************************************************
* Tokens.Attribute.cs                                                           *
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
    /// Represents an <c>attribute</c> token for a single attribute name and its optional C# value expression.
    /// </summary>
    /// <example><code><![CDATA[input(type="checkbox" checked)]]></code></example>
    internal record AttributeToken : AttributeItemToken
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

        private static bool TryReadValue
        (
            SourceReader source,
            ref int offset,
            out CSharpSyntax<ExpressionSyntax>? expression,
            out bool mustEscape
        )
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
                    expression = null;
                    mustEscape = false;
                    return false;
            }

            expression = ExpressionReader.Read
            (
                source,
                offsetAfterName + source.Skip(offsetAfterName, c_whitespaceCharacters),
                consumeFullText: false,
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
        /// Gets the optional C# value expression and its original source span.
        /// </summary>
        public CSharpSyntax<ExpressionSyntax>? Expression { get; init; }

        public static bool TryTokenize(LexerState state, out AttributeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name))
                return false;

            _ = TryReadValue(source, ref offset, out CSharpSyntax<ExpressionSyntax>? expression, out bool mustEscape);

            int trailingOffset = GetTrailingOffset(source, offset);

            token = new AttributeToken
            {
                HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                SourceSpan = new
                (
                    source.Document,
                    source.Consume(leadingWhitespace),
                    source.Consume(offset - leadingWhitespace)
                ),
                Name = name,
                Expression = expression,
                MustEscape = mustEscape
            };

            source.Consume(trailingOffset - offset);

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(Name);

            if (Expression is not null)
            {
                output.Write(MustEscape ? "=" : "!=");
                output.Write(Expression.Value.Syntax.ToFullString());
            }

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
