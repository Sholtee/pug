/********************************************************************************
* MemoryStreamExtensions.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Text;

namespace Pug
{
    internal static class MemoryStreamExtensions
    {
        extension(MemoryStream stream)
        {
            /// <summary>Decodes the entire stream as UTF-8 regardless of its current position.</summary>
            /// <remarks>The stream must expose its buffer and start at offset zero.</remarks>
            public string ToUtf8String() => Encoding.UTF8.GetString
            (
                stream.GetBuffer(),
                0,
                checked((int) stream.Length)
            );
        }
    }
}
