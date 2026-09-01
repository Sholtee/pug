/********************************************************************************
* LoweringRequestTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class LoweringRequestTests
    {
        private sealed class OtherData;
        private sealed class TestData;

        [Test]
        public void CreateForRuntime_ShouldConvertReflectionBackedType()
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TestData));

            Assert.That
            (
                request.DataType.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.ASTLowerer.Tests.LoweringRequestTests.TestData")
            );
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedType()
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();

            _ = LoweringRequest.CreateForRuntime(typeof(TestData), compilationContext);

            Assert.That(compilationContext.Types, Does.Contain(typeof(TestData)));
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedTypeAssembly()
        {
            CompilationContext compilationContext = CompilationContext.CreateDefault();

            _ = LoweringRequest.CreateForRuntime(typeof(TestData), compilationContext);

            Assert.That(compilationContext.References.Select(static reference => reference.Display), Does.Contain(typeof(TestData).Assembly.Location).IgnoreCase);
        }

        [Test]
        public void CreateForRuntime_DocumentedRequestShouldCreateDeterministicName()
        {
            SourceDocument document = new("Page.pug", "Views/Page.pug");

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), document: document),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), document: document);

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Does.Match("^Template_[0-9A-F]{32}$"));
            });
        }

        [Test]
        public void CreateForRuntime_AnonymousRequestsShouldCreateDistinctNames()
        {
            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData)),
                second = LoweringRequest.CreateForRuntime(typeof(TestData));

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Does.Match("^Template_[0-9A-F]{32}$"));
                Assert.That(second.GeneratedTypeName, Does.Match("^Template_[0-9A-F]{32}$"));
            });
        }

        [Test]
        public void CreateForRuntime_DocumentWithoutPhysicalPathShouldCreateRandomName()
        {
            SourceDocument document = new("Page.pug");

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), document: document),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), document: document);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForRuntime_DataTypeShouldContributeToDeterministicName()
        {
            SourceDocument document = new("Page.pug", "Views/Page.pug");

            LoweringRequest first = LoweringRequest.CreateForRuntime(typeof(TestData), document: document),
                second = LoweringRequest.CreateForRuntime(typeof(OtherData), document: document);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForSourceGeneration_ShouldCreateDeterministicName()
        {
            LoweringRequest
                first = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Views/Page.pug|Pug.Tests.PageTemplate"),
                second = LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), "Views/Page.pug|Pug.Tests.PageTemplate");

            Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForSourceGeneration_MissingStableIdentityShouldThrow()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>
            (
                () => LoweringRequest.CreateForSourceGeneration(IdentifierName("PageData"), string.Empty)
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("stableIdentity"));
        }
    }
}
