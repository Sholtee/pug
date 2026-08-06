/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Provides shared parsing and serialization for inline or indentation-delimited comments.
    /// </summary>
    internal abstract record CommentToken : ValueToken
    {
        protected static string ReadValue(LexerState state, int valueStart, out SourceLocation end)
        {
            string value = state
                .Source
                .ReadUntil(valueStart, c_lineBreakCharacters)
                .ToString();

            StringBuilder? multilineValue = null;
            int tokenEnd = valueStart + value.Length;

            while (LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation))
            {
                bool blankLine = state.Source.IsEndOfLine(tokenEnd + lineIndentation.PrefixLength);

                if (!blankLine && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                    break;

                if (!blankLine)
                    state.Indentation.IndentCharacter ??= lineIndentation.IndentCharacter;

                int contentStart = tokenEnd + lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent);
                ReadOnlySpan<char> content = state.Source.ReadUntil(contentStart, c_lineBreakCharacters);

                multilineValue ??= new StringBuilder(value);

                multilineValue
                    .Append('\n')
                    .Append(content.ToString());

                tokenEnd = contentStart + content.Length;
            }

            end = state.Source.Consume(tokenEnd);
            return multilineValue?.ToString() ?? value;
        }
    }

    /// <summary>
    /// Represents an inline or indentation-delimited comment that is included in the rendered output.
    /// </summary>
    /// <example><code><![CDATA[// This comment is rendered.
    ///   Multiline content is retained.]]></code></example>
    internal sealed record RenderedCommentToken : CommentToken
    {
        private const string c_prefix = "//";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal) || source.Peek(c_prefix.Length) is '-')
                return false;

            SourceLocation start = source.Location;
            string value = ReadValue(state, c_prefix.Length, out SourceLocation end);

            tokens.Add
            (
                new RenderedCommentToken
                {
                    Document = source.Document,
                    Start = start,
                    Value = value,
                    End = end
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_prefix);
            output.Write(Value);
        }
    }

    /// <summary>
    /// Represents an inline or indentation-delimited comment that is omitted from the rendered output.
    /// </summary>
    /// <example><code><![CDATA[//- This comment is silent.
    ///   Multiline content is ignored by the renderer.]]></code></example>
    internal sealed record SilentCommentToken : CommentToken
    {
        private const string c_prefix = "//-";

        public static bool TryTokenize(LexerState state, IList<Token> tokens)
        {
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return false;

            SourceLocation start = source.Location;
            string value = ReadValue(state, c_prefix.Length, out SourceLocation end);

            tokens.Add
            (
                new SilentCommentToken
                {
                    Document = source.Document,
                    Start = start,
                    Value = value,
                    End = end
                }
            );

            return true;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_prefix);
            output.Write(Value);
        }
    }
}
