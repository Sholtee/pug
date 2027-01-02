/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
    internal sealed record AttributeToken : RenderedValueToken
    {
        #region Private
        private const char
            c_equalsSign = '=',
            c_bangSign = '!';

        private const string c_nameTerminators = "),!=" + c_whitespaceCharacters;

        private readonly record struct AttributeName(string Text, char? Quote, int TokenEnd);

        private readonly record struct AttributeValue(CSharpSyntax<ExpressionSyntax> Expression, bool MustEscape, int TokenEnd);

        private static bool TryReadName(SourceReader source, int start, out AttributeName result)
        {
            result = default;

            char? quote = source.Peek(start) is int c and ('"' or '\'')
                ? (char) c
                : null;

            int nameStart = quote is null ? start : start + 1;

            // Quoted names may contain attribute delimiters such as "(click)".
            ReadOnlySpan<char> value = source.ReadUntil(nameStart, quote is char delimiter ? [delimiter] : c_nameTerminators);
            if (value.IsEmpty)
                return false;

            int end = nameStart + value.Length;
            if (quote is char closingQuote)
            {
                if (source.Peek(end) != closingQuote)
                    return false;

                end++;
                int next = source.Peek(end);
                if (next != -1 && c_nameTerminators.IndexOf((char) next) < 0)
                    return false;
            }

            result = new AttributeName
            (
                value.ToString(),
                quote,
                end
            );
            return true;
        }

        private static bool TryReadOptionalValue(LexerState state, int start, out AttributeValue result)
        {
            SourceReader source = state.Source;
            int offset = start + source.Skip(start, c_whitespaceCharacters);
            bool mustEscape;

            switch (source.Peek(offset))
            {
                case c_equalsSign:
                    mustEscape = true;
                    offset++;
                    break;

                case c_bangSign when source.Peek(offset + 1) is c_equalsSign:
                    mustEscape = false;
                    offset += 2;
                    break;

                default:
                    result = new AttributeValue(CSharpSyntax.Empty, false, start);
                    return true;
            }

            // TODO: Retain malformed values only when a C# aware boundary identifies the next
            // attribute or list closer without consuming them as part of the expression.
            result = default;
            offset += source.Skip(offset, c_whitespaceCharacters);
            if (!TryReadExpression(state, offset, consumeFullText: false, out ExpressionResult parsed))
                return false;

            // The surrounding lexer mode checks for a missing closing parenthesis at end of source.
            if
            (
                source.Peek(parsed.TokenEnd) is int next and not (-1 or ')' or ',') &&
                c_whitespaceCharacters.IndexOf((char) next) < 0
            )
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(parsed.TokenEnd),
                    source.Document
                );
                return false;
            }

            result = new AttributeValue(parsed.Expression, mustEscape, parsed.TokenEnd);
            return true;
        }
        #endregion

        /// <summary>
        /// Gets the attribute name.
        /// </summary>
        public required string Name { get; init; }

        /// <summary>
        /// Gets the single or double quote enclosing the attribute name, or <see langword="null"/> for an unquoted name.
        /// </summary>
        /// <example>
        /// In <c>button("@attributes"=handler)</c>, <see cref="Name"/> is <c>@attributes</c>
        /// and <see cref="NameQuote"/> is <c>'"'</c>. The quoted name denotes a literal attribute.
        /// </example>
        public char? NameQuote { get; init; }

        /// <summary>
        /// Gets whether this token has the unquoted <c>@attributes</c> name that marks a spread on an element.
        /// </summary>
        /// <example><c>button(@attributes=attrs)</c> spreads the attributes in <c>attrs</c>.</example>
        public bool IsSpread => this is { Name: "@attributes", NameQuote: null };

        /// <summary>
        /// Gets the separator that <see cref="WriteTo"/> writes after this attribute.
        /// </summary>
        /// <value>
        /// A single space for whitespace between attributes, <c>", "</c> for an explicit comma
        /// between attributes, or <see langword="null"/> for the last attribute, even with a trailing comma.
        /// </value>
        public string? Separator { get; init; }

        public static TokenizationResult TryTokenize(LexerState state, out AttributeToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int leadingWhitespace = source.Skip(0, c_whitespaceCharacters);
            if (!TryReadName(source, leadingWhitespace, out AttributeName name))
                return TokenizationResult.NoMatch;

            if (!TryReadOptionalValue(state, name.TokenEnd, out AttributeValue value))
                return TokenizationResult.Error;

            int
                trailingOffset = value.TokenEnd + source.Skip(value.TokenEnd, c_whitespaceCharacters),
                next = source.Peek(trailingOffset);
            bool hasComma = next is ',';

            if (hasComma)
            {
                trailingOffset++;
                // Whitespace after the comma belongs to the next token.
                next = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters));
            }

            token = new AttributeToken
            {
                // Keep explicit commas that may disambiguate adjacent C# expressions.
                Separator = next is -1 or ')' ? null : hasComma ? ", " : " ",
                SourceSpan = new SourceSpan
                (
                    source.Document,
                    source.Consume(leadingWhitespace),
                    source.Consume(value.TokenEnd - leadingWhitespace)
                ),
                Name = name.Text,
                NameQuote = name.Quote,
                Expression = value.Expression,
                MustEscape = value.MustEscape
            };

            source.Consume(trailingOffset - value.TokenEnd);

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

            if (Separator is not null)
                output.Write(Separator);
        }
    }
}
