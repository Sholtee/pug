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
    using Lexer;

    [TestFixture]
    internal sealed class TokenizedTemplateTests
    {
        private static TokenizedTemplate Create(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            return TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
        }

        private static string Render(TokenizedTemplate template) => TokenWriter.Stringify(template.GetBody());

        [TestCase("")]
        [TestCase("p Body")]
        [TestCase("\n//- Comment\np Body")]
        [TestCase("\n//- Comment\n")]
        public static void Create_ShouldPreserveLexerTokensWithoutPreamble(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            Token[] expected = [.. Lexer.Tokenize(source, new DiagnosticBag())];

            TokenizedTemplate template = Create(text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.GetBody(), Is.EqualTo(expected));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }

        [TestCase("doctype", "")]
        [TestCase("using System\n\ndoctype xml\np Body", "xml")]
        public static void Create_ShouldRetainDeclaredDoctypeInTokenStream(string input, string value)
        {
            TokenizedTemplate template = Create(input);
            DoctypeToken declaration = template.Tokens.OfType<DoctypeToken>().Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.DeclaredDoctype, Is.SameAs(declaration));
                    Assert.That(template.DeclaredDoctype!.Value, Is.EqualTo(value));
                    Assert.That(template.GetBody().OfType<DoctypeToken>().Single(), Is.SameAs(declaration));
                }
            );
        }

        // Header extraction records normalized distinct imports and removes their preamble trivia from the body.
        [Test]
        public static void Create_ShouldCanonicalizePreambleImports()
        {
            TokenizedTemplate template = Create("\n//- Before\nusing  System . Text  \n//- Between\nusing global::System . IO\nusing System.Text\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings.Select(static name => name.ToFullString()), Is.EquivalentTo((string[]) ["System.Text", "global::System.IO"]));
                    Assert.That(template.GetBody()[0], Is.TypeOf<TagToken>());
                    Assert.That(template.GetBody().OfType<UsingToken>(), Is.Empty);
                    Assert.That(template.GetBody().OfType<SilentCommentToken>(), Is.Empty);
                    Assert.That(template.Extends, Is.Null);
                }
            );
        }


        // Once extends is recognized as a header, adjacent preamble trivia is not part of the body.
        [TestCase("")]
        [TestCase("using System.Text\n")]
        public static void Create_ShouldExtractExtendsPreamble(string usings)
        {
            TokenizedTemplate template = Create(usings + "\n//- Before\nextends Layout.pug\n//- After\n\np Body");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Not.Null);
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.GetBody()[0], Is.TypeOf<TagToken>());
                    Assert.That(template.GetBody().OfType<ExtendsToken>(), Is.Empty);
                    Assert.That(template.GetBody().OfType<SilentCommentToken>(), Is.Empty);
                }
            );
        }

        [TestCase("using System.Text")]
        [TestCase("using System.Text\n//- Comment\n")]
        [TestCase("extends Layout.pug")]
        [TestCase("using System.Text\nextends Layout.pug\n//- Comment\n")]
        public static void Create_ShouldRetainSingleEndTokenForPreambleOnly(string text)
        {
            TokenizedTemplate template = Create(text);

            Assert.That(template.GetBody().Single(), Is.TypeOf<EosToken>());
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_ShouldLeaveLateExtendsInBody(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "extends Layout.pug");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends, Is.Null);
                    Assert.That(template.GetBody().OfType<ExtendsToken>().Single().Value, Is.EqualTo("Layout.pug"));
                }
            );
        }

        [TestCase("p Body\n")]
        [TestCase("// Visible\n")]
        public static void Create_ShouldKeepLateUsingAsTag(string prefix)
        {
            TokenizedTemplate template = Create(prefix + "using System.Text");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.GetBody().OfType<TagToken>().Select(static tag => tag.Value), Does.Contain("using"));
                }
            );
        }

        // The inheritance header ends preamble recognition, so later directives are ordinary body content.
        [TestCase("using System.Text", typeof(TagToken))]
        [TestCase("extends Other.pug", typeof(ExtendsToken))]
        public static void Create_ShouldKeepContentAfterExtendsInBody(string text, Type tokenType)
        {
            TokenizedTemplate template = Create("extends Layout.pug\n//- Comment\n" + text);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.Value, Is.EqualTo("Layout.pug"));
                    Assert.That(template.Usings, Is.Empty);
                    Assert.That(template.GetBody()[0], Is.TypeOf(tokenType));
                }
            );
        }

        [Test]
        public static void Create_ShouldPreserveSourceSpansAfterPreambleRemoval()
        {
            SourceDocument document = new("LogicalPage.pug", Path.GetFullPath("Page.pug"));
            using SourceReader source = new(new StringReader("using System.Text\nextends Layout.pug\np Body"), document);

            TokenizedTemplate template = TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.Extends!.SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.Extends.SourceSpan.Start, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(template.GetBody()[0].SourceSpan.Document, Is.SameAs(document));
                    Assert.That(template.GetBody()[0].SourceSpan.Start, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(template.GetBody()[0].SourceSpan.End, Is.EqualTo(new SourceLocation(3, 2)));
                    Assert.That(template.GetBody()[template.GetBody().Count - 1], Is.TypeOf<EosToken>());
                }
            );
        }

        [Test]
        public static void Create_ShouldPropagateCancellation()
        {
            CancellationToken cancellation = new(canceled: true);
            using SourceReader source = new(new StringReader("using System.Text\np Body"));

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => TokenizedTemplate.Create(source, new DiagnosticBag(), null, cancellation))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void Create_ShouldReportAllInvalidImports()
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader("using System..Text\nusing System.Linq\nusing\np Body"), document);

            DiagnosticBag diagnostics = new();
            TokenizedTemplate template = TokenizedTemplate.Create(source, diagnostics, null, CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        template.Diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo(new[] { new SourceLocation(1, 14), new SourceLocation(3, 6) })
                    );
                    Assert.That
                    (
                        template.Diagnostics.Select(static diagnostic => diagnostic.Message),
                        Is.EqualTo
                        (
                            new[]
                            {
                                Properties.Resources.UsingToken_InvalidNamespace,
                                string.Format(Properties.Resources.Culture, Properties.Resources.KeywordValueToken_MissingValue, "using")
                            }
                        )
                    );
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(document));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(DiagnosticOrigin.Lexer));
                }
            );
        }

        [TestCase("extends Base.pug\nextends Other.pug", 2, 1)]
        [TestCase("p Before\nextends Other.pug", 2, 1)]
        [TestCase("block content\n  p Child\nextends Other.pug", 3, 1)]
        public static void Create_ShouldReportMisplacedExtends(string input, int line, int column)
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader(input), document);
            DiagnosticBag diagnostics = new();

            TokenizedTemplate template = TokenizedTemplate.Create(source, diagnostics, null, CancellationToken.None);
            Diagnostic diagnostic = template.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics));
                    Assert.That(diagnostic.Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_InvalidExtends));
                    Assert.That(diagnostic.Code, Is.EqualTo("PUG024"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        [Test]
        public static void Create_ShouldReportEveryMisplacedExtends()
        {
            TokenizedTemplate template = Create("extends Base.pug\nextends Other.pug\nextends Last.pug");

            Assert.That
            (
                template.Diagnostics.Select(static diagnostic => diagnostic.Location),
                Is.EqualTo(new[] { new SourceLocation(2, 1), new SourceLocation(3, 1) })
            );
        }

        [TestCase("?", 1, 1)]
        [TestCase("using", 1, 6)]
        [TestCase("using System.Text\np Valid\nif", 3, 3)]
        [TestCase("extends Base.pug\nif", 2, 3)]
        [TestCase("extends Base.pug\nblock content\n  extends Other.pug", 3, 3)]
        public static void Create_ShouldRetainLexerDiagnostics(string input, int line, int column)
        {
            SourceDocument document = new("Invalid.pug");
            using SourceReader source = new(new StringReader(input), document);

            TokenizedTemplate template = TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
            Diagnostic diagnostic = template.Diagnostics.Single();

            using SourceReader expectedSource = new(new StringReader(input), document);
            DiagnosticBag expectedDiagnostics = new();
            _ = Lexer.Tokenize(expectedSource, expectedDiagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(expectedDiagnostics));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostic.Document, Is.SameAs(document));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(line, column)));
                }
            );
        }

        [TestCase("block content\n  main\n    p Body\nfooter", "main\n  p Body\nfooter\n")]
        [TestCase("main\n  block outer\n    section\n      block inner\n        p Body\nfooter", "main\n  section\n    p Body\nfooter\n")]
        [TestCase("block outer\n  block inner\np After", "p After\n")]
        [TestCase("p Before\nblock content\np After", "p Before\n\np After\n")]
        public static void GetBody_ShouldNormalizeBlockBodies(string source, string expected) =>
            Assert.That(Render(Create(source)), Is.EqualTo(expected));

        [Test]
        public static void GetBody_ShouldRemainUsableAfterCanceledNormalization()
        {
            const string c_source = "block content\n  p Body";
            const string c_expected = "p Body\n";
            TokenizedTemplate template = Create(c_source);
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => template.GetBody(cancellation))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
                    Assert.That(Render(template), Is.EqualTo(c_expected));
                }
            );
        }

    }
}
