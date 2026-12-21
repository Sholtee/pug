/********************************************************************************
* LoweringRequestTests.cs                                                       *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.ASTLowerer.Tests
{
    using CodeAnalysis;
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

        private interface ICaption
        {
            string Caption { get; }
        }

        private interface ILeft : ICaption;

        private interface IRight : ICaption
        {
            new int Caption { get; }
        }

        private interface IDiamond : ILeft, IRight;

        private interface IRefData
        {
            ref int Number { get; }

            ReadOnlySpan<int> Values { get; }
        }

        private sealed class OtherData;

        private sealed class TestData : ICaption
        {
            private string _value = string.Empty;

            private string Hidden => _value;

            string ICaption.Caption => _value;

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
                Assert.That(request.DataProperties[nameof(TestData.Readable)].ReceiverType, Is.Null);
            });
        }

        [TestCase(nameof(IRefData.Number), "global::System.Int32")]
        [TestCase(nameof(IRefData.Values), "global::System.ReadOnlySpan<global::System.Int32>")]
        public void CreateForRuntime_ShouldRetainValueTypeForByRefOrRefLikeProperties(string name, string expectedType)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                typeof(IRefData),
                null,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                )
            );
            DataProperty property = request.DataProperties[name];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(property.Flags, Is.EqualTo(DataPropertyFlags.ByRefOrRefLike));
                    Assert.That(property.Type.NormalizeWhitespace().ToFullString(), Is.EqualTo(expectedType));
                }
            );
        }

        [TestCase(typeof(HiddenCaptionData), false, nameof(CaptionData))]
        [TestCase(typeof(HiddenCaptionData), true, nameof(CaptionData))]
        [TestCase(typeof(IDiamond), false, nameof(IRight))]
        public void CreateForRuntime_ShouldSetInheritedPropertyReceiverType(Type modelType, bool ignoreAccessibility, string declaringType)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                modelType,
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
                Assert.That
                (
                    request.DataProperties[nameof(CaptionData.Caption)].ReceiverType
                        ?.NormalizeWhitespace()
                        .ToFullString(),
                    Is.EqualTo($"global::Pug.ASTLowerer.Tests.LoweringRequestTests.{declaringType}")
                );
            });
        }

        // A public generic definition still needs a private signature when its type argument is non-public.
        [TestCase(typeof(object), false, false, LoweringFlags.None)]
        [TestCase(typeof(object), false, true, LoweringFlags.None)]
        [TestCase(typeof(TestData), false, false, LoweringFlags.None)]
        [TestCase(typeof(TestData), false, true, LoweringFlags.PrivateRenderMethod)]
        [TestCase(typeof(List<TestData>), false, false, LoweringFlags.None)]
        [TestCase(typeof(List<TestData>), false, true, LoweringFlags.PrivateRenderMethod)]
        [TestCase(typeof(TestData), true, false, LoweringFlags.RequiresSerializableOutput)]
        [TestCase(typeof(TestData), true, true, LoweringFlags.RequiresSerializableOutput | LoweringFlags.PrivateRenderMethod)]
        public void CreateForRuntime_ShouldSetLoweringFlags(Type dataType, bool requiresSerializableOutput, bool ignoreAccessibility, LoweringFlags expectedFlags)
        {
            LoweringRequest request = LoweringRequest.CreateForRuntime
            (
                dataType,
                null,
                new DependencyCollector
                (
                    new AssemblyReferenceProvider()
                ),
                requiresSerializableOutput,
                ignoreAccessibility: ignoreAccessibility
            );

            Assert.That(request.Flags, Is.EqualTo(expectedFlags));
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
                Assert.That(request.DataProperties["Title"].ReceiverType, Is.Null);
            });
        }

        [Test]
        public void CreateForSourceGeneration_ShouldSetLoweringFlags()
        {
            LoweringRequest request = LoweringRequest.CreateForSourceGeneration(SourceTypes.PageData, "Views/Page.pug");

            Assert.That(request.Flags, Is.EqualTo(LoweringFlags.RequiresSerializableOutput));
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
