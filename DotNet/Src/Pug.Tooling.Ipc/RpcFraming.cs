/********************************************************************************
* RpcFraming.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pug.Tooling.Ipc
{
    /// <summary>Reads length-prefixed UTF-8 messages and retains read-ahead for the next frame.</summary>
    /// <remarks>Use one reader per connection. The caller owns the streams and serializes writes.</remarks>
    internal sealed class RpcFraming(Stream input) : IAsyncEnumerable<byte[]>
    {
        #region Private
        private const string
            c_contentLengthPrefix = "Content-Length: ",
            c_headerTerminator = "\r\n\r\n";

        private const int
            c_maxHeaderLength = 128,
            c_maxBodyLength = 16 * 1024 * 1024;

        private static readonly byte[]
            s_contentLengthPrefix = Encoding.ASCII.GetBytes(c_contentLengthPrefix),
            s_headerTerminator = Encoding.ASCII.GetBytes(c_headerTerminator);

        private readonly byte[] _buffer = new byte[c_maxHeaderLength];
        private int _count;

        private static int ParseLength(ReadOnlySpan<byte> header)
        {
            if (!header.StartsWith(s_contentLengthPrefix))
                throw new InvalidDataException();

            ReadOnlySpan<byte> digits = header[s_contentLengthPrefix.Length..];
            if
            (
                !Utf8Parser.TryParse(digits, out uint length, out int consumed) ||
                consumed != digits.Length ||
                length > c_maxBodyLength
            )
                throw new InvalidDataException();

            return (int) length;
        }
        #endregion

        /// <summary>Reads successive frame bodies until the peer closes the stream.</summary>
        public async IAsyncEnumerator<byte[]> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            while (await ReadAsync(cancellationToken) is { } body)
                yield return body;
        }

        /// <summary>Reads one body, returning null only for EOF between frames.</summary>
        public async ValueTask<byte[]?> ReadAsync(CancellationToken cancellationToken = default)
        {
            // A complete frame may already be buffered. Leave it for the next read if this one is canceled.
            cancellationToken.ThrowIfCancellationRequested();

            int headerEnd;
            while ((headerEnd = _buffer.AsSpan(0, _count).IndexOf(s_headerTerminator)) < 0)
            {
                if (_count == _buffer.Length)
                    throw new InvalidDataException();

                int read = await input.ReadAsync
                (
                    _buffer.AsMemory(_count),
                    cancellationToken
                );
                if (read is 0)
                {
                    if (_count is 0)
                        return null;

                    throw new EndOfStreamException();
                }
                _count += read;
            }

            byte[] body = new byte[ParseLength(_buffer.AsSpan(0, headerEnd))];
            ReadOnlySpan<byte> remaining = _buffer.AsSpan((headerEnd + s_headerTerminator.Length).._count);
            int buffered = Math.Min(body.Length, remaining.Length);
            remaining[..buffered].CopyTo(body);

            remaining[buffered..].CopyTo(_buffer);
            _count = remaining.Length - buffered;

            await input.ReadExactlyAsync
            (
                body.AsMemory(buffered),
                cancellationToken
            );
            return body;
        }

        /// <summary>Writes and flushes one complete frame.</summary>
        public static async ValueTask WriteAsync(Stream output, ReadOnlyMemory<byte> body, CancellationToken cancellationToken = default)
        {
            if (body.Length > c_maxBodyLength)
                throw new InvalidDataException();

            byte[] header = Encoding.ASCII.GetBytes
            (
                c_contentLengthPrefix + body.Length.ToString(CultureInfo.InvariantCulture) + c_headerTerminator
            );
            await output.WriteAsync(header, cancellationToken);
            await output.WriteAsync(body, cancellationToken);
            await output.FlushAsync(cancellationToken);
        }
    }
}
