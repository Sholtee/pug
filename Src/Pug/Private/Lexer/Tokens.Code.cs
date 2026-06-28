/********************************************************************************
* Tokens.Code.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a rendered <c>code</c> token for buffered C# output.
    /// </summary>
    /// <example><code><![CDATA[= pageTitle]]></code></example>
    internal sealed record CodeToken : RenderedValueTokenEx<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            int valueStart;
            bool mustEscape;

            switch (source.Peek(0))
            {
                case '=':
                    valueStart = 1;
                    mustEscape = true;
                    break;

                case '!' when source.Peek(1) == '=':
                    valueStart = 2;
                    mustEscape = false;
                    break;

                default:
                    return false;
            }

            valueStart += source.Skip(valueStart, " \t");

            if (source.Peek(valueStart) is -1 or '\r' or '\n')
                return false;

            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            token = new CodeToken
            {
                Start = source.Location,
                Value = value.ToString(),
                End = source.Commit(valueStart + value.Length),
                IsRendered = true,
                MustEscape = mustEscape
            };

            return true;
        }
    }
}
