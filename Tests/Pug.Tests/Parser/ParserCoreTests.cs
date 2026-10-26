/********************************************************************************
* ParserCoreTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

using Moq;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Compilation;
    using Composition;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ParserCoreTests
    {
        #region Private

        private static EosToken CreateOwner(SourceDocument? document = null) => new()
        {
            SourceSpan = new
            (
                document,
                new SourceLocation(2, 3),
                new SourceLocation(2, 7)
            )
        };

        private static Document? Parse(string template, out DiagnosticBag diagnostics)
        {
            using StringReader source = new(template);
            return Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory), out diagnostics);
        }

        private static Document? Parse(ComposedTemplate template, out DiagnosticBag diagnostics, CancellationToken cancellationToken = default)
        {
            diagnostics = [.. template.Diagnostics];
            return Parser.Parse(template, diagnostics, cancellationToken);
        }

        #endregion

        [Test]
        public static void Consume_ShouldReportMissingTokenDiagnosticBeforeParsingStarts()
        {
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            Assert.That(parser.ParseWithRecovery(static current => current.Consume<TagToken>()), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ToReadOnlyList()[0].Location, Is.Null);
                    Assert.That(diagnostics.ToReadOnlyList()[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Document, Is.Null);
                }
            );
        }

        [Test]
        public static void Expected_ShouldUseOwnerSourceBeforeCursorStarts()
        {
            SourceDocument document = new("Owner.pug");
            EosToken owner = CreateOwner(document);
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            EosToken? result = parser.ParseWithRecovery
            (
                current =>
                {
                    current.Expected<TagToken>(owner);
                    return owner;
                }
            );
            Assert.That(result, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ToReadOnlyList()[0].Location, Is.EqualTo(owner.SourceSpan.End));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Document, Is.SameAs(document));
                }
            );
        }

        // The previous end-of-stream token supplies the location, while its missing document falls back to the owner.
        [Test]
        public static void Expected_ShouldCombinePreviousLocationWithOwnerDocument()
        {
            SourceDocument ownerDocument = new("Owner.pug");
            EosToken owner = CreateOwner(ownerDocument);
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);
            parser.Parse();

            EosToken? result = parser.ParseWithRecovery
            (
                current =>
                {
                    current.Expected<TagToken>(owner);
                    return owner;
                }
            );
            Assert.That(result, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.ToReadOnlyList()[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostics.ToReadOnlyList()[0].Document, Is.SameAs(ownerDocument));
                }
            );
        }

        [Test]
        public static void ParseRequiredBody_ShouldReportMissingIndentation()
        {
            EosToken owner = CreateOwner();
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            Assert.That(parser.ParseWithRecovery(current => current.ParseRequiredBody(owner)), Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.ToReadOnlyList()[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
        }

        [Test]
        public static void ConsumeRequiredIndent_ShouldReportMissingIndentation()
        {
            EosToken owner = CreateOwner();
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            EosToken? result = parser.ParseWithRecovery
            (
                current =>
                {
                    current.ConsumeRequiredIndent(owner);
                    return owner;
                }
            );
            Assert.That(result, Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.ToReadOnlyList()[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
        }

        [Test]
        public static void ParseTextBody_ShouldReturnEmptyBlockBeforeParsingStarts()
        {
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(tokens, new DiagnosticBag());

            Assert.That(parser.ParseTextBody(TextMode.Inline), Is.SameAs(Block.Empty));
        }

        // Adjacent unindented text statements must remain sibling outputs rather than one combined text body.
        [Test]
        public static void Parse_ShouldKeepAdjacentTextStatementsSeparate()
        {
            Document? document = Parse("| first\n| second", out DiagnosticBag diagnostics);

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

        [Test]
        public static void ParseInterpolated_ShouldRejectEmptyElement()
        {
            SourceDocument document = new("Owner.pug");
            StartTagInterpolationToken start = new()
            {
                SourceSpan = new
                (
                    document,
                    new SourceLocation(1, 1),
                    new SourceLocation(1, 3)
                )
            };
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            Assert.That(parser.ParseWithRecovery(current => ElementNode.ParseInterpolated(current, start)), Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.ToReadOnlyList()[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
        }

        [Test]
        public static void Parse_ShouldRejectUnsupportedElementToken()
        {
            SourceDocument document = new("Owner.pug");
            EosToken unsupported = CreateOwner(document);
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            DiagnosticBag diagnostics = new();
            Parser parser = new(tokens, diagnostics);

            Assert.That(parser.ParseWithRecovery(current => ElementNode.Parse(current, unsupported)), Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.ToReadOnlyList()[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
        }

        // The lexer accepts a standalone else token, so the root parser owns rejecting it here.
        [Test]
        public static void Parse_ShouldRejectUnsupportedRootToken()
        {
            using StringReader source = new("else");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Assert.That(tokens.IsValid, Is.True);

            Assert.That(Parse(tokens, out DiagnosticBag diagnostics), Is.Null);
            Assert.That(diagnostics.ErrorCount, Is.EqualTo(1));
            Assert.That(diagnostics.Single().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
        }

        [Test]
        public static void Parse_ShouldReportUnexpectedTokenDiagnosticAfterEndOfSource()
        {
            SourceDocument document = new("Trailing.pug");
            EosToken trailing = CreateOwner(document);
            ComposedTemplate source = new([new EosToken { SourceSpan = new(null, new(1, 1), new(1, 1)) }, trailing], [], [], []);

            Assert.That(Parse(source, out DiagnosticBag diagnostics), Is.Null);
            SourceDiagnostic diagnostic = diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(EosToken))));
                    Assert.That(diagnostic.Location, Is.EqualTo(trailing.SourceSpan.Start));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                }
            );
        }

        // An unmatched root outdent and a token after EOS fail the two final checks.
        // Neither failure should inspect later token storage.
        [TestCase(false)]
        [TestCase(true)]
        public static void Parse_ShouldStopReadingTokensAfterTerminalFailure(bool afterEndOfSource)
        {
            int unreadIndex = afterEndOfSource ? 2 : 1;
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(unreadIndex + 1);
            tokens.Setup(value => value[0]).Returns(afterEndOfSource ? CreateOwner() : new OutdentToken { Width = 0, SourceSpan = default });
            if (afterEndOfSource)
                tokens.Setup(value => value[1]).Returns(CreateOwner());
            tokens.Setup(value => value[unreadIndex]).Throws(new InvalidOperationException("Token storage failed"));
            ComposedTemplate source = new(tokens.Object, [], [], []);

            Document? document = Parse(source, out DiagnosticBag diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document, Is.Null);
                    Assert.That(diagnostics, Has.Count.EqualTo(1));
                }
            );
            tokens.Verify(value => value[unreadIndex], Times.Never);
        }

        [Test]
        public static void Parse_ShouldPreserveExistingErrorsWhenSkippingKnownDamage()
        {
            SourceDocument document = new("Damaged.pug");
            SourceDiagnostic diagnostic = new("Already diagnosed", SourceDiagnosticSeverity.Error, new SourceLocation(2, 3), document) { Origin = SourceDiagnosticOrigin.Lexer };
            ComposedTemplate source = new
            (
                [new ErrorToken { SourceSpan = new(document, new(2, 3), new(2, 4)) }, CreateOwner(document)],
                [],
                [diagnostic],
                []
            );

            Assert.That(Parse(source, out DiagnosticBag diagnostics), Is.Null);
            Assert.That(diagnostics, Is.EqualTo(new[] { diagnostic }));
        }

        [Test]
        public static void Parse_ShouldPermitSourceWithOnlyWarnings()
        {
            SourceDiagnostic warning = new("Warning", SourceDiagnosticSeverity.Warning);
            ComposedTemplate source = new([new EosToken { SourceSpan = default }], [], [warning], []);

            Assert.That(Parse(source, out DiagnosticBag diagnostics), Is.Not.Null);
            Assert.That(diagnostics, Is.EqualTo(new[] { warning }));
        }

        [Test]
        public static void Parse_ShouldThrowOperationCanceledExceptionForPreCanceledToken()
        {
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(1);
            tokens.Setup(value => value[0]).Returns(new EosToken { SourceSpan = default });
            ComposedTemplate source = new(tokens.Object, [], [], []);
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => Parse(source, out _, cancellationToken)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            tokens.Verify(value => value[It.IsAny<int>()], Times.Never);
        }

        [Test]
        public static void Parse_ShouldInferHtmlDocTypeFromStaticHtmlFirstContentNode()
        {
            Document? document = Parse("\nusing System\n\nhtml", out DiagnosticBag diagnostics);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document!.DocType, Is.SameAs(DocType.Html));
                    Assert.That(document.Body.Nodes, Has.Count.EqualTo(1));
                    Assert.That(document.Body.Nodes[0], Is.TypeOf<ElementNode>());
                }
            );
        }

        [TestCase("div")]
        [TestCase("// Visible")]
        [TestCase("//- Silent")]
        [TestCase("| text")]
        [TestCase("- var value = 1;")]
        public static void Parse_ShouldNotInferDocTypeFromNonHtmlFirstContentNode(string first)
        {
            Document? document = Parse(first + "\nhtml", out DiagnosticBag diagnostics);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.Null);
        }

        [Test]
        public static void Parse_ShouldNotInferDocTypeFromDynamicFirstContentNode()
        {
            Document? document = Parse("#{tagName}", out DiagnosticBag diagnostics);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.Null);
        }

        [Test]
        public static void Parse_ShouldPreferDeclaredDocTypeOverHtmlRoot()
        {
            Document? document = Parse("doctype xml\nhtml", out DiagnosticBag diagnostics);

            Assert.That(diagnostics, Is.Empty);
            Assert.That(document, Is.Not.Null);

            Assert.That(document!.DocType, Is.SameAs(DocType.Xml));
        }

        [Test]
        public static void DocumentType_ShouldBeInitializedBeforeParsing()
        {
            using StringReader source = new("doctype xml\nimg Body");
            ComposedTemplate template = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(template, new DiagnosticBag());

            Assert.That(parser.DocumentType, Is.SameAs(DocType.Xml));
        }

        // Inheritance prepends descendant mixins ahead of the root declaration token. XML mode
        // must already apply when their bodies are parsed, including HTML void names with content.
        [Test]
        public static void Parse_ShouldAllowHtmlVoidElementContentInMixinBeforeXmlDoctype()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                layoutDocument = new("Layout.pug", Path.GetFullPath("Layout.pug"));
            using StringReader entry = new("extends Layout.pug\nmixin image()\n  img Body");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(layoutDocument)).Returns(() => new StringReader("doctype xml\nhtml"));
            ComposedTemplate template = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);

            Document? document = Parse(template, out DiagnosticBag diagnostics);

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
