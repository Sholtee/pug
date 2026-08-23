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
        public void Allocate_ShouldUseIndependentMonotonicSuffixes()
        {
            GeneratedNameAllocator allocator = new();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(allocator.Allocate("entry"), Is.EqualTo("entry_0"));
                    Assert.That(allocator.Allocate("hasValues"), Is.EqualTo("hasValues_0"));
                    Assert.That(allocator.Allocate("entry"), Is.EqualTo("entry_1"));
                    Assert.That(allocator.Allocate("hasValues"), Is.EqualTo("hasValues_1"));
                }
            );
        }
    }
}
