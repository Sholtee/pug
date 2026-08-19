/********************************************************************************
* Tokens.EscapedAttributeSpread.cs                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Represents a spread-shaped valueless attribute escaped with an additional pair of braces.
    /// </summary>
    /// <example><code><![CDATA[div({{...attributes}})]]></code></example>
    internal sealed record EscapedAttributeSpreadToken : AttributeToken
    {
        #region Private
        private const string c_operator = "...";

        private static int FindItemEnd(SourceReader source, int start)
        {
            int
                braceDepth = 2,
                quote = -1;

            bool isEscaped = false;

            for (int offset = start; ; offset++)
            {
                int value = source.Peek(offset);
                if (value is -1 or '\r' or '\n')
                    throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(offset), source.Document);

                if (quote >= 0)
                {
                    if (isEscaped)
                    {
                        isEscaped = false;
                        continue;
                    }

                    if (value is '\\')
                    {
                        isEscaped = true;
                        continue;
                    }

                    if (value == quote)
                        quote = -1;

                    continue;
                }

                if (value is '\'' or '"' or '`')
                {
                    quote = value;
                    continue;
                }

                if (value is '{')
                {
                    braceDepth++;
                    continue;
                }

                if (value is '}' && --braceDepth is 0)
                    return offset + 1;
            }
        }
        #endregion

        public new static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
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

            string name = source.Read(nameStart, itemEnd - nameStart - 1).ToString();

            int next = source.Peek(itemEnd);
            if (next is not (-1 or ')' or ',') && c_whitespaceCharacters.IndexOf((char) next) < 0)
                throw new SourceException(Resources.ValueToken_InvalidExpression, source.GetLocation(itemEnd), source.Document);

            int trailingOffset = GetTrailingOffset(source, itemEnd);

            tokens.Add
            (
                new EscapedAttributeSpreadToken
                {
                    Document = source.Document,
                    HasFollowingItem = source.Peek(trailingOffset + source.Skip(trailingOffset, c_whitespaceCharacters)) is not (-1 or ')'),
                    Start = source.Consume(leadingWhitespace),
                    End = source.Consume(itemEnd - leadingWhitespace),
                    Expression = null!, // A value must not be written for an escaped spread name.
                    MustEscape = false,
                    Name = name
                }
            );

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
