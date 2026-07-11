/********************************************************************************
* Tokens.Doctype.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>doctype</c> token.
    /// </summary>
    /// <example><code><![CDATA[doctype html]]></code></example>
    internal sealed record DoctypeToken : ValueToken
    {
        public static TokenizationResult TryTokenize(LexerState state)
        {
            const string doctype = "doctype";

            SourceReader source = state.Source;

            if (!source.Read(0, doctype.Length).Equals(doctype, StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            int valueStart = doctype.Length + source.Skip(doctype.Length, " ");
            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            return new TokenizationSuccess
            (
                new DoctypeToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length)
                }
            );
        }
    }
}
