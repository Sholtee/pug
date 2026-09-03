/********************************************************************************
* TemplateTokenWriter.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Composition
{
    using Lexer;

    /// <summary>
    /// Provides the stream state used by tokens to write a canonical Pug template.
    /// </summary>
    internal sealed class TemplateTokenWriter(TextWriter writer) : ITextOutput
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

        private readonly TextWriter _writer = writer;

        private int _indentationWidth;
        private OutputState _state;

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

            int valueStart = 0;

            while (valueStart < value.Length)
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

                    string line = value.Substring(valueStart, valueEnd - valueStart);
                    _writer.Write(line);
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
        /// <param name="tokens">The tokens to write.</param>
        public void Write(params IEnumerable<Token> tokens)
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
    }
}
