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
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, DependencyCollector.CreateDefault());

            Assert.That
            (
                request.DataType.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.ASTLowerer.Tests.LoweringRequestTests.TestData")
            );
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedType()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            _ = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, dependencyCollector);

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(TestData)));
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedTypeAssembly()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            _ = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, dependencyCollector);

            Assert.That(dependencyCollector.References.Select(static reference => reference.Display), Does.Contain(typeof(TestData).Assembly.Location).IgnoreCase);
        }

        [Test]
        public void CreateForRuntime_ShouldExposePublicReadableInstanceProperties()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, DependencyCollector.CreateDefault());

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo(nameof(TestData.Readable)));
                Assert.That(request.DataProperties[nameof(TestData.Readable)].NormalizeWhitespace().ToFullString(), Is.EqualTo("global::System.String"));
            });
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldCreateMachineIndependentName()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            LoweringRequest
                first = LoweringRequestFactory.CreateForRuntime(typeof(TestData), @"Views\Page.pug", dependencyCollector),
                second = LoweringRequestFactory.CreateForRuntime(typeof(TestData), "Views/Page.pug", dependencyCollector);

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_7281A4D85080CF46F3E98FF46D379ABD"));
            });
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldExposeNormalizedTemplatePath()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(TestData), @"Views\Page.pug", DependencyCollector.CreateDefault());

            Assert.That(request.TemplatePath, Is.EqualTo("Views/Page.pug"));
        }

        [Test]
        public void CreateForRuntime_AnonymousRequestsShouldCreateDistinctNames()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            LoweringRequest
                first = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, dependencyCollector),
                second = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, dependencyCollector);

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Does.Match("^Template_[0-9A-F]{32}$"));
                Assert.That(second.GeneratedTypeName, Does.Match("^Template_[0-9A-F]{32}$"));
            });
        }

        [Test]
        public void CreateForRuntime_AnonymousRequestShouldOmitTemplatePath()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForRuntime(typeof(TestData), null, DependencyCollector.CreateDefault());

            Assert.That(request.TemplatePath, Is.Null);
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldContributeToDeterministicName()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            LoweringRequest
                first = LoweringRequestFactory.CreateForRuntime(typeof(TestData), "Views/First.pug", dependencyCollector),
                second = LoweringRequestFactory.CreateForRuntime(typeof(TestData), "Views/Second.pug", dependencyCollector);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForRuntime_DataTypeShouldContributeToDeterministicName()
        {
            DependencyCollector dependencyCollector = DependencyCollector.CreateDefault();

            LoweringRequest first = LoweringRequestFactory.CreateForRuntime(typeof(TestData), "Views/Page.pug", dependencyCollector),
                second = LoweringRequestFactory.CreateForRuntime(typeof(OtherData), "Views/Page.pug", dependencyCollector);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForSourceGeneration_DocumentNameShouldCreateMachineIndependentName()
        {
            LoweringRequest
                first = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, @"Views\Page.pug"),
                second = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_F8138DA0C8E84E8132BF4C381D29DD7C"));
            });
        }

        [Test]
        public void CreateForSourceGeneration_DocumentNameShouldExposeNormalizedTemplatePath()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, @"Views\Page.pug");

            Assert.That(request.TemplatePath, Is.EqualTo("Views/Page.pug"));
        }

        [Test]
        public void CreateForSourceGeneration_ShouldDeterminePublicReadableInstanceProperties()
        {
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo("Title"));
                Assert.That(request.DataProperties["Title"].NormalizeWhitespace().ToFullString(), Is.EqualTo("string"));
            });
        }

        [Test]
        public void CreateForSourceGeneration_ShouldExposeCodeGenerationOptions()
        {
            CodeGenerationOptions options = new()
            {
                InternalVariableNamePrefix = "_custom_"
            };
            LoweringRequest request = LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug", options);

            Assert.That(request.CodeGeneration, Is.EqualTo(options));
        }

        [Test]
        public void CreateForSourceGeneration_MissingTemplatePathShouldThrow()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>
            (
                () => LoweringRequestFactory.CreateForSourceGeneration(SourceTypes.PageData, string.Empty)
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("templatePath"));
        }
    }
}
