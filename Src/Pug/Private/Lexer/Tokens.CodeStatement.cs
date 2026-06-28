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
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (source.Peek(0) != '-')
                return false;

            int valueStart = source.Skip(1, " \t") + 1;

            if (source.Peek(valueStart) is -1 or '\r' or '\n')
                return false;

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            token = new CodeStatementToken
            {
                Start = source.Location,
                Value = value.ToString(),
                End = source.Commit(valueStart + value.Length)
            };

            return true;
        }
    }
}
