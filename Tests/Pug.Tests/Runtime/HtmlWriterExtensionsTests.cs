/********************************************************************************
* HtmlWriterExtensionsTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Moq;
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

        [TestCase("disabled", false, "<element disabled=\"disabled\" />")]
        [TestCase("disabled", true, "<element disabled />")]
        [TestCase("class", false, "<element class=\"class\" />")]
        [TestCase("class", true, "<element class />")]
        [TestCase("style", false, "<element style=\"style\" />")]
        [TestCase("style", true, "<element style />")]
        public static void WriteAttributes_ShouldUnwrapExplicitJsonBooleanAttributes(string name, bool terse, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":true}");
            object value = model.value;

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    terse,
                    new AttributeItem(name, value)
                )
            );

            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("disabled", false, "<element disabled=\"disabled\" />")]
        [TestCase("disabled", true, "<element disabled />")]
        [TestCase("class", false, "<element class=\"class\" />")]
        [TestCase("class", true, "<element class />")]
        [TestCase("style", false, "<element style=\"style\" />")]
        [TestCase("style", true, "<element style />")]
        public static void WriteAttributes_ShouldUnwrapSpreadJsonBooleanAttributes(string name, bool terse, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":true}");
            Dictionary<string, object> spread = new() { [name] = model.value };

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    terse,
                    new AttributeItem(spread)
                )
            );

            Assert.That(result, Is.EqualTo(expected));
        }

        [Test]
        public static void WriteAttributes_ShouldOmitExplicitJsonAttributes([Values("false", "null")] string json, [Values("disabled", "class", "style")] string name)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            object? value = model.value;

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem(name, value)
                )
            );

            Assert.That(result, Is.EqualTo("<element />"));
        }

        [Test]
        public static void WriteAttributes_ShouldOmitSpreadJsonAttributes([Values("false", "null")] string json, [Values("disabled", "class", "style")] string name)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            Dictionary<string, object?> spread = new() { [name] = model.value };

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem(spread)
                )
            );

            Assert.That(result, Is.EqualTo("<element />"));
        }

        [TestCase("class", "primary", "<element class=\"primary\" />")]
        [TestCase("style", "display:block", "<element style=\"display:block\" />")]
        public static void WriteAttributes_ShouldMergeExplicitJsonBooleansWithText(string name, string text, string expected)
        {
            dynamic model = JsonObject.FromString("{\"yes\":true,\"no\":false}");
            object yes = model.yes, no = model.no;

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem(name, yes),
                    new AttributeItem(name, text),
                    new AttributeItem(name, no)
                )
            );

            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("class", "primary", "<element class=\"primary\" />")]
        [TestCase("style", "display:block", "<element style=\"display:block\" />")]
        public static void WriteAttributes_ShouldMergeSpreadJsonBooleansWithText(string name, string text, string expected)
        {
            dynamic model = JsonObject.FromString("{\"yes\":true,\"no\":false}");
            Dictionary<string, object>
                yes = new() { [name] = model.yes },
                no = new() { [name] = model.no };

            string result = Render
            (
                htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem(yes),
                    new AttributeItem(name, text),
                    new AttributeItem(no)
                )
            );

            Assert.That(result, Is.EqualTo(expected));
        }

        [TestCase("{...props}")]
        [TestCase("disabled")]
        public static void WriteAttributes_ShouldWriteValuelessAttributes(string name)
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(new AttributeItem(name))),
                Is.EqualTo($"<element {name}=\"{name}\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldWriteFrameworkAttributeNames()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(new AttributeItem("@click", "submit()"))),
                Is.EqualTo("<element @click=\"submit()\" />")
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
        public static void WriteAttributes_ShouldUseLaterValuelessAttribute()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("attribute", "value"),
                    new AttributeItem("attribute")
                )),
                Is.EqualTo("<element attribute=\"attribute\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldUseLaterValuedAttribute()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes
                (
                    new AttributeItem("attribute"),
                    new AttributeItem("attribute", "value")
                )),
                Is.EqualTo("<element attribute=\"value\" />")
            );
        }

        [TestCase("class")]
        [TestCase("style")]
        public static void WriteAttributes_ShouldPreserveValuelessMergedAttributes(string name)
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(new AttributeItem(name))),
                Is.EqualTo($"<element {name}=\"{name}\" />")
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
        public static void WriteAttributes_ShouldWriteTerseTrueClassAsValueless()
        {
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(true, new AttributeItem("class", true))),
                Is.EqualTo("<element class />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldWriteMergedAttributesBeforeOrdinarySpreadAttributes()
        {
            Dictionary<string, object> attributes = new()
            {
                ["id"] = "42",
                ["class"] = "primary",
                ["style"] = "display:block"
            };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes))),
                Is.EqualTo("<element class=\"primary\" style=\"display:block\" id=\"42\" />")
            );
        }

        // A spread dictionary can reject indexer calls for missing keys.
        [Test]
        public static void WriteAttributes_ShouldSkipMissingSpreadKeys()
        {
            Hashtable entries = new() { ["id"] = "42" };
            Mock<IDictionary> spread = new(MockBehavior.Strict);
            spread
                .Setup
                (
                    dictionary => dictionary.Contains(It.IsAny<object>())
                )
                .Returns<object>(entries.Contains);
            spread
                .Setup
                (
                    dictionary => dictionary.GetEnumerator()
                )
                .Returns(entries.GetEnumerator);

            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(new AttributeItem(spread.Object))),
                Is.EqualTo("<element id=\"42\" />")
            );
        }

        [TestCase(true, "<element title=\"bad&quot; data-injected=&quot;true\" />")]
        [TestCase(false, "<element title=\"bad\" data-injected=\"true\" />")]
        public static void WriteAttributes_ShouldHonorSpreadEscaping(bool mustEscape, string expected)
        {
            Dictionary<string, object> attributes = new() { ["title"] = "bad\" data-injected=\"true" };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes, mustEscape))),
                Is.EqualTo(expected)
            );
        }

        [Test]
        [SetCulture("hu-HU")]
        public static void WriteAttributes_ShouldFormatValuesUsingInvariantCulture()
        {
            Dictionary<string, object> attributes = new() { ["data-opacity"] = 0.5 };

            string result = Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem(attributes)));

            Assert.That(result, Is.EqualTo("<element data-opacity=\"0.5\" />"));
        }

        [Test]
        public static void WriteAttributes_ShouldApplyOrderedOverrides()
        {
            Dictionary<string, object>
                defaults = new()
                {
                    ["id"] = "default",
                    ["title"] = "default",
                    ["data-base"] = "base"
                },
                overrides = new()
                {
                    ["id"] = "spread",
                    ["data-extra"] = "extra"
                };

            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        new AttributeItem(defaults),
                        new AttributeItem("id", "explicit"),
                        new AttributeItem(overrides),
                        new AttributeItem("title", "final")
                    )
                ),
                Is.EqualTo("<element data-base=\"base\" id=\"spread\" data-extra=\"extra\" title=\"final\" />")
            );
        }

        [TestCase(true, "<element title=\"bad&quot; data-injected=&quot;true\" />")]
        [TestCase(false, "<element title=\"bad\" data-injected=\"true\" />")]
        public static void WriteAttributes_ShouldUseWinningAttributeEscaping(bool mustEscape, string expected)
        {
            const string c_unsafeValue = "bad\" data-injected=\"true";

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes
                (
                    new AttributeItem("title", c_unsafeValue, !mustEscape),
                    new AttributeItem("title", c_unsafeValue, mustEscape)
                )),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeExplicitAndSpreadClassValues()
        {
            Dictionary<string, object> spread = new() { ["class"] = "spread-class" };

            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        new AttributeItem("class", "explicit-class"),
                        new AttributeItem(spread)
                    )
                ),
                Is.EqualTo("<element class=\"explicit-class spread-class\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeSpreadAndExplicitStyleValues()
        {
            Dictionary<string, object> spread = new() { ["style"] = "display:block" };

            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        new AttributeItem(spread),
                        new AttributeItem
                        (
                            "style",
                            new Dictionary<string, object>
                            {
                                ["width"] = "1px"
                            }
                        )
                    )
                ),
                Is.EqualTo("<element style=\"display:block;width:1px;\" />")
            );
        }

        [Test]
        public static void WriteContent_ShouldWriteEscapedValuesInOrder()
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
        public static void WriteContent_ShouldAcceptReadOnlyLists()
        {
            Assert.That
            (
                Render
                (
                    writer => HtmlWriterExtensions.WriteContent
                    (
                        writer,
                        new List<object?>
                        {
                            "before ",
                            null,
                            "<escaped>",
                            '!'
                        }
                    )
                ),
                Is.EqualTo("<element>before &lt;escaped&gt;!</element>")
            );
        }

        [Test]
        public static void WriteTrustedContent_ShouldAcceptReadOnlyLists()
        {
            Assert.That
            (
                Render
                (
                    writer => HtmlWriterExtensions.WriteTrustedContent
                    (
                        writer,
                        new List<object?>
                        {
                            "<strong>",
                            null,
                            42,
                            "</strong>"
                        }
                    )
                ),
                Is.EqualTo("<element><strong>42</strong></element>")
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
                    new AttributeItem
                    (
                        "style",
                        new Dictionary<string, object>
                        {
                            ["display"] = "block"
                        }
                    ),
                    new AttributeItem("style", "width:1px;")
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
                    new AttributeItem("style", "display:block")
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
                    new AttributeItem("style", "display:block"))
                ),
                Is.EqualTo("<element style=\"  display:block\" />")
            );
        }

        [Test]
        [SetCulture("hu-HU")]
        public static void WriteAttributes_ShouldFormatStyleDictionaryValuesUsingInvariantCulture()
        {
            Dictionary<string, object> styles = new() { ["opacity"] = 0.5 };

            string style = Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("style", styles)));

            Assert.That(style, Is.EqualTo("<element style=\"opacity:0.5;\" />"));
        }

        [TestCase(true, "<element style=\"color:red&quot; onclick=&quot;alert(1);\" />")]
        [TestCase(false, "<element style=\"color:red\" onclick=\"alert(1);\" />")]
        public static void WriteAttributes_ShouldHonorStyleDictionaryEscaping(bool mustEscape, string expected)
        {
            Dictionary<string, object> styles = new() { ["color"] = "red\" onclick=\"alert(1)" };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(new AttributeItem("style", styles, mustEscape))),
                Is.EqualTo(expected)
            );
        }
    }
}
