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

namespace Pug.Tests
{
    using Internals;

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
        public static void WriteStartAttribute_ShouldAcceptHtmlAttributeNames(string name) =>
            Assert.That(
                Render(htmlWriter => htmlWriter.WriteAttributeString(name, "value")),
                Is.EqualTo($"<element {name}=\"value\"></element>"));

        [TestCase("")]
        [TestCase("invalid name")]
        [TestCase("invalid\"name")]
        [TestCase("invalid'name")]
        [TestCase("invalid>name")]
        [TestCase("invalid/name")]
        [TestCase("invalid=name")]
        [TestCase("invalid\u0001name")]
        [TestCase("invalid\uFDD0name")]
        public static void WriteStartAttribute_ShouldRejectInvalidHtmlAttributeNames(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);
            htmlWriter.WriteStartElement("element");

            ArgumentException exception = Assert.Throws<ArgumentException>(() => htmlWriter.WriteAttributeString(name, "value"))!;

            Assert.That(exception.Message, Does.StartWith(Properties.Resources.HtmlWriter_InvalidAttributeName));
        }

        [TestCase("invalid name")]
        [TestCase("a:b:c")]
        public static void WriteStartElement_ShouldRetainStructuredNameValidation(string name)
        {
            using MemoryStream output = new();
            using HtmlWriter htmlWriter = new(output);

            Assert.Throws<XmlException>(() => htmlWriter.WriteStartElement(name));
        }

        [Test]
        public static void WriteValuelessAttribute_ShouldWriteHtmlEmptyAttributeSyntax()
        {
            Assert.That(
                Render(htmlWriter => htmlWriter.WriteValuelessAttribute("disabled")),
                Is.EqualTo("<element disabled></element>"));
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
