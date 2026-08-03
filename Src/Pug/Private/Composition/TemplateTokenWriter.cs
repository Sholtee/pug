/********************************************************************************
* TemplateTokenWriter.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;

namespace Pug.Internals
{
    /// <summary>
    /// Provides the stream state used by tokens to write a canonical Pug template.
    /// </summary>
    internal sealed class TemplateTokenWriter(TextWriter writer)
    {
        #region Private
        private const int c_nestedIndentationWidth = 2;

        private enum LineState
        {
            Start,
            Content,
            BreakPending
        }

        private readonly TextWriter _writer = writer;

        private int _indentationWidth;
        private bool _inPipelessText;
        private LineState _lineState;

        private void PrepareInline()
        {
            if (_lineState is LineState.BreakPending)
                WriteLineBreak();

            if (_lineState is LineState.Start)
                WriteIndentation(_indentationWidth);
        }

        private void ResetTextState() => _inPipelessText = false;

        private void WriteIndentation(int width)
        {
            if (width > 0)
                _writer.Write(new string(' ', width));

            _lineState = LineState.Content;
        }

        private void WriteMultiline(string value, int indentationWidth)
        {
            int valueStart = 0;

            while (valueStart < value.Length)
            {
                int valueEnd = valueStart;

                while (valueEnd < value.Length && value[valueEnd] is not ('\r' or '\n'))
                    valueEnd++;

                if (valueEnd > valueStart)
                {
                    if (_lineState is LineState.Start)
                        WriteIndentation(indentationWidth);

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
        #endregion

        #region Token output
        internal void BeginPipelessText()
        {
            if (_lineState is not LineState.Start)
                WriteLineBreak();

            _inPipelessText = true;
        }

        internal void BeginTextInterpolation()
        {
            if (_inPipelessText)
            {
                if (_lineState is LineState.Start)
                    WriteIndentation(_indentationWidth + c_nestedIndentationWidth);
            }
            else
            {
                PrepareInline();
            }
        }

        internal void Complete()
        {
            if (_lineState is not LineState.Start)
                WriteLineBreak();
        }

        internal string NewLine => _writer.NewLine;

        internal void WriteLayout(int width)
        {
            _indentationWidth = width;

            if (_lineState is not LineState.Start)
                _lineState = LineState.BreakPending;

            ResetTextState();
        }

        internal void WriteInline(string value)
        {
            PrepareInline();
            _writer.Write(value);
        }

        internal void WriteLineBreak()
        {
            _writer.WriteLine();
            _lineState = LineState.Start;
        }

        internal void WriteMultiline(string value) => WriteMultiline(value, _indentationWidth);

        internal void WriteNestedMultiline(string value) => WriteMultiline(value, _indentationWidth + c_nestedIndentationWidth);

        internal void WriteNewline()
        {
            WriteLineBreak();
            ResetTextState();
        }

        #endregion

        /// <summary>
        /// Writes all tokens in enumeration order.
        /// </summary>
        /// <param name="tokens">The tokens to write.</param>
        public void Write(IEnumerable<Token> tokens)
        {
            foreach (Token token in tokens)
                token.WriteTo(this);
        }
    }
}
