/********************************************************************************
* AssemblyReferenceProviderTests.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
#if NETCOREAPP
using System.Runtime.Loader;
#endif

using Moq;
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

            Assert.That(AssemblyReferenceProvider.TryGetFrameworkReferencePaths(RuntimeInformation.FrameworkDescription, out IEnumerable<string>? paths), Is.True);
            Assert.That(paths, Is.Not.Null);
            Assert.That(paths, Is.Not.Empty);
            Assert.That(paths, Has.All.Matches<string>(File.Exists));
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

            Assert.That(provider.GetOrLoadAssembly(assembly, assembly.GetName()), Is.SameAs(assembly));
        }

        [Test]
        public static void GetOrLoadAssembly_ShouldReuseAssemblyForCaseInsensitiveIdentity()
        {
            Assembly context = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyName name = context.GetName();
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader.Setup(value => value.Resolve(context, name)).Returns(context);
            AssemblyReferenceProvider provider = new(loader.Object);
            Assembly first = provider.GetOrLoadAssembly(context, name);

            Assert.That(provider.GetOrLoadAssembly(context, new AssemblyName(name.FullName.ToUpperInvariant())), Is.SameAs(first));
            loader.Verify(value => value.Resolve(context, name), Times.Once);
        }

        [Test]
        public static void GetOrLoadAssembly_ShouldUseConfiguredLoaderEvenWhenIdentityIsAlreadyLoaded()
        {
            Assembly context = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyName name = context.GetName();
            TestAssembly resolved = new(context.Location);
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader.Setup(value => value.Resolve(context, name)).Returns(resolved);
            AssemblyReferenceProvider provider = new(loader.Object);

            Assert.That(provider.GetOrLoadAssembly(context, name), Is.SameAs(resolved));
        }

        [Test]
        public static void GetOrLoadAssembly_ShouldKeepSameIdentitySeparateForDifferentContextAssemblies()
        {
            string path = typeof(AssemblyReferenceProviderTests).Assembly.Location;
            TestAssembly firstContext = new(path), secondContext = new(path), firstDependency = new(path), secondDependency = new(path);
            AssemblyName name = firstDependency.GetName();
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader.Setup(value => value.Resolve(firstContext, name)).Returns(firstDependency);
            loader.Setup(value => value.Resolve(secondContext, name)).Returns(secondDependency);
            AssemblyReferenceProvider provider = new(loader.Object);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(provider.GetOrLoadAssembly(firstContext, name), Is.SameAs(firstDependency));
                    Assert.That(provider.GetOrLoadAssembly(secondContext, name), Is.SameAs(secondDependency));
                    Assert.That(provider.GetOrLoadAssembly(firstContext, name), Is.SameAs(firstDependency));
                }
            );
            loader.Verify(value => value.Resolve(firstContext, name), Times.Once);
            loader.Verify(value => value.Resolve(secondContext, name), Times.Once);
        }

        [Test]
        public static void GetOrLoadAssembly_FailedResolutionCanBeRetried()
        {
            Assembly context = typeof(AssemblyReferenceProviderTests).Assembly;
            AssemblyName name = context.GetName();
            Mock<IAssemblyLoader> loader = new(MockBehavior.Strict);
            loader
                .SetupSequence(value => value.Resolve(context, name))
                .Throws<FileNotFoundException>()
                .Returns(context);
            AssemblyReferenceProvider provider = new(loader.Object);

            Assert.Throws<FileNotFoundException>(() => provider.GetOrLoadAssembly(context, name));
            Assert.That(provider.GetOrLoadAssembly(context, name), Is.SameAs(context));
        }

#if NETCOREAPP
        [Test]
        public static void GetOrLoadAssembly_ShouldResolveSameIdentityInEachIsolatedLoadContext()
        {
            AssemblyLoadContext
                first = new(null, isCollectible: true),
                second = new(null, isCollectible: true);

            AssemblyReferenceProvider provider = new(new AssemblyLoadContextLoader());

            try
            {
                Assembly
                    firstContext = first.LoadFromAssemblyPath(typeof(AssemblyReferenceProviderTests).Assembly.Location),
                    secondContext = second.LoadFromAssemblyPath(typeof(AssemblyReferenceProviderTests).Assembly.Location),
                    firstDependency = first.LoadFromAssemblyPath(typeof(Mock).Assembly.Location),
                    secondDependency = second.LoadFromAssemblyPath(typeof(Mock).Assembly.Location);
                AssemblyName name = firstDependency.GetName();

                Assert.Multiple
                (
                    () =>
                    {
                        Assert.That(provider.GetOrLoadAssembly(firstContext, name), Is.SameAs(firstDependency));
                        Assert.That(provider.GetOrLoadAssembly(secondContext, name), Is.SameAs(secondDependency));
                    }
                );
            }
            finally
            {
                first.Unload();
                second.Unload();
            }
        }
#endif

        [TestCase(".NET")]
        [TestCase(".NET invalid")]
        [TestCase("Unknown 1.0")]
        [TestCase(".NET 99.99")]
        [TestCase(".NET Core 99.99")]
        [TestCase(".NET Framework 99.99")]
        public static void TryGetFrameworkReferencePaths_ShouldReturnFalseWhenReferencesAreUnavailable(string description)
        {
            Assert.That(AssemblyReferenceProvider.TryGetFrameworkReferencePaths(description, out IEnumerable<string>? paths), Is.False);
            Assert.That(paths, Is.Null);
        }

        [Test]
        public static void TryGetDotNetReferencePackPaths_ShouldReturnFalseWhenNoPackMatches()
        {
            Assert.That(AssemblyReferenceProvider.TryGetDotNetReferencePackPaths("net", new Version(99, 99), out IEnumerable<string>? paths), Is.False);
            Assert.That(paths, Is.Null);
        }

        [Test]
        public static void TryGetNetFrameworkReferencePaths_ShouldReturnFalseWhenVersionIsMissing()
        {
            Assert.That(AssemblyReferenceProvider.TryGetNetFrameworkReferencePaths(new Version(99, 99), out IEnumerable<string>? paths), Is.False);
            Assert.That(paths, Is.Null);
        }

        // Reference assemblies are optional machine prerequisites. A directory alone may be
        // left by an SDK without the actual assemblies, so require its core assembly before testing.
        [Test]
        public static void TryGetNetFrameworkReferencePaths_ShouldReturnInstalledAssemblies()
        {
            string referenceDirectory = Path.Combine
            (
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Reference Assemblies",
                "Microsoft",
                "Framework",
                ".NETFramework",
                "v4.8"
            );
            string coreAssembly = Path.Combine(referenceDirectory, "mscorlib.dll");
            if (!File.Exists(coreAssembly))
                Assert.Ignore("Framework reference assemblies are not installed.");

            Assert.That(AssemblyReferenceProvider.TryGetNetFrameworkReferencePaths(new Version(4, 8), out IEnumerable<string>? paths), Is.True);
            Assert.That(paths, Is.Not.Null);
            Assert.That(paths, Does.Contain(coreAssembly));
            Assert.That(paths, Has.All.Matches<string>(File.Exists));

            string facade = Path.Combine(referenceDirectory, "Facades", "netstandard.dll");
            if (File.Exists(facade))
                Assert.That(paths, Does.Contain(facade));
        }
    }
}
