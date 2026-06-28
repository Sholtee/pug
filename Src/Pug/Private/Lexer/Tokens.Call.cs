/********************************************************************************
* Tokens.Call.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : ArgumentsToken
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            const string spaces = " \t";

            token = null;

            if (source.Peek(0) is not '+')
                return false;

            // spaces are allowed between the + and the mixin name
            int valueStart = source.Skip(1, spaces) + 1;

            if (!TryReadName(source, valueStart, out string value, out int tokenEnd))
                return false;

            string? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                if (!ExpressionReader.TryReadEnclosed(source, argumentsStart, '(', out ReadOnlySpan<char> parsedArguments, out int argumentsEnd))
                    return false;

                arguments = parsedArguments.ToString();
                tokenEnd = argumentsEnd;
            }

            token = new CallToken
            {
                Start = source.Location,
                Value = value,
                Arguments = arguments,
                End = source.Commit(tokenEnd)
            };

            return true;
        }

        private static bool TryReadName(SourceReader source, int start, out string value, out int tokenEnd)
        {
            ReadOnlySpan<char> name = source.ReadUntil(start, " \t\r\n(");

            if (name.IsEmpty)
            {
                value = null!;
                tokenEnd = start;
                return false;
            }

            value = name.ToString();
            tokenEnd = start + name.Length;
            return true;
        }
    }
}
