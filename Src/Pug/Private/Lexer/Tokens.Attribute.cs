/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Pug.Lexer
{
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

        private static TokenizationResult TryReadValue(LexerState state, ref int offset, out CSharpSyntax<ExpressionSyntax> expression, out bool mustEscape)
        {
            SourceReader source = state.Source;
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
                    expression = CSharpSyntax.Empty;
                    mustEscape = false;
                    return TokenizationResult.NoMatch;
            }

            if (!TryReadExpression
            (
                state,
                offsetAfterName + source.Skip(offsetAfterName, c_whitespaceCharacters),
                consumeFullText: false,
                out expression!,
                out offset
            ))
                return TokenizationResult.Error;

            int next = source.Peek(offset);

            // End of source is a valid boundary for the expression itself. The surrounding lexer mode
            // remains responsible for requiring EndAttributesToken, so an unclosed attribute list still fails.
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
            {
                state.Diagnostics.AddError(Resources.ValueToken_InvalidExpression, source.GetLocation(offset), source.Document);
                return TokenizationResult.Error;
            }

            return TokenizationResult.Matched;
        }
        #endregion

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out AttributeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name))
                return TokenizationResult.NoMatch;

            if (TryReadValue(state, ref offset, out CSharpSyntax<ExpressionSyntax> expression, out bool mustEscape) is TokenizationResult.Error)
                return TokenizationResult.Error;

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

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(Name);

            if (Expression != CSharpSyntax.Empty)
            {
                output.Write(MustEscape ? "=" : "!=");
                output.Write(Expression.Syntax.ToFullString());
            }

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
