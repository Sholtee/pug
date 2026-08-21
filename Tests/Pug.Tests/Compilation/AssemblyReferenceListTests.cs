/********************************************************************************
* AssemblyReferenceListTests.cs                                                 *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using Microsoft.CodeAnalysis;
using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Internals;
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
        public void GetOrAdd_ShouldNotAddOrAliasRuntimeAssemblies()
        {
            Mock<Func<AssemblyName, string?>> getAlias = new(MockBehavior.Strict);
            getAlias.Setup(provider => provider(It.IsAny<AssemblyName>())).Returns("SystemPrivateCoreLib");

            Assert.That
            (
                References.GetOrAdd(typeof(object).Assembly, getAlias.Object.Invoke).Properties.Aliases,
                Is.Empty
            );

            Assert.That(References, Is.Empty);
            getAlias.Verify(provider => provider(It.IsAny<AssemblyName>()), Times.Never);
        }

        [Test]
        public void GetOrAdd_ShouldAddAnAssemblyOnceAndUpdateItsAlias()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;
            Mock<Func<AssemblyName, string?>> getAlias = new(MockBehavior.Strict);
            getAlias.Setup(provider => provider(It.IsAny<AssemblyName>())).Returns("NUnitFramework");

            References.GetOrAdd(assembly);
            References.GetOrAdd(assembly, getAlias.Object.Invoke);
            var reference = References.GetOrAdd(assembly, getAlias.Object.Invoke);

            Assert.Multiple(() =>
            {
                Assert.That(References, Has.Count.EqualTo(1));
                Assert.That(reference.Properties.Aliases.Single(), Is.EqualTo("NUnitFramework"));
            });
            getAlias.Verify(provider => provider(It.IsAny<AssemblyName>()), Times.Exactly(2));
        }

        [Test]
        public void GetOrAdd_ShouldResolvePathsAndNamesToTheSameReference()
        {
            Assembly assembly = typeof(TestAttribute).Assembly;

            MetadataReference fromPath = References.GetOrAdd(assembly.Location);
            MetadataReference fromName = References.GetOrAdd(assembly.GetName());

            Assert.Multiple(() =>
            {
                Assert.That(fromName, Is.SameAs(fromPath));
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
    }
}
