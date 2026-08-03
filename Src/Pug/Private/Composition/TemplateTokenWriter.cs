/********************************************************************************
* TemplateTokenWriter.cs                                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;

namespace Pug.Internals
{
    /// <summary>
    /// Provides the stream state used by tokens to write a canonical Pug template.
    /// </summary>
    internal sealed class TemplateTokenWriter(TextWriter writer) : ITemplateOutput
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

        private void WriteLineBreak()
        {
            _writer.WriteLine();
            _lineState = LineState.Start;
        }

        private void WriteMultiline(string value, int indentationWidth)
        {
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

        #region ITemplateOutput
        string ITemplateOutput.NewLine => _writer.NewLine;

        void ITemplateOutput.BeginPipelessText()
        {
            if (_lineState is not LineState.Start)
                WriteLineBreak();

            _inPipelessText = true;
        }

        void ITemplateOutput.BeginTextInterpolation()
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

        void ITemplateOutput.Complete()
        {
            if (_lineState is not LineState.Start)
                WriteLineBreak();
        }

        void ITemplateOutput.WriteLayout(int width)
        {
            _indentationWidth = width;

            if (_lineState is not LineState.Start)
                _lineState = LineState.BreakPending;

            ResetTextState();
        }

        void ITemplateOutput.WriteInline(string value)
        {
            PrepareInline();
            _writer.Write(value);
        }

        void ITemplateOutput.WriteLineBreak() => WriteLineBreak();

        void ITemplateOutput.WriteMultiline(string value) => WriteMultiline(value, _indentationWidth);

        void ITemplateOutput.WriteNestedMultiline(string value) => WriteMultiline(value, _indentationWidth + c_nestedIndentationWidth);

        void ITemplateOutput.WriteNewline()
        {
            WriteLineBreak();
            ResetTextState();
        }
        #endregion

        /// <summary>
        /// Writes all tokens in enumeration order.
        /// </summary>
        /// <param name="tokens">The tokens to write.</param>
        public void Write(params IEnumerable<Token> tokens)
        {
            foreach (Token token in tokens)
                token.WriteTo(this);
        }
    }
}
