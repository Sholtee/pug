/********************************************************************************
* AssemblyReferenceProviderTests.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using TestUtilities;

    [TestFixture]
    internal static class AssemblyReferenceProviderTests
    {
        [Test]
        public static void FrameworkReferences_ShouldContainExistingAssemblies()
        {
            AssemblyReferenceProvider provider = new();
            if (provider.FrameworkReferences is null)
                Assert.Ignore("Framework reference assemblies are not installed.");

            Assert.That(provider.FrameworkReferences, Is.Not.Empty);
            Assert.That(provider.FrameworkReferences!.Values, Has.All.Matches<AssemblyReferenceEntry>(entry => File.Exists(entry.Reference.FilePath)));
        }

        [Test]
        public static void RuntimeReferences_ShouldContainManagedAssembliesKeyedBySimpleName()
        {
            AssemblyReferenceProvider provider = new();

            Assert.That(provider.RuntimeReferences, Is.Not.Empty);

            foreach (KeyValuePair<string, AssemblyReferenceEntry> reference in provider.RuntimeReferences)
            {
                Assert.Multiple(() =>
                {
                    Assert.That(reference.Key, Is.EqualTo(reference.Value.Name.Name));
                    Assert.That(File.Exists(reference.Value.Reference.FilePath), Is.True);
                    Assert.That(provider.RuntimeReferences[reference.Key.ToUpperInvariant()], Is.SameAs(reference.Value));
                });
            }
        }

        [Test]
        public static void GetOrAddReferenceEntry_ShouldReuseEntryForTheSameAssembly()
        {
            AssemblyReferenceProvider provider = new();
            Assembly assembly = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyReferenceEntry first = provider.GetOrAddReferenceEntry(assembly);

            Assert.Multiple(() =>
            {
                Assert.That(provider.GetOrAddReferenceEntry(assembly), Is.SameAs(first));
                Assert.That(first.Name.FullName, Is.EqualTo(assembly.FullName));
                Assert.That(first.Reference.FilePath, Is.EqualTo(assembly.Location));
            });
        }

        [Test]
        public static void GetOrAddReferenceEntry_ShouldKeepEntriesScopedToProvider()
        {
            Assembly assembly = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyReferenceProvider first = new(), second = new();

            Assert.That(first.GetOrAddReferenceEntry(assembly), Is.Not.SameAs(second.GetOrAddReferenceEntry(assembly)));
        }

        [Test]
        public static void GetOrAddReferenceEntry_ShouldPreserveSuppliedAssemblyLocation()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll");
            TestAssembly assembly = new(path);
            AssemblyReferenceProvider provider = new();

            try
            {
                File.Copy(typeof(AssemblyReferenceProviderTests).Assembly.Location, path);
                AssemblyReferenceEntry entry = provider.GetOrAddReferenceEntry(assembly);

                Assert.That(entry.Reference.FilePath, Is.EqualTo(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static void GetOrAddReferenceEntry_SamePathShouldReuseEntryAcrossAssemblyInstances()
        {
            Assembly original = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyReferenceProvider provider = new();
            AssemblyReferenceEntry
                first = provider.GetOrAddReferenceEntry(original),
                second = provider.GetOrAddReferenceEntry(new TestAssembly(original.Location));

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.SameAs(first));
                Assert.That(second.Reference, Is.SameAs(first.Reference));
            });
        }

        [Test]
        public static void GetOrAddReferenceEntry_SameIdentityAtDifferentPathsShouldKeepSeparateEntries()
        {
            Assembly original = typeof(AssemblyReferenceProviderTests).Assembly;
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll");
            AssemblyReferenceProvider provider = new();

            try
            {
                File.Copy(original.Location, path);

                AssemblyReferenceEntry
                    first = provider.GetOrAddReferenceEntry(original),
                    second = provider.GetOrAddReferenceEntry(new TestAssembly(path));

                Assert.Multiple(() =>
                {
                    Assert.That(second.Name.FullName, Is.EqualTo(first.Name.FullName));
                    Assert.That(second, Is.Not.SameAs(first));
                });
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public static void GetOrLoadAssembly_ShouldReturnAlreadyLoadedAssembly()
        {
            AssemblyReferenceProvider provider = new();
            Assembly assembly = typeof(AssemblyReferenceProviderTests).Assembly;

            Assert.That(provider.GetOrLoadAssembly(assembly.GetName()), Is.SameAs(assembly));
        }

        [Test]
        public static void GetOrLoadAssembly_ShouldReuseAssemblyForCaseInsensitiveIdentity()
        {
            AssemblyReferenceProvider provider = new();
            AssemblyName name = typeof(AssemblyReferenceProviderTests).Assembly.GetName();
            Assembly first = provider.GetOrLoadAssembly(name);

            Assert.That(provider.GetOrLoadAssembly(new AssemblyName(name.FullName.ToUpperInvariant())), Is.SameAs(first));
        }

        [TestCase(".NET")]
        [TestCase(".NET invalid")]
        [TestCase("Unknown 1.0")]
        public static void GetFrameworkReferencePaths_UnsupportedDescriptionShouldReturnNull(string description) =>
            Assert.That(AssemblyReferenceProvider.GetFrameworkReferencePaths(description), Is.Null);

        [Test]
        public static void GetDotNetReferencePackPaths_NoMatchingPackShouldReturnNull() =>
            Assert.That(AssemblyReferenceProvider.GetDotNetReferencePackPaths("net", new Version(99, 99)), Is.Null);

        [Test]
        public static void GetNetFrameworkReferencePaths_MissingVersionShouldReturnNull() =>
            Assert.That(AssemblyReferenceProvider.GetNetFrameworkReferencePaths(new Version(99, 99)), Is.Null);
    }
}
