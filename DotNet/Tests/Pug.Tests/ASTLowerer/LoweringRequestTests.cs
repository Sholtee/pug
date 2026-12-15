/********************************************************************************
* LoweringRequestTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using Compilation;

    [TestFixture]
    internal sealed partial class LoweringRequestTests
    {
        #region Private
        private class CaptionData
        {
            public string Caption { get; } = string.Empty;
        }

        private sealed class HiddenCaptionData : CaptionData
        {
            private new int Caption { get; } = 42;
        }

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
        #endregion

        [Test]
        public void CreateForRuntime_ShouldConvertReflectionBackedType()
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TestData), null, new DependencyCollector(new AssemblyReferenceProvider()));

            Assert.That
            (
                request.DataType.NormalizeWhitespace().ToFullString(),
                Is.EqualTo("global::Pug.ASTLowerer.Tests.LoweringRequestTests.TestData")
            );
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedType()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            _ = LoweringRequest.CreateForRuntime(typeof(TestData), null, dependencyCollector);

            Assert.That(dependencyCollector.Types, Does.Contain(typeof(TestData)));
        }

        [Test]
        public void CreateForRuntime_ShouldRegisterReflectionBackedTypeAssembly()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            _ = LoweringRequest.CreateForRuntime(typeof(TestData), null, dependencyCollector);

            Assert.That(dependencyCollector.MetadataReferences.Select(static reference => reference.Display), Does.Contain(typeof(TestData).Assembly.Location).IgnoreCase);
        }

        [Test]
        public void CreateForRuntime_ShouldExposePublicReadableInstanceProperties([Values(false, true)] bool ignoreAccessibility)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(TestData),
                null,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                ),
                ignoreAccessibility: ignoreAccessibility
            );

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo(nameof(TestData.Readable)));
                Assert.That(request.DataProperties[nameof(TestData.Readable)].PropertyType.NormalizeWhitespace().ToFullString(), Is.EqualTo("global::System.String"));
                Assert.That(request.DataProperties[nameof(TestData.Readable)].ReceiverType, Is.Null);
            });
        }

        // Different property types keep the inherited public property visible to reflection despite the private name collision.
        [TestCase(false, null)]
        [TestCase(true, "global::Pug.ASTLowerer.Tests.LoweringRequestTests.CaptionData")]
        public void CreateForRuntime_ShouldSetInheritedPropertyReceiverType(bool ignoreAccessibility, string? expectedReceiverType)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(HiddenCaptionData),
                null,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                ),
                ignoreAccessibility: ignoreAccessibility
            );

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo(nameof(CaptionData.Caption)));
                Assert.That(request.DataProperties[nameof(CaptionData.Caption)].PropertyType.NormalizeWhitespace().ToFullString(), Is.EqualTo("global::System.String"));
                Assert.That(request.DataProperties[nameof(CaptionData.Caption)].ReceiverType?.NormalizeWhitespace().ToFullString(), Is.EqualTo(expectedReceiverType));
            });
        }

        // A public generic definition still needs a private signature when its type argument is non-public.
        [TestCase(typeof(object), false, false)]
        [TestCase(typeof(object), true, false)]
        [TestCase(typeof(TestData), false, false)]
        [TestCase(typeof(TestData), true, true)]
        [TestCase(typeof(List<TestData>), false, false)]
        [TestCase(typeof(List<TestData>), true, true)]
        public void CreateForRuntime_ShouldSetRenderMethodVisibility(Type dataType, bool ignoreAccessibility, bool expectedPrivateRenderMethod)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                dataType,
                null,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                ),
                ignoreAccessibility: ignoreAccessibility
            );

            Assert.That(request.PrivateRenderMethod, Is.EqualTo(expectedPrivateRenderMethod));
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldCreateMachineIndependentName()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), @"Views\Page.pug", dependencyCollector),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), "Views/Page.pug", dependencyCollector);

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_C9151EF53CA60E16159842CC542196203F484F01D875403F1C5A4EE13D4859B4"));
            });
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldExposeNormalizedTemplatePath()
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TestData), @"Views\Page.pug", new DependencyCollector(new AssemblyReferenceProvider()));

            Assert.That(request.TemplatePath, Is.EqualTo("Views/Page.pug"));
        }

        [Test]
        public void CreateForRuntime_AnonymousRequestsShouldCreateDistinctNames()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), null, dependencyCollector),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), null, dependencyCollector);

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
            LoweringRequest request = LoweringRequest.CreateForRuntime(typeof(TestData), null, new DependencyCollector(new AssemblyReferenceProvider()));

            Assert.That(request.TemplatePath, Is.Null);
        }

        [Test]
        public void CreateForRuntime_LogicalDocumentNameShouldContributeToDeterministicName()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            LoweringRequest
                first = LoweringRequest.CreateForRuntime(typeof(TestData), "Views/First.pug", dependencyCollector),
                second = LoweringRequest.CreateForRuntime(typeof(TestData), "Views/Second.pug", dependencyCollector);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForRuntime_DataTypeShouldContributeToDeterministicName()
        {
            DependencyCollector dependencyCollector = new(new AssemblyReferenceProvider());

            LoweringRequest first = LoweringRequest.CreateForRuntime(typeof(TestData), "Views/Page.pug", dependencyCollector),
                second = LoweringRequest.CreateForRuntime(typeof(OtherData), "Views/Page.pug", dependencyCollector);

            Assert.That(first.GeneratedTypeName, Is.Not.EqualTo(second.GeneratedTypeName));
        }

        [Test]
        public void CreateForSourceGeneration_DocumentNameShouldCreateMachineIndependentName()
        {
            LoweringRequest
                first = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, @"Views\Page.pug"),
                second = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.Multiple(() =>
            {
                Assert.That(first.GeneratedTypeName, Is.EqualTo(second.GeneratedTypeName));
                Assert.That(first.GeneratedTypeName, Is.EqualTo("Template_B3A593E25D954382E1083137E50F0330410B4C9FC23A028FB2DE11D0FC35314B"));
            });
        }

        [Test]
        public void CreateForSourceGeneration_DocumentNameShouldExposeNormalizedTemplatePath()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, @"Views\Page.pug");

            Assert.That(request.TemplatePath, Is.EqualTo("Views/Page.pug"));
        }

        [Test]
        public void CreateForSourceGeneration_ShouldDeterminePublicReadableInstanceProperties()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.Multiple(() =>
            {
                Assert.That(request.DataProperties.Keys.Single(), Is.EqualTo("Title"));
                Assert.That(request.DataProperties["Title"].PropertyType.NormalizeWhitespace().ToFullString(), Is.EqualTo("global::System.String"));
                Assert.That(request.DataProperties["Title"].ReceiverType, Is.Null);
            });
        }

        [Test]
        public void CreateForSourceGeneration_ShouldKeepRenderMethodPublic()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.That(request.PrivateRenderMethod, Is.False);
        }

        [Test]
        public void CreateForSourceGeneration_ShouldExposeCodeGenerationOptions()
        {
            CodeGenerationOptions options = new()
            {
                InternalVariableNamePrefix = "_custom_"
            };
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug", options);

            Assert.That(request.CodeGeneration, Is.EqualTo(options));
        }

        [Test]
        public void CreateForSourceGeneration_MissingTemplatePathShouldThrow()
        {
            ArgumentException exception = Assert.Throws<ArgumentException>
            (
                () => LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, string.Empty)
            )!;

            Assert.That(exception.ParamName, Is.EqualTo("templatePath"));
        }
    }
}
