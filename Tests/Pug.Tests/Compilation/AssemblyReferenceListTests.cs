/********************************************************************************
* AssemblyReferenceListTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections;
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
            Assert.That(References.GetOrAdd(typeof(object).Assembly).Properties.Aliases, Is.Empty);

            Assert.That(References, Is.Empty);
        }

        [Test]
        public void GetOrAdd_ShouldAddAnAssemblyOnce()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;
            MetadataReference first = References.GetOrAdd(assembly);
            MetadataReference second = References.GetOrAdd(assembly);

            Assert.Multiple(() =>
            {
                Assert.That(References, Has.Count.EqualTo(1));
                Assert.That(second, Is.SameAs(first));
                Assert.That(second.Properties.Aliases, Is.Empty);
            });
        }

        [Test]
        public void GetOrAdd_ShouldResolvePathToTheSameReference()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;

            MetadataReference
                fromAssembly = References.GetOrAdd(assembly),
                fromPath = References.GetOrAdd(assembly.Location);

            Assert.Multiple(() =>
            {
                Assert.That(fromPath, Is.SameAs(fromAssembly));
                Assert.That(References, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void GetOrAdd_ShouldResolveNameToTheSameReference()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;

            MetadataReference
                fromAssembly = References.GetOrAdd(assembly),
                fromName = References.GetOrAdd(assembly.GetName());

            Assert.Multiple(() =>
            {
                Assert.That(fromName, Is.SameAs(fromAssembly));
                Assert.That(References, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public void GetOrAdd_ShouldRejectDynamicAssemblies()
        {
            Assembly assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("DynamicReference"), AssemblyBuilderAccess.Run);

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => References.GetOrAdd(assembly))!;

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
