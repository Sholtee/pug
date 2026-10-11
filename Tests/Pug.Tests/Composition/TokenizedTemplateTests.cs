/********************************************************************************
* TokenizedTemplateTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Exceptions;
    using Lexer;

    [TestFixture]
    internal sealed class TokenizedTemplateTests
    {
        private static TokenizedTemplate Create(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            return TokenizedTemplate.Create(source, null, CancellationToken.None);
        }

        [TestCase("")]
        [TestCase("p Body")]
        [TestCase("\n//- Comment\np Body")]
        [TestCase("\n//- Comment\n")]
        public static void Create_WithoutPreambleShouldPreserveAllLexerTokens(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            Token[] expected = [.. Lexer.Tokenize(source, new DiagnosticBag())];

            TokenizedTemplate template = Create(text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Body, Is.EqualTo(expected));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }

        [Test]
        public static void Create_ShouldNormalizePreambleUsingsInSourceOrderWithoutDeduplicating()
        {
            TokenizedTemplate template = Create("\n//- Before\nusing  System . Text  \n//- Between\nusing global::System . IO\nusing System.Text\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static name => name.ToFullString()), Is.EqualTo((string[]) ["System.Text", "global::System.IO", "System.Text"]));
                    Assert.That(template.Body[0], Is.TypeOf<TagToken>());
                    Assert.That(template.Body.OfType<UsingToken>(), Is.Empty);
                    Assert.That(template.Body.OfType<SilentCommentToken>(), Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }

        [TestCase("")]
        [TestCase("using System.Text\n")]
        public static void Create_ShouldExtractExtendsAndRemoveSurroundingPreambleTrivia(string usings)
        {
            TokenizedTemplate template = Create(usings + "\n//- Before\nextends Layout.pug\n//- After\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Not.Null);
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.Body[0], Is.TypeOf<TagToken>());
                    Assert.That(template.Body.OfType<ExtendsToken>(), Is.Empty);
                    Assert.That(template.Body.OfType<SilentCommentToken>(), Is.Empty);
                }
            );
        }

        [TestCase("using System.Text")]
        [TestCase("using System.Text\n//- Comment\n")]
        [TestCase("extends Layout.pug")]
        [TestCase("using System.Text\nextends Layout.pug\n//- Comment\n")]
        public static void Create_WithPreambleOnlyShouldRetainOneEndOfSourceToken(string text)
        {
            TokenizedTemplate template = Create(text);

            Assert.That(template.Body.Single(), Is.TypeOf<EosToken>());
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_AfterOrdinaryContentShouldLeaveExtendsInBody(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "extends Layout.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Null);
                    Assert.That(template.Body.OfType<ExtendsToken>().Single().Value, Is.EqualTo("Layout.pug"));
                }
            );
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_AfterOrdinaryContentShouldKeepUsingAsOrdinaryTag(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "using System.Text");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.Body.OfType<TagToken>().Any(static tag => tag.Value == "using"), Is.True);
                }
            );
        }

        [TestCase("using System.Text", typeof(TagToken))]
        [TestCase("extends Other.pug", typeof(ExtendsToken))]
        public static void Create_AfterExtendsShouldKeepFollowingContentInBody(string text, Type tokenType)
        {
            TokenizedTemplate template = Create("extends Layout.pug\n//- Comment\n" + text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.Body[0], Is.TypeOf(tokenType));
                }
            );
        }

        [Test]
        public static void Create_ShouldPreserveDocumentAndLocationsAfterRemovingPreamble()
        {
            SourceDocument document = new("LogicalPage.pug", Path.GetFullPath("Page.pug"));
            using SourceReader source = new(new StringReader("using System.Text\nextends Layout.pug\np Body"), document);

            TokenizedTemplate template = TokenizedTemplate.Create(source, null, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.Extends.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(template.Body[0].SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.Body[0].SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(template.Body[0].SourceSpan.End, Is.EqualTo(new SourceLocation(3, 2)));
                    Assert.That(template.Body[template.Body.Count - 1], Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Create_ShouldPropagateCancellation()
        {
            CancellationToken cancellation = new(canceled: true);
            using SourceReader source = new(new StringReader("using System.Text\np Body"));

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => TokenizedTemplate.Create(source, null, cancellation))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void Create_ShouldReportEachInvalidImportBeforeRejectingSource()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("using System..Text\nusing System.Linq\nusing\np Body"), document);

            SourceException exception = Assert.Throws<SourceException>(() => TokenizedTemplate.Create(source, null, CancellationToken.None))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        exception.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(1, 14), new SourceLocation(3, 6) })
                    );
                    Assert.That
                    (
                        exception.Diagnostics.Select(static diagnostic => diagnostic.Message),
                        Is.EqualTo
                        (
                            new[]
                            {
                                Properties.Resources.UsingToken_InvalidNamespace,
                                string.Format(Properties.Resources.Culture, Properties.Resources.KeywordValueToken_MissingValue, "using")
                            }
                        )
                    );
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(document));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Lexer));
                }
            );
        }

        [TestCase("?", 1, 1)]
        [TestCase("using", 1, 6)]
        [TestCase("using System.Text\np Valid\nif", 3, 3)]
        [TestCase("extends Base.pug\nif", 2, 3)]
        public static void Create_ShouldThrowSourceExceptionWithLexerDiagnostics(string input, int line, int column)
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader(input), document);

            SourceException exception = Assert.Throws<SourceException>(() => TokenizedTemplate.Create(source, null, CancellationToken.None))!;
            SourceDiagnostic diagnostic = exception.Diagnostics.Single();

            using SourceReader expectedSource = new(new StringReader(input), document);
            DiagnosticBag expectedDiagnostics = new();
            _ = Lexer.Tokenize(expectedSource, expectedDiagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics, Is.EqualTo(expectedDiagnostics.ToReadOnlyList()));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }
    }
}
