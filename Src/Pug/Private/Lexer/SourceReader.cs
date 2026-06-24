/********************************************************************************
* SourceReader.cs                                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Text;

namespace Pug.Internals
{
    /// <summary>
    /// Reads tokenizer input forward while retaining already-read text for local rollback.
    /// </summary>
    internal sealed class SourceReader(TextReader source, int readBufferLength = 4096)
    {
        private readonly char[] _readBuffer = new char[readBufferLength];
        private readonly StringBuilder _buffer = new();
        private bool _endOfSource;

        public Location Location { get; private set; } = new(1, 1);

        public int RetainedLength => _buffer.Length;
#if DEBUG
        internal StringBuilder Buffer => _buffer;
#endif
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

        public int Peek(int offset = 0)
        {
            EnsureBuffered(offset + 1);

            return offset >= _buffer.Length
                ? -1
                : _buffer[offset];
        }

        public int Read() => Peek();

        public string Read(int count) => Read(0, count);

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

        private void EnsureBuffered(int count)
        {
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
    }
}
