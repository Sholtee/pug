/********************************************************************************
* IEnumerableExtensionsTests.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class IEnumerableExtensionsTests
    {
        [TestCase(1L)]
        [TestCase("1")]
        public static void Each_ShouldPreserveClrCastFailures(object value)
        {
            IEnumerable source = new[] { value };

            Assert.Throws<InvalidCastException>(() => source.Each<int>().ToArray());
        }

        [TestCase(1L)]
        [TestCase("1")]
        public static void EachWithKey_ShouldPreserveClrCastFailures(object value)
        {
            IEnumerable source = new[] { value };

            Assert.Throws<InvalidCastException>(() => source.Each<int, int>().ToArray());
        }

        [Test]
        public static void Each_ShouldConvertNullableJsonValues()
        {
            dynamic model = JsonObject.FromString("{\"items\":[1,null,\"3\"]}");
            IEnumerable source = model.items;

            int?[] values = source
                .Each<int?>()
                .ToArray();

            Assert.That(values, Is.EqualTo(new int?[] { 1, null, 3 }));
        }

        [Test]
        public static void Each_ShouldRetainJsonWrappersForObjectValues()
        {
            dynamic model = JsonObject.FromString("{\"items\":[42]}");
            IEnumerable source = model.items;

            object value = source
                .Each<object>()
                .Single();

            Assert.That(value, Is.SameAs((object) model.items[0]));
        }

        [Test]
        public static void EachWithKey_ShouldEnumerateTypedDictionaryEntries()
        {
            IEnumerable source = new Dictionary<string, int> { ["answer"] = 42 };

            KeyValuePair<string, int>[] result = source.Each<string, int>().ToArray();

            Assert.That(result, Is.EqualTo(new[] { new KeyValuePair<string, int>("answer", 42) }));
        }

        [Test]
        public static void EachWithKey_ShouldEnumerateUntypedDictionaryEntries()
        {
            IEnumerable source = new Hashtable { ["answer"] = 42 };

            KeyValuePair<string, int>[] result = source.Each<string, int>().ToArray();

            Assert.That(result, Is.EqualTo(new[] { new KeyValuePair<string, int>("answer", 42) }));
        }

        [Test]
        public static void EachWithKey_ShouldRejectIntegerKeysForJsonObjects()
        {
            IEnumerable source = JsonObject.FromString("""{"answer":42}""");

            Assert.Throws<InvalidCastException>(() => source.Each<int, object?>().ToArray());
        }

        [Test]
        public static void EachWithKey_ShouldIndexJsonObjectValues()
        {
            IDictionary dict = JsonObject.FromString("""{"left":42,"right":17}""");

            KeyValuePair<int, int>[] result = dict
                .Values
                .Each<int, int>()
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.Select(pair => pair.Key), Is.EqualTo(new[] { 0, 1 }));
                    Assert.That(result.Select(pair => pair.Value), Is.EquivalentTo(new[] { 42, 17 }));
                }
            );
        }

        [Test]
        public static void EachWithKey_ShouldPreserveMatchingPairsInOrder()
        {
            KeyValuePair<string, int>[] pairs =
            [
                new KeyValuePair<string, int>("b", 2),
                new KeyValuePair<string, int>("a", 1)
            ];

            Assert.That(pairs.Each<string, int>(), Is.EqualTo(pairs));
        }

        [Test]
        public static void EachWithKey_ShouldAddIndexesToTypedSequence()
        {
            IEnumerable source = new[] { "first", "second" };

            KeyValuePair<int, string>[] result = source.Each<int, string>().ToArray();

            Assert.That(result, Is.EqualTo(new[]
            {
                new KeyValuePair<int, string>(0, "first"),
                new KeyValuePair<int, string>(1, "second")
            }));
        }

        [Test]
        public static void EachWithKey_ShouldAddIndexesToUntypedSequence()
        {
            IEnumerable source = new ArrayList { "first", "second" };

            KeyValuePair<int, string>[] result = source.Each<int, string>().ToArray();

            Assert.That(result, Is.EqualTo(new[]
            {
                new KeyValuePair<int, string>(0, "first"),
                new KeyValuePair<int, string>(1, "second")
            }));
        }

        [Test]
        public static void EachWithKey_ShouldExplainUnsupportedSequenceKeyType()
        {
            IEnumerable source = new[] { "value" };

            NotSupportedException exception = Assert.Throws<NotSupportedException>(
                () => source.Each<string, string>().ToArray())!;

            Assert.That(exception.Message, Is.EqualTo(Resources.IEnumerableExtensions_UnsupportedKeyType));
        }

        [Test]
        public static void Each_ShouldEnumerateDictionaryValues()
        {
            IEnumerable source = new Hashtable { ["key"] = "value" };

            string[] result = source.Each<string>().ToArray();

            Assert.That(result, Is.EqualTo(new[] { "value" }));
        }

        [Test]
        public static void Each_ShouldEnumerateSequenceValues()
        {
            IEnumerable source = new[] { "first", "second" };

            string[] result = source.Each<string>().ToArray();

            Assert.That(result, Is.EqualTo(new[] { "first", "second" }));
        }
    }
}
