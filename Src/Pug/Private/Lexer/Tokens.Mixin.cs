/********************************************************************************
* Tokens.Mixin.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : ArgumentsToken
    {
        private const string Spaces = " \t";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;
            const string keyword = "mixin";

            if (!source.Read(0, keyword.Length).Equals(keyword.AsSpan(), StringComparison.Ordinal))
                return false;

            int nameStart = keyword.Length + source.Skip(keyword.Length, Spaces);
            if (nameStart == keyword.Length)
                return false;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, NameCharacters));
            if (name.IsEmpty)
                return false;

            int tokenEnd = nameStart + name.Length;
            string? arguments = null;

            int argumentsStart = tokenEnd + source.Skip(tokenEnd, Spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                arguments = ReadEnclosedExpression(source, argumentsStart, out int argumentsEnd).ToString();
                tokenEnd = argumentsEnd;
            }

            tokenEnd += source.Skip(tokenEnd, Spaces);

            tokens.Add
            (
                new MixinToken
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
