/********************************************************************************
* SourceReader.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;
using System.Text;

namespace Pug.Lexer
{
    /// <summary>
    /// Reads lexer input forward while retaining already-read text for local rollback.
    /// </summary>
    /// <param name="source">The text source that provides lexer input.</param>
    /// <param name="document">The optional source document represented by <paramref name="source" />.</param>
    /// <param name="minReadBufferLength">The minimum number of characters requested from <paramref name="source" /> when buffering lookahead.</param>
    /// <param name="leaveOpen"><see langword="true" /> to leave <paramref name="source" /> open when this instance is disposed; otherwise, <see langword="false" />.</param>
    internal sealed class SourceReader(TextReader source, SourceDocument? document = null, int minReadBufferLength = 4096, bool leaveOpen = false) : IDisposable
    {
        #region Private
        private delegate int IndexOfAnyExceptDelegate(ReadOnlySpan<char> span, ReadOnlySpan<char> values);

        private static readonly IndexOfAnyExceptDelegate s_indexOfAnyExcept = FindIndexOfAnyExceptMethod();

        private char[] _buffer = [];

        // _buffer[_bufferStart..(_bufferStart + RetainedLength)].
        // Keeping a movable head avoids shifting the retained suffix after every Consume call.
        private int _bufferStart;

        private static IndexOfAnyExceptDelegate FindIndexOfAnyExceptMethod()
        {
            foreach (MethodInfo candidate in typeof(MemoryExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (candidate.Name is not "IndexOfAnyExcept" || candidate.GetGenericArguments() is not { Length: 1 } gas)
                    continue;

                Type spanType = typeof(ReadOnlySpan<>).MakeGenericType(gas);

                if (candidate.GetParameters() is not { Length: 2 } paramz || paramz[0].ParameterType != spanType || paramz[1].ParameterType != spanType)
                    continue;

                return (IndexOfAnyExceptDelegate) candidate
                    .MakeGenericMethod(typeof(char))
                    .CreateDelegate(typeof(IndexOfAnyExceptDelegate));
            }

            return IndexOfAnyExceptSlow;

            static int IndexOfAnyExceptSlow(ReadOnlySpan<char> span, ReadOnlySpan<char> values)
            {
                for (int index = 0; index < span.Length; index++)
                    if (values.IndexOf(span[index]) < 0)
                        return index;

                return -1;
            }
        }

        private SourceLocation GetLocation(int offset, ReadOnlySpan<char> traversed)
        {
            if (offset is 0)
                return Location;

            int
                lineBreaks = 0,
                lastLineBreak = -1;

            for (; ; )
            {
                int nextLineBreak = traversed.IndexOf('\n');
                if (nextLineBreak is -1)
                    break;

                lineBreaks++;
                lastLineBreak += nextLineBreak + 1;
                traversed = traversed[(nextLineBreak + 1)..];
            }

            return new SourceLocation
            (
                Location.Line + lineBreaks,
                lineBreaks is 0
                    ? Location.Column + offset
                    : offset - lastLineBreak
            );
        }

        private void EnsureBuffered(int count)
        {
            // TextReader may return a positive short read, so keep filling until the requested
            // logical length is available or a zero-length read confirms the end of the source.
            while (RetainedLength < count && !EndOfSource)
            {
                // Read ahead by at least the buffer size so small lookahead requests still retain a useful slice.
                int
                    required = count - RetainedLength,
                    preferredReadLength = Math.Max(required, minReadBufferLength),
                    bufferEnd = _bufferStart + RetainedLength,
                    available = _buffer.Length - bufferEnd;

                if (available < required)
                {
                    int newBufferLength = _buffer.Length - RetainedLength >= preferredReadLength
                        // Rebase without growing only when it leaves room for a useful read.
                        // Otherwise small consumes followed by large lookahead would repeatedly
                        // allocate a same-size buffer just to read a few more characters.
                        ? _buffer.Length

                        // Reserve room for at least one preferred read and otherwise double the buffer.
                        // This makes repeated growth amortized instead of reallocating for every chunk.
                        : Math.Max(RetainedLength + preferredReadLength, _buffer.Length * 2);

                    // Always rebase into a new array here. A caller may still hold a span over the
                    // old buffer while asking for more lookahead, so in-place compaction would mutate it.
                    char[] newBuffer = new char[newBufferLength];
                    _buffer.AsSpan(_bufferStart, RetainedLength).CopyTo(newBuffer);
                    _buffer = newBuffer;
                    _bufferStart = 0;
                    bufferEnd = RetainedLength;
                    available = newBufferLength - bufferEnd;
                }

                int charsRead = source.Read
                (
                    _buffer,
                    bufferEnd,
                    Math.Min(preferredReadLength, available)
                );

                if (charsRead is 0)
                {
                    EndOfSource = true;
                    return;
                }

                RetainedLength += charsRead;
            }
        }
        #endregion

        /// <summary>
        /// Gets the source document represented by this reader, if known.
        /// </summary>
        public SourceDocument? Document { get; } = document;

        /// <summary>
        /// Gets the current source location after committed characters.
        /// </summary>
        public SourceLocation Location { get; private set; } = new(1, 1);

        /// <summary>
        /// Gets the number of characters currently retained for lookahead and rollback.
        /// </summary>
        public int RetainedLength { get; private set; }

        /// <summary>
        /// Gets the source location at the specified lookahead offset without consuming input.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current source location.</param>
        /// <returns>The source location at <paramref name="offset"/>.</returns>
        public SourceLocation GetLocation(int offset) => GetLocation(offset, Read(0, offset));

        /// <summary>
        /// Discards already-tokenized characters and advances the current source location.
        /// </summary>
        /// <param name="position">The number of retained characters to discard from the start of the buffer.</param>
        /// <returns>The source location after committing <paramref name="position" /> characters.</returns>
        public SourceLocation Consume(int position)
        {
            if (position is 0)
                return Location;

            Location = GetLocation(position);

            // Advance the logical head instead of copying the retained suffix on every consume.
            RetainedLength -= position;
            _bufferStart += position;

            if (RetainedLength is 0)
                _bufferStart = 0;
            else if (!EndOfSource && _bufferStart >= _buffer.Length / 2)
            {
                // Reclaim space only while more input may arrive.
                // Consume invalidates borrowed spans, so it is safe to compact in place here.
                // Waiting until half the buffer is discarded amortizes the copy cost.
                Array.Copy(_buffer, _bufferStart, _buffer, 0, RetainedLength);
                _bufferStart = 0;
            }

            return Location;
        }

        /// <summary>
        /// Returns a character at the specified lookahead offset without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <returns>The character code at <paramref name="offset" />, or <c>-1</c> when the source is exhausted before that offset.</returns>
        public int Peek(int offset)
        {
            // Most lexer lookahead hits this fast path without calling the underlying TextReader.
            if (offset >= RetainedLength)
                EnsureBuffered(offset + 1);

            return offset >= RetainedLength
                ? -1
                : _buffer[_bufferStart + offset];
        }

        /// <summary>
        /// Returns a lookahead slice without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="count">The maximum number of characters to return.</param>
        /// <returns>The available characters in the requested range. The returned span remains valid until this reader mutates its retained buffer.</returns>
        public ReadOnlySpan<char> Read(int offset, int count)
        {
            int required = offset + count;

            if (required > RetainedLength)
                EnsureBuffered(required);

            // Clamp against the logical retained window, not unused or discarded array capacity.
            int availableChars = RetainedLength - offset;

            if (availableChars <= 0)
                return default;

            if (availableChars > count)
                availableChars = count;

            return _buffer.AsSpan(_bufferStart + offset, availableChars);
        }

        /// <summary>
        /// Appends a lookahead range directly to a string builder without allocating an intermediate string.
        /// </summary>
        /// <param name="builder">The destination builder.</param>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="count">The maximum number of characters to append.</param>
        public void AppendTo(StringBuilder builder, int offset, int count)
        {
            int availableChars = Read(offset, count).Length;

            if (availableChars > 0)
                builder.Append(_buffer, _bufferStart + offset, availableChars);
        }

        /// <summary>
        /// Counts consecutive lookahead characters contained in a supplied character set.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The characters to skip.</param>
        /// <returns>The number of matching characters found from <paramref name="offset" />.</returns>
        public int Skip(int offset, ReadOnlySpan<char> chars)
        {
            for (int availableChars = RetainedLength - offset, count = 0; ; count = availableChars)
            {
                // Refill only after every currently retained character has already matched.
                if (availableChars <= count)
                {
                    EnsureBuffered(offset + count + 1);
                    availableChars = RetainedLength - offset;

                    if (availableChars <= count)
                        return count;
                }

                ReadOnlySpan<char> available = _buffer.AsSpan(_bufferStart + offset + count, availableChars - count);

                int index = s_indexOfAnyExcept(available, chars);
                if (index >= 0)
                    return count + index;
            }
        }

        /// <summary>
        /// Returns lookahead text until one of the supplied delimiter characters is reached.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The delimiter characters that stop the read.</param>
        /// <returns>The available text before the first delimiter or the end of the source. An empty delimiter span reads to the end.</returns>
        public ReadOnlySpan<char> ReadUntil(int offset, ReadOnlySpan<char> chars)
        {
            for (int availableChars = RetainedLength - offset, count = 0; ; count = availableChars)
            {
                // Refill only after the existing retained suffix has been searched completely.
                if (availableChars <= count)
                {
                    EnsureBuffered(offset + count + 1);
                    availableChars = RetainedLength - offset;

                    // EnsureBuffered reached EOF. Return only the scanned logical window.
                    if (availableChars <= count)
                        return availableChars <= 0 ? default : _buffer.AsSpan(_bufferStart + offset, count);
                }

                int delimiterIndex = chars.IsEmpty
                    ? -1
                    : _buffer
                        .AsSpan(_bufferStart + offset + count, availableChars - count)
                        .IndexOfAny(chars);

                if (delimiterIndex >= 0)
                    return _buffer.AsSpan(_bufferStart + offset, count + delimiterIndex);
            }
        }

        /// <summary>
        /// Reads and consumes all remaining text, including any retained lookahead.
        /// </summary>
        /// <returns>The remaining text, or an empty string when all input has already been consumed.</returns>
        /// <remarks>
        /// Advances <see cref="Location"/> to the end of the source, clears <see cref="RetainedLength"/>,
        /// and sets <see cref="EndOfSource"/>. Like <see cref="Consume"/>, this invalidates borrowed spans.
        /// </remarks>
        public string ReadToEnd()
        {
            if (EndOfSource && RetainedLength is 0)
                return string.Empty;

            string content = EndOfSource ? string.Empty : source.ReadToEnd();

            if (RetainedLength > 0)
                content = string.Concat(new string(_buffer, _bufferStart, RetainedLength), content);

            Location = GetLocation(content.Length, content.AsSpan());
            RetainedLength = 0;
            _bufferStart = 0;
            EndOfSource = true;

            return content;
        }

        /// <summary>
        /// Gets a value indicating whether the underlying source has no more characters to read.
        /// </summary>
        public bool EndOfSource { get; private set; }

        /// <inheritdoc />
        public void Dispose()
        {
            if (!leaveOpen)
                source.Dispose();

            GC.SuppressFinalize(this);
        }
    }

    internal static class SourceReaderExtensions
    {
        extension(SourceReader source)
        {
            /// <summary>
            /// Gets the length of the line break that starts at the lookahead position.
            /// </summary>
            /// <param name="offset">The zero-based offset from the current committed position.</param>
            /// <returns>The length of the line break, or <c>0</c> when no supported line break starts at the lookahead position.</returns>
            public int GetLineBreakLength(int offset = 0) => source.Peek(offset) switch
            {
                '\n' => 1,
                '\r' when source.Peek(offset + 1) is '\n' => 2,
                _ => 0
            };

            /// <summary>
            /// Determines whether the lookahead position is a line terminator or the end of the source.
            /// </summary>
            /// <param name="offset">The zero-based offset from the current committed position.</param>
            /// <returns><see langword="true" /> when the lookahead is a line terminator or end of source; otherwise, <see langword="false" />.</returns>
            public bool IsEndOfLine(int offset = 0) => source.GetLineBreakLength(offset) > 0 || source.Peek(offset) is -1;
        }
    }
}
