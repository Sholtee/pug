/********************************************************************************
* Tokens.Attribute.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;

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

                name = value.ToString();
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

        private static bool TryReadOptionalValue(LexerState state, ref int offset, [NotNullWhen(true)] out CSharpSyntax<ExpressionSyntax>? expression, out bool mustEscape)
        {
            SourceReader source = state.Source;
            int offsetAfterName = offset + source.Skip(offset, c_whitespaceCharacters);

            switch (source.Peek(offsetAfterName))
            {
                case c_equalsSign:
                    mustEscape = true;
                    offsetAfterName++;
                    break;

                case c_bangSign when source.Peek(offsetAfterName + 1) is c_equalsSign:
                    mustEscape = false;
                    offsetAfterName += 2;
                    break;

                default:
                    expression = CSharpSyntax.Empty;
                    mustEscape = false;
                    return true;
            }

            // TODO: Retain malformed values only when a C# aware boundary identifies the next
            // attribute or list closer without consuming them as part of the expression.
            if
            (
                !TryReadExpression
                (
                    state,
                    offsetAfterName + source.Skip(offsetAfterName, c_whitespaceCharacters),
                    consumeFullText: false,
                    out expression,
                    out offset
                )
            )
                return false;

            // The surrounding lexer mode checks for a missing closing parenthesis at end of source.
            if
            (
                source.Peek(offset) is int next and not (-1 or ')' or ',') &&
                c_whitespaceCharacters.IndexOf((char) next) < 0
            )
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(offset),
                    source.Document
                );

                expression = null;
                return false;
            }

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

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                offset = leadingWhitespace;

            if (!TryReadName(source, ref offset, out string name, out char? nameQuote))
                return TokenizationResult.NoMatch;

            if (!TryReadOptionalValue(state, ref offset, out CSharpSyntax<ExpressionSyntax>? expression, out bool mustEscape))
                return TokenizationResult.Error;

            int
                trailingOffset = offset + source.Skip(offset, c_whitespaceCharacters),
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

            if (Separator is not null)
                output.Write(Separator);
        }
    }
}
