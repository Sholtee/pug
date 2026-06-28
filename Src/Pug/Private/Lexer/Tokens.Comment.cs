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
    internal sealed record CommentToken : RenderedValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token)
        {
            token = null;

            if (!source.Read(0, 2).Equals("//", StringComparison.Ordinal))
                return false;

            bool isRendered = source.Peek(2) is not '-';
            int valueStart = isRendered ? 2 : 3;
            ReadOnlySpan<char> value = source.ReadUntil(valueStart, "\r\n");

            token = new CommentToken
            {
                Start = source.Location,
                Value = value.ToString(),
                End = source.Commit(valueStart + value.Length),
                IsRendered = isRendered
            };

            return true;
        }
    }
}
