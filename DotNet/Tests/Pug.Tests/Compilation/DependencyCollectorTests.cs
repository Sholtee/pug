/********************************************************************************
* DependencyCollectorTests.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Properties;
    using TestUtilities;

    [TestFixture]
    internal sealed class DependencyCollectorTests
    {
        [Test]
        public void Constructor_ShouldIncludeProviderDefaults()
        {
            AssemblyReferenceProvider provider = new();
            DependencyCollector collector = new(provider);

            Assert.That
            (
                collector.MetadataReferences,
                Is.EquivalentTo((provider.FrameworkReferences ?? provider.RuntimeReferences).Values.Select(entry => entry.Reference))
            );
        }

        public static Type[] ElementTypes =>
        [
            typeof(DependencyCollectorTests[]),
            typeof(DependencyCollectorTests).MakeByRefType(),
            typeof(DependencyCollectorTests).MakePointerType()
        ];

        [TestCaseSource(nameof(ElementTypes))]
        public void AddType_ShouldNormalizeElementTypes(Type type)
        {
            DependencyCollector collector = new(new AssemblyReferenceProvider());

            MetadataReference reference = collector.AddType(type);

            Assert.Multiple(() =>
            {
                Assert.That(collector.Types, Is.EqualTo(new[] { typeof(DependencyCollectorTests) }));
                Assert.That(reference.Display, Is.EqualTo(typeof(DependencyCollectorTests).Assembly.Location));
            });
        }

        [Test]
        public void AddType_ShouldCollectDependenciesOnce()
        {
            DependencyCollector collector = new(new AssemblyReferenceProvider());

            MetadataReference first = collector.AddType(typeof(DependencyCollectorTests));
            MetadataReference[] references = collector.MetadataReferences.ToArray();
            MetadataReference second = collector.AddType(typeof(DependencyCollectorTests));

            Assert.Multiple(() =>
            {
                Assert.That(second, Is.SameAs(first));
                Assert.That(collector.MetadataReferences, Is.EquivalentTo(references));
                Assert.That(references.Select(reference => Path.GetFileNameWithoutExtension(reference.Display)), Does.Contain("Pug"));
                Assert.That(collector.Types, Is.EqualTo(new[] { typeof(DependencyCollectorTests) }));
            });
        }

        [Test]
        public void AddType_ShouldCollectTransitiveDependencies()
        {
            Assembly assembly = typeof(DependencyCollectorTests).Assembly;
            DependencyCollector collector = new(new AssemblyReferenceProvider());

            Assert.That(assembly.GetReferencedAssemblies().Select(dependency => dependency.Name), Does.Not.Contain("Castle.Core"));

            collector.AddType(typeof(DependencyCollectorTests));

            Assert.That
            (
                collector.MetadataReferences.Select(reference => Path.GetFileNameWithoutExtension(reference.Display)),
                Does.Contain("Castle.Core")
            );
        }

        [Test]
        public void AddAssembly_ShouldUseAssemblyVersionCompatibleWithRequestedAssembly()
        {
            Assembly assembly = typeof(ImmutableArray<>).Assembly;
            DependencyCollector collector = new(new AssemblyReferenceProvider());

            MetadataReference reference = collector.AddAssembly(assembly);

            Assert.Multiple(() =>
            {
                Assert.That(AssemblyName.GetAssemblyName(reference.Display!).Version, Is.GreaterThanOrEqualTo(assembly.GetName().Version!));
                Assert.That(collector.MetadataReferences, Does.Contain(reference));
            });
        }

        [TestCase(1, 2, true)]
        [TestCase(2, 1, false)]
        [TestCase(2, 2, false)]
        public void AddAssembly_SameSimpleNameShouldSelectHighestVersion(int firstVersion, int secondVersion, bool selectsSecond)
        {
            string
                firstPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll"),
                secondPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll");

            AssemblyReferenceProvider provider = new();
            DependencyCollector collector = new(provider);

            try
            {
                Mock<MockableAssembly>
                    first = CreateAssembly(firstPath, "VersionedReference", firstVersion, provider),
                    second = CreateAssembly(secondPath, "VERSIONEDREFERENCE", secondVersion, provider);

                MetadataReference
                    firstReference = collector.AddAssembly(first.Object),
                    selected = collector.AddAssembly(second.Object);

                string expectedPath = selectsSecond ? secondPath : firstPath;

                Assert.Multiple(() =>
                {
                    Assert.That(selected.Display, Is.EqualTo(expectedPath));
                    Assert.That(collector.MetadataReferences.Count(reference => ReferenceEquals(reference, selected)), Is.EqualTo(1));
                    if (selectsSecond)
                        Assert.That(collector.MetadataReferences, Does.Not.Contain(firstReference));
                });
                first.Verify
                (
                    assembly => assembly.GetReferencedAssemblies(),
                    Times.Once
                );
                second.Verify
                (
                    assembly => assembly.GetReferencedAssemblies(),
                    selectsSecond ? Times.Once() : Times.Never()
                );
            }
            finally
            {
                File.Delete(firstPath);
                File.Delete(secondPath);
            }

            static Mock<MockableAssembly> CreateAssembly(string path, string name, int majorVersion, AssemblyReferenceProvider provider)
            {
                CSharpCompilation compilation = CSharpCompilation.Create
                (
                    name,
                    [CSharpSyntaxTree.ParseText($"[assembly: System.Reflection.AssemblyVersion(\"{majorVersion}.0.0.0\")]")],
                    new DependencyCollector(provider).MetadataReferences,
                    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                );

                using (FileStream stream = File.Create(path))
                    Assert.That(compilation.Emit(stream).Success, Is.True);

                Mock<MockableAssembly> assembly = new(MockBehavior.Strict);
                assembly
                    .SetupGet(value => value.IsDynamic)
                    .Returns(false);
                assembly
                    .SetupGet(value => value.Location)
                    .Returns(path);
                assembly
                    .Setup
                    (
                        value => value.GetName()
                    )
                    .Returns
                    (
                        AssemblyName.GetAssemblyName(path)
                    );
                assembly
                    .Setup
                    (
                        value => value.GetReferencedAssemblies()
                    )
                    .Returns([]);
                return assembly;
            }
        }

        [Test]
        public void AddAssembly_ShouldRejectDynamicAssemblies()
        {
            Assembly assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("DynamicReference"), AssemblyBuilderAccess.Run);
            DependencyCollector collector = new(new AssemblyReferenceProvider());

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => collector.AddAssembly(assembly))!;

            Assert.That(exception.Message, Is.EqualTo(Resources.AssemblyReferenceList_DynamicAssembly));
        }

        [Test]
        public void SharedProvider_ShouldKeepCollectorReferencesAndTypesIndependent()
        {
            AssemblyReferenceProvider provider = new();
            DependencyCollector first = new(provider);
            MetadataReference added = first.AddType(typeof(DependencyCollectorTests));
            DependencyCollector second = new(provider);

            Assert.Multiple(() =>
            {
                Assert.That(second.MetadataReferences, Does.Not.Contain(added));
                Assert.That(second.Types, Is.Empty);
            });
        }

        [Test]
        public void SharedProvider_ShouldReuseMetadata()
        {
            AssemblyReferenceProvider provider = new();

            DependencyCollector
                first = new(provider),
                second = new(provider);

            MetadataReference
                firstReference = first.AddType(typeof(DependencyCollectorTests)),
                secondReference = second.AddType(typeof(DependencyCollectorTests));

            Assert.That(secondReference, Is.SameAs(firstReference));
        }
    }
}
