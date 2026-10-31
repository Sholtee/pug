/********************************************************************************
* HtmlWriterTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Text;
using System.Xml;

using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal sealed class HtmlWriterTests
    {
        private static string Render(Action<HtmlWriter> render)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("element");
                render(htmlWriter);
                htmlWriter.WriteFullEndElement();
            }

            return Encoding.UTF8.GetString(output.ToArray());
        }

        [TestCase("@click")]
        [TestCase(":prop")]
        [TestCase("#default")]
        [TestCase("@[event]")]
        [TestCase(":[attribute]")]
        [TestCase("{...props}")]
        [TestCase("emoji\U0001F600")]
        public static void WriteStartAttribute_ShouldAcceptHtmlAttributeNames(string name) =>
            Assert.That(
                Render(htmlWriter =>
                {
                    htmlWriter.WriteStartAttribute(null, name, null);
                    htmlWriter.WriteString("value");
                    htmlWriter.WriteEndAttribute();
                }),
                Is.EqualTo($"<element {name}=\"value\"></element>"));

        [TestCase("")]
        [TestCase("invalid name")]
        [TestCase("invalid\"name")]
        [TestCase("invalid'name")]
        [TestCase("invalid>name")]
        [TestCase("invalid/name")]
        [TestCase("invalid=name")]
        [TestCase("invalid\u0001name", TestName = "WriteStartAttribute_ShouldRejectControlCharacters")]
        [TestCase("invalid\uFDD0name")]
        [TestCase("invalid\U0001FFFFname")]
        public static void WriteStartAttribute_ShouldRejectInvalidHtmlAttributeNames(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartAttribute(null, name, null))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        // Use code units so test metadata and result files do not contain unpaired surrogates.
        [TestCase(0xD800, "")]
        [TestCase(0xD800, "name")]
        [TestCase(0xDC00, "name")]
        public static void WriteStartAttribute_ShouldRejectUnpairedSurrogates(int codeUnit, string suffix)
        {
            string name = string.Concat("invalid", (char) codeUnit, suffix);
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartAttribute(null, name, null))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        [TestCase("element")]
        [TestCase("namespace:element")]
        public static void WriteStartElement_ShouldWriteValidXmlQualifiedNames(string name)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement(null, name, null);
                htmlWriter.WriteFullEndElement();
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo($"<{name}></{name}>"));
        }

        [TestCase("invalid name")]
        [TestCase("a:b:c")]
        public static void WriteStartElement_ShouldRetainStructuredNameValidation(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            Assert.Throws<XmlException>(() => htmlWriter.WriteStartElement(null, name, null));
        }

        [Test]
        public static void WriteStartElement_ShouldRejectExplicitPrefix()
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            Assert.Throws<ArgumentException>(() => htmlWriter.WriteStartElement("namespace", "element", null));
        }

        [TestCase(false, "<element/>")]
        [TestCase(true, "<element>")]
        public static void WriteEmptyElement_ShouldWriteRequestedSyntax(bool terse, string expected)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("element");
                htmlWriter.WriteEmptyElement(terse);
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo(expected));
        }

        [Test]
        public static void WriteEmptyElement_ShouldRestoreWriterStateAndOutput()
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("parent");
                htmlWriter.WriteStartElement("element");
                htmlWriter.WriteEmptyElement(false);
                htmlWriter.WriteString("content");
                htmlWriter.WriteFullEndElement();
            }

            Assert.That(Encoding.UTF8.GetString(output.ToArray()), Is.EqualTo("<parent><element/>content</parent>"));
        }

        [TestCase("disabled")]
        [TestCase("@click")]
        [TestCase("{...props}")]
        public static void WriteValuelessAttribute_ShouldWriteHtmlEmptyAttributeSyntax(string name)
        {
            Assert.That(
                Render(htmlWriter => htmlWriter.WriteValuelessAttribute(name)),
                Is.EqualTo($"<element {name}></element>"));
        }

        [TestCase("")]
        [TestCase("invalid name")]
        [TestCase("invalid\"name")]
        [TestCase("invalid'name")]
        [TestCase("invalid>name")]
        [TestCase("invalid/name")]
        [TestCase("invalid=name")]
        [TestCase("invalid\u0001name", TestName = "WriteValuelessAttribute_ShouldRejectControlCharacters")]
        [TestCase("invalid\uFDD0name")]
        public static void WriteValuelessAttribute_ShouldRejectInvalidHtmlAttributeNames(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteValuelessAttribute(name))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        [Test]
        public static void Dispose_ShouldLeaveOutputOpen()
        {
            using MemoryStream output = new();

            using (HtmlWriter htmlWriter = new(output))
                htmlWriter.WriteStartElement("element");

            Assert.That(output.CanWrite, Is.True);
        }
    }
}
