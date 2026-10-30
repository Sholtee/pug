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
        private const string c_nameTerminators = "),!=" + c_whitespaceCharacters;

        private static bool TryReadName(SourceReader source, ref int offset, out string name, out char? quote)
        {
            name = null!;
            quote = source.Peek(offset) is int c and ('"' or '\'') ? (char) c : null;

            if (quote is char delimiter)
            {
                // Quoted names may contain attribute delimiters such as "(click)".
                ReadOnlySpan<char> value = source.ReadUntil(offset + 1, [delimiter]);

                if (value.IsEmpty || source.Peek(offset + value.Length + 1) != delimiter)
                    return false;

                int next = source.Peek(offset + value.Length + 2);
                if (next != -1 && c_nameTerminators.IndexOf((char) next) < 0)
                    return false;

                // Looking past the closing quote may have grown the source buffer.
                name = source.Read(offset + 1, value.Length).ToString();
                offset += value.Length + 2;
            }
            else
            {
                ReadOnlySpan<char> value = source.ReadUntil(offset, c_nameTerminators);
                if (value.IsEmpty)
                    return false;

                name = value.ToString();
                offset += value.Length;
            }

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

            // TODO: Retain malformed values only when a C# aware boundary identifies the next
            // attribute or list closer without consuming them as part of the expression.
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
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(offset),
                    source.Document
                );
                return TokenizationResult.Error;
            }

            return TokenizationResult.Matched;
        }
        #endregion

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the name quote when available. 
        /// </summary>
        public char? NameQuote { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out AttributeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name, out char? nameQuote))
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
                NameQuote = nameQuote,
                Expression = expression,
                MustEscape = mustEscape
            };

            source.Consume(trailingOffset - offset);

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            if (NameQuote is not null)
                output.Write(NameQuote.ToString());

            output.Write(Name);

            if (NameQuote is not null)
                output.Write(NameQuote.ToString());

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
