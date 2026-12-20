/********************************************************************************
* TemplateComposerTests.Dependencies.cs                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp;
using Moq;
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using CodeAnalysis;
    using Lexer;

    internal sealed partial class TemplateComposerTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("Entry.pug")]
        public static void Compose_ShouldTrackOnlyPhysicalDependencies(string? filePath)
        {
            SourceDocument document = new("Entry.pug", filePath);
            using StringReader reader = new("p Body");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            CompositionRequest request = new
            (
                new TemplateReference(document),
                new DiagnosticBag()
            )
            {
                SourceReader = reader
            };

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                request
            );

            Assert.That
            (
                result.Dependencies,
                string.IsNullOrEmpty(filePath)
                    ? Is.Empty
                    : Is.EquivalentTo
                    (
                        new[]
                        {
                            new TemplateReference(document)
                        }
                    )
            );
        }

        // Compose the closing reference separately so an ancestor's dependencies cannot hide a missing dependency.
        [Test]
        public static void Compose_ShouldRetainCycleDependencyInCurrentFragment()
        {
            DiagnosticBag diagnostics = new();
            TemplateReference entry = new
            (
                new SourceDocument("Entry.pug", "Entry.pug")
            );
            CompositionRequest request = new(entry, diagnostics);
            IncludeToken directive = new()
            {
                Value = "Entry.pug",
                SourceSpan = new SourceSpan(entry.Document, new SourceLocation(1, 1), new SourceLocation(1, 18))
            };
            Assert.That(request.ReferenceValidator.TryAddReference(entry, null), Is.True);
            Assert.That(request.TryForDirective(directive, out CompositionRequest? referenced), Is.True);
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            ComposedTemplate result = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                referenced!
            );

            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG019"));
                    Assert.That(diagnostic.Message, Is.EqualTo("Circular template reference: Entry.pug -> Entry.pug"));
                    Assert.That(diagnostic.Document, Is.SameAs(entry.Document));
                    Assert.That(diagnostic.Location, Is.EqualTo(directive.SourceSpan.Start));
                    Assert.That(result.Dependencies, Is.EquivalentTo(new[] { entry }));
                }
            );
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include Partial.txt")]
        [TestCase("include:plain Partial.txt")]
        public static void Compose_ShouldTrackLiteralIncludeDependency(string directive)
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                includedDocument = new("Partial.txt", Path.GetFullPath("Partial.txt"));

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(includedDocument))
                .Returns(() => new StringReader("content"));

            ComposedTemplate result = ComposeText
            (
                directive,
                entryDocument,
                sourceFactory.Object
            );

            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Dependencies, Is.EquivalentTo(new[] { new TemplateReference(entryDocument), new TemplateReference(includedDocument, isLiteral: true) }));
        }

        [TestCase("include Missing.pug", false)]
        [TestCase("extends Missing.pug", false)]
        [TestCase("include:raw Missing.pug", true)]
        public static void Compose_ShouldTrackEveryDependencyEncounteredByFailedNestedReference(string childSource, bool isLiteral)
        {
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(Document("Child.pug")))
                .Returns(() => new StringReader(childSource));
            sourceFactory
                .Setup(factory => factory(Document("Missing.pug")))
                .Throws<IOException>();

            ComposedTemplate result = ComposeText
            (
                "include Child.pug",
                Document("Entry.pug"),
                sourceFactory.Object
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That
                    (
                        result.Dependencies,
                        Is.EquivalentTo
                        (
                            new[]
                            {
                                new TemplateReference
                                (
                                    Document("Entry.pug")
                                ),
                                new TemplateReference
                                (
                                    Document("Child.pug")
                                ),
                                new TemplateReference(Document("Missing.pug"), isLiteral)
                            }
                        )
                    );
                }
            );
        }
    }
}
