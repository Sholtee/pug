/********************************************************************************
* GeneratedNameAllocatorTests.cs                                                *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    [TestFixture]
    internal sealed class GeneratedNameAllocatorTests
    {
        [Test]
        public void Allocate_RepeatedPrefixShouldIncrementSuffix()
        {
            GeneratedNameAllocator allocator = new();
            string
                first = allocator.Allocate("entry"),
                second = allocator.Allocate("entry");

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo("__entry_0"));
                Assert.That(second, Is.EqualTo("__entry_1"));
            });
        }

        [Test]
        public void Allocate_DifferentPrefixShouldStartAtZero()
        {
            GeneratedNameAllocator allocator = new();
            string
                entry = allocator.Allocate("entry"),
                hasValues = allocator.Allocate("hasValues");

            Assert.Multiple(() =>
            {
                Assert.That(entry, Is.EqualTo("__entry_0"));
                Assert.That(hasValues, Is.EqualTo("__hasValues_0"));
            });
        }
    }
}
