/********************************************************************************
* Tokens.Mixin.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>mixin</c> token for declaring a reusable Pug mixin.
    /// </summary>
    /// <example><code><![CDATA[mixin list(string[] items)]]></code></example>
    internal sealed record MixinToken : ArgumentsToken
    {
        private const string Spaces = " \t";

        public static TokenizationResult TryTokenize(LexerState state)
        {
            SourceReader source = state.Source;
            const string keyword = "mixin";

            if (!source.Read(0, keyword.Length).Equals(keyword.AsSpan(), StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            int nameStart = keyword.Length + source.Skip(keyword.Length, Spaces);
            if (nameStart == keyword.Length)
                return TokenizationFailure.Instance;

            ReadOnlySpan<char> name = source.Read(nameStart, source.Skip(nameStart, NameCharacters));
            if (name.IsEmpty)
                return TokenizationFailure.Instance;

            int tokenEnd = nameStart + name.Length;
            string? arguments = null;

            int argumentsStart = tokenEnd + source.Skip(tokenEnd, Spaces);

            if (source.Peek(argumentsStart) is '(')
            {
                if (!TryReadEnclosedExpression(source, argumentsStart, out ReadOnlySpan<char> parsedArguments, out int argumentsEnd))
                    return TokenizationFailure.Instance;

                arguments = parsedArguments.ToString();
                tokenEnd = argumentsEnd;
            }

            tokenEnd += source.Skip(tokenEnd, Spaces);

            return new TokenizationSuccess
            (
                new MixinToken
                {
                    Start = source.Location,
                    Value = name.ToString(),
                    Arguments = arguments,
                    End = source.Consume(tokenEnd)
                }
            );
        }
    }
}
