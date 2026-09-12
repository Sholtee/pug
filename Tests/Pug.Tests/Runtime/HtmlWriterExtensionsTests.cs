/********************************************************************************
* HtmlWriterExtensionsTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal sealed class HtmlWriterExtensionsTests
    {
        private static string Render(Action<HtmlWriter> render)
        {
            using MemoryStream output = new();
            using (HtmlWriter htmlWriter = new(output))
            {
                htmlWriter.WriteStartElement("element");
                render(htmlWriter);
                htmlWriter.WriteEndElement();
            }

            return Encoding.UTF8.GetString(output.ToArray());
        }

        [Test]
        public static void WriteAttributes_ShouldWriteValuelessAndFrameworkAttributes()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("{...props}"),
                    new AttributeItem("@click", "submit()"),
                    new AttributeItem("disabled"))
                ),
                Is.EqualTo("<element {...props}=\"{...props}\" @click=\"submit()\" disabled=\"disabled\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldDistinguishValuelessAndNullAttributes()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("valueless"),
                    new AttributeItem("null", null))
                ),
                Is.EqualTo("<element valueless=\"valueless\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldUseWinningAttributeKind()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("attribute", "value"),
                    new AttributeItem("attribute"))
                ),
                Is.EqualTo("<element attribute=\"attribute\" />")
            );
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("attribute"),
                    new AttributeItem("attribute", "value"))
                ),
                Is.EqualTo("<element attribute=\"value\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldPreserveValuelessClassAndStyleAttributes()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("class"),
                    new AttributeItem("style"))
                ),
                Is.EqualTo("<element class=\"class\" style=\"style\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeEscapedClassValues()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("class", (object) classes))),
                Is.EqualTo("<element class=\"safe bad&quot; onclick=&quot;alert(1)\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldHonorRawClassValue()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("class", (object) classes, false))),
                Is.EqualTo("<element class=\"safe bad\" onclick=\"alert(1)\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeEnumerableClassValues()
        {
            Queue<object?> classes = new();
            classes.Enqueue("primary");
            classes.Enqueue(null);
            classes.Enqueue("selected");

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("class", classes))),
                Is.EqualTo("<element class=\"primary selected\" />")
            );
        }

        [Test]
        public static void WriteAttributes_TerseTrueClassShouldBeValueless()
        {
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(true, new AttributeItem("class", true))),
                Is.EqualTo("<element class />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeClassAndStyleFromSpread()
        {
            Dictionary<string, object> attributes = new()
            {
                ["id"] = "42",
                ["class"] = "ignored",
                ["style"] = "ignored",
                ["title"] = "bad\" data-injected=\"true"
            };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes))),
                Is.EqualTo("<element class=\"ignored\" style=\"ignored\" id=\"42\" title=\"bad&quot; data-injected=&quot;true\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldHonorSpreadEscaping()
        {
            const string c_unsafeValue = "bad\" data-injected=\"true";
            Dictionary<string, object> attributes = new() { ["title"] = c_unsafeValue };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes))),
                Is.EqualTo("<element title=\"bad&quot; data-injected=&quot;true\" />")
            );
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes, false))),
                Is.EqualTo("<element title=\"bad\" data-injected=\"true\" />")
            );
        }

        [Test]
        [NonParallelizable]
        public static void WriteAttributes_ShouldFormatValuesUsingInvariantCulture()
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");

                string result = Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(new Dictionary<string, object> { ["data-opacity"] = 0.5 })));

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
            Dictionary<string, object>
                defaults = new()
                {
                    ["id"] = "default",
                    ["title"] = "default",
                    ["data-base"] = "base",
                    ["class"] = "ignored"
                },
                overrides = new()
                {
                    ["id"] = "spread",
                    ["data-extra"] = "extra",
                    ["style"] = "ignored"
                };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem(defaults),
                    new("id", "explicit"),
                    new(overrides),
                    new("title", "final"))
                ),
                Is.EqualTo("<element class=\"ignored\" style=\"ignored\" data-base=\"base\" id=\"spread\" data-extra=\"extra\" title=\"final\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldUseWinningAttributeEscaping()
        {
            const string c_unsafeValue = "bad\" data-injected=\"true";

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("title", c_unsafeValue, false),
                    new("title", c_unsafeValue))
                ),
                Is.EqualTo("<element title=\"bad&quot; data-injected=&quot;true\" />")
            );
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("title", c_unsafeValue),
                    new("title", c_unsafeValue, false))
                ),
                Is.EqualTo("<element title=\"bad\" data-injected=\"true\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeExplicitAndSpreadClassAndStyleValues()
        {
            Dictionary<string, object> spread = new()
            {
                ["class"] = "spread-class",
                ["style"] = "display:block"
            };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("class", "explicit-class", false),
                    new(spread),
                    new("style", new Dictionary<string, object> { ["width"] = "1px" }))
                ),
                Is.EqualTo("<element class=\"explicit-class spread-class\" style=\"display:block;width:1px;\" />")
            );
        }

        [Test]
        public static void WriteContent_ShouldSupportStaticInvocationAndWriteEscapedValuesInOrder()
        {
            object escaped = "<escaped>";

            Assert.That
            (
                Render(htmlWriter => HtmlWriterExtensions.WriteContent
                (
                    htmlWriter,
                    "before ",
                    escaped,
                    " after")
                ),
                Is.EqualTo("<element>before &lt;escaped&gt; after</element>")
            );
        }

        [Test]
        public static void WriteTrustedContent_ShouldWriteValuesWithoutEscaping()
        {
            Assert.That
            (
                Render(htmlWriter =>
                {
                    htmlWriter.WriteContent("before ");
                    htmlWriter.WriteTrustedContent("<strong>");
                    htmlWriter.WriteTrustedContent("raw", "</strong>");
                    htmlWriter.WriteContent(" after");
                }),
                Is.EqualTo("<element>before <strong>raw</strong> after</element>")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeStyleFragmentsAndDictionaryEntries()
        {
            string style = Render
            (
                xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("style", "color:red"),
                    new("style", new Dictionary<string, object> { ["display"] = "block" }),
                    new("style", "width:1px;")
                )
            );

            Assert.That(style, Is.EqualTo("<element style=\"color:red;display:block;width:1px;\" />"));
        }

        [Test]
        public static void WriteAttributes_ShouldSeparateStyleFragments()
        {
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("style", "color:red"),
                    new("style", "display:block")
                )),
                Is.EqualTo("<element style=\"color:red;display:block\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldNotInsertSemicolonAfterWhitespaceOnlyStyleFragment()
        {
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("style", "  "),
                    new("style", "display:block"))
                ),
                Is.EqualTo("<element style=\"  display:block\" />")
            );
        }

        [Test]
        [NonParallelizable]
        public static void WriteAttributes_ShouldFormatStyleDictionaryValuesUsingInvariantCulture()
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");

                string style = Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("style", new Dictionary<string, object> { ["opacity"] = 0.5 }))
                );

                Assert.That(style, Is.EqualTo("<element style=\"opacity:0.5;\" />"));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public static void WriteAttributes_ShouldHonorRawStyleDictionaryValues()
        {
            Dictionary<string, object> styles = new() { ["color"] = "red\" onclick=\"alert(1)" };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("style", styles))),
                Is.EqualTo("<element style=\"color:red&quot; onclick=&quot;alert(1);\" />")
            );
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("style", styles, false))),
                Is.EqualTo("<element style=\"color:red\" onclick=\"alert(1);\" />")
            );
        }
    }
}
