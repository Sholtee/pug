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
            GeneratedNameAllocator allocator = new(CodeGenerationOptions.Default);
            string
                first = allocator.Allocate("entry"),
                second = allocator.Allocate("entry");

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo("__pug_entry_0"));
                Assert.That(second, Is.EqualTo("__pug_entry_1"));
            });
        }

        [Test]
        public void Allocate_DifferentPrefixShouldStartAtZero()
        {
            GeneratedNameAllocator allocator = new(CodeGenerationOptions.Default);
            string
                entry = allocator.Allocate("entry"),
                hasValues = allocator.Allocate("hasValues");

            Assert.Multiple(() =>
            {
                Assert.That(entry, Is.EqualTo("__pug_entry_0"));
                Assert.That(hasValues, Is.EqualTo("__pug_hasValues_0"));
            });
        }

        [Test]
        public void Allocate_CustomInternalVariableNamePrefixShouldBeApplied()
        {
            GeneratedNameAllocator allocator = new
            (
                new CodeGenerationOptions
                {
                    InternalVariableNamePrefix = "_custom_"
                }
            );

            Assert.That(allocator.Allocate("entry"), Is.EqualTo("_custom_entry_0"));
        }
    }
}
