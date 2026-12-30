/********************************************************************************
* HtmlWriter.cs                                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Xml;

namespace Pug.Runtime
{
    using Properties;

    /// <summary>
    /// Writes HTML markup through an <see cref="XmlWriter"/>-compatible API.
    /// </summary>
    /// <remarks>
    /// Standard XML writers reject HTML and framework-style attribute names, cannot emit valueless attributes, and
    /// cannot produce the exact <c>&gt;</c> and <c>/&gt;</c> empty-element endings required by document modes. This
    /// type adds those features and supports HTML comments with double or trailing hyphens while retaining
    /// structured writing for the rest of the document.
    /// <para>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </para>
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public sealed class HtmlWriter : XmlTextWriter
    {
        #region Private
        private sealed class OutputStream(Stream output, CancellationToken cancellationToken) : Stream
        {
            public bool Aborted { get; private set; }

            /// <summary>
            /// XmlTextWriter.Close
            /// <see href="https://github.com/dotnet/runtime/blob/af7109c896ccf89111f2246d1db9472428dd50db/src/libraries/System.Private.Xml/src/System/Xml/Core/XmlTextWriter.cs#L1014">swallows</see>
            /// failures while completing open elements. Remember the first failure and suppress further output to avoid
            /// retrying writes. Close rethrows it only if it was first encountered during that close operation.
            /// </summary>
            public ExceptionDispatchInfo? Failure { get; private set; }

            [ExcludeFromCodeCoverage]
            public override bool CanRead => false;

            [ExcludeFromCodeCoverage]
            public override bool CanSeek => false;

            [ExcludeFromCodeCoverage]
            public override bool CanWrite => output.CanWrite;

            [ExcludeFromCodeCoverage]
            public override long Length => throw new NotSupportedException();

            [ExcludeFromCodeCoverage]
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public void Abort() => Aborted = true;

            public override void Flush()
            {
                // After a failure, no more data is written or flushed to the output stream.
                if (Aborted || Failure is not null)
                    return;

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    output.Flush();
                }
                catch (Exception failure)
                {
                    Failure = ExceptionDispatchInfo.Capture(failure);
                    throw;
                }
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                if (Aborted || Failure is not null)
                    return;

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    output.Write(buffer, offset, count);
                }
                catch (Exception failure)
                {
                    Failure = ExceptionDispatchInfo.Capture(failure);
                    throw;
                }
            }

            [ExcludeFromCodeCoverage]
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

            [ExcludeFromCodeCoverage]
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

            [ExcludeFromCodeCoverage]
            public override void SetLength(long value) => throw new NotSupportedException();

            public CancellationToken Cancellation => cancellationToken;
        }

        private sealed class ElementTextWriter(OutputStream stream, CancellationToken cancellationToken) : StreamWriter(stream, s_encoding, 1024, false)
        {
            public void Abort() => stream.Abort();

            public override void Flush()
            {
                if (stream.Aborted)
                    return;

                // Redirection affects new writes only. Earlier markup may still need flushing.
                cancellationToken.ThrowIfCancellationRequested();
                base.Flush();
            }

            public override void Write(char value)
            {
                if (stream.Aborted)
                    return;

                cancellationToken.ThrowIfCancellationRequested();

                if (Redirect is { } target)
                    target.Write(value);
                else
                    base.Write(value);
            }

            public override void Write(char[] buffer, int index, int count)
            {
                if (stream.Aborted)
                    return;

                cancellationToken.ThrowIfCancellationRequested();

                if (Redirect is { } target)
                    target.Write(buffer, index, count);
                else
                    base.Write(buffer, index, count);
            }

            // XmlTextWriter writes its empty-element suffix through this overload.
            public override void Write(char[]? buffer)
            {
                if (buffer is null)
                    return;

                Write(buffer, 0, buffer.Length);
            }

            public override void Write(string? value)
            {
                if (stream.Aborted)
                    return;

                cancellationToken.ThrowIfCancellationRequested();

                if (Redirect is { } target)
                    target.Write(value);
                else
                    base.Write(value);
            }

            public bool Aborted => stream.Aborted;

            public TextWriter? Redirect { get; set; }
        }

        private static readonly Encoding s_encoding = new UTF8Encoding(false);

        private readonly ElementTextWriter _output;

        private HtmlWriter(ElementTextWriter output) : base(output)
        {
            _output = output;
            Namespaces = false;
        }

        /// <summary>
        /// Redirects one XML operation while preserving its effect on the writer's state and formatting.
        /// </summary>
        private void WriteTo(TextWriter target, Action<XmlWriter> write)
        {
            TextWriter? previous = _output.Redirect;
            _output.Redirect = target;

            try
            {
                write(this);
            }
            finally
            {
                _output.Redirect = previous;
            }
        }

        private static void ValidateAttributeName(string name, string parameterName)
        {
            if (!IsValidAttributeName(name))
                throw new ArgumentException(Resources.HtmlWriter_InvalidAttributeName, parameterName);
        }
        #endregion

        /// <summary>
        /// Checks whether an attribute name can be written as HTML.
        /// </summary>
        public static bool IsValidAttributeName(string name)
        {
            if (name is not { Length: > 0 })
                return false;

            for (int i = 0; i < name.Length; i++)
            {
                char chr = name[i];

                if (char.IsHighSurrogate(chr))
                {
                    if (++i >= name.Length)
                        return false;

                    char lowSurrogate = name[i];

                    if (!char.IsLowSurrogate(lowSurrogate) || IsNonCharacter(char.ConvertToUtf32(chr, lowSurrogate)))
                        return false;

                    continue;
                }

                if (char.IsLowSurrogate(chr) || char.IsControl(chr) || chr is ' ' or '"' or '\'' or '>' or '/' or '=' || IsNonCharacter(chr))
                    return false;
            }

            return true;

            static bool IsNonCharacter(int value) => value is >= 0xFDD0 and <= 0xFDEF || (value & 0xFFFF) is 0xFFFE or 0xFFFF;
        }

        /// <summary>
        /// Creates a writer that emits UTF-8 HTML to <paramref name="output"/> without taking ownership of it.
        /// </summary>
        /// <param name="output">The output stream.</param>
        /// <param name="cancellationToken">The cancellation token observed during output and completion.</param>
        /// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException"><paramref name="output"/> is not writable.</exception>
        public HtmlWriter(Stream output, CancellationToken cancellationToken = default) : this
        (
            new ElementTextWriter
            (
                new OutputStream
                (
                    output ?? throw new ArgumentNullException(nameof(output)),
                    cancellationToken
                ),
                cancellationToken
            )
        )
        { }

        /// <summary>
        /// Gets the cancellation token for this writer's render invocation.
        /// </summary>
        public CancellationToken CancellationToken => ((OutputStream) _output.BaseStream).Cancellation;

        /// <summary>
        /// Suppresses further output after a failed render, leaving the output stream open.
        /// </summary>
        /// <remarks>
        /// Subsequent closing or disposal discards buffered output and suppresses the markup that
        /// <see cref="XmlTextWriter.Close"/> would otherwise generate to complete open elements and attributes.
        /// </remarks>
        public void Abort() => _output.Abort();

        /// <inheritdoc/>
        /// <exception cref="OperationCanceledException">The invocation token is canceled.</exception>
        /// <exception cref="IOException">The output stream cannot be written or flushed.</exception>
        public override void Close()
        {
            if (WriteState is WriteState.Closed)
                return;

            OutputStream output = (OutputStream) _output.BaseStream;

            // XmlTextWriter.Close swallows failures while completing open elements.
            // Rethrow only failures first recorded during this close; earlier failures were already reported.
            bool hadFailure = output.Failure is not null;

            base.Close();

            if (!output.Aborted && !hadFailure)
                output.Failure?.Throw();
        }

        /// <summary>
        /// Finishes the current element using compact empty-element syntax.
        /// </summary>
        /// <param name="terse">
        /// <see langword="true"/> to omit the self-closing slash and emit <c>&gt;</c>; otherwise, to emit <c>/&gt;</c>.
        /// </param>
        /// <remarks>
        /// The current element must not contain content. Unlike <see cref="XmlWriter.WriteEndElement"/>, this method
        /// emits no space before the self-closing slash.
        /// </remarks>
        public void WriteEmptyElement(bool terse)
        {
            // Pop the element without emitting the XML suffix " />".
            WriteTo
            (
                TextWriter.Null,
                static writer => writer.WriteEndElement()
            );
            _output.Write(terse ? ">" : "/>");
        }

        /// <summary>
        /// Writes an HTML comment verbatim while preserving indentation of the surrounding markup.
        /// </summary>
        /// <param name="text">The comment body validated by the template parser.</param>
        public void WriteHtmlComment(string text)
        {
            const string c_end = "-->";

            // Abort suppresses redirected writes too, so trimming "-->" from the empty buffer would throw.
            if (_output.Aborted)
                return;

            using StringWriter comment = new(CultureInfo.InvariantCulture);

            // Capture an empty comment so XmlTextWriter closes any open start tag and handles indentation.
            // WriteRaw would mark the parent as mixed content and suppress indentation for later siblings.
            WriteTo
            (
                comment,
                static writer => writer.WriteComment(null)
            );

            StringBuilder markup = comment.GetStringBuilder();
            _output.Write
            (
                markup.ToString(0, markup.Length - c_end.Length)
            );
            _output.Write(text);
            _output.Write(c_end);
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentException">The resulting attribute name is not valid HTML.</exception>
        public override void WriteStartAttribute(string? prefix, string localName, string? ns)
        {
            ValidateAttributeName(string.IsNullOrEmpty(prefix) ? localName : string.Concat(prefix, ":", localName), nameof(localName));
            base.WriteStartAttribute(prefix, localName, ns);
        }

        /// <inheritdoc/>
        /// <exception cref="XmlException">The resulting element name is not a valid XML qualified name.</exception>
        public override void WriteStartElement(string? prefix, string localName, string? ns)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                int separator = localName.IndexOf(':');

                if (separator < 0)
                    XmlConvert.VerifyNCName(localName);
                else
                {
                    XmlConvert.VerifyNCName(localName[..separator]);
                    XmlConvert.VerifyNCName(localName[(separator + 1)..]);
                }
            }
            else
            {
                XmlConvert.VerifyNCName(prefix);
                XmlConvert.VerifyNCName(localName);
            }

            base.WriteStartElement(prefix, localName, ns);
        }

        /// <summary>
        /// Writes an HTML attribute that has no explicit value.
        /// </summary>
        /// <param name="name">The attribute name.</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid HTML attribute name.</exception>
        public void WriteValuelessAttribute(string name)
        {
            ValidateAttributeName(name, nameof(name));
            Flush();
            _output.Write($" {name}");
        }
    }
}
