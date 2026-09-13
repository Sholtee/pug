/********************************************************************************
* DependencyCollectorTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    [TestFixture]
    internal sealed class DependencyCollectorTests
    {
        [Test]
        public void AddType_ShouldNormalizeElementTypes()
        {
            AssemblyReferenceList references = new();
            DependencyCollector dependencyCollector = new(references);

            MetadataReference
                first = dependencyCollector.AddType(typeof(DependencyCollectorTests[])),
                second = dependencyCollector.AddType(typeof(DependencyCollectorTests).MakeByRefType());

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.SameAs(first));
                Assert.That(dependencyCollector.Types, Is.EqualTo(new[] { typeof(DependencyCollectorTests) }));
                Assert.That(Path.GetFileNameWithoutExtension(first.Display), Is.EqualTo("Pug.Tests"));
                Assert.That(first.Properties.Aliases, Is.Empty);
            });
        }

        [Test]
        public void AddType_ShouldCollectDependenciesOnce()
        {
            AssemblyReferenceList references = new();
            DependencyCollector dependencyCollector = new(references);

            dependencyCollector.AddType(typeof(DependencyCollectorTests));
            int referenceCount = references.Count;
            dependencyCollector.AddType(typeof(DependencyCollectorTests));

            Assert.Multiple(() =>
            {
                Assert.That(references, Has.Count.EqualTo(referenceCount));
                Assert.That(references.Select(static reference => Path.GetFileNameWithoutExtension(reference.Display)), Does.Contain("Pug"));
            });
        }

        [Test]
        public void CreateDefault_ShouldIncludeFrameworkReferences() =>
            Assert.That(DependencyCollector.CreateDefault().References, Is.Not.Empty);
    }
}
