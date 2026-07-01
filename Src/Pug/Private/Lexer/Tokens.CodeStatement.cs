/********************************************************************************
* Tokens.CodeStatement.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents an unbuffered <c>code</c> token for a C# statement.
    /// </summary>
    /// <example><code><![CDATA[- var title = "Pug"]]></code></example>
    internal sealed record CodeStatementToken : ValueToken<string>
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;

            if (source.Peek(0) != '-')
                return TokenizationFailure.Instance;

            int valueStart = source.Skip(1, " \t") + 1;

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            if (value.IsEmpty)
                return TokenizationFailure.Instance;

            return new TokenizationSuccess
            (
                new CodeStatementToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Commit(valueStart + value.Length)
                }
            );
        }
    }
}
