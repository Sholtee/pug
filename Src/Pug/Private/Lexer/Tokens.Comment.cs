/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>comment</c> token for buffered or silent Pug comments.
    /// </summary>
    /// <example><code><![CDATA[// This comment is rendered.]]></code></example>
    internal sealed record CommentToken : RenderedValueToken<string>
    {
        public static bool TryTokenize(SourceReader source, out Token? token) =>
            TryTokenizePlaceholder(source, out token);
    }
}
