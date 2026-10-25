/********************************************************************************
* ParserCoreTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

using Moq;
using NUnit.Framework;

namespace Pug.Parser.Tests
{
    using Compilation;
    using Composition;
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ParserCoreTests
    {
        private static EosToken CreateOwner(SourceDocument? document = null) => new()
        {
            SourceSpan = new
            (
                document,
                new SourceLocation(2, 3),
                new SourceLocation(2, 7)
            )
        };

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
            using StringReader source = new("| first\n| second");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);

            Document document = Parser.Parse(tokens);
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

            Assert.Throws<SourceException>(() => Parser.Parse(tokens));
        }

        [Test]
        public static void Parse_ShouldReportUnexpectedTokenDiagnosticAfterEndOfSource()
        {
            SourceDocument document = new("Trailing.pug");
            EosToken trailing = CreateOwner(document);
            ComposedTemplate source = new([new EosToken { SourceSpan = new(null, new(1, 1), new(1, 1)) }, trailing], [], [], []);

            SourceException exception = Assert.Throws<SourceException>(() => Parser.Parse(source))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(EosToken))));
                    Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(trailing.SourceSpan.Start));
                    Assert.That(exception.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(exception.Diagnostics[0].Document, Is.SameAs(document));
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
            DiagnosticBag diagnostics = new();

            Document? document = Parser.Parse(source, diagnostics);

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

            SourceException exception = Assert.Throws<SourceException>(() => Parser.Parse(source))!;

            Assert.That(exception.Diagnostics, Is.EqualTo(new[] { diagnostic }));
        }

        [Test]
        public static void Parse_ShouldPermitSourceWithOnlyWarnings()
        {
            SourceDiagnostic warning = new("Warning", SourceDiagnosticSeverity.Warning);
            ComposedTemplate source = new([new EosToken { SourceSpan = default }], [], [warning], []);

            Assert.That(Parser.Parse(source), Is.Not.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Parse_ShouldThrowOperationCanceledExceptionForPreCanceledToken(bool useCallerDiagnostics)
        {
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(1);
            tokens.Setup(value => value[0]).Returns(new EosToken { SourceSpan = default });
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () =>
                {
                    if (useCallerDiagnostics)
                        Parser.Parse(source, diagnostics, cancellationToken);
                    else
                        Parser.Parse(source, cancellationToken);
                }
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
            tokens.Verify(value => value[It.IsAny<int>()], Times.Never);
        }

        [Test]
        public static void Parse_ShouldInferHtmlDocTypeFromStaticHtmlFirstContentNode()
        {
            using StringReader source = new("\nusing System\n\nhtml");

            Document document = Parser.Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document.DocType, Is.SameAs(DocType.Html));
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
            using StringReader source = new(first + "\nhtml");

            Document document = Parser.Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory));

            Assert.That(document.DocType, Is.Null);
        }

        [Test]
        public static void Parse_ShouldNotInferDocTypeFromDynamicFirstContentNode()
        {
            using StringReader source = new("#{tagName}");

            Document document = Parser.Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory));

            Assert.That(document.DocType, Is.Null);
        }

        [Test]
        public static void Parse_ShouldPreferDeclaredDocTypeOverHtmlRoot()
        {
            using StringReader source = new("doctype xml\nhtml");

            Document document = Parser.Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory));

            Assert.That(document.DocType, Is.SameAs(DocType.Xml));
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

            Document document = Parser.Parse(template);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document.DocType, Is.SameAs(DocType.Xml));
                    Assert.That(document.Body.Nodes[0], Is.TypeOf<MixinDeclarationNode>());
                    Assert.That(document.Body.Nodes[1], Is.TypeOf<DoctypeNode>());
                }
            );
            sourceFactory.Verify(factory => factory(layoutDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

    }
}
