/********************************************************************************
* SpreadTests.cs                                                                *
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
    [TestFixture]
    internal static class SpreadTests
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
        public static void For_ShouldPassThroughDictionaries()
        {
            Hashtable attributes = new() { ["title"] = "Save" };
            AttributeItem spread = Spread.For<object>(attributes);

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
        public static void For_ShouldHonorUnescapedValues()
        {
            AttributeItem spread = Spread.For(new object(), false);

            Assert.That(spread.Flags, Is.EqualTo(AttributeItemFlags.Spread));
        }

        [Test]
        public static void For_ShouldPassThroughJsonObjects()
        {
            JsonObject model = JsonObject.FromString("""{"title":"Save"}""");
            IDictionary attributes = (IDictionary) Spread.For<object>(model).Value!;

            Assert.That(attributes, Is.SameAs(model));
            Assert.That(attributes.IsReadOnly, Is.True);
        }

        [Test]
        public static void For_ShouldIncludeOnlyPublicReadableInstancePropertiesWithoutParameters()
        {
            IDictionary attributes = (IDictionary) Spread.For(new AttributeSource(() => "Save")).Value!;

            Assert.That(attributes.Keys, Is.EquivalentTo(new[] { "Title" }));
        }

        [Test]
        public static void For_ShouldSnapshotGettersOncePerSpread()
        {
            Mock<Func<string>> readTitle = new(MockBehavior.Strict);
            readTitle
                .Setup(read => read())
                .Returns("first");
            AttributeSource source = new(readTitle.Object);
            IDictionary first = (IDictionary) Spread.For(source).Value!;

            readTitle
                .Setup(read => read())
                .Returns("second");
            IDictionary second = (IDictionary) Spread.For(source).Value!;

            Assert.That(first["Title"], Is.EqualTo("first"));
            Assert.That(second["Title"], Is.EqualTo("second"));
            readTitle.Verify
            (
                read => read(),
                Times.Exactly(2)
            );
        }

        [Test]
        public static void For_ShouldSpreadAnonymousObjectProperties()
        {
            IDictionary attributes = (IDictionary) Spread.For(new { @class = "action", tabindex = 2 }).Value!;

            Assert.That(attributes, Is.EqualTo(new Hashtable { ["class"] = "action", ["tabindex"] = 2 }));
        }

        [Test]
        public static void For_ShouldUsePropertiesOfTheDeclaredType()
        {
            object source = new { Title = "Save" };
            IDictionary attributes = (IDictionary) Spread.For(source).Value!;

            Assert.That(attributes, Is.Empty);
        }

        // Both Title getters use the same sequence so the last value is independent of reflection order.
        [Test]
        public static void For_ShouldEnumerateOneDictionaryEntryForHiddenProperties()
        {
            Mock<Func<string>> readTitle = new(MockBehavior.Strict);
            readTitle
                .SetupSequence(read => read())
                .Returns("first")
                .Returns("last");
            HiddenAttributes source = new(readTitle.Object);
            IDictionary attributes = (IDictionary) Spread.For(source).Value!;

            Assert.That(attributes.Values.Cast<string>().Single(), Is.EqualTo("last"));
        }
    }
}
