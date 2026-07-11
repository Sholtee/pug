/********************************************************************************
* SourceReader.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Reflection;

namespace Pug.Internals
{
    /// <summary>
    /// Reads tokenizer input forward while retaining already-read text for local rollback.
    /// </summary>
    /// <param name="source">The text source that provides tokenizer input.</param>
    /// <param name="minReadBufferLength">The minimum number of characters requested from <paramref name="source" /> when buffering lookahead.</param>
    internal sealed class SourceReader(TextReader source, int minReadBufferLength = 4096)
    {
        private delegate int IndexOfAnyExcept(ReadOnlySpan<char> span, ReadOnlySpan<char> values);

        private static readonly IndexOfAnyExcept s_indexOfAnyExcept = FindIndexOfAnyExceptMethod();

        private static int IndexOfAnyExceptSlow(ReadOnlySpan<char> span, ReadOnlySpan<char> values)
        {
            for (int index = 0; index < span.Length; index++)
                if (values.IndexOf(span[index]) < 0)
                    return index;

            return -1;
        }

        private static IndexOfAnyExcept FindIndexOfAnyExceptMethod()
        {
            foreach (MethodInfo candidate in typeof(MemoryExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (candidate.Name != nameof(IndexOfAnyExcept) || candidate.GetGenericArguments() is not { Length: 1 } gas)
                    continue;

                Type spanType = typeof(ReadOnlySpan<>).MakeGenericType(gas);

                if (candidate.GetParameters() is not { Length: 2 } paramz || paramz[0].ParameterType != spanType || paramz[1].ParameterType != spanType)
                    continue;

                return (IndexOfAnyExcept) candidate
                    .MakeGenericMethod(typeof(char))
                    .CreateDelegate(typeof(IndexOfAnyExcept));
            }

            return IndexOfAnyExceptSlow;
        }

        private char[] _buffer = [];

        private void EnsureBuffered(int count)
        {
            if (RetainedLength >= count || EndOfSource)
                return;

            // Read ahead by at least the buffer size so small lookahead requests still retain a useful slice.
            int
                toRead = Math.Max(count - RetainedLength, minReadBufferLength),
                available = _buffer.Length - RetainedLength,
                required = toRead - available;

            if (required > 0)
                Array.Resize(ref _buffer, _buffer.Length + required);

            int charsRead = source.Read(_buffer, RetainedLength, toRead);

            EndOfSource = charsRead is 0;
            RetainedLength += charsRead;
        }

        /// <summary>
        /// Gets the current source location after committed characters.
        /// </summary>
        public Location Location { get; private set; } = new(1, 1);

        /// <summary>
        /// Gets the number of characters currently retained for lookahead and rollback.
        /// </summary>
        public int RetainedLength { get; private set; }

        /// <summary>
        /// Discards already-tokenized characters and advances the current source location.
        /// </summary>
        /// <param name="position">The number of retained characters to discard from the start of the buffer.</param>
        /// <returns>The source location after committing <paramref name="position" /> characters.</returns>
        public Location Consume(int position)
        {
            if (position == 0)
                return Location;

            int
                lineBreaks = 0,
                lastLineBreak = -1,
                nextLineBreak;

            for (ReadOnlySpan<char> discarded = _buffer.AsSpan(0, position); (nextLineBreak = discarded.IndexOf('\n')) is not -1;)
            {
                lineBreaks++;
                lastLineBreak += nextLineBreak + 1;
                discarded = discarded.Slice(nextLineBreak + 1);
            }

            Location = new Location
            (
                Location.Line + lineBreaks,
                lineBreaks is 0
                    ? Location.Column + position
                    : position - lastLineBreak
            );

            RetainedLength -= position;

            if (RetainedLength > 0)
                Array.Copy(_buffer, position, _buffer, 0, RetainedLength);

            return Location;
        }

        /// <summary>
        /// Returns a character at the specified lookahead offset without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <returns>The character code at <paramref name="offset" />, or <c>-1</c> when the source is exhausted before that offset.</returns>
        public int Peek(int offset)
        {
            EnsureBuffered(offset + 1);

            return offset >= RetainedLength
                ? -1
                : _buffer[offset];
        }

        /// <summary>
        /// Returns a lookahead slice without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="count">The maximum number of characters to return.</param>
        /// <returns>The available characters in the requested range. The returned span remains valid until this reader mutates its retained buffer.</returns>
        public ReadOnlySpan<char> Read(int offset, int count)
        {
            EnsureBuffered(offset + count);

            int availableChars = _buffer.Length - offset;

            if (availableChars <= 0)
                return default;

            if (availableChars > count)
                availableChars = count;

            return _buffer.AsSpan(offset, availableChars);
        }

        /// <summary>
        /// Counts consecutive lookahead characters contained in a supplied character set.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The characters to skip.</param>
        /// <returns>The number of matching characters found from <paramref name="offset" />.</returns>
        public int Skip(int offset, ReadOnlySpan<char> chars)
        {
            int count = 0;

            while (true)
            {
                EnsureBuffered(offset + count + 1);

                int availableChars = RetainedLength - offset;

                if (availableChars <= count)
                    return count;

                ReadOnlySpan<char> available = _buffer.AsSpan(offset + count, availableChars - count);

                int index = s_indexOfAnyExcept(available, chars);
                if (index >= 0)
                    return count + index;

                count = availableChars;
            }
        }

        /// <summary>
        /// Returns lookahead text until one of the supplied delimiter characters is reached.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The delimiter characters that stop the read.</param>
        /// <returns>The available text before the first delimiter or the end of the source.</returns>
        public ReadOnlySpan<char> ReadUntil(int offset, ReadOnlySpan<char> chars)
        {
            int count = 0;

            while (true)
            {
                EnsureBuffered(offset + count + 1);

                int availableChars = RetainedLength - offset;

                if (availableChars <= count)
                    return _buffer.AsSpan(offset, count);

                int delimiterIndex = _buffer
                    .AsSpan(offset + count, availableChars - count)
                    .IndexOfAny(chars);

                if (delimiterIndex >= 0)
                    return _buffer.AsSpan(offset, count + delimiterIndex);

                count = availableChars;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the underlying source has no more characters to read.
        /// </summary>
        public bool EndOfSource { get; private set; }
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
            public bool IsEndOfLine(int offset = 0) => source.Peek(offset) is -1 or '\r' or '\n';
        }
    }
}
