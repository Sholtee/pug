/********************************************************************************
* AttributeTests.Spread.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    internal static partial class AttributeTests
    {
        private sealed class AttributeSource(Func<string> readTitle)
        {
            public string Title => readTitle();

            public static string StaticName => "static";

            public string PrivateGetter { private get; set; } = "private";

            public string this[int index] => "indexed";
        }

        private class BaseAttributes(Func<string> readTitle)
        {
            protected Func<string> ReadTitle { get; } = readTitle;

            public object Title => ReadTitle();
        }

        private sealed class HiddenAttributes(Func<string> readTitle) : BaseAttributes(readTitle)
        {
            public new string Title => ReadTitle();
        }

        [Test]
        public static void Spread_ShouldPassThroughDictionaries()
        {
            Hashtable attributes = new() { ["title"] = "Save" };
            AttributeItem spread = Attribute.Spread<object>(attributes);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(spread.Value, Is.SameAs(attributes));
                    Assert.That(spread.Name, Is.Null);
                    Assert.That(spread.Flags, Is.EqualTo(AttributeItemFlags.Spread | AttributeItemFlags.MustEscape));
                }
            );
        }

        [Test]
        public static void Spread_ShouldHonorUnescapedValues()
        {
            AttributeItem spread = Attribute.Spread(new object(), false);

            Assert.That(spread.Flags, Is.EqualTo(AttributeItemFlags.Spread));
        }

        [Test]
        public static void Spread_ShouldPassThroughJsonObjects()
        {
            JsonObject model = JsonObject.FromString("""{"title":"Save"}""");
            IDictionary attributes = (IDictionary) Attribute.Spread<object>(model).Value!;

            Assert.That(attributes, Is.SameAs(model));
            Assert.That(attributes.IsReadOnly, Is.True);
        }

        [Test]
        public static void Spread_ShouldIncludeOnlyPublicReadableInstancePropertiesWithoutParameters()
        {
            IDictionary attributes = (IDictionary) Attribute.Spread(new AttributeSource(() => "Save")).Value!;

            Assert.That(attributes.Keys, Is.EquivalentTo(new[] { "Title" }));
        }

        [Test]
        public static void Spread_ShouldSnapshotGettersOncePerSpread()
        {
            Mock<Func<string>> readTitle = new(MockBehavior.Strict);
            readTitle
                .Setup(read => read())
                .Returns("first");
            AttributeSource source = new(readTitle.Object);
            IDictionary first = (IDictionary) Attribute.Spread(source).Value!;

            readTitle
                .Setup(read => read())
                .Returns("second");
            IDictionary second = (IDictionary) Attribute.Spread(source).Value!;

            Assert.That(first["Title"], Is.EqualTo("first"));
            Assert.That(second["Title"], Is.EqualTo("second"));
            readTitle.Verify
            (
                read => read(),
                Times.Exactly(2)
            );
        }

        [Test]
        public static void Spread_ShouldSpreadAnonymousObjectProperties()
        {
            IDictionary attributes = (IDictionary) Attribute.Spread(new { @class = "action", tabindex = 2 }).Value!;

            Assert.That(attributes, Is.EqualTo(new Hashtable { ["class"] = "action", ["tabindex"] = 2 }));
        }

        [Test]
        public static void Spread_ShouldUsePropertiesOfTheDeclaredType()
        {
            object source = new { Title = "Save" };
            IDictionary attributes = (IDictionary) Attribute.Spread(source).Value!;

            Assert.That(attributes, Is.Empty);
        }

        // Both Title getters use the same sequence so the last value is independent of reflection order.
        [Test]
        public static void Spread_ShouldEnumerateOneDictionaryEntryForHiddenProperties()
        {
            Mock<Func<string>> readTitle = new(MockBehavior.Strict);
            readTitle
                .SetupSequence(read => read())
                .Returns("first")
                .Returns("last");
            HiddenAttributes source = new(readTitle.Object);
            IDictionary attributes = (IDictionary) Attribute.Spread(source).Value!;

            Assert.That(attributes.Values.Cast<string>().Single(), Is.EqualTo("last"));
        }
    }
}
