/********************************************************************************
* ParserCoreTests.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Threading;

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
            Parser parser = new(tokens);

            SourceException exception = Assert.Throws<SourceException>(() => parser.Consume<TagToken>())!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(default(SourceLocation)));
                    Assert.That(exception.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(exception.Diagnostics[0].Document, Is.Null);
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
            Parser parser = new(tokens);

            SourceException exception = Assert.Throws<SourceException>(() => parser.Expected<TagToken>(owner))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(owner.SourceSpan.End));
                    Assert.That(exception.Diagnostics[0].Document, Is.SameAs(document));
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
            Parser parser = new(tokens);
            parser.Parse();

            SourceException exception = Assert.Throws<SourceException>(() => parser.Expected<TagToken>(owner))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(exception.Diagnostics[0].Document, Is.SameAs(ownerDocument));
                }
            );
        }

        [Test]
        public static void ParseRequiredBody_ShouldReportMissingIndentation()
        {
            EosToken owner = CreateOwner();
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(tokens);

            Assert.Throws<SourceException>(() => parser.ParseRequiredBody(owner));
        }

        [Test]
        public static void ConsumeRequiredIndent_ShouldReportMissingIndentation()
        {
            EosToken owner = CreateOwner();
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(tokens);

            Assert.Throws<SourceException>(() => parser.ConsumeRequiredIndent(owner));
        }

        [Test]
        public static void ParseTextBody_ShouldReturnEmptyBlockBeforeParsingStarts()
        {
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(tokens);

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
            Parser parser = new(tokens);

            Assert.Throws<SourceException>(() => ElementNode.ParseInterpolated(parser, start));
        }

        [Test]
        public static void Parse_ShouldRejectUnsupportedElementToken()
        {
            SourceDocument document = new("Owner.pug");
            EosToken unsupported = CreateOwner(document);
            using StringReader source = new("");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            Parser parser = new(tokens);

            Assert.Throws<SourceException>(() => ElementNode.Parse(parser, unsupported));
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

        [Test]
        public static void Parse_ShouldPreserveExistingErrorsWhenRejectedBeforeParsing()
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

        [Test]
        public static void Parse_ShouldThrowOperationCanceledExceptionForPreCanceledToken()
        {
            using StringReader source = new("p Text");
            ComposedTemplate tokens = TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory);
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => Parser.Parse(tokens, cancellationToken))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }

        [Test]
        public static void Parse_ShouldInferHtmlDocTypeFromStaticHtmlFirstContentNode()
        {
            using StringReader source = new("\nusing System\n\nhtml");

            Document document = Parser.Parse(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory));

            Assert.That(document.DocType, Is.SameAs(DocType.Html));
        }

        [Test]
        public static void Parse_ShouldNotInferDocTypeFromNonHtmlFirstContentNode()
        {
            using StringReader source = new("div\nhtml");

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
        public static void DocumentType_ShouldThrowInvalidOperationExceptionWhenSetTwice()
        {
            using StringReader source = new(string.Empty);
            Parser parser = new(TemplateComposer.Compose(null, source, CompilationOptions.Default.SourceFactory))
            {
                DocumentType = DocType.Html
            };

            Assert.That
            (
                () => parser.DocumentType = DocType.Xml,
                Throws.TypeOf<InvalidOperationException>().With.Message.EqualTo(Resources.Parser_DocumentTypeAlreadySet)
            );
        }
    }
}
