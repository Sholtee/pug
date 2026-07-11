/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>comment</c> token for buffered or silent Pug comments.
    /// </summary>
    /// <example><code><![CDATA[// This comment is rendered.]]></code></example>
    internal sealed record CommentToken : RenderedValueToken
    {
        /// <summary>
        /// Gets a value indicating whether the token writes content to the rendered output.
        /// </summary>
        public bool IsRendered { get; init; }

        public static TokenizationResult TryTokenize(LexerState state)
        {
            const string prefix = "//";

            SourceReader source = state.Source;

            if (!source.Read(0, prefix.Length).Equals(prefix, StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            bool isRendered = source.Peek(prefix.Length) is not '-';
            int valueStart = isRendered ? prefix.Length : prefix.Length + 1;
            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            return new TokenizationSuccess
            (
                new CommentToken
                {
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length),
                    IsRendered = isRendered
                }
            );
        }
    }
}
