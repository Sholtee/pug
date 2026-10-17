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
        #region Private
        private static TokenizedTemplate Create(string text)
        {
            using SourceReader source = new(new StringReader(text), new SourceDocument("Page.pug"));
            return TokenizedTemplate.Create(source, new DiagnosticBag(), null, CancellationToken.None);
        }

        private static string Render(TokenizedTemplate template)
        {
            using StringWriter output = new() { NewLine = "\n" };
            new TokenWriter(output).Write(template.GetBody());
            return output.ToString();
        }
        #endregion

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
                    Assert.That(template.GetBody(), Is.EqualTo(expected));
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
                    Assert.That(template.GetBody()[0], Is.TypeOf<TagToken>());
                    Assert.That(template.GetBody().OfType<UsingToken>(), Is.Empty);
                    Assert.That(template.GetBody().OfType<SilentCommentToken>(), Is.Empty);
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
        public static void Create_WithPreambleOnlyShouldRetainOneEndOfSourceToken(string text)
        {
            TokenizedTemplate template = Create(text);

            Assert.That(template.GetBody().Single(), Is.TypeOf<EosToken>());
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
                    Assert.That(template.GetBody().OfType<ExtendsToken>().Single().Value, Is.EqualTo("Layout.pug"));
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
                    Assert.That(template.GetBody().OfType<TagToken>().Any(static tag => tag.Value == "using"), Is.True);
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
                    Assert.That(template.GetBody()[0], Is.TypeOf(tokenType));
                }
            );
        }

        [Test]
        public static void Create_ShouldPreserveDocumentAndLocationsAfterRemovingPreamble()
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
        public static void Create_ShouldReportEachInvalidImport()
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
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics.ToReadOnlyList()));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(document));
                    Assert.That(template.Diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Lexer));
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
            SourceDiagnostic diagnostic = template.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(diagnostics.ToReadOnlyList()));
                    Assert.That(diagnostic.Message, Is.EqualTo(Properties.Resources.TemplateTokenReader_InvalidExtends));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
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
            SourceDiagnostic diagnostic = template.Diagnostics.Single();

            using SourceReader expectedSource = new(new StringReader(input), document);
            DiagnosticBag expectedDiagnostics = new();
            _ = Lexer.Tokenize(expectedSource, expectedDiagnostics).ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.IsValid, Is.False);
                    Assert.That(template.Diagnostics, Is.EqualTo(expectedDiagnostics.ToReadOnlyList()));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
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

        [TestCase("p Body", "p Body\n")]
        [TestCase("block content\n  p Body", "p Body\n")]
        public static void GetBody_AfterCancellationShouldRemainUsable(string source, string expected)
        {
            TokenizedTemplate template = Create(source);
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => template.GetBody(cancellation))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
                    Assert.That(Render(template), Is.EqualTo(expected));
                }
            );
        }

        [Test]
        public static void BlockSlot_ShouldPreservePreviouslyPublishedBody()
        {
            TokenizedTemplate
                template = Create("main\n  block content\n    p Default\nfooter"),
                replacement = Create("block content\n  p Child");
            Token[] original = [.. template.GetBody()];

            TokenizedTemplate updated = template.Blocks.Single().Apply(replacement.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(template.GetBody(), Is.EqualTo(original));
                    Assert.That(Render(updated), Is.EqualTo("main\n  p Child\nfooter\n"));
                }
            );
        }

        [TestCase("block", "main\n  section\n    p Child\nfooter\n")]
        [TestCase("append", "main\n  p Root\n  section\n    p Child\nfooter\n")]
        [TestCase("prepend", "main\n  section\n    p Child\n  p Root\nfooter\n")]
        public static void BlockSlot_ShouldApplyOperationWithoutChangingSourceSnapshots(string directive, string expected)
        {
            TokenizedTemplate
                template = Create("main\n  block content\n    p Root\nfooter"),
                operation = Create($"{directive} content\n  section\n    p Child");

            TokenizedTemplate updated = template.Blocks.Single().Apply(operation.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(updated), Is.EqualTo(expected));
                    Assert.That(Render(template), Is.EqualTo("main\n  p Root\nfooter\n"));
                    Assert.That(Render(operation), Is.EqualTo("section\n  p Child\n"));
                }
            );
        }

        [TestCase("append", "block", "p Child\n")]
        [TestCase("prepend", "append", "p Root\np Child\n")]
        [TestCase("append", "prepend", "p Child\np Root\n")]
        public static void BlockSlot_ShouldUseOperationDeclarationMode(string targetDirective, string operationDirective, string expected)
        {
            TokenizedTemplate
                template = Create($"{targetDirective} content\n  p Root"),
                operation = Create($"{operationDirective} content\n  p Child");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo(expected));
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void BlockSlot_ShouldPreserveTargetDeclarationAndTemplateMetadata(string directive)
        {
            TokenizedTemplate
                template = Create("using System.Text\nextends Layout.pug\nblock content\n  p Root"),
                operation = Create($"{directive} content\n  p Child");

            TokenizedTemplate updated = template.Blocks.Single().Apply(operation.Blocks.Single());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(updated.Blocks.Single().Declaration, Is.SameAs(template.Blocks.Single().Declaration));
                    Assert.That(updated.Usings, Is.EqualTo(template.Usings));
                    Assert.That(updated.Extends, Is.SameAs(template.Extends));
                    Assert.That(updated.Diagnostics, Is.EqualTo(template.Diagnostics));
                    Assert.That(updated.IsValid, Is.EqualTo(template.IsValid));
                }
            );
        }

        [TestCase("block", "p Before\np After\n")]
        [TestCase("append", "p Before\np Root\np After\n")]
        [TestCase("prepend", "p Before\np Root\np After\n")]
        public static void BlockSlot_ShouldApplyEmptyOperationBodies(string directive, string expected)
        {
            TokenizedTemplate
                template = Create("p Before\nblock content\n  p Root\np After"),
                operation = Create($"{directive} content");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo(expected));
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void BlockSlot_ShouldPopulateEmptyTargetBodies(string directive)
        {
            TokenizedTemplate
                template = Create("main\n  block content\nfooter"),
                operation = Create($"{directive} content\n  p Child");

            Assert.That(Render(template.Blocks.Single().Apply(operation.Blocks.Single())), Is.EqualTo("main\n  p Child\nfooter\n"));
        }

        [TestCase("append", false, "p Root\np Child\n")]
        [TestCase("prepend", false, "p Child\np Root\n")]
        [TestCase("append", true, "p Child\np Root\n")]
        [TestCase("prepend", true, "p Root\np Child\n")]
        public static void BlockSlot_ShouldRetainEmptyNestedBlocksForLaterReplacement(string directive, bool nestedInTarget, string expected)
        {
            TokenizedTemplate
                template = Create(nestedInTarget ? "block content\n  block nested" : "block content\n  p Root"),
                operation = Create($"{directive} content\n  " + (nestedInTarget ? "p Root" : "block nested")),
                replacement = Create("block nested\n  p Child");

            TokenizedTemplate combined = template.Blocks[0].Apply(operation.Blocks[0]);
            TokenizedTemplate updated = combined.Blocks.Single(static block => block.Declaration.Value == "nested").Apply(replacement.Blocks.Single());

            Assert.That(Render(updated), Is.EqualTo(expected));
        }

        [TestCase("block")]
        [TestCase("append")]
        [TestCase("prepend")]
        public static void BlockSlot_ShouldPropagateCancellation(string directive)
        {
            TokenizedTemplate
                template = Create("block content\n  p Root"),
                operation = Create($"{directive} content\n  p Child");
            CancellationToken cancellation = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>
            (
                () => template.Blocks.Single().Apply(operation.Blocks.Single(), cancellation)
            )!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation));
        }

        [Test]
        public static void IncludeSlot_ShouldReplaceIncludesUsingSlotsFromTheUpdatedSnapshot()
        {
            TokenizedTemplate
                template = Create("using System\nextends Layout.pug\nblock content\n  section\n    include First.pug\n  include Second.pug\np After"),
                first = Create("span First"),
                second = Create("em Second");
            string original = Render(template);

            TokenizedTemplate result = template.Includes[0].Replace(first.GetBody());
            result = result.Includes[0].Replace(second.GetBody());

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(Render(result), Is.EqualTo("section\n  span First\nem Second\np After\n"));
                    Assert.That(result.Includes, Is.Empty);
                    Assert.That(result.Usings, Is.SameAs(template.Usings));
                    Assert.That(result.Extends, Is.SameAs(template.Extends));
                    Assert.That(Render(template), Is.EqualTo(original));
                    Assert.That(template.Includes, Has.Count.EqualTo(2));
                }
            );
        }

        [Test]
        public static void IncludeSlot_ShouldIndexInsertedIncludesInTheNewSnapshot()
        {
            TokenizedTemplate
                template = Create("include First.pug"),
                content = Create("include Nested.pug");

            TokenizedTemplate result = template.Includes[0].Replace(content.GetBody());

            Assert.That(result.Includes.Select(include => ((IncludeToken) include.Declaration).Value), Is.EqualTo(new[] { "Nested.pug" }));
        }

        [Test]
        public static void IncludeSlot_ShouldPropagateCancellation()
        {
            TokenizedTemplate
                template = Create("include First.pug"),
                content = Create("p Content");
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();

            Assert.Throws<OperationCanceledException>(() => template.Includes[0].Replace(content.GetBody(), cancellation.Token));
        }
    }
}
