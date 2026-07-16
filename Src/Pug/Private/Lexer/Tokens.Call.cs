/********************************************************************************
* Tokens.Call.cs                                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>call</c> token for invoking a mixin.
    /// </summary>
    /// <example><code><![CDATA[+list(new[] { "one", "two" })]]></code></example>
    internal sealed record CallToken : ArgumentsToken
    {
        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            const string spaces = " \t";

            if (source.Peek(0) is not '+')
                return false;

            // spaces are allowed between the + and the mixin name
            int nameStart = source.Skip(1, spaces) + 1;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, NameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;

            string? arguments = null;

            // spaces are allowed between the mixin name and (
            int argumentsStart = tokenEnd + source.Skip(tokenEnd, spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                arguments = ReadEnclosedExpression(source, argumentsStart, out int argumentsEnd).ToString();
                tokenEnd = argumentsEnd;
            }

            // Whitespace immediately before a line boundary belongs to the call.
            // Leaving it behind would make the line-end registration reject an
            // otherwise complete mixin invocation.
            int trailingWhitespaces = source.Skip(tokenEnd, spaces);
            if (source.IsEndOfLine(tokenEnd + trailingWhitespaces))
                tokenEnd += trailingWhitespaces;

            tokens.Add
            (
                new CallToken
                {
                    Start = source.Location,
                    Value = name.ToString(),
                    Arguments = arguments,
                    End = source.Consume(tokenEnd)
                }
            );

            return true;
        }
    }
}
