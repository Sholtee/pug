/********************************************************************************
* ParserTests.Core.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Moq;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using CodeAnalysis;
    using Compilation;
    using Composition;
    using Lexer;

    internal sealed partial class ParserTests
    {
        #region Private

        private readonly record struct ParseResult(bool Success, DiagnosticBag Diagnostics, Document? Document)
        {
            public Document AssertSuccess()
            {
                Assert.That(Success, Is.True);
                Assert.That(Diagnostics, Is.Empty);
                Assert.That(Document, Is.Not.Null);
                return Document!;
            }
        }

        private static ParseResult Parse(string template)
        {
            using StringReader source = new(template);
            ComposedTemplate composed = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(null),
                    new DiagnosticBag()
                )
                {
                    SourceReader = source
                }
            );
            return Parse(composed);
        }

        private static ParseResult Parse(ComposedTemplate template, CancellationToken cancellationToken = default)
        {
            DiagnosticBag diagnostics = [.. template.Diagnostics];
            bool success = Parser.TryParse(template, diagnostics, out Document? document, cancellationToken);
            return new ParseResult(success, diagnostics, document);
        }

        #endregion

        // Adjacent unindented text statements must remain sibling outputs rather than one combined text body.
        [Test]
        public static void TryParse_ShouldKeepAdjacentTextStatementsSeparate()
        {
            Document document = Parse("| first\n| second")
                .AssertSuccess();

            Assert.That(document.Body.Nodes, Has.Count.EqualTo(2));

            OutputNode
                first = (OutputNode) document.Body.Nodes[0],
                second = (OutputNode) document.Body.Nodes[1];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((TextNode) first.Content.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"first\""));
                    Assert.That(((TextNode) second.Content.Nodes[0]).Expression.ToFullString(), Is.EqualTo("\"second\""));
                }
            );
        }

        [TestCase("=", true)]
        [TestCase("!=", false)]
        public static void TryParse_ShouldKeepRenderedExpressionsSeparateFromFollowingStatement(string marker, bool mustEscape)
        {
            Document document = Parse($"{marker} model.Value\np After")
                .AssertSuccess();

            Assert.That(document.Body.Nodes, Has.Count.EqualTo(2));

            TextNode expression = (TextNode) document.Body.Nodes[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(expression.Expression.ToFullString(), Is.EqualTo("model.Value"));
                    Assert.That(expression.MustEscape, Is.EqualTo(mustEscape));
                    Assert.That(document.Body.Nodes[1], Is.TypeOf<ElementNode>());
                }
            );
        }

        // The lexer accepts a standalone else token, so the root parser owns rejecting it here.
        [Test]
        public static void TryParse_ShouldRejectUnsupportedRootToken()
        {
            using StringReader source = new("else");
            ComposedTemplate tokens = TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(null),
                    new DiagnosticBag()
                )
                {
                    SourceReader = source
                }
            );
            Assert.That(tokens.IsValid, Is.True);

            ParseResult result = Parse(tokens);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Document, Is.Null);
            Assert.That(result.Diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(result.Diagnostics.Single().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
        }

        [Test]
        public static void TryParse_ShouldThrowOperationCanceledExceptionForPreCanceledToken()
        {
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(1);
            tokens.Setup(value => value[0]).Returns(new EosToken { SourceSpan = default });
            ComposedTemplate source = new(tokens.Object, [], [], []);
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Parse(source, cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            tokens.Verify(value => value[It.IsAny<int>()], Times.Never);
        }

        [TestCase("\nusing System\n\nhtml", 1)]
        [TestCase("//- Silent\nhtml", 2)]
        [TestCase("mixin first()\n  p First\nmixin second()\n  p Second\nhtml", 3)]
        [TestCase("mixin menu()\n  // menu -- desktop\nhtml", 2)]
        [TestCase("mixin heading()\n  h1 Title\n//- Silent\nhtml", 3)]
        public static void TryParse_ShouldInferHtmlDocTypeFromStaticHtmlFirstContentNode(string template, int nodeCount)
        {
            Document document = Parse(template)
                .AssertSuccess();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document.DocType, Is.SameAs(DocType.Html));
                    Assert.That(document.Body.Nodes, Has.Count.EqualTo(nodeCount));
                    Assert.That(document.Body.Nodes[^1], Is.TypeOf<ElementNode>());
                }
            );
        }

        [TestCase("div")]
        [TestCase("// Visible")]
        [TestCase("| text")]
        [TestCase("- var value = 1;")]
        [TestCase("mixin heading()\n  h1 Title\n+heading()")]
        public static void TryParse_ShouldNotInferDocTypeFromNonHtmlFirstContentNode(string first)
        {
            Document document = Parse(first + "\nhtml")
                .AssertSuccess();

            Assert.That(document.DocType, Is.Null);
        }

        [Test]
        public static void TryParse_ShouldNotInferDocTypeFromHtmlInsideMixin()
        {
            Document document = Parse("mixin page()\n  html")
                .AssertSuccess();

            Assert.That(document.DocType, Is.Null);
        }

        [TestCase("#{tagName}")]
        [TestCase("#{\"html\"}")]
        [TestCase("mixin page()\n  p Body\n#{\"html\"}")]
        [TestCase("mixin page()\n  p Body\n#{(\"html\")}")]
        public static void TryParse_ShouldNotInferDocTypeFromDynamicFirstContentNode(string template)
        {
            Document document = Parse(template)
                .AssertSuccess();

            Assert.That(document.DocType, Is.Null);
        }

        [Test]
        public static void TryParse_ShouldPreferDeclaredDocTypeOverHtmlRoot()
        {
            Document document = Parse("doctype xml\nhtml")
                .AssertSuccess();

            Assert.That(document.DocType, Is.SameAs(DocType.Xml));
        }

        [Test]
        public static void TryParse_ShouldApplyLayoutXmlDoctypeToInheritedMixin()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug"));
            using StringReader entry = new("extends Layout.pug\nmixin image()\n  img Body");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("doctype xml\nhtml"));
            ComposedTemplate template = TemplateComposer.Compose
            (
                new CompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(entryDocument),
                    new DiagnosticBag()
                )
                {
                    SourceReader = entry
                }
            );

            Document document = Parse(template)
                .AssertSuccess();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document.DocType, Is.SameAs(DocType.Xml));
                    Assert.That(document.Body.Nodes[0], Is.TypeOf<DoctypeNode>());
                    Assert.That(document.Body.Nodes[1], Is.TypeOf<MixinDeclarationNode>());
                }
            );
            sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

    }
}
