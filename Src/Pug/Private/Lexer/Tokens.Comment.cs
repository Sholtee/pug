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
            SourceReader source = state.Source;

            if (!source.Read(0, 2).Equals("//", StringComparison.Ordinal))
                return TokenizationFailure.Instance;

            bool isRendered = source.Peek(2) is not '-';
            int valueStart = isRendered ? 2 : 3;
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
