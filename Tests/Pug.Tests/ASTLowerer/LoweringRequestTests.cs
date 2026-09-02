/********************************************************************************
* LoweringRequestTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed class LoweringRequestTests
    {
        private sealed class OtherData;
        private sealed class TestData
        {
            private string _value = string.Empty;

            private string Hidden => _value;

            public static string Static => string.Empty;

            public string Readable => _value;

            public string WriteOnly { set => _value = value; }

            public string this[int index] => index >= 0 ? _value : string.Empty;
        }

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
        public void CreateForRuntime_ShouldExposePublicReadableInstanceProperties()
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TestData));

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo(nameof(TestData.Readable)));
                Assert.That(request.DataProperties[nameof(TestData.Readable)].NormalizeWhitespace().ToFullString(), Is.EqualTo("global::System.String"));
            });
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldCreateMachineIndependentName()
        {
            SourceDocument
                windowsDocument = new(@"Views\Page.pug", @"C:\agent\work\Views\Page.pug"),
                linuxDocument = new("Views/Page.pug", "/home/runner/work/Views/Page.pug");

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), document: windowsDocument),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), document: linuxDocument);

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_7281A4D85080CF46F3E98FF46D379ABD"));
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
        public void CreateForRuntime_LogicalDocumentNameShouldContributeToDeterministicName()
        {
            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), document: new SourceDocument("Views/First.pug")),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), document: new SourceDocument("Views/Second.pug"));

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForRuntime_DataTypeShouldContributeToDeterministicName()
        {
            SourceDocument document = new("Views/Page.pug");

            LoweringRequest first = LoweringRequest.CreateForRuntime(typeof(TestData), document: document),
                second = LoweringRequest.CreateForRuntime(typeof(OtherData), document: document);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForSourceGeneration_StableIdentityShouldCreateMachineIndependentName()
        {
            LoweringRequest
                first = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, @"Views\Page.pug|Pug.Tests.PageTemplate"),
                second = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug|Pug.Tests.PageTemplate");

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_5BA3314C86029EA19677A39D75A322C2"));
            });
        }

        [Test]
        public void CreateForSourceGeneration_ShouldDeterminePublicReadableInstanceProperties()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug|Pug.Tests.PageTemplate");

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo("Title"));
                Assert.That(request.DataProperties["Title"].NormalizeWhitespace().ToFullString(), Is.EqualTo("string"));
            });
        }

        [Test]
        public void CreateForSourceGeneration_MissingStableIdentityShouldThrow()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>
            (
                () => LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, string.Empty)
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("stableIdentity"));
        }
    }
}
