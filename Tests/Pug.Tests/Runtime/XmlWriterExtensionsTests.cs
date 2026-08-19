/********************************************************************************
* XmlWriterExtensionsTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class XmlWriterExtensionsTests
    {
        private static string Render(Action<XmlWriter> render)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using (XmlWriter xmlWriter = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
            {
                xmlWriter.WriteStartElement("element");
                render(xmlWriter);
                xmlWriter.WriteEndElement();
            }

            return output.ToString();
        }

        [Test]
        public static void WriteClass_ShouldMergeEscapedValues()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteClass(ReadOnlySpan<int>.Empty, (object) classes)),
                Is.EqualTo("<element class=\"safe bad&quot; onclick=&quot;alert(1)\" />"));
        }

        [Test]
        public static void WriteClass_ShouldHonorRawValueIndices()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteClass([0], (object) classes)),
                Is.EqualTo("<element class=\"safe bad\" onclick=\"alert(1)\" />"));
        }

        [Test]
        public static void WriteAttributes_ShouldEscapeAttributesExceptClassAndStyle()
        {
            Dictionary<string, object> attributes = new()
            {
                ["id"] = "42",
                ["class"] = "ignored",
                ["style"] = "ignored",
                ["title"] = "bad\" data-injected=\"true"
            };

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes([], attributes)),
                Is.EqualTo("<element id=\"42\" title=\"bad&quot; data-injected=&quot;true\" />"));
        }

        [Test]
        public static void WriteAttributes_ShouldHonorSpreadEscaping()
        {
            const string c_unsafeValue = "bad\" data-injected=\"true";
            Dictionary<string, object> attributes = new() { ["title"] = c_unsafeValue };

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes([], attributes)),
                Is.EqualTo("<element title=\"bad&quot; data-injected=&quot;true\" />"));
            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes([0], attributes)),
                Is.EqualTo("<element title=\"bad\" data-injected=\"true\" />"));
        }

        [Test]
        [NonParallelizable]
        public static void WriteAttributes_ShouldFormatValuesUsingInvariantCulture()
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");

                string result = Render(xmlWriter => xmlWriter.WriteAttributes([], new Dictionary<string, object> { ["data-opacity"] = 0.5 }));

                Assert.That(result, Is.EqualTo("<element data-opacity=\"0.5\" />"));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public static void WriteAttributes_ShouldApplyOrderedOverrides()
        {
            Dictionary<string, object> defaults = new()
            {
                ["id"] = "default",
                ["title"] = "default",
                ["data-base"] = "base",
                ["class"] = "ignored"
            };
            Dictionary<string, object> overrides = new()
            {
                ["id"] = "spread",
                ["data-extra"] = "extra",
                ["style"] = "ignored"
            };

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes(
                    [],
                    defaults,
                    new DictionaryEntry("id", "explicit"),
                    overrides,
                    new DictionaryEntry("title", "final"))),
                Is.EqualTo("<element data-base=\"base\" id=\"spread\" data-extra=\"extra\" title=\"final\" />"));
        }

        [Test]
        public static void WriteAttributes_ShouldUseWinningAttributeEscaping()
        {
            const string c_unsafeValue = "bad\" data-injected=\"true";

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes(
                    [0],
                    new DictionaryEntry("title", c_unsafeValue),
                    new DictionaryEntry("title", c_unsafeValue))),
                Is.EqualTo("<element title=\"bad&quot; data-injected=&quot;true\" />"));
            Assert.That(
                Render(xmlWriter => xmlWriter.WriteAttributes(
                    [1],
                    new DictionaryEntry("title", c_unsafeValue),
                    new DictionaryEntry("title", c_unsafeValue))),
                Is.EqualTo("<element title=\"bad\" data-injected=\"true\" />"));
        }

        [Test]
        public static void WriteRawAttribute_ShouldWriteUnescapedValue()
        {
            Assert.That(
                Render(xmlWriter => xmlWriter.WriteRawAttribute("title", "bad\" data-injected=\"true")),
                Is.EqualTo("<element title=\"bad\" data-injected=\"true\" />"));
        }

        [Test]
        public static void WriteStyle_ShouldMergeFragmentsAndDictionaryEntries()
        {
            string style = Render(xmlWriter => xmlWriter.WriteStyle(
                ReadOnlySpan<int>.Empty,
                "color:red",
                new Dictionary<string, object> { ["display"] = "block" },
                "width:1px;"));

            Assert.That(style, Is.EqualTo("<element style=\"color:red;display:block;width:1px;\" />"));
        }

        [Test]
        public static void WriteStyle_ShouldNotInsertSemicolonAfterWhitespaceOnlyFragment()
        {
            Assert.That(
                Render(xmlWriter => xmlWriter.WriteStyle(ReadOnlySpan<int>.Empty, "  ", "display:block")),
                Is.EqualTo("<element style=\"  display:block\" />"));
        }

        [Test]
        [NonParallelizable]
        public static void WriteStyle_ShouldFormatDictionaryValuesUsingInvariantCulture()
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");

                string style = Render(xmlWriter => xmlWriter.WriteStyle(
                    ReadOnlySpan<int>.Empty,
                    new Dictionary<string, object> { ["opacity"] = 0.5 }));

                Assert.That(style, Is.EqualTo("<element style=\"opacity:0.5;\" />"));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public static void WriteStyle_ShouldHonorRawDictionaryValues()
        {
            Dictionary<string, object> styles = new() { ["color"] = "red\" onclick=\"alert(1)" };

            Assert.That(
                Render(xmlWriter => xmlWriter.WriteStyle(ReadOnlySpan<int>.Empty, styles)),
                Is.EqualTo("<element style=\"color:red&quot; onclick=&quot;alert(1);\" />"));
            Assert.That(
                Render(xmlWriter => xmlWriter.WriteStyle([0], styles)),
                Is.EqualTo("<element style=\"color:red\" onclick=\"alert(1);\" />"));
        }
    }
}
