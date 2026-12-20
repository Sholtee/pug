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

        private static bool TryParse(string template, out DiagnosticBag diagnostics, out Document? document)
        {
            using StringReader source = new(template);
            return TryParse(TemplateComposer.Compose
            (
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(null),
                    new DiagnosticBag()
                )
                {
                    SourceReader = source
                }
            ), out diagnostics, out document);
        }

        private static bool TryParse(ComposedTemplate template, out DiagnosticBag diagnostics, out Document? document, CancellationToken cancellationToken = default)
        {
            diagnostics = [.. template.Diagnostics];
            return Parser.TryParse(template, diagnostics, out document, cancellationToken);
        }

        #endregion

        // Adjacent unindented text statements must remain sibling outputs rather than one combined text body.
        [Test]
        public static void TryParse_ShouldKeepAdjacentTextStatementsSeparate()
        {
            Assert.That(TryParse("| first\n| second", out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);
            Assert.That(document!.Body.Nodes, Has.Count.EqualTo(2));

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
            Assert.That(TryParse($"{marker} model.Value\np After", out DiagnosticBag diagnostics, out Document? document), Is.True);
            Assert.That(document!.Body.Nodes, Has.Count.EqualTo(2));

            TextNode expression = (TextNode) document.Body.Nodes[0];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Is.Empty);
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
                new TemplateCompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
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

            Assert.That(TryParse(tokens, out DiagnosticBag diagnostics, out Document? result), Is.False);
            Assert.That(result, Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.Single().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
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
                () => TryParse(source, out _, out _, cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            tokens.Verify(value => value[It.IsAny<int>()], Times.Never);
        }

        [TestCase("\nusing System\n\nhtml", 1)]
        [TestCase("mixin first()\n  p First\nmixin second()\n  p Second\nhtml", 3)]
        public static void TryParse_ShouldInferHtmlDocTypeFromStaticHtmlFirstContentNode(string template, int nodeCount)
        {
            Assert.That(TryParse(template, out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document!.DocType, Is.SameAs(DocType.Html));
                    Assert.That(document.Body.Nodes, Has.Count.EqualTo(nodeCount));
                    Assert.That(document.Body.Nodes[^1], Is.TypeOf<ElementNode>());
                }
            );
        }

        [TestCase("div")]
        [TestCase("// Visible")]
        [TestCase("//- Silent")]
        [TestCase("| text")]
        [TestCase("- var value = 1;")]
        [TestCase("mixin heading()\n  h1 Title\n+heading()")]
        [TestCase("mixin heading()\n  h1 Title\n//- Silent")]
        public static void TryParse_ShouldNotInferDocTypeFromNonHtmlFirstContentNode(string first)
        {
            Assert.That(TryParse(first + "\nhtml", out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.Null);
        }

        [Test]
        public static void TryParse_ShouldNotInferDocTypeFromHtmlInsideMixin()
        {
            Assert.That(TryParse("mixin page()\n  html", out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document!.DocType, Is.Null);
        }

        [TestCase("#{tagName}")]
        [TestCase("#{\"html\"}")]
        [TestCase("mixin page()\n  p Body\n#{\"html\"}")]
        [TestCase("mixin page()\n  p Body\n#{(\"html\")}")]
        public static void TryParse_ShouldNotInferDocTypeFromDynamicFirstContentNode(string template)
        {
            Assert.That(TryParse(template, out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.Null);
        }

        [Test]
        public static void TryParse_ShouldPreferDeclaredDocTypeOverHtmlRoot()
        {
            Assert.That(TryParse("doctype xml\nhtml", out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.SameAs(DocType.Xml));
        }

        // Inheritance prepends descendant mixins ahead of the root declaration token. XML mode
        // must already apply when their bodies are parsed, including HTML void names with content.
        [Test]
        public static void TryParse_ShouldAllowHtmlVoidElementContentInMixinBeforeXmlDoctype()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug"));
            using StringReader entry = new("extends Layout.pug\nmixin image()\n  img Body");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("doctype xml\nhtml"));
            ComposedTemplate template = TemplateComposer.Compose
            (
                new TemplateCompositionContext(sourceFactory.Object, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(entryDocument),
                    new DiagnosticBag()
                )
                {
                    SourceReader = entry
                }
            );

            Assert.That(TryParse(template, out DiagnosticBag diagnostics, out Document? document), Is.True);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document!.DocType, Is.SameAs(DocType.Xml));
                    Assert.That(document.Body.Nodes[0], Is.TypeOf<MixinDeclarationNode>());
                    Assert.That(document.Body.Nodes[1], Is.TypeOf<DoctypeNode>());
                }
            );
            sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

    }
}
