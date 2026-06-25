/********************************************************************************
* SourceReader.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Frozen;
using System.IO;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Reads tokenizer input forward while retaining already-read text for local rollback.
    /// </summary>
    /// <param name="source">The text source that provides tokenizer input.</param>
    /// <param name="readBufferLength">The maximum number of characters requested from <paramref name="source" /> in a single block read.</param>
    internal sealed class SourceReader(TextReader source, int readBufferLength = 4096)
    {
        private readonly char[] _readBuffer = new char[readBufferLength];
        private readonly StringBuilder _buffer = new();
        private bool _endOfSource;

        private void EnsureBuffered(int count)
        {
            if (_buffer.Length >= count || _endOfSource)
                return;

            while (_buffer.Length < count && !_endOfSource)
            {
                int readChars = source.Read(_readBuffer, 0, _readBuffer.Length);

                if (readChars == 0)
                {
                    _endOfSource = true;
                    break;
                }

                _buffer.Append(_readBuffer, 0, readChars);
            }
        }

        /// <summary>
        /// Gets the current source location after committed characters.
        /// </summary>
        public Location Location { get; private set; } = new(1, 1);

        /// <summary>
        /// Gets the number of characters currently retained for lookahead and rollback.
        /// </summary>
        public int RetainedLength => _buffer.Length;

        /// <summary>
        /// Discards already-tokenized characters and advances the current source location.
        /// </summary>
        /// <param name="position">The number of retained characters to discard from the start of the buffer.</param>
        public void Commit(int position)
        {
            if (position == 0)
                return;

            string discarded = _buffer.ToString(0, position);

            int
                lineBreaks = 0,
                lastLineBreak = -1;

            for (int nextLineBreak = discarded.IndexOf('\n'); nextLineBreak != -1; nextLineBreak = discarded.IndexOf('\n', nextLineBreak + 1))
            {
                lineBreaks++;
                lastLineBreak = nextLineBreak;
            }

            Location = new Location
            (
                Location.Line + lineBreaks,
                lineBreaks == 0
                    ? Location.Column + position
                    : position - lastLineBreak
            );

            _buffer.Remove(0, position);
        }

        /// <summary>
        /// Returns a character at the specified lookahead offset without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <returns>The character code at <paramref name="offset" />, or <c>-1</c> when the source is exhausted before that offset.</returns>
        public int Peek(int offset)
        {
            EnsureBuffered(offset + 1);

            return offset >= _buffer.Length
                ? -1
                : _buffer[offset];
        }

        /// <summary>
        /// Returns a lookahead slice without consuming it.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="count">The maximum number of characters to return.</param>
        /// <returns>The available characters in the requested range.</returns>
        public string Read(int offset, int count)
        {
            EnsureBuffered(offset + count);

            int availableChars = _buffer.Length - offset;

            if (availableChars <= 0)
                return string.Empty;

            if (availableChars > count)
                availableChars = count;

            return _buffer.ToString(offset, availableChars);
        }

        /// <summary>
        /// Checks whether lookahead text starts with an ASCII case-insensitive token prefix.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="value">The token prefix to match.</param>
        /// <returns><see langword="true" /> when the lookahead text starts with <paramref name="value" />.</returns>
        public bool StartsWith(int offset, string value)
        {
            EnsureBuffered(offset + value.Length);

            if (_buffer.Length - offset < value.Length)
                return false;

            for (int index = 0; index < value.Length; index++)
                if (!EqualsIgnoreCase(_buffer[offset + index], value[index]))
                    return false;

            return true;

            // we should match ASCII-ish tokens/keywords only
            static bool EqualsIgnoreCase(char left, char right)
            {
                if (left is >= 'A' and <= 'Z')
                    left = (char) (left + ('a' - 'A'));

                if (right is >= 'A' and <= 'Z')
                    right = (char) (right + ('a' - 'A'));

                return left == right;
            }
        }

        /// <summary>
        /// Counts consecutive lookahead characters contained in a supplied character set.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The characters to skip.</param>
        /// <returns>The number of matching characters found from <paramref name="offset" />.</returns>
        public int Skip(int offset, FrozenSet<char> chars)
        {
            int count = 0;

            while (true)
            {
                int next = Peek(offset + count);

                if (!chars.Contains((char) next))
                    return count;

                count++;
            }
        }

        /// <summary>
        /// Returns lookahead text until one of the supplied delimiter characters is reached.
        /// </summary>
        /// <param name="offset">The zero-based offset from the current committed position.</param>
        /// <param name="chars">The delimiter characters that stop the read.</param>
        /// <returns>The available text before the first delimiter or the end of the source.</returns>
        public string ReadUntilChars(int offset, FrozenSet<char> chars)
        {
            int count = 0;

            while (true)
            {
                int next = Peek(offset + count);

                if (next == -1 || chars.Contains((char) next))
                    break;

                count++;
            }

            return _buffer.ToString(offset, count);
        }
    }
}
