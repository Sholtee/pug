/********************************************************************************
* LoweringRequestTests.Dynamic.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Runtime.CompilerServices;

using Microsoft.CSharp.RuntimeBinder;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Compilation.Tests;

    internal sealed partial class LoweringRequestTests
    {
        [Test]
        public static void CreateForRuntime_ShouldPreserveTopLevelDynamicProperty()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(IDynamicTemplateData), null, dependencies);

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.Data)].PropertyType.ToString(), Is.EqualTo("dynamic"));
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.StaticData)].PropertyType.ToString(), Is.EqualTo("global::System.Object"));
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.Items)].PropertyType.ToString(), Is.EqualTo("global::System.Collections.Generic.IReadOnlyList<global::System.Object>"));
            });
        }

        [Test]
        public static void CreateForRuntime_ShouldIncludeDynamicBinderReferences()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());

            _ = LoweringRequest.CreateForRuntime(typeof(JsonModel), null, dependencies);

            Assert.That
            (
                dependencies.MetadataReferences.Select(static reference => System.IO.Path.GetFileName(reference.Display)),
                Does.Contain("Microsoft.CSharp.dll").IgnoreCase
            );
            Assert.That(dependencies.Types, Does.Contain(typeof(Binder)));
            Assert.That(dependencies.Types, Does.Contain(typeof(DynamicAttribute)));
        }

        [TestCase(typeof(EmptyModel))]
        [TestCase(typeof(TestData))]
        public static void CreateForRuntime_ShouldOmitDynamicBinderRegistrationsForStaticModels(Type modelType)
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());

            _ = LoweringRequest.CreateForRuntime(modelType, null, dependencies);

            Assert.Multiple(() =>
            {
                Assert.That(dependencies.Types, Does.Not.Contain(typeof(Binder)));
                Assert.That(dependencies.Types, Does.Not.Contain(typeof(DynamicAttribute)));
            });
        }

        [Test]
        public static void CreateForSourceGeneration_ShouldPreserveDynamicPropertyTypes()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            dependencies.AddType(typeof(IDynamicTemplateData));
            Microsoft.CodeAnalysis.CSharp.CSharpCompilation compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create
            (
                "Pug.DynamicModel.Metadata.Tests",
                references: dependencies.MetadataReferences
            );
            INamedTypeSymbol model = compilation.GetTypeByMetadataName(typeof(IDynamicTemplateData).FullName!)!;

            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(model, "Dynamic.pug");

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.Data)].PropertyType.ToString(), Is.EqualTo("dynamic"));
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.StaticData)].PropertyType.ToString(), Is.EqualTo("object"));
                Assert.That(request.DataProperties[nameof(IDynamicTemplateData.Items)].PropertyType.ToString(), Is.EqualTo("global::System.Collections.Generic.IReadOnlyList<dynamic>"));
            });
        }
    }
}
