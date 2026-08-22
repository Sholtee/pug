/********************************************************************************
* Tokens.Include.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents an <c>include</c> token for including another Pug file.
    /// </summary>
    /// <example><code><![CDATA[include includes/head.pug]]></code></example>
    internal sealed record IncludeToken : KeywordValueToken
    {
        private const string c_keyword = "include";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!TryReadKeywordValue(source, c_keyword, out string value, out int valueStart, out int tokenEnd))
                return false;

            EnsureKeywordValueNotEmpty(source, c_keyword, value, valueStart);

            tokens.Add
            (
                new IncludeToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write($"{c_keyword} ");
            output.Write(Value);
        }
    }
}
