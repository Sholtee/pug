/********************************************************************************
* Tokens.ValueToken.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics;

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Base type for lexer tokens that carry a typed value.
    /// </summary>
    internal abstract record ValueToken : Token
    {
        protected const string
            SignificantNameCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_",
            InsignificantNameCharacters = "0123456789-",
            WordCharacters = SignificantNameCharacters + "0123456789",
            NameCharacters = SignificantNameCharacters + InsignificantNameCharacters;

        /// <summary>
        /// Reads a quoted string value, including escaped quote characters.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset of the opening quote character.</param>
        /// <param name="tokenEnd">The offset immediately after the closing quote.</param>
        /// <returns>The quoted text, including the opening and closing quote characters.</returns>
#if DEBUG
        internal
#endif
        protected static ReadOnlySpan<char> ReadString(SourceReader source, int start, out int tokenEnd)
        {
            tokenEnd = start;

            int quote = source.Peek(start);
            if (quote is not ('\'' or '"'))
                throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

            ReadOnlySpan<char> terminators = stackalloc char[] { (char) quote };

            int valueStart = start + 1;
            tokenEnd = valueStart;

            while (true)
            {
                tokenEnd += source.ReadUntil(tokenEnd, terminators).Length;

                if (source.Peek(tokenEnd) is -1)
                    throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

                int backslashes = 0;

                // A quote closes only when an even number of backslashes precedes it:
                // \" stays in the string, while \\" closes after an escaped backslash.
                for (int i = tokenEnd - 1; i >= valueStart && source.Peek(i) is '\\'; i--)
                    backslashes++;

                tokenEnd++;

                if (backslashes % 2 is 0)
                    return source.Read(start, tokenEnd - start);
            }
        }

        /// <summary>
        /// Reads an expression enclosed by parentheses, square brackets, or braces.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset of the opening delimiter.</param>
        /// <param name="tokenEnd">The offset immediately after the matching closing delimiter.</param>
        /// <returns>The enclosed expression text, excluding the opening and closing delimiters.</returns>
#if DEBUG
        internal
#endif
        protected static ReadOnlySpan<char> ReadEnclosedExpression(SourceReader source, int start, out int tokenEnd)
        {
            tokenEnd = start + 1;

            char closer = source.Peek(start) switch
            {
                '(' => ')',
                '[' => ']',
                '{' => '}',
                _ => throw new InvalidOperationException(Resources.ValueToken_InvalidExpression)
            };

            ReadOnlySpan<char> controlCharacters = stackalloc char[] { '\'', '"', '(', '[', '{', closer };

            while (true)
            {
                tokenEnd += source.ReadUntil(tokenEnd, controlCharacters).Length;

                switch (source.Peek(tokenEnd))
                {
                    case -1:
                        throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

                    case '\'' or '"':
                        ReadString(source, tokenEnd, out tokenEnd);
                        continue;

                    case '(' or '[' or '{':
                        ReadEnclosedExpression(source, tokenEnd, out tokenEnd);
                        continue;

                    case int c when c == closer:
                        tokenEnd++;
                        return source.Read(start + 1, tokenEnd - start - 2);

                    default:
                        Debug.Fail("Unknown control character");
                        throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);
                }
            }
        }

        /// <summary>
        /// Reads a bare expression until one of the supplied terminators is reached.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminators">Characters that end the bare expression and are not consumed.</param>
        /// <param name="tokenEnd">The offset of the first terminator, or the end of source.</param>
        /// <returns>The expression text before the first terminator.</returns>
        /// <remarks>Nested parentheses, square brackets, braces, and quoted strings are skipped so terminators inside them do not end the expression.</remarks>
#if DEBUG
        internal
#endif
        protected static ReadOnlySpan<char> ReadExpression(SourceReader source, int start, ReadOnlySpan<char> terminators, out int tokenEnd)
        {
            tokenEnd = start;

            const string baseTerminators = "'\"([{";

            Span<char> controlCharacters = stackalloc char[terminators.Length + baseTerminators.Length];
            terminators.CopyTo(controlCharacters);
            baseTerminators.AsSpan().CopyTo(controlCharacters.Slice(terminators.Length));

            while (true)
            {
                tokenEnd += source.ReadUntil(tokenEnd, controlCharacters).Length;

                switch (source.Peek(tokenEnd))
                {
                    case -1:
                        if (tokenEnd == start)
                            throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

                        return source.Read(start, tokenEnd - start);

                    case int c when terminators.IndexOf((char) c) >= 0:
                        if (tokenEnd == start)
                            throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);

                        return source.Read(start, tokenEnd - start);

                    case '\'' or '"':
                        ReadString(source, tokenEnd, out tokenEnd);
                        continue;

                    case '(' or '[' or '{':
                        ReadEnclosedExpression(source, tokenEnd, out tokenEnd);
                        continue;

                    default:
                        Debug.Fail("Unknown control character");
                        throw new InvalidOperationException(Resources.ValueToken_InvalidExpression);
                }
            }
        }

        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required string Value { get; init; }
    }
}
