/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;

namespace Pug.Internals
{
    /// <summary>
    /// Represents a <c>comment</c> token for buffered or silent Pug comments.
    /// </summary>
    /// <example><code><![CDATA[// This comment is rendered.]]></code></example>
    internal sealed record CommentToken : ValueToken
    {
        /// <summary>
        /// Gets a value indicating whether the token writes content to the rendered output.
        /// </summary>
        public bool IsRendered { get; init; }

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            const string c_prefix = "//";

            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return false;

            bool isRendered = source.Peek(c_prefix.Length) is not '-';
            int valueStart = isRendered ? c_prefix.Length : c_prefix.Length + 1;
            ReadOnlySpan<char> value = source.ReadUntil(valueStart, c_lineBreakCharacters);

            tokens.Add
            (
                new CommentToken
                {
                    Document = source.Document,
                    Start = source.Location,
                    Value = value.ToString(),
                    End = source.Consume(valueStart + value.Length),
                    IsRendered = isRendered
                }
            );

            return true;
        }

        public override void WriteTo(TemplateTokenWriter writer)
        {
            writer.WriteInline(IsRendered ? "//" : "//-");
            writer.WriteInline(Value);
        }
    }
}
