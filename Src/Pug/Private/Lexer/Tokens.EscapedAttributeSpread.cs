/********************************************************************************
* Tokens.EscapedAttributeSpread.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Properties;

    /// <summary>
    /// Represents a spread-shaped valueless attribute escaped with an additional pair of braces.
    /// </summary>
    /// <example><code><![CDATA[div({{...attributes}})]]></code></example>
    internal sealed record EscapedAttributeSpreadToken : AttributeToken
    {
        private const string c_operator = "...";

        private static bool TryFindItemEnd(LexerState state, int start, out int itemEnd)
        {
            SourceReader source = state.Source;
            ReadOnlySpan<char> value = source.ReadUntil(start, c_lineBreakCharacters);

            int closingStart = value.IndexOf("}}", StringComparison.Ordinal);
            if (closingStart < 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(start + value.Length),
                    source.Document
                );
                itemEnd = 0;
                return false;
            }

            // The final two braces in the first closing run form the delimiter, allowing
            // an expression-ending '}' immediately before it. Embedded "}}" is not supported.
            ReadOnlySpan<char> trailing = value[(closingStart + 2)..];

            itemEnd = start + value.Length - trailing.TrimStart("}").Length;
            int next = source.Peek(itemEnd);

            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
            {
                state.Diagnostics.AddLexerError
                (
                    DiagnosticCode.InvalidExpression,
                    Resources.ValueToken_InvalidExpression,
                    source.GetLocation(itemEnd),
                    source.Document
                );
                itemEnd = 0;
                return false;
            }

            return true;
        }

        public static TokenizationResult TryTokenize(LexerState state, out EscapedAttributeSpreadToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                operatorStart = leadingWhitespace + 2;

            if (source.Peek(leadingWhitespace) is not '{' || source.Peek(leadingWhitespace + 1) is not '{')
                return TokenizationResult.NoMatch;

            if (source.Peek(operatorStart) is '!')
                operatorStart++;

            if (!source.Read(operatorStart, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            if (!TryFindItemEnd(state, operatorStart + c_operator.Length, out int itemEnd))
                return TokenizationResult.Error;

            int
                nameStart = leadingWhitespace + 1,
                trailingOffset = GetTrailingOffset(source, itemEnd);

            token = new EscapedAttributeSpreadToken
            {
                Expression = CSharpSyntax.Empty, // A value must not be written for an escaped spread name.
                HasFollowingItem = source.Peek
                (
                    trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)
                ) is not (-1 or ')'),
                MustEscape = false,
                Name = source.Read(nameStart, itemEnd - nameStart - 1).ToString(),
                SourceSpan = new
                (
                    source.Document,
                    source.GetLocation(leadingWhitespace),
                    source.GetLocation(itemEnd)
                )
            };

            source.Consume(trailingOffset);

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write("{");
            output.Write(Name);
            output.Write("}");

            if (HasFollowingItem)
                output.Write(" ");
        }
    }
}
