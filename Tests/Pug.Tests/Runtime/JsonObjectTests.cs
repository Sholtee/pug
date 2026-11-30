/********************************************************************************
* JsonObjectTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

using Microsoft.CSharp.RuntimeBinder;
using Moq;
using NUnit.Framework;

namespace Pug.Runtime.Tests
{
    [TestFixture]
    internal static partial class JsonObjectTests
    {
        [Test]
        public static void FromString_ShouldAcceptMaximumDefaultDepth()
        {
            string json = string.Concat(Enumerable.Repeat("{\"value\":", 63)) + "{}" + new string('}', 63);

            Assert.DoesNotThrow(() => JsonObject.FromString(json));
        }

        [Test]
        public static void FromString_ShouldRejectExcessiveDepth()
        {
            string json = string.Concat(Enumerable.Repeat("{\"value\":", 64)) + "{}" + new string('}', 64);

            Assert.Catch<JsonException>(() => JsonObject.FromString(json));
        }

        [TestCase("first-name")]
        [TestCase("first name")]
        [TestCase("first.name")]
        [TestCase("first/name")]
        [TestCase("first_name")]
        public static void FromString_ShouldNormalizeInvalidIdentifierCharacters(string name)
        {
            dynamic model = JsonObject.FromString("{\"" + name + "\":42}");

            Assert.That((long) model.first_name, Is.EqualTo(42));
        }

        [Test]
        public static void FromString_ShouldSupportIdentifierBoundaries()
        {
            dynamic model = JsonObject.FromString("{\"\":1,\"123\":2,\"class\":3,\"éclair\":4,\"名\":5,\"😀\":6}");

            Assert.Multiple(() =>
            {
                Assert.That((long) model._, Is.EqualTo(1));
                Assert.That((long) model._123, Is.EqualTo(2));
                Assert.That((long) model.@class, Is.EqualTo(3));
                Assert.That((long) model.éclair, Is.EqualTo(4));
                Assert.That((long) model.名, Is.EqualTo(5));
                Assert.That((long) model.__, Is.EqualTo(6));
            });
        }

        [Test]
        public static void FromString_ShouldNormalizeObjectsInsideNestedArrays()
        {
            JsonModelOptions options = new() { IgnoreCase = true };
            dynamic model = JsonObject.FromString("{\"GROUPS\":[[{\"Customer-Name\":{\"FIRST-name\":\"Ada\"}}]]}", options);

            Assert.That((string) model.groups[0][0].customer_name.first_NAME, Is.EqualTo("Ada"));
        }

        [Test]
        public static void FromString_ShouldCanonicalizeIgnoredIdentifierCharacters()
        {
            dynamic model = JsonObject.FromString("{\"a\\u200Cb\":42}");

            Assert.That((long) model.ab, Is.EqualTo(42));
        }

        [TestCase("{\"name\":1,\"name\":2}")]
        [TestCase("{\"first-name\":1,\"first_name\":2}")]
        [TestCase("{\"\":1,\"_\":2}")]
        [TestCase("{\"123\":1,\"_123\":2}")]
        [TestCase("{\"a\\u200Cb\":1,\"ab\":2}")]
        [TestCase("{\"child\":{\"name\":1,\"name\":2}}")]
        [TestCase("{\"items\":[[{\"first-name\":1,\"first_name\":2}]]}")]
        public static void FromString_ShouldRejectCollidingNamesAtEveryLevel(string json) =>
            Assert.Throws<ArgumentException>(() => JsonObject.FromString(json));

        [Test]
        public static void FromString_ShouldNormalizeOnlySourcePropertyNamesDuringConstruction()
        {
            Mock<Func<string, string>> normalizer = new(MockBehavior.Strict);
            normalizer
                .Setup(map => map("rows-in"))
                .Returns("Rows");
            normalizer
                .Setup(map => map("item-in"))
                .Returns("item-out!");

            JsonModelOptions options = new() { NameNormalizer = normalizer.Object };
            dynamic model = JsonObject.FromString("""{"rows-in":[{"item-in":"item-in"}]}""", options);

            normalizer.Verify
            (
                map => map("rows-in"),
                Times.Once
            );
            normalizer.Verify
            (
                map => map("item-in"),
                Times.Once
            );

            IDictionary row = model.Rows[0];
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(row.Keys, Is.EquivalentTo(new[] { "item-out!" }));
                    Assert.That((string) (dynamic) row["item-out!"]!, Is.EqualTo("item-in"));
                }
            );
            normalizer.VerifyNoOtherCalls();
        }

        [TestCase(true, """{"xRows":[{"xID":1,"yid":2}]}""")]
        [TestCase(false, """{"xRows":[{"xID":1,"yID":2}]}""")]
        [SetCulture("tr-TR")]
        public static void FromString_ShouldRejectCollisionsBetweenCustomNames(bool ignoreCase, string json)
        {
            JsonModelOptions options = new() { IgnoreCase = ignoreCase, NameNormalizer = static name => name.Substring(1) };

            Assert.Throws<ArgumentException>
            (
                () => JsonObject.FromString(json, options)
            );
        }

        [TestCase("0", 0L)]
        [TestCase("-0", 0L)]
        [TestCase("42", 42L)]
        [TestCase("-42", -42L)]
        [TestCase("9007199254740993", 9007199254740993L)]
        [TestCase("9223372036854775807", long.MaxValue)]
        [TestCase("-9223372036854775808", long.MinValue)]
        public static void FromString_ShouldRepresentIntegerLiteralsWithinInt64RangeAsLong(string number, long expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + number + "}");

            Assert.That((Type) model.value.GetType(), Is.EqualTo(typeof(long)));
            Assert.That((long) model.value, Is.EqualTo(expected));
        }

        [TestCase("0.0", 0.0)]
        [TestCase("0e99999", 0.0)]
        [TestCase("-0.0E+99999", 0.0)]
        [TestCase("42.000", 42.0)]
        [TestCase("4.2e1", 42.0)]
        [TestCase("420e-1", 42.0)]
        [TestCase("4200000000000000000000e-20", 42.0)]
        [TestCase("4.20E+1", 42.0)]
        [TestCase("0.5", 0.5)]
        [TestCase("-1.25e-2", -0.0125)]
        [TestCase("0.9999999999999999999999999", 1.0)]
        [TestCase("1.000000000000000000001", 1.0)]
#if !NETCOREAPP3_1
        // The .NET Core 3.1 JSON parser rounds this midpoint up to 9007199254740994.
        [TestCase("9007199254740993.0", 9007199254740992.0)]
#endif
        [TestCase("1e-99999", 0.0)]
        [TestCase("-2e-324", 0.0)]
        [TestCase("5e-324", double.Epsilon)]
        [TestCase("-5e-324", -double.Epsilon)]
        [TestCase("9223372036854775807.000", 9223372036854775808.0)]
        [TestCase("92233720368547758070e-1", 9223372036854775808.0)]
        [TestCase("-9.223372036854775808e18", -9223372036854775808.0)]
        [TestCase("9223372036854775807.1", 9223372036854775808.0)]
        [TestCase("9223372036854775808", 9223372036854775808.0)]
        [TestCase("-9223372036854775809", -9223372036854775808.0)]
        [TestCase("9223372036854775808.0", 9223372036854775808.0)]
        [TestCase("9.223372036854775808e18", 9223372036854775808.0)]
        [TestCase("1.7976931348623157e308", double.MaxValue)]
        [TestCase("-1.7976931348623157e308", double.MinValue)]
        public static void FromString_ShouldRepresentOtherNumbersAsFiniteDouble(string number, double expected)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + number + "}");

            Assert.That((Type) model.value.GetType(), Is.EqualTo(typeof(double)));
            Assert.That((double) model.value, Is.EqualTo(expected));
        }

#if !NETFRAMEWORK
        // The .NET Framework JSON number parser discards the sign when a double is zero.
        [TestCase("-0.0")]
        [TestCase("-1e-99999")]
        public static void FromString_ShouldPreserveNegativeFloatingPointZero(string number)
        {
            dynamic model = JsonObject.FromString("{\"value\":" + number + "}");
            double value = model.value;

            Assert.That((Type) model.value.GetType(), Is.EqualTo(typeof(double)));
            Assert.That(BitConverter.DoubleToInt64Bits(value), Is.EqualTo(long.MinValue));
        }
#endif

        [TestCase("42", 42L)]
        [TestCase("42.0", 42.0)]
        [TestCase("9223372036854775808", 9223372036854775808.0)]
        public static void FromString_ShouldMaterializeNumbersInsideNestedArrays(string number, object expected)
        {
            dynamic model = JsonObject.FromString("{\"items\":[[" + number + "]]}");
            dynamic value = model.items[0][0];

            Assert.That((Type) value.GetType(), Is.EqualTo(expected.GetType()));
            Assert.That((bool) value.Equals(expected), Is.True);
        }

        [TestCase("1.7976931348623159e308")]
        [TestCase("-1.7976931348623159e308")]
        [TestCase("1e99999")]
        [TestCase("1e999999999999999999999")]
        [TestCase("-1e99999")]
        public static void FromString_ShouldRejectExponentOverflow(string number) =>
            Assert.Throws<OverflowException>(() => JsonObject.FromString("{\"value\":" + number + "}"));

        [TestCase("")]
        [TestCase(".1")]
        public static void FromString_ShouldRejectLiteralOverflow(string suffix)
        {
            string number = "1" + new string('0', 309) + suffix;

            Assert.Throws<OverflowException>(() => JsonObject.FromString("{\"value\":" + number + "}"));
        }

        [Test]
        public static void FromString_ShouldDistinguishMissingMemberFromExplicitNull()
        {
            dynamic model = JsonObject.FromString("{\"nothing\":null}");

            Assert.That((object?) model.nothing, Is.Null);
            Assert.Throws<RuntimeBinderException>(() => _ = model.Nothing);
        }

        [Test]
        public static void FromString_ShouldRejectObjectIndexing()
        {
            dynamic model = JsonObject.FromString("{\"name\":\"Ada\"}");

            Assert.Throws<RuntimeBinderException>(() => _ = model["name"]);
        }

        [Test]
        public static void FromString_ShouldRejectDynamicMutationAtEveryObjectLevel()
        {
            dynamic model = JsonObject.FromString("{\"name\":\"Ada\",\"items\":[{\"name\":\"Grace\"}]}");

            Assert.Throws<RuntimeBinderException>(() => model.name = "changed");
            Assert.Throws<RuntimeBinderException>(() => model.items[0].name = "changed");
            Assert.Throws<RuntimeBinderException>(() => model.newMember = true);
            Assert.Multiple(() =>
            {
                Assert.That((string) model.name, Is.EqualTo("Ada"));
                Assert.That((string) model.items[0].name, Is.EqualTo("Grace"));
            });
        }

        [Test]
        public static void FromString_ShouldPreserveArrayShape()
        {
            dynamic model = JsonObject.FromString("{\"items\":[1,\"two\",false,null,[]]}");
            IReadOnlyList<object?> items = model.items;

            Assert.Multiple(() =>
            {
                Assert.That((int) model.items.Length, Is.EqualTo(5));
                Assert.That(items.Count, Is.EqualTo(5));
                Assert.That(items.Take(4).Select(static value => value?.ToString()), Is.EqualTo(new string?[] { "1", "two", "False", null }));
                Assert.That((int) model.items[4].Length, Is.Zero);
                Assert.That((IEnumerable) items[4]!, Is.Empty);
            });
        }

        [Test]
        public static void FromString_ShouldSupportTypedForeachOverDynamicArray()
        {
            dynamic model = JsonObject.FromString("{\"items\":[3,1,2]}");
            List<int> values = [];

            foreach (int value in model.items)
                values.Add(value);

            Assert.That(values, Is.EqualTo(new[] { 3, 1, 2 }));
        }

        [Test]
        public static void Dictionary_ShouldExposeNormalizedMembers()
        {
            IDictionary members = JsonObject.FromString("""{"first-name":"Ada","count":42,"missing":null}""");

            Assert.Multiple(() =>
            {
                Assert.That(members.Keys, Is.EquivalentTo(new[] { "first_name", "count", "missing" }));
                Assert.That((string) (dynamic) members["first_name"]!, Is.EqualTo("Ada"));
                Assert.That((int) (dynamic) members["count"]!, Is.EqualTo(42));
                Assert.That(members["missing"], Is.Null);
            });
        }

        [Test]
        public static void Dictionary_ShouldPreserveNestedValues()
        {
            IDictionary members = JsonObject.FromString("""{"child":{"name":"Ada"},"items":[1]}""");
            dynamic data = members;

            Assert.Multiple(() =>
            {
                Assert.That((object) members["child"]!, Is.SameAs((object) data.child));
                Assert.That((object) members["items"]!, Is.SameAs((object) data.items));
            });
        }

        [Test]
        public static void GetEnumerator_ShouldSupportEmptyObjects()
        {
            IDictionary model = JsonObject.FromString("{}");

            Assert.That(model.GetEnumerator().MoveNext(), Is.False);
        }

        [Test]
        public static void GetEnumerator_ShouldExposeDictionaryEntriesThroughNonGenericEnumeration()
        {
            IEnumerable model = JsonObject.FromString("""{"first-name":"Ada"}""");
            DictionaryEntry member = model
                .Cast<DictionaryEntry>()
                .Single();

            Assert.That(member.Key, Is.EqualTo("first_name"));
            Assert.That((string) (dynamic) member.Value!, Is.EqualTo("Ada"));
        }

        [Test]
        public static void Dictionary_ShouldRejectMutation()
        {
            IDictionary members = JsonObject.FromString("""{"existing":null}""");

            Assert.Multiple(() =>
            {
                Assert.That(members.IsReadOnly, Is.True);
                Assert.That(members.IsFixedSize, Is.True);
                Assert.Throws<NotSupportedException>(() => members["existing"] = 1);
                Assert.Throws<NotSupportedException>(() => members.Add("added", 1));
                Assert.Throws<NotSupportedException>(() => members.Remove("existing"));
                Assert.Throws<NotSupportedException>(members.Clear);
                Assert.That(members.Count, Is.EqualTo(1));
                Assert.That(members.Contains("existing"), Is.True);
                Assert.That(members["existing"], Is.Null);
            });
        }

        [Test]
        public static void CopyTo_ShouldCopyEntriesAtTheRequestedOffset()
        {
            IDictionary members = JsonObject.FromString("""{"first-name":null}""");
            DictionaryEntry[] entries = new DictionaryEntry[2];

            members.CopyTo(entries, 1);

            Assert.That(entries[0], Is.EqualTo(default(DictionaryEntry)));
            Assert.That(entries[1], Is.EqualTo(new DictionaryEntry("first_name", null)));
        }

        [Test]
        public static void Dictionary_ShouldExposeAStableSyncRoot()
        {
            ICollection members = JsonObject.FromString("{}");

            Assert.That(members.IsSynchronized, Is.False);
            Assert.That(members.SyncRoot, Is.Not.Null);
            Assert.That(members.SyncRoot, Is.SameAs(members.SyncRoot));
        }

        [Test]
        public static void FromString_ShouldRejectGenericArrayMutation()
        {
            dynamic model = JsonObject.FromString("{\"items\":[1]}");
            IList<object?> items = model.items;

            Assert.That(items.IsReadOnly, Is.True);
            Assert.Throws<NotSupportedException>(() => items[0] = 2L);
            Assert.Throws<NotSupportedException>(() => items.Add(2L));
            Assert.Throws<NotSupportedException>(() => items.Remove(1L));
            Assert.Throws<NotSupportedException>(() => items.Clear());
            Assert.That(items.Count, Is.EqualTo(1));
            Assert.That((long) model.items[0], Is.EqualTo(1));
        }

        [Test]
        public static void FromString_ShouldRejectNonGenericArrayMutation()
        {
            dynamic model = JsonObject.FromString("{\"items\":[1]}");
            IList items = model.items;

            Assert.Multiple(() =>
            {
                Assert.That(items.IsReadOnly, Is.True);
                Assert.That(items.IsFixedSize, Is.True);
            });
            Assert.Throws<NotSupportedException>(() => items[0] = 2L);
            Assert.Throws<NotSupportedException>(() => items.Add(2L));
            Assert.Throws<NotSupportedException>(() => items.RemoveAt(0));
            Assert.That(items.Count, Is.EqualTo(1));
            Assert.That((long) model.items[0], Is.EqualTo(1));
        }

        [Test]
        public static void FromString_ShouldRejectNestedArrayMutation()
        {
            dynamic model = JsonObject.FromString("{\"items\":[[1]]}");
            IList<object?> nested = model.items[0];

            Assert.Throws<NotSupportedException>(() => nested[0] = 2L);
            Assert.Throws<NotSupportedException>(() => nested.Insert(0, 2L));
            Assert.Throws<NotSupportedException>(() => nested.RemoveAt(0));
            Assert.That((long) model.items[0][0], Is.EqualTo(1));
        }
    }
}
