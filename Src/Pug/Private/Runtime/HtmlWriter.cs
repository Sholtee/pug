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
    /// This type is public so generated code can access it, but it is an implementation detail and is not part of
    /// the supported public API.
    /// </remarks>
    [SuppressMessage("ApiDesign", "RS0016:Add public types and members to the declared API", Justification = "Pug.Internals members are not public API; public accessibility is required by generated code.")]
    public sealed class HtmlWriter : XmlTextWriter
    {
        #region Private
        private const int c_bufferSize = 1024;

        private static readonly Encoding s_encoding = new UTF8Encoding(false);

        private static void ValidateAttributeName(string name, string parameterName)
        {
            if (name.Length == 0)
                throw new ArgumentException(Resources.HtmlWriter_InvalidAttributeName, parameterName);

            for (int i = 0; i < name.Length; i++)
            {
                char character = name[i];

                if (char.IsHighSurrogate(character))
                {
                    if (++i >= name.Length || !char.IsLowSurrogate(name[i]) || IsNonCharacter(char.ConvertToUtf32(character, name[i])))
                        throw new ArgumentException(Resources.HtmlWriter_InvalidAttributeName, parameterName);

                    continue;
                }

                if (char.IsLowSurrogate(character) || char.IsControl(character) || character is ' ' or '"' or '\'' or '>' or '/' or '=' || IsNonCharacter(character))
                    throw new ArgumentException(Resources.HtmlWriter_InvalidAttributeName, parameterName);
            }

            static bool IsNonCharacter(int value) => value is >= 0xFDD0 and <= 0xFDEF || (value & 0xFFFF) is 0xFFFE or 0xFFFF;
        }
        #endregion

        /// <summary>
        /// Creates a writer that emits UTF-8 HTML to <paramref name="output"/> without taking ownership of it.
        /// </summary>
        /// <param name="output">The output stream.</param>
        /// <exception cref="ArgumentNullException"><paramref name="output"/> is <see langword="null"/>.</exception>
        public HtmlWriter(Stream output) : base(new StreamWriter(output, s_encoding, c_bufferSize, true)) => Namespaces = false;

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
            BaseStream!.Write(attribute, 0, attribute.Length);
        }
    }
}
