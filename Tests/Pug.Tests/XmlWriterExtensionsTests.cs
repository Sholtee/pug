/********************************************************************************
* XmlWriterExtensionsTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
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
        #region Private
        private static string RenderClass(params object[] classes) => RenderClass(ReadOnlySpan<int>.Empty, classes);

        private static string RenderClass(ReadOnlySpan<int> rawValueIndices, params object[] classes)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using (XmlWriter xmlWriter = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
            {
                xmlWriter.WriteStartElement("element");
                xmlWriter.WriteClass(rawValueIndices, classes);
                xmlWriter.WriteEndElement();
            }

            return output.ToString();
        }

        private static string RenderStyle(params object[] styles) => RenderStyle(ReadOnlySpan<int>.Empty, styles);

        private static string RenderStyle(ReadOnlySpan<int> rawValueIndices, params object[] styles)
        {
            using StringWriter output = new(CultureInfo.InvariantCulture);
            using (XmlWriter xmlWriter = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
            {
                xmlWriter.WriteStartElement("element");
                xmlWriter.WriteStyle(rawValueIndices, styles);
                xmlWriter.WriteEndElement();
            }

            return output.ToString();
        }
        #endregion

        [Test]
        public static void WriteClass_ShouldMergeEscapedValues()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That(
                RenderClass((object) classes),
                Is.EqualTo("<element class=\"safe bad&quot; onclick=&quot;alert(1)\" />"));
        }

        [Test]
        public static void WriteClass_ShouldHonorRawValueIndices()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That(
                RenderClass([0], (object) classes),
                Is.EqualTo("<element class=\"safe bad\" onclick=\"alert(1)\" />"));
        }

        [Test]
        public static void WriteStyle_ShouldMergeFragmentsAndDictionaryEntries()
        {
            string style = RenderStyle(
                "color:red",
                new Dictionary<string, object> { ["display"] = "block" },
                "width:1px;");

            Assert.That(style, Is.EqualTo("<element style=\"color:red;display:block;width:1px;\" />"));
        }

        [Test]
        public static void WriteStyle_ShouldNotInsertSemicolonAfterWhitespaceOnlyFragment()
        {
            Assert.That(
                RenderStyle("  ", "display:block"),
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

                string style = RenderStyle(new Dictionary<string, object> { ["opacity"] = 0.5 });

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
                RenderStyle(styles),
                Is.EqualTo("<element style=\"color:red&quot; onclick=&quot;alert(1);\" />"));
            Assert.That(
                RenderStyle([0], styles),
                Is.EqualTo("<element style=\"color:red\" onclick=\"alert(1);\" />"));
        }
    }
}
