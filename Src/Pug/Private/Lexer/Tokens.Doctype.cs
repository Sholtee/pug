/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : KeywordValueToken
    {
        private const string c_keyword = "doctype";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int tokenEnd))
                return false;

            tokens.Add
            (
                new DoctypeToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,  // empty values are allowed
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_keyword);

            if (Value.Length > 0)
            {
                output.Write(" ");
                output.Write(Value);
            }
        }
    }
}
