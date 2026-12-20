/********************************************************************************
* TokenWriter.cs                                                                *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Lexer
{
    /// <summary>
    /// Provides the stream state used by tokens to write a canonical Pug template.
    /// </summary>
    internal sealed class TokenWriter : ITextOutput
    {
        #region Private
        private const int c_nestedIndentationWidth = 2;

        private enum OutputState
        {
            Start,
            PipelessStart,
            Content,
            PipelessContent,
            BreakPending
        }

        private readonly TextWriter _writer;

        private int _indentationWidth;

        private OutputState _state;

        private TokenWriter(TextWriter writer) => _writer = writer;

        private bool IsLineStart => _state is OutputState.Start or OutputState.PipelessStart;

        private void WriteIndentation(int width)
        {
            if (width > 0)
                _writer.Write(new string(' ', width));

            _state = _state is OutputState.PipelessStart
                ? OutputState.PipelessContent
                : OutputState.Content;
        }

        private void WriteLineBreak()
        {
            _writer.WriteLine();
            _state = _state is OutputState.PipelessStart or OutputState.PipelessContent
                ? OutputState.PipelessStart
                : OutputState.Start;
        }

        private void WriteTokens(IEnumerable<Token> tokens)
        {
            foreach (Token token in tokens)
            {
                switch (token)
                {
                    case IndentationToken indentation:
                        _indentationWidth = indentation.Width;
                        _state = IsLineStart ? OutputState.Start : OutputState.BreakPending;
                        continue;

                    case StartPipelessTextToken:
                        if (!IsLineStart)
                            WriteLineBreak();

                        _state = OutputState.PipelessStart;
                        continue;

                    case TextInterpolationToken when _state is OutputState.PipelessStart:
                        WriteIndentation(_indentationWidth + c_nestedIndentationWidth);
                        break;
                }

                token.WriteTo(this);

                if (token is NewlineToken)
                    _state = OutputState.Start;
            }

            if (!IsLineStart)
                WriteLineBreak();
        }
        #endregion

        #region ITextOutput
        string ITextOutput.NewLine => _writer.NewLine;

        void ITextOutput.Write(string value)
        {
            if (_state is OutputState.BreakPending)
                WriteLineBreak();

            if (value.Length is 0)
            {
                if (IsLineStart)
                    WriteIndentation(_indentationWidth);

                return;
            }

            for (int valueStart = 0; valueStart < value.Length;)
            {
                int
                    relativeValueEnd = value.AsSpan(valueStart).IndexOfAny("\r\n"),
                    valueEnd = relativeValueEnd < 0
                        ? value.Length
                        : valueStart + relativeValueEnd;

                if (valueEnd > valueStart)
                {
                    if (IsLineStart)
                        WriteIndentation(_indentationWidth);

                    _writer.Write(value[valueStart..valueEnd]);
                }

                if (valueEnd == value.Length)
                    break;

                if (value[valueEnd] is '\r' && valueEnd + 1 < value.Length && value[valueEnd + 1] is '\n')
                    valueEnd++;

                WriteLineBreak();
                valueStart = valueEnd + 1;
            }
        }

        void ITextOutput.WriteLine() => WriteLineBreak();
        #endregion

        /// <summary>
        /// Writes all tokens in enumeration order.
        /// </summary>
        /// <param name="output">The destination, whose newline setting is preserved and which remains open.</param>
        /// <param name="tokens">The tokens to write.</param>
        public static void Write(TextWriter output, params IEnumerable<Token> tokens) => new TokenWriter(output).WriteTokens(tokens);

        /// <summary>
        /// Produces canonical Pug text using line-feed newlines.
        /// </summary>
        /// <param name="tokens">The tokens to write.</param>
        /// <returns>The canonical text, with a final line break when content was written.</returns>
        public static string Stringify(params IEnumerable<Token> tokens)
        {
            using StringWriter output = new() { NewLine = "\n" };

            Write(output, tokens);

            return output.ToString();
        }
    }
}
