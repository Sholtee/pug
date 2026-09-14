/********************************************************************************
* AssemblyReferenceListTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class AssemblyReferenceListTests
    {
        private AssemblyReferenceList References { get; set; } = null!;

        [SetUp]
        public void SetUp() => References = new AssemblyReferenceList();

        [Test]
        public void CreateFrameworkProvided_ShouldReturnIndependentLists() =>
            Assert.That(AssemblyReferenceList.CreateFrameworkProvided(), Is.Not.SameAs(AssemblyReferenceList.CreateFrameworkProvided()));

        [Test]
        public void GetOrAdd_ShouldNotAddRuntimeAssemblies()
        {
            MetadataReference reference = References.GetOrAdd(typeof(object).Assembly, out bool added);

            Assert.Multiple(() =>
            {
                Assert.That(reference.Properties.Aliases, Is.Empty);
                Assert.That(added, Is.False);
                Assert.That(References, Is.Empty);
            });
        }

        [Test]
        public void GetOrAdd_ShouldUseAssemblyVersionCompatibleWithRequestedAssembly()
        {
            Assembly assembly = typeof(ImmutableArray<>).Assembly;
            AssemblyReferenceList references = AssemblyReferenceList.CreateFrameworkProvided();

            MetadataReference reference = references.GetOrAdd(assembly, out _);

            Assert.Multiple(() =>
            {
                Assert.That(AssemblyName.GetAssemblyName(reference.Display!).Version, Is.GreaterThanOrEqualTo(assembly.GetName().Version!));
                Assert.That(references, Does.Contain(reference));
            });
        }

        [Test]
        public void GetOrAdd_ShouldAddAnAssemblyOnce()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;

            MetadataReference
                first = References.GetOrAdd(assembly, out bool firstAdded),
                second = References.GetOrAdd(assembly, out bool secondAdded);

            Assert.Multiple(() =>
            {
                Assert.That(References, Has.Count.EqualTo(1));
                Assert.That(firstAdded, Is.True);
                Assert.That(secondAdded, Is.False);
                Assert.That(second, Is.SameAs(first));
                Assert.That(second.Properties.Aliases, Is.Empty);
            });
        }

        [Test]
        public void GetOrAdd_ShouldRejectDynamicAssemblies()
        {
            Assembly assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("DynamicReference"), AssemblyBuilderAccess.Run);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => References.GetOrAdd(assembly, out _))!;

            Assert.That(exception.Message, Is.EqualTo(Resources.AssemblyReferenceList_DynamicAssembly));
        }

        [Test]
        public void NonGenericEnumerator_ShouldEnumerateReferences()
        {
            IEnumerator enumerator = ((IEnumerable) References).GetEnumerator();

            Assert.That(enumerator.MoveNext(), Is.False);
        }
    }
}
