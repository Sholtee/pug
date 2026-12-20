/********************************************************************************
* SourceTextReader.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;

using Microsoft.CodeAnalysis.Text;

namespace Pug.SourceGeneration
{
    /// <summary>
    /// Adapts Roslyn source text to a sequential text reader.
    /// </summary>
    internal sealed class SourceTextReader(SourceText source) : TextReader
    {
        private const int c_noData = -1;

        private int _position;

        public override int Peek() => _position < source.Length ? source[_position] : c_noData;

        public override int Read() => _position < source.Length ? source[_position++] : c_noData;

        public override int Read(char[] buffer, int index, int count)
        {
            int charsToRead = Math.Min(count, source.Length - _position);
            source.CopyTo(_position, buffer, index, charsToRead);
            _position += charsToRead;
            return charsToRead;
        }
    }
}
