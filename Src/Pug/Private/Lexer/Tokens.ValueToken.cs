/********************************************************************************
* Tokens.ValueToken.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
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
        /// <param name="value">The quoted text, including the opening and closing quote characters.</param>
        /// <param name="tokenEnd">The offset immediately after the closing quote.</param>
        /// <returns><see langword="true" /> when the quoted value is complete; otherwise, <see langword="false" />.</returns>
#if DEBUG
        internal
#endif
        protected static bool TryReadString(SourceReader source, int start, out ReadOnlySpan<char> value, out int tokenEnd)
        {
            value = default;
            tokenEnd = start;

            int quote = source.Peek(start);
            if (quote is not ('\'' or '"'))
                return false;

            int valueStart = start + 1;
            tokenEnd = valueStart;

            while (source.Peek(tokenEnd) is int c and not -1)
            {
                int backslashes = 0;

                // A quote closes only when an even number of backslashes precedes it:
                // \" stays in the string, while \\" closes after an escaped backslash.
                for (int i = tokenEnd - 1; i >= valueStart && source.Peek(i) is '\\'; i--)
                    backslashes++;

                if (c == quote && backslashes % 2 is 0)
                {
                    value = source.Read(start, tokenEnd - start + 1);
                    tokenEnd++;
                    return true;
                }

                tokenEnd++;
            }

            return false;
        }

        /// <summary>
        /// Reads an expression enclosed by parentheses or square brackets.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset of the opening parenthesis or square bracket.</param>
        /// <param name="opener">The opening delimiter, either <c>(</c> or <c>[</c>.</param>
        /// <param name="value">The enclosed expression text, excluding the opening and closing delimiters.</param>
        /// <param name="tokenEnd">The offset immediately after the matching closing delimiter.</param>
        /// <returns><see langword="true" /> when the enclosure is complete; otherwise, <see langword="false" />.</returns>
#if DEBUG
        internal
#endif
        protected static bool TryReadEnclosedExpression(SourceReader source, int start, int opener, out ReadOnlySpan<char> value, out int tokenEnd)
        {
            value = default;
            tokenEnd = start + 1;

            for (int closer = opener is '(' ? ')' : ']'; ;)
            {
                switch (source.Peek(tokenEnd))
                {
                    case -1:
                        return false;

                    case '\'' or '"':
                        if (!TryReadString(source, tokenEnd, out _, out tokenEnd))
                            return false;
                        continue;

                    case int nestedOpener when nestedOpener is '(' or '[':
                        if (!TryReadEnclosedExpression(source, tokenEnd, nestedOpener, out _, out tokenEnd))
                            return false;
                        continue;

                    case int c when c == closer:
                        tokenEnd++;
                        value = source.Read(start + 1, tokenEnd - start - 2);
                        return true;

                    default:
                        tokenEnd++;
                        continue;
                }
            }
        }

        /// <summary>
        /// Reads a bare expression until one of the supplied terminators is reached.
        /// </summary>
        /// <param name="source">The source reader to inspect.</param>
        /// <param name="start">The offset where the expression starts.</param>
        /// <param name="terminators">Characters that end the bare expression and are not consumed.</param>
        /// <param name="value">The expression text before the first terminator.</param>
        /// <param name="tokenEnd">The offset of the first terminator, or the end of source.</param>
        /// <returns><see langword="true" /> when at least one expression character is read; otherwise, <see langword="false" />.</returns>
        /// <remarks>Nested parentheses and square brackets are skipped so terminators inside them do not end the expression.</remarks>
#if DEBUG
        internal
#endif
        protected static bool TryReadExpression(SourceReader source, int start, ReadOnlySpan<char> terminators, out ReadOnlySpan<char> value, out int tokenEnd)
        {
            value = default;
            tokenEnd = start;

            while (source.Peek(tokenEnd) is int c && c is not -1 && terminators.IndexOf((char) c) is -1)
            {
                if (c is '(' or '[')
                {
                    if (!TryReadEnclosedExpression(source, tokenEnd, c, out _, out tokenEnd))
                        return false;
                    continue;
                }

                tokenEnd++;
            }

            if (tokenEnd == start)
                return false;

            value = source.Read(start, tokenEnd - start);
            return true;
        }

        /// <summary>
        /// Gets the value captured by the token.
        /// </summary>
        public required string Value { get; init; }
    }
}
