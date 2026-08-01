/********************************************************************************
* IDictionaryExtensionsTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections;

using NUnit.Framework;

namespace Pug.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class IDictionaryExtensionsTests
    {
        [Test]
        public static void TryGetValue_ShouldReturnExistingValue()
        {
            IDictionary dictionary = new Hashtable { ["key"] = "value" };

            bool found = dictionary.TryGetValue("key", out object? value);

            Assert.That(found, Is.True);
            Assert.That(value, Is.EqualTo("value"));
        }

        [Test]
        public static void TryGetValue_ShouldFindExistingNullValue()
        {
            IDictionary dictionary = new Hashtable { ["key"] = null };

            bool found = dictionary.TryGetValue("key", out object? value);

            Assert.That(found, Is.True);
            Assert.That(value, Is.Null);
        }

        [Test]
        public static void TryGetValue_ShouldReturnFalseForMissingKey()
        {
            IDictionary dictionary = new Hashtable();

            bool found = dictionary.TryGetValue("key", out object? value);

            Assert.That(found, Is.False);
            Assert.That(value, Is.Null);
        }
    }
}
