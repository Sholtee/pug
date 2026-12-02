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

        [TestCase("disabled", AttributeWritingFlags.None, "<element disabled=\"disabled\" />")]
        [TestCase("disabled", AttributeWritingFlags.Terse, "<element disabled />")]
        [TestCase("class", AttributeWritingFlags.None, "<element class=\"class\" />")]
        [TestCase("class", AttributeWritingFlags.Terse, "<element class />")]
        [TestCase("style", AttributeWritingFlags.None, "<element style=\"style\" />")]
        [TestCase("style", AttributeWritingFlags.Terse, "<element style />")]
        public static void WriteAttributes_ShouldUnwrapExplicitJsonBooleanAttributes(string name, AttributeWritingFlags flags, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":true}");
            object value = model.value;

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        flags,
                        Attribute.Item(name, value)
                    )
                ),
                Is.EqualTo(expected)
            );
        }

        [TestCase("disabled", AttributeWritingFlags.None, "<element disabled=\"disabled\" />")]
        [TestCase("disabled", AttributeWritingFlags.Terse, "<element disabled />")]
        [TestCase("class", AttributeWritingFlags.None, "<element class=\"class\" />")]
        [TestCase("class", AttributeWritingFlags.Terse, "<element class />")]
        [TestCase("style", AttributeWritingFlags.None, "<element style=\"style\" />")]
        [TestCase("style", AttributeWritingFlags.Terse, "<element style />")]
        public static void WriteAttributes_ShouldUnwrapSpreadJsonBooleanAttributes(string name, AttributeWritingFlags flags, string expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":true}");
            Dictionary<string, object> spread = new() { [name] = model.value };

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        flags,
                        Attribute.Spread(spread)
                    )
                ),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void WriteAttributes_ShouldOmitExplicitJsonAttributes([Values("false", "null")] string json, [Values("disabled", "class", "style")] string name)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            object? value = model.value;

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Item(name, value)
                    )
                ),
                Is.EqualTo("<element />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldOmitSpreadJsonAttributes([Values("false", "null")] string json, [Values("disabled", "class", "style")] string name)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + json + "}");
            Dictionary<string, object?> spread = new() { [name] = model.value };

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Spread(spread)
                    )
                ),
                Is.EqualTo("<element />")
            );
        }

        [TestCase("class", "primary", "<element class=\"primary\" />")]
        [TestCase("style", "display:block", "<element style=\"display:block\" />")]
        public static void WriteAttributes_ShouldMergeExplicitJsonBooleansWithText(string name, string text, string expected)
        {
            dynamic model = JsonObject.FromString("{\"yes\":true,\"no\":false}");
            object
                yes = model.yes,
                no = model.no;

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Item(name, yes),
                        Attribute.Item(name, text),
                        Attribute.Item(name, no)
                    )
                ),
                Is.EqualTo(expected)
            );
        }

        [TestCase("class", "primary", "<element class=\"primary\" />")]
        [TestCase("style", "display:block", "<element style=\"display:block\" />")]
        public static void WriteAttributes_ShouldMergeSpreadJsonBooleansWithText(string name, string text, string expected)
        {
            dynamic model = JsonObject.FromString("{\"yes\":true,\"no\":false}");
            Dictionary<string, object>
                yes = new() { [name] = model.yes },
                no = new() { [name] = model.no };

            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Spread(yes),
                        Attribute.Item(name, text),
                        Attribute.Spread(no)
                    )
                ),
                Is.EqualTo(expected)
            );
        }

        [TestCase("{...props}")]
        [TestCase("disabled")]
        public static void WriteAttributes_ShouldWriteValuelessAttributes(string name)
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(Attribute.Item(name))),
                Is.EqualTo($"<element {name}=\"{name}\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldWriteFrameworkAttributeNames()
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(Attribute.Item("@click", "submit()"))),
                Is.EqualTo("<element @click=\"submit()\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldDistinguishValuelessAndNullAttributes()
        {
            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Item("valueless"),
                        Attribute.Item("null", null)
                    )
                ),
                Is.EqualTo("<element valueless=\"valueless\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldUseLaterValuelessAttribute()
        {
            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Item("attribute", "value"),
                        Attribute.Item("attribute")
                    )
                ),
                Is.EqualTo("<element attribute=\"attribute\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldUseLaterValuedAttribute()
        {
            Assert.That
            (
                Render
                (
                    htmlWriter => htmlWriter.WriteAttributes
                    (
                        Attribute.Item("attribute"),
                        Attribute.Item("attribute", "value")
                    )
                ),
                Is.EqualTo("<element attribute=\"value\" />")
            );
        }

        [TestCase("class")]
        [TestCase("style")]
        public static void WriteAttributes_ShouldPreserveValuelessMergedAttributes(string name)
        {
            Assert.That
            (
                Render(htmlWriter => htmlWriter.WriteAttributes(Attribute.Item(name))),
                Is.EqualTo($"<element {name}=\"{name}\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldMergeEscapedClassValues()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Item("class", (object) classes))),
                Is.EqualTo("<element class=\"safe bad&quot; onclick=&quot;alert(1)\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldHonorRawClassValue()
        {
            string[] classes = ["safe", "bad\" onclick=\"alert(1)"];

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Item("class", (object) classes, false))),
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
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Item("class", classes))),
                Is.EqualTo("<element class=\"primary selected\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldWriteTerseTrueClassAsValueless()
        {
            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(AttributeWritingFlags.Terse, Attribute.Item("class", true))),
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
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Spread(attributes))),
                Is.EqualTo("<element class=\"primary\" style=\"display:block\" id=\"42\" />")
            );
        }

        // The writer checks every spread for class and style. This one contains only id, so both Contains
        // calls should return false. The writer can then enumerate id without reading either missing key by indexer.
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
                Render(htmlWriter => htmlWriter.WriteAttributes(Attribute.Spread(spread.Object))),
                Is.EqualTo("<element id=\"42\" />")
            );

            spread.Verify
            (
                dictionary => dictionary.Contains("class"),
                Times.Once
            );
            spread.Verify
            (
                dictionary => dictionary.Contains("style"),
                Times.Once
            );
            spread.VerifyGet(dictionary => dictionary["class"], Times.Never);
            spread.VerifyGet(dictionary => dictionary["style"], Times.Never);
        }

        [TestCase(true, "<element title=\"bad&quot; data-injected=&quot;true\" />")]
        [TestCase(false, "<element title=\"bad\" data-injected=\"true\" />")]
        public static void WriteAttributes_ShouldHonorSpreadEscaping(bool mustEscape, string expected)
        {
            Dictionary<string, object> attributes = new() { ["title"] = "bad\" data-injected=\"true" };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Spread(attributes, mustEscape))),
                Is.EqualTo(expected)
            );
        }

        [Test]
        [SetCulture("hu-HU")]
        public static void WriteAttributes_ShouldFormatValuesUsingInvariantCulture()
        {
            Dictionary<string, object> attributes = new() { ["data-opacity"] = 0.5 };

            string result = Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Spread(attributes)));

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
                        Attribute.Spread(defaults),
                        Attribute.Item("id", "explicit"),
                        Attribute.Spread(overrides),
                        Attribute.Item("title", "final")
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
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        Attribute.Item("title", c_unsafeValue, !mustEscape),
                        Attribute.Item("title", c_unsafeValue, mustEscape)
                    )
                ),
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
                        Attribute.Item("class", "explicit-class"),
                        Attribute.Spread(spread)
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
                        Attribute.Spread(spread),
                        Attribute.Item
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
                Render
                (
                    htmlWriter => HtmlWriterExtensions.WriteContent
                    (
                        htmlWriter,
                        "before ",
                        escaped,
                        " after"
                    )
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
            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        Attribute.Item("style", "color:red"),
                        Attribute.Item
                        (
                            "style",
                            new Dictionary<string, object>
                            {
                                ["display"] = "block"
                            }
                        ),
                        Attribute.Item("style", "width:1px;")
                    )
                ),
                Is.EqualTo("<element style=\"color:red;display:block;width:1px;\" />")
            );
        }

        [Test]
        public static void WriteAttributes_ShouldSeparateStyleFragments()
        {
            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes
                    (
                        Attribute.Item("style", "color:red"),
                        Attribute.Item("style", "display:block")
                    )
                ),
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
                    Attribute.Item("style", "  "),
                    Attribute.Item("style", "display:block"))
                ),
                Is.EqualTo("<element style=\"  display:block\" />")
            );
        }

        [Test]
        [SetCulture("hu-HU")]
        public static void WriteAttributes_ShouldFormatStyleDictionaryValuesUsingInvariantCulture()
        {
            Dictionary<string, object> styles = new() { ["opacity"] = 0.5 };

            Assert.That
            (
                Render
                (
                    xmlWriter => xmlWriter.WriteAttributes(Attribute.Item("style", styles))
                ),
                Is.EqualTo("<element style=\"opacity:0.5;\" />")
            );
        }

        [TestCase(true, "<element style=\"color:red&quot; onclick=&quot;alert(1);\" />")]
        [TestCase(false, "<element style=\"color:red\" onclick=\"alert(1);\" />")]
        public static void WriteAttributes_ShouldHonorStyleDictionaryEscaping(bool mustEscape, string expected)
        {
            Dictionary<string, object> styles = new() { ["color"] = "red\" onclick=\"alert(1)" };

            Assert.That
            (
                Render(xmlWriter => xmlWriter.WriteAttributes(Attribute.Item("style", styles, mustEscape))),
                Is.EqualTo(expected)
            );
        }
    }
}
