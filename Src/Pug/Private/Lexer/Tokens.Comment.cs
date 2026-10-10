/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Pug.Lexer
{
    /// <summary>
    /// Provides shared parsing and serialization for inline or indentation-delimited comments.
    /// </summary>
    internal abstract record CommentToken : ValueToken
    {
        protected static bool TryReadValue(LexerState state, int valueStart, [NotNullWhen(true)] out string? value, out SourceLocation end)
        {
            string firstLine = state
                .Source
                .ReadUntil(valueStart, c_lineBreakCharacters)
                .ToString();

            StringBuilder? lines = null;
            int tokenEnd = valueStart + firstLine.Length;

            while (true)
            {
                TokenizationResult result = LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation);

                if (result is TokenizationResult.Error)
                {
                    value = null;
                    end = default;
                    return false;
                }

                if (result is TokenizationResult.NoMatch)
                    break;

                bool blankLine = state.Source.IsEndOfLine(tokenEnd + lineIndentation.PrefixLength);

                if (!blankLine && lineIndentation.Indents <= state.Indentation.CurrentIndent)
                    break;

                int contentStart = tokenEnd + lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, state.Indentation.CurrentIndent);
                ReadOnlySpan<char> content = state.Source.ReadUntil(contentStart, c_lineBreakCharacters);

                lines ??= new StringBuilder(firstLine);
                
                state.Source.AppendTo
                (
                    lines.Append('\n'),
                    contentStart,
                    content.Length
                );

                tokenEnd = contentStart + content.Length;
            }

            end = state.Source.Consume(tokenEnd);
            value = lines?.ToString() ?? firstLine;
            return true;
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

        public static TokenizationResult TryTokenize(LexerState state, out RenderedCommentToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal) || source.Peek(c_prefix.Length) is '-')
                return TokenizationResult.NoMatch;

            SourceLocation start = source.Location;

            if (!TryReadValue(state, c_prefix.Length, out string? value, out SourceLocation end))
                return TokenizationResult.Error;

            token = new RenderedCommentToken
            {
                Value = value,
                SourceSpan = new
                (
                    source.Document,
                    start,
                    end
                )
            };

            return TokenizationResult.Matched;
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

        public static TokenizationResult TryTokenize(LexerState state, out SilentCommentToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, c_prefix.Length).Equals(c_prefix, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            SourceLocation start = source.Location;

            if (!TryReadValue(state, c_prefix.Length, out string? value, out SourceLocation end))
                return TokenizationResult.Error;

            token = new SilentCommentToken
            {
                Value = value,
                SourceSpan = new
                (
                    source.Document,
                    start,
                    end
                )
            };

            return TokenizationResult.Matched;
        }

        public override void WriteTo(ITextOutput output)
        {
            output.Write(c_prefix);
            output.Write(Value);
        }
    }
}
