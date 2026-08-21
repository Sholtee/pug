/********************************************************************************
* CompilationContextTests.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class CompilationContextTests
    {
        [Test]
        public void Add_ShouldNormalizeElementTypesAndCollectDependenciesOnce()
        {
            AssemblyReferenceList references = new();
            CompilationContext context = new(references);

            MetadataReference first = context.Add(typeof(CompilationContextTests[]));
            int referenceCount = references.Count;
            MetadataReference second = context.Add(typeof(CompilationContextTests).MakeByRefType());

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.SameAs(first));
                Assert.That(context.Types, Is.EqualTo(new[] { typeof(CompilationContextTests) }));
                Assert.That(references, Has.Count.EqualTo(referenceCount));
                Assert.That(references.Select(static reference => Path.GetFileNameWithoutExtension(reference.Display)), Does.Contain("Pug"));
                Assert.That(Path.GetFileNameWithoutExtension(first.Display), Is.EqualTo("Pug.Tests"));
                Assert.That(first.Properties.Aliases.Single(), Is.EqualTo("PugTests"));
            });
        }

        [Test]
        public void CreateDefault_ShouldIncludeFrameworkReferences() =>
            Assert.That(CompilationContext.CreateDefault().References, Is.Not.Empty);
    }
}
