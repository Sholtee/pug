/********************************************************************************
* CompositionRequestTests.cs                                                    *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Threading;

using Moq;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Lexer;

    [TestFixture]
    internal sealed class CompositionRequestTests
    {
        [Test]
        public static void TryForDirective_ShouldRetainTraversalState()
        {
            using StringReader reader = new("include Child.pug");
            using CancellationTokenSource cancellation = new();
            DiagnosticBag diagnostics = new();
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            CompositionRequest request = new
            (
                new TemplateReference(entry),
                diagnostics
            )
            {
                SourceReader = reader,
                CancellationToken = cancellation.Token
            };
            IncludeToken directive = new()
            {
                Value = "Child.pug",
                SourceSpan = new SourceSpan(entry, new SourceLocation(1, 1), new SourceLocation(1, 18))
            };

            Assert.That(request.TryForDirective(directive, out CompositionRequest? referenced), Is.True);
            cancellation.Cancel();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(referenced!.Diagnostics, Is.SameAs(diagnostics));
                    Assert.That(referenced.ReferenceValidator, Is.SameAs(request.ReferenceValidator));
                    Assert.That(referenced.CancellationToken.IsCancellationRequested, Is.True);
                    Assert.That(referenced.Directive?.Token, Is.SameAs(directive));
                    Assert.That(referenced.Source.Document, Is.EqualTo(new SourceDocument("Child.pug", Path.GetFullPath("Child.pug"))));
                    Assert.That(referenced.SourceReader, Is.Null);
                    Assert.That(request.Source.Document, Is.SameAs(entry));
                    Assert.That(request.SourceReader, Is.SameAs(reader));
                    Assert.That(request.Directive, Is.Null);
                    Assert.That(diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("include", false)]
        [TestCase("include:plain", true)]
        [TestCase("extends", false)]
        public static void TryForDirective_ShouldUseCurrentDirectiveOrigin(string directive, bool literal)
        {
            DiagnosticBag diagnostics = new();
            SourceDocument
                entry = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                child = new("Child.pug", Path.GetFullPath("Parts/Child.pug"));
            CompositionRequest request = new
            (
                new TemplateReference(entry),
                diagnostics
            );
            IncludeToken childDirective = new()
            {
                Value = "Parts/Child.pug",
                SourceSpan = new SourceSpan(entry, new SourceLocation(1, 1), new SourceLocation(1, 24))
            };
            SourceSpan span = new(child, new SourceLocation(3, 5), new SourceLocation(3, 9));
            CompositionDirective nestedDirective = directive switch
            {
                "include" => new IncludeToken { Value = "Leaf", SourceSpan = span },
                "include:plain" => new IncludePathToken { Value = "Leaf", SourceSpan = span },
                _ => new ExtendsToken { Value = "Leaf", SourceSpan = span }
            };

            Assert.That(request.TryForDirective(childDirective, out CompositionRequest? referenced), Is.True);
            Assert.That(referenced!.TryForDirective(nestedDirective, out CompositionRequest? nested), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(nested!.Source.Document, Is.EqualTo(new SourceDocument("Leaf.pug", Path.GetFullPath("Parts/Leaf.pug"))));
                    Assert.That(nested.Source.IsLiteral, Is.EqualTo(literal));
                    Assert.That(nested.Directive?.Token, Is.SameAs(nestedDirective.Token));
                    Assert.That(diagnostics, Is.Empty);
                }
            );
        }

        // A physical origin lets the malformed path reach normalization instead of failing for a missing base path.
        [TestCase("Child.pug", false)]
        [TestCase("Invalid\0.pug", true)]
        public static void TryForDirective_ShouldReturnFailureForUnresolvablePath(string path, bool hasOrigin)
        {
            DiagnosticBag diagnostics = new();
            SourceDocument? document = hasOrigin ? new SourceDocument("Entry.pug", "Entry.pug") : null;
            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            );
            IncludeToken directive = new()
            {
                Value = path,
                SourceSpan = new SourceSpan(document, new SourceLocation(3, 5), new SourceLocation(3, 18))
            };

            bool resolved = request.TryForDirective(directive, out CompositionRequest? referenced);

            Assert.That(diagnostics, Has.Count.EqualTo(1));
            Diagnostic diagnostic = diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(resolved, Is.False);
                    Assert.That(referenced, Is.EqualTo(default(CompositionRequest)));
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG018"));
                    Assert.That(diagnostic.Location, Is.EqualTo(directive.SourceSpan.Start));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void TryOpenSource_ShouldLeaveSuppliedReaderOpen(bool anonymous)
        {
            SourceDocument? document = anonymous ? null : new SourceDocument("Entry.pug");
            using StringReader supplied = new("p Body");
            DiagnosticBag diagnostics = new();
            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            )
            {
                SourceReader = supplied
            };
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);

            Assert.That(request.TryOpenSource(sourceFactory.Object, out SourceReader? reader), Is.True);
            using (reader)
                Assert.That(reader!.Document, Is.SameAs(document));

            Assert.That(supplied.ReadToEnd(), Is.EqualTo("p Body"));
            Assert.That(diagnostics, Is.Empty);
            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Never);
        }

        [Test]
        public static void TryOpenSource_ShouldTransferFactoryReaderOwnership()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            using StringReader supplied = new("p Body");
            DiagnosticBag diagnostics = new();
            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            );
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(document))
                .Returns(supplied);

            Assert.That(request.TryOpenSource(sourceFactory.Object, out SourceReader? reader), Is.True);
            using (reader)
            {
                Assert.That(reader!.Document, Is.SameAs(document));
                Assert.That(reader.ReadToEnd(), Is.EqualTo("p Body"));
            }

            Assert.Throws<ObjectDisposedException>(() => supplied.Peek());
            Assert.That(diagnostics, Is.Empty);
            sourceFactory.Verify(factory => factory(document), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void TryOpenSource_ShouldReportEntryFailure()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            DiagnosticBag diagnostics = new();
            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            );
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(document))
                .Throws<IOException>();

            bool opened = request.TryOpenSource(sourceFactory.Object, out SourceReader? reader);
            using SourceReader? openedReader = reader;

            Assert.That(diagnostics, Has.Count.EqualTo(1));
            Diagnostic diagnostic = diagnostics.Single();
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(opened, Is.False);
                    Assert.That(openedReader, Is.Null);
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG016"));
                    Assert.That(diagnostic.Message, Is.EqualTo("Failed to resolve template \"Entry.pug\"."));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
            sourceFactory.Verify(factory => factory(document), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        public static void TryOpenSource_ShouldPropagateFactoryCancellation()
        {
            SourceDocument document = new("Entry.pug", Path.GetFullPath("Entry.pug"));
            DiagnosticBag diagnostics = new();
            CompositionRequest request = new
            (
                new TemplateReference(document),
                diagnostics
            );
            OperationCanceledException expected = new();
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(document))
                .Throws(expected);

            OperationCanceledException actual = Assert.Throws<OperationCanceledException>
            (
                () => request.TryOpenSource(sourceFactory.Object, out _)
            )!;

            Assert.That(actual, Is.SameAs(expected));
            Assert.That(diagnostics, Is.Empty);
            sourceFactory.Verify(factory => factory(document), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [TestCase("include", "Child", "Child.pug", false, false)]
        [TestCase("include", "../Shared.v1/Child", "../Shared.v1/Child.pug", false, false)]
        [TestCase("include", "Child", "Child.pug", true, false)]
        [TestCase("include", "Child.pug", "Child.pug", false, false)]
        [TestCase("include", "Child.template", "Child.template", false, true)]
        [TestCase("include", ".Child", ".Child", false, true)]
        [TestCase("include", "Child.", "Child..pug", false, false)]
        [TestCase("extends", "Child", "Child.pug", false, false)]
        [TestCase("extends", @"Shared.v1\Child", "Shared.v1/Child.pug", false, false)]
        [TestCase("extends", "Child", "Child.pug", true, false)]
        [TestCase("include:plain", "Child", "Child.pug", false, true)]
        [TestCase("include:plain", "Child.txt", "Child.txt", false, true)]
        public static void TryForDirective_ShouldResolveReferencePathExtensions
        (
            string directive,
            string referencePath,
            string expectedPath,
            bool absolute,
            bool literal
        )
        {
            SourceDocument entry = new("Entry.pug", Path.GetFullPath("Views/Entry.pug"));
            DiagnosticBag diagnostics = new();
            CompositionRequest request = new
            (
                new TemplateReference(entry),
                diagnostics
            );
            if (absolute)
                referencePath = Path.GetFullPath(Path.Combine("Views", referencePath));
            SourceSpan span = new(entry, new SourceLocation(1, 1), new SourceLocation(1, 20));
            CompositionDirective reference = directive switch
            {
                "include" => new IncludeToken { Value = referencePath, SourceSpan = span },
                "include:plain" => new IncludePathToken { Value = referencePath, SourceSpan = span },
                _ => new ExtendsToken { Value = referencePath, SourceSpan = span }
            };

            Assert.That(request.TryForDirective(reference, out CompositionRequest? referenced), Is.True);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        referenced!.Source.Document,
                        Is.EqualTo
                        (
                            new SourceDocument
                            (
                                Path.GetFileName(expectedPath),
                                Path.GetFullPath(Path.Combine("Views", expectedPath))
                            )
                        )
                    );
                    Assert.That(referenced.Source.IsLiteral, Is.EqualTo(literal));
                    Assert.That(diagnostics, Is.Empty);
                }
            );
        }
    }
}
