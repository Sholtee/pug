/********************************************************************************
* Tokens.EscapedAttributeSpread.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Lexer
{
    using Exceptions;
    using Properties;

    /// <summary>
    /// Represents a spread-shaped valueless attribute escaped with an additional pair of braces.
    /// </summary>
    /// <example><code><![CDATA[div({{...attributes}})]]></code></example>
    internal sealed record EscapedAttributeSpreadToken : AttributeToken
    {
        private const string c_operator = "...";

        private static int FindItemEnd(SourceReader source, int start)
        {
            ReadOnlySpan<char> value = source.ReadUntil(start, c_lineBreakCharacters);

            int closingStart = value.IndexOf("}}", StringComparison.Ordinal);
            if (closingStart < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(start + value.Length), source.Document);

            // The final two braces in the first closing run form the delimiter, allowing
            // an expression-ending '}' immediately before it. Embedded "}}" is not supported.
            ReadOnlySpan<char> trailing = value[(closingStart + 2)..];

            int
                itemEnd = start + value.Length - trailing.TrimStart("}").Length,
                next = source.Peek(itemEnd);

            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(itemEnd), source.Document);

            return itemEnd;
        }

        public static bool TryTokenize(LexerState state, out EscapedAttributeSpreadToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            int
                leadingWhitespace = source.Skip(0, c_whitespaceCharacters),
                operatorStart = leadingWhitespace + 2;

            if (source.Peek(leadingWhitespace) is not '{' || source.Peek(leadingWhitespace + 1) is not '{')
                return false;

            if (source.Peek(operatorStart) is '!')
                operatorStart++;

            if (!source.Read(operatorStart, c_operator.Length).Equals(c_operator, StringComparison.Ordinal))
                return false;

            int
                itemEnd = FindItemEnd(source, operatorStart + c_operator.Length),
                nameStart = leadingWhitespace + 1;

            int trailingOffset = GetTrailingOffset(source, itemEnd);

            bool hasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')');
            SourceLocation start = source.Consume(leadingWhitespace);
            string name = source.Read(nameStart, itemEnd - nameStart - 1).ToString();
            SourceLocation end = source.Consume(itemEnd - leadingWhitespace);

            token = new EscapedAttributeSpreadToken
            {
                Expression = null!, // A value must not be written for an escaped spread name.
                HasFollowingItem = hasFollowingItem,
                MustEscape = false,
                Name = name,
                SourceSpan = new(source.Document, start, end)
            };

            source.Consume(trailingOffset - itemEnd);

            return true;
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
