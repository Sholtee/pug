/********************************************************************************
* LoweringRequestTests.Dynamic.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CSharp.RuntimeBinder;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;
    using Compilation.Tests;

    internal sealed partial class LoweringRequestTests
    {
        [Test]
        public static void CreateForRuntime_ShouldIncludeDynamicModelProperties()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(IDynamicTemplateData), null, dependencies);

            Assert.That(request.DataProperties.Keys, Is.EquivalentTo(new[] { "Data", "StaticData", "Items" }));
        }

        [TestCase(typeof(JsonModel))]
        [TestCase(typeof(IDynamicCollections<object>))]
        public static void CreateForRuntime_ShouldIncludeDynamicBinderReferences(Type modelType)
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());

            _ = LoweringRequest.CreateForRuntime(modelType, null, dependencies);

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
        public static void CreateForSourceGeneration_ShouldIncludeDynamicModelProperties()
        {
            DependencyCollector dependencies = new(new AssemblyReferenceProvider());
            dependencies.AddType(typeof(IDynamicTemplateData));
            CSharpCompilation compilation = CSharpCompilation.Create
            (
                "Pug.DynamicModel.Metadata.Tests",
                references: dependencies.MetadataReferences
            );
            INamedTypeSymbol model = compilation.GetTypeByMetadataName(typeof(IDynamicTemplateData).FullName!)!;

            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(model, "Dynamic.pug");

            Assert.That(request.DataProperties.Keys, Is.EquivalentTo(new[] { "Data", "StaticData", "Items" }));
        }
    }
}
