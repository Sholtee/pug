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
        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            const string spaces = " \t";

            if (source.Peek(0) is not '+')
                return TokenizationFailure.Instance;

            // spaces are allowed between the + and the mixin name
            int valueStart = source.Skip(1, spaces) + 1;

            if (!TryReadName(source, valueStart, out string value, out int tokenEnd))
                return TokenizationFailure.Instance;

            string? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                if (!ExpressionReader.TryReadEnclosed(source, argumentsStart, '(', out ReadOnlySpan<char> parsedArguments, out int argumentsEnd))
                    return TokenizationFailure.Instance;

                arguments = parsedArguments.ToString();
                tokenEnd = argumentsEnd;
            }

            return new TokenizationSuccess
            (
                new CallToken
                {
                    Start = source.Location,
                    Value = value,
                    Arguments = arguments,
                    End = source.Commit(tokenEnd)
                }
            );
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
