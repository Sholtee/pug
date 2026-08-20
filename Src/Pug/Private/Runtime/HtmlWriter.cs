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

namespace Pug.Internals
{
    using Properties;

    /// <summary>
    /// Writes HTML markup while retaining the structured writing API provided by <see cref="XmlWriter"/>.
    /// </summary>
    /// <remarks>
    /// HTML attribute names are less restrictive than XML names and may use framework-specific forms such as
    /// <c>@click</c>, <c>:prop</c>, or <c>{...props}</c>. The standard <see cref="XmlWriter"/> implementations reject
    /// such names under XML naming rules and cannot emit valueless HTML attributes, so this type applies HTML
    /// attribute validation while retaining the structured writer API for the rest of the document.
    /// <para>
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </para>
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public sealed class HtmlWriter : XmlTextWriter
    {
        #region Private
        private static readonly Encoding s_encoding = new UTF8Encoding(false);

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
        public HtmlWriter(Stream output) : base(new StreamWriter(output, s_encoding, 1024, true)) => Namespaces = false;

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
