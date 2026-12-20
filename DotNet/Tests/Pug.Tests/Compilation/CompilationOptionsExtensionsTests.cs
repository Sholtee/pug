/********************************************************************************
* CompilationOptionsExtensionsTests.cs                                          *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Reflection;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal static class CompilationOptionsExtensionsTests
    {
        [Test]
        public static void WithReference_ShouldAppendToACopyPreservingDuplicates()
        {
            Assembly
                first = typeof(string).Assembly,
                second = typeof(CompilationOptionsExtensionsTests).Assembly;
            CompilationOptions original = new() { References = [first, second] };

            CompilationOptions copy = original.WithReference(second);

            Assert.Multiple(() =>
            {
                Assert.That(copy, Is.Not.SameAs(original));
                Assert.That(copy.References, Is.EqualTo(new[] { first, second, second }));
                Assert.That(original.References, Is.EqualTo(new[] { first, second }));
            });
        }

        [Test]
        public static void WithReference_ShouldRejectNull()
        {
            Assert.Throws<ArgumentNullException>
            (
                () => CompilationOptions.Default.WithReference(null!)
            );
        }

        [Test]
        public static void WithReferences_ShouldAppendExpandedArgumentsPreservingOrderAndDuplicates()
        {
            Assembly
                first = typeof(string).Assembly,
                second = typeof(CompilationOptionsExtensionsTests).Assembly;
            CompilationOptions original = new() { References = [second] };

            CompilationOptions copy = original.WithReferences(first, second, first);

            Assert.Multiple(() =>
            {
                Assert.That(copy, Is.Not.SameAs(original));
                Assert.That(copy.References, Is.EqualTo(new[] { second, first, second, first }));
                Assert.That(original.References, Is.EqualTo(new[] { second }));
            });
        }

        [Test]
        public static void WithReferences_ShouldSnapshotMutableCollection()
        {
            Assembly
                first = typeof(string).Assembly,
                second = typeof(CompilationOptionsExtensionsTests).Assembly;
            List<Assembly> additions = [second, first];
            CompilationOptions original = new() { References = [first] };

            CompilationOptions copy = original.WithReferences(additions);
            additions.Clear();

            Assert.That(copy.References, Is.EqualTo(new[] { first, second, first }));
        }

        [Test]
        public static void WithReferences_ShouldCopyOptionsWhenNoReferencesAreAdded()
        {
            Assembly reference = typeof(string).Assembly;
            CompilationOptions original = new() { References = [reference] };

            CompilationOptions copy = original.WithReferences();

            Assert.Multiple(() =>
            {
                Assert.That(copy, Is.Not.SameAs(original));
                Assert.That(copy.References, Is.EqualTo(new[] { reference }));
            });
        }

        [Test]
        public static void WithReferences_ShouldRejectNullCollection()
        {
            Assert.Throws<ArgumentNullException>
            (
                () => CompilationOptions.Default.WithReferences((IReadOnlyCollection<Assembly>) null!)
            );
        }
    }
}
