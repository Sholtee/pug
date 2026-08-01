/********************************************************************************
* IEnumerableExtensionsTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class IEnumerableExtensionsTests
    {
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

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0], Is.EqualTo("value"));
        }

        [Test]
        public static void Each_ShouldEnumerateSequenceValues()
        {
            IEnumerable source = new[] { "first", "second" };

            string[] result = source.Each<string>().ToArray();

            Assert.That(result, Has.Length.EqualTo(2));
            Assert.That(result[0], Is.EqualTo("first"));
            Assert.That(result[1], Is.EqualTo("second"));
        }
    }
}
