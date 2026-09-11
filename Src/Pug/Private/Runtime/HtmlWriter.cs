/********************************************************************************
* HtmlWriter.cs                                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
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
    /// type adds those HTML features while retaining structured writing for the rest of the document.
    /// <para>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </para>
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Internal members are not public API; public accessibility is required by generated code.")]
    public sealed class HtmlWriter : XmlTextWriter
    {
        #region Private
        // XmlTextWriter's element stack can only be advanced through WriteEndElement(), which always emits " />".
        // Intercepting that output lets WriteEmptyElement() retain the writer's internal state while emitting the
        // exact PugJS forms "/>" and ">", including when the underlying stream is not seekable.
        private sealed class ElementTextWriter(TextWriter writer) : TextWriter
        {
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                    writer.Dispose();

                base.Dispose(disposing);
            }

            public override void Flush() => writer.Flush();

            public override void Write(char value)
            {
                if (!SuppressWrites)
                    writer.Write(value);
            }

            public override void Write(char[] buffer, int index, int count)
            {
                if (!SuppressWrites)
                    writer.Write(buffer, index, count);
            }

            public override void Write(string? value)
            {
                if (!SuppressWrites)
                    writer.Write(value);
            }

            public override Encoding Encoding => writer.Encoding;

            public bool SuppressWrites { get; set; }
        }

        private static readonly Encoding s_encoding = new UTF8Encoding(false);

        private readonly ElementTextWriter _output;

        private HtmlWriter(ElementTextWriter output) : base(output)
        {
            _output = output;
            Namespaces = false;
        }

        private static void ValidateAttributeName(string name, string parameterName)
        {
            if (name.Length == 0)
                goto InvalidAttributeName;

            for (int i = 0; i < name.Length; i++)
            {
                char chr = name[i];

                if (char.IsHighSurrogate(chr))
                {
                    if (++i >= name.Length)
                        goto InvalidAttributeName;

                    char lowSurrogate = name[++i];

                    if (!char.IsLowSurrogate(lowSurrogate) || IsNonCharacter(char.ConvertToUtf32(chr, lowSurrogate)))
                        goto InvalidAttributeName;

                    continue;
                }

                if (char.IsLowSurrogate(chr) || char.IsControl(chr) || chr is ' ' or '"' or '\'' or '>' or '/' or '=' || IsNonCharacter(chr))
                    goto InvalidAttributeName;
            }

            return;

        InvalidAttributeName:
            throw new ArgumentException(Resources.HtmlWriter_InvalidAttributeName, parameterName);

            static bool IsNonCharacter(int value) => value is >= 0xFDD0 and <= 0xFDEF || (value & 0xFFFF) is 0xFFFE or 0xFFFF;
        }
        #endregion

        /// <summary>
        /// Creates a writer that emits UTF-8 HTML to <paramref name="output"/> without taking ownership of it.
        /// </summary>
        /// <param name="output">The output stream.</param>
        /// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
        public HtmlWriter(Stream output) : this
        (
            new ElementTextWriter
            (
                new StreamWriter(output, s_encoding, 1024, true)
            )
        ) { }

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
            _output.SuppressWrites = true;

            try
            {
                WriteEndElement();
            }
            finally
            {
                _output.SuppressWrites = false;
            }

            _output.Write(terse ? ">" : "/>");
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

            byte[] attribute = s_encoding.GetBytes(string.Concat(" ", name));
            BaseStream.Write(attribute, 0, attribute.Length);
        }
    }
}
