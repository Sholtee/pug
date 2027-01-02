/********************************************************************************
* Tokens.Comment.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Text;

namespace Pug.Lexer
{
    /// <summary>
    /// Represents a rendered (<c>//</c>) or silent (<c>//-</c>) comment and its indentation-delimited content.
    /// </summary>
    internal sealed record CommentToken : ValueToken
    {
        #region Private
        private const string
            c_renderedPrefix = "//",
            c_silentPrefix = "//-";

        private static TokenizationResult TryTokenize(LexerState state, string requiredPrefix, out CommentToken token)
        {
            token = null!;
            SourceReader source = state.Source;

            if (!source.Read(0, requiredPrefix.Length).Equals(requiredPrefix, StringComparison.Ordinal))
                return TokenizationResult.NoMatch;

            bool isRendered = source.Peek(c_renderedPrefix.Length) is not '-';
            int valueStart = isRendered ? c_renderedPrefix.Length : c_silentPrefix.Length;
            string firstLine = source
                .ReadUntil(valueStart, c_lineBreakCharacters)
                .ToString();

            StringBuilder? lines = null;
            int
                tokenEnd = valueStart + firstLine.Length,
                parentIndent = state.Indentation.CurrentIndent;

            try
            {
                while (true)
                {
                    TokenizationResult result = LineIndentation.TryRead(state, tokenEnd, out LineIndentation lineIndentation);

                    if (result is TokenizationResult.Error)
                        return result;

                    if (result is TokenizationResult.NoMatch)
                        break;

                    if (!source.IsEndOfLine(tokenEnd + lineIndentation.PrefixLength) /*not blank line*/ && lineIndentation.Indents <= parentIndent)
                        break;

                    int
                        contentStart = tokenEnd + lineIndentation.LineBreakLength + Math.Min(lineIndentation.Indents, parentIndent),
                        contentLength = source.ReadUntil(contentStart, c_lineBreakCharacters).Length;

                    if (lines is null)
                    {
                        lines = state.StringBuilderPool.Rent();
                        lines.Append(firstLine);
                    }

                    source.AppendTo
                    (
                        lines.Append('\n'),
                        contentStart,
                        contentLength
                    );

                    tokenEnd = contentStart + contentLength;
                }

                SourceLocation
                    start = source.Location,
                    end = source.Consume(tokenEnd);

                token = new CommentToken
                {
                    Value = lines?.ToString() ?? firstLine,
                    IsRendered = isRendered,
                    SourceSpan = new SourceSpan(source.Document, start, end)
                };

                return TokenizationResult.Matched;
            }
            finally
            {
                if (lines is not null)
                    state.StringBuilderPool.Return(lines);
            }
        }
        #endregion

        /// <summary>
        /// Gets whether the comment is included in the rendered output.
        /// </summary>
        public required bool IsRendered { get; init; }

        /// <summary>
        /// Attempts to read a rendered or silent comment, including its indentation-delimited content.
        /// </summary>
        public static TokenizationResult TryTokenize(LexerState state, out CommentToken token) =>
            TryTokenize(state, c_renderedPrefix, out token);

        /// <summary>
        /// Matches only silent comments so a rendered comment can end the template preamble.
        /// </summary>
        public static TokenizationResult TryTokenizeSilent(LexerState state, out CommentToken token) =>
            TryTokenize(state, c_silentPrefix, out token);

        /// <inheritdoc/>
        public override void WriteTo(ITextOutput output)
        {
            output.Write(IsRendered ? c_renderedPrefix : c_silentPrefix);
            output.Write(Value);
        }
    }
}
