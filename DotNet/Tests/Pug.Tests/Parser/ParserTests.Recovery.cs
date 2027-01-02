/********************************************************************************
* ParserTests.Recovery.cs                                                       *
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
    using Properties;

    internal sealed partial class ParserTests
    {
        #region Private

        private static readonly SourceDocument s_document = new("Recovery.pug");

        private static ComposedTemplate Compose(string input)
        {
            using StringReader source = new(input);
            return TemplateComposer.Compose
            (
                new CompositionContext(CompilationOptions.Default.SourceFactory, CSharpParseOptions.Latest),
                new CompositionRequest
                (
                    new TemplateReference(s_document),
                    new DiagnosticBag()
                )
                {
                    SourceReader = source
                }
            );
        }

        private static DiagnosticBag CreateDiagnostics(ComposedTemplate source)
        {
            DiagnosticBag diagnostics = new();
            foreach (Diagnostic diagnostic in source.Diagnostics)
                diagnostics.Add(diagnostic);
            return diagnostics;
        }

        private static SourceSpan Source(int line) => new(s_document, new(line, 1), new(line, 2));

        #endregion

        // Reading the next token fails inside the node parser's recovery callback, before syntax diagnostics.
        [Test]
        public static void TryParse_ShouldPropagateCancellationFromNodeParsing()
        {
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();
            OperationCanceledException failure = new(cancellation.Token);
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens
                .SetupGet(value => value.Count)
                .Returns(2);
            tokens
                .Setup(value => value[0])
                .Returns
                (
                    new ElseToken
                    {
                        SourceSpan = Source(1)
                    }
                );
            tokens
                .Setup(value => value[1])
                .Throws(failure);
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();

            Assert.That(Assert.Throws<OperationCanceledException>(() => Parser.TryParse(source, diagnostics, out _)), Is.SameAs(failure));
            Assert.That(diagnostics, Is.Empty);
        }

        // else
        // p Valid
        // else
        //
        // After an author removes the matching if statements, report both orphaned else lines in order.
        // The nested variant also checks that recovery visits errors inside div before returning to the root.
        [TestCase("else\np Valid\nelse", new[] { 1, 3 })]
        [TestCase("div\n  else\n  p Valid\n  else\nelse", new[] { 2, 4, 5 })]
        public static void TryParse_ShouldCollectIndependentErrorsInTraversalOrder(string input, int[] lines)
        {
            ComposedTemplate source = Compose(input);
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document, Is.Null);
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(lines));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Has.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(s_document));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Has.All.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // Nested and sibling void-content errors remain available alongside lexical and grammar
        // errors. The upstream diagnostic stays first; each parser error retains its own location.
        [Test]
        public static void TryParse_ShouldAccumulateVoidContentErrorsAlongsideOtherDiagnostics()
        {
            ComposedTemplate source = Compose("?\nimg\n  input Bad\nbr Bad\ndiv#first#second\np After");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(5));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => diagnostic.Severity), Has.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => diagnostic.Document), Has.All.SameAs(s_document));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => (diagnostic.Location!.Value, diagnostic.Message)), Is.EquivalentTo(new[]
                    {
                        (new SourceLocation(2, 1), string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "img")),
                        (new SourceLocation(3, 3), string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "input")),
                        (new SourceLocation(4, 1), string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "br")),
                        (new SourceLocation(5, 10), string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken)))
                    }));
                }
            );
        }

        // Included physical coordinates do not determine traversal order in the effective document.
        [Test]
        public static void TryParse_ShouldRetainIncludedVoidContentDiagnosticLocations()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            using StringReader entry = new("include Child.pug\nbr After");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(() => new StringReader("\n\nimg Body"));
            ComposedTemplate source = TemplateComposer.Compose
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
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Is.EqualTo(new[] { childDocument, entryDocument }));
                    Assert.That
                    (
                        diagnostics.Select(static diagnostic => diagnostic.Location),
                        Is.EqualTo
                        (
                            new SourceLocation?[]
                            {
                                new SourceLocation(3, 1),
                                new SourceLocation(2, 1)
                            }
                        )
                    );
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Is.EqualTo(new[]
                    {
                        string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "img"),
                        string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "br")
                    }));
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
        }

        [Test]
        public static void TryParse_ShouldNotValidateUnfinishedVoidElement()
        {
            ComposedTemplate source = Compose("img#first#second\n  span Body\nbr Good");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "br")));
                    Assert.That(diagnostics.Last().Code, Is.EqualTo("PUG015"));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
                }
            );
        }

        // The first branch completes its void element, then a later branch has no required body.
        // Abandoning the conditional must not erase the already established content error.
        [Test]
        public static void TryParse_ShouldRetainCompletedVoidErrorAfterEnclosingConditionalFailure()
        {
            ComposedTemplate source = Compose("if ready\n  img Bad\nelse if next\np After");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Diagnostic contentError = diagnostics.Single(diagnostic => diagnostic.Message == string.Format(Resources.Culture, Resources.Parser_VoidElementContent, "img"));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(contentError.Location, Is.EqualTo(new SourceLocation(2, 3)));
                    Assert.That(contentError.Document, Is.EqualTo(s_document));
                    Assert.That(contentError.Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(contentError.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                }
            );
        }

        // The first element has a duplicate ID or an ID after its attribute list. Recovery must
        // reach the duplicate ID on the next line, even inside interpolation or a colon expansion.
        [TestCase("p #[div()#id.more] tail\ndiv#third#fourth")]
        [TestCase("div#first#second\ndiv#third#fourth")]
        [TestCase("p: div#first#second\np: div#third#fourth")]
        [TestCase("p #[div#first#second]\ndiv#third#fourth")]
        [TestCase("p #[div#first#second: em] tail\ndiv#third#fourth")]
        public static void TryParse_ShouldRecoverAfterPartiallyConsumedElement(string input)
        {
            ComposedTemplate source = Compose(input);
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 1, 2 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Has.All.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }


        // while ready
        // else
        //   p Body
        //
        // An author writes an else after an unfinished while or mixin declaration. Report both the
        // missing indented body and the misplaced else: neither statement supports an else branch.
        [TestCase("while ready")]
        [TestCase("mixin panel")]
        public static void TryParse_ShouldDiagnoseUnownedBranchAfterMissingStatementBody(string statement)
        {
            ComposedTemplate source = Compose(statement + "\nelse\n  p Body");
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(2, 1), new SourceLocation(2, 1) }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Is.EqualTo(new[]
                    {
                        string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken)),
                        string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))
                    }));
                }
            );
        }

        // p:
        // p#first#second
        //
        // An author starts a colon expansion but leaves its child blank. Keep the lexer's error and
        // report the next paragraph's extra ID, including when the unfinished expansion was inside a div.
        [TestCase("p: ", 2)]
        [TestCase("div\n  p: ", 3)]
        public static void TryParse_ShouldContinueAfterLexicallyIncompleteExpansion(string prefix, int laterLine)
        {
            ComposedTemplate source = Compose(prefix + "\np#first#second");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(source.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics.Last().Code, Is.EqualTo("PUG014"));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(laterLine, 8)));
                }
            );
        }

        // if ready
        // else
        //   else
        // p Valid
        // else
        //
        // Deleting the if body leaves a broken conditional. Report its missing body once and skip its
        // remaining branches; after p Valid, the final else is independent and must still be reported.
        [Test]
        public static void TryParse_ShouldSkipDependentBranchesAfterMissingConditionalBody()
        {
            ComposedTemplate source = Compose("if ready\nelse\n  else\np Valid\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 5 }));
                    Assert.That(diagnostics.First().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics.First().Code, Is.EqualTo("PUG001"));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // Recovery skips dependent branches and sections of the damaged inline child.
        // Only the outer alternative and the independent paragraph should report duplicate IDs.
        [TestCase("if true: if false: p Inner\nelse\nelse: div#one#two", 3, 3, 14)]
        [TestCase("if true: each (int item) in items: p Inner\nelse\nelse: div#one#two", 3, 3, 14)]
        [TestCase("if false: each (int item) in new int[0]\nelse if true: div#a#b", 2, 2, 20)]
        [TestCase("each (int item) in items: if false\nelse: div#a#b\nelse: div#one#two", 2, 3, 14)]
        [TestCase("if true: if false\nelse if true: div#a#b\nelse: div#a#b\nelse if true: div#a#b", 2, 4, 20)]
        [TestCase("if false: p First\nelse if true: each (int i) in xs: each (int j) in ys\nelse if true: div#a#b", 3, 3, 20)]
        [TestCase("if true: case 0\nwhen 1: p\nelse: div#a#b", 2, 3, 12)]
        [TestCase("if true: case 0\nwhen 1: p\n//- note\nwhen 2: p\ndefault: p\nelse: div#a#b", 2, 6, 12)]
        [TestCase("each (int i) in xs: case i\n\ndefault: br Text\nwhen 1\n  div#a#b\nelse: div#a#b", 3, 6, 12)]
        // A skipped inline body can introduce more branches before the outer alternative.
        [TestCase("if true: case 0\nwhen 1: if ok: p\nelse: div#a#b\nelse if true: div#a#b", 2, 4, 20)]
        [TestCase("if true: if false\nelse: if true: p Nested\nelse: p NestedFallback\nelse: div#one#two", 2, 4, 14)]
        [TestCase("if true: if false\nelse: each (int i) in xs: p Item\nelse if true: div#a#b", 2, 3, 20)]
        [TestCase("if true: if false\nelse: if true: each (int i) in xs: p Item\nelse: p Empty\nelse if true: div#a#b\nelse: p Fallback\nelse: div#one#two", 2, 6, 14)]
        [TestCase("if true: if false\nelse: div\n  p: if true: p Nested\nelse: div#one#two", 2, 4, 14)]
        public static void TryParse_ShouldPreserveOuterAlternativeAfterMissingExpandedBody(string input, int missingLine, int outerLine, int column)
        {
            ComposedTemplate source = Compose(input + "\np#a#b");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG001", new SourceLocation(missingLine, 1)),
                    ("PUG014", new SourceLocation(outerLine, column)),
                    ("PUG014", new SourceLocation(outerLine + 1, 4))
                })
            );
        }

        // The lexer normally inserts an error token after an empty expansion. Exercise the
        // parser boundary directly by leaving the newline immediately after the inner colon.
        [Test]
        public static void TryParse_ShouldPreserveOuterElseAfterEmptyElseExpansion()
        {
            Token[] tokens = Compose("if true: if false: p\nelse: \nelse: div#a#b")
                .Tokens!
                .Where(static token => token is not ErrorToken)
                .ToArray();
            ComposedTemplate source = new(tokens, [], [], []);
            DiagnosticBag diagnostics = new();

            Assert.That(Parser.TryParse(source, diagnostics, out _), Is.False);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG001", new SourceLocation(3, 1)),
                    ("PUG014", new SourceLocation(3, 12))
                })
            );
        }

        // An extra indent after inline text should not detach the enclosing conditional's else.
        [TestCase("if true: p Inline\n  span Extra", 2)]
        [TestCase("if true\n  p Inline\n    span Extra", 3)]
        public static void TryParse_ShouldPreserveElseAfterUnexpectedIndent(string input, int line)
        {
            ComposedTemplate source = Compose(input + "\nelse: div#a#b");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out _), Is.False);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG014", new SourceLocation(line, 1)),
                    ("PUG014", new SourceLocation(line + 1, 12))
                })
            );
        }

        // No enclosing statement can claim the second else after the missing body.
        [TestCase("if ready")]
        [TestCase("each (int item) in items")]
        public static void TryParse_ShouldSkipUnclaimedAlternativesOfFailedExpansion(string owner)
        {
            ComposedTemplate source = Compose($"div: {owner}\nelse: p Fallback\nelse: div#a#b\np#a#b");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out _), Is.False);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG001", new SourceLocation(2, 1)),
                    ("PUG014", new SourceLocation(4, 4))
                })
            );
        }

        // Only the malformed loop and the duplicate ID in the next independent statement
        // or the outer loop's else should be diagnosed.
        [TestCase("div: each bad\nelse: p\np#a#b", 11, 4)]
        [TestCase("each (int x) in items: each bad\nelse if b: p\nelse: div#a#b", 29, 12)]
        public static void TryParse_ShouldSkipOnlyUnclaimedBranchesAfterMalformedInlineEach(string input, int loopColumn, int idColumn)
        {
            ComposedTemplate source = Compose(input);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out _), Is.False);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG009", new SourceLocation(1, loopColumn)),
                    ("PUG014", new SourceLocation(3, idColumn))
                })
            );
        }

        // The enclosing if is at a different depth or already in its terminal else.
        [TestCase("if true: div\n  each (int item) in items\n  else if true: div#a#b", 3)]
        [TestCase("if true: p Valid\nelse: each (int item) in items\nelse if true: div#a#b", 1)]
        public static void TryParse_ShouldSkipLoopAlternativeWithoutAnOpenConditional(string input, int column)
        {
            ComposedTemplate source = Compose(input);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out _), Is.False);
            Assert.That(diagnostics.Count, Is.EqualTo(1));
            Assert.That(diagnostics.Single().Code, Is.EqualTo("PUG001"));
            Assert.That(diagnostics.Single().Location, Is.EqualTo(new SourceLocation(3, column)));
        }

        // case value
        //   p Invalid
        //   when 1: p One
        //   default: p Other
        // else
        //
        // A paragraph was pasted directly into a case body instead of under a section. Report it,
        // continue recognizing the valid when/default sections, and report the orphaned else after the case.
        [Test]
        public static void TryParse_ShouldRecoverFromInvalidCaseSection()
        {
            ComposedTemplate source = Compose("case value\n  p Invalid\n  when 1: p One\n  default: p Other\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 5 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(DiagnosticOrigin.Parser));
                }
            );
        }

        // A missing case body owns the unindented labels and silent comments up to the next independent statement.
        [TestCase("case value\nwhen 1: div#first#second\ndefault: div#third#fourth\np Valid\nelse", 5, 1, nameof(ElseToken))]
        [TestCase("case 1\nwhen 1: p A\n//- note\nwhen 2: p B\ndefault: p C\np#a#b", 6, 4, nameof(IdToken))]
        [TestCase("case 1\nwhen 1: p A\n// note\nwhen 2: p B", 4, 1, nameof(WhenToken))]
        [TestCase("case 1\nwhen 1: p A\n//- note\np Valid\ndefault: p C", 5, 1, nameof(DefaultToken))]
        public static void TryParse_ShouldSkipDependentSectionsAfterMissingCaseBody(string input, int line, int column, string tokenName)
        {
            ComposedTemplate source = Compose(input);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First().Location, Is.EqualTo(new SourceLocation(2, 1)));
                    Assert.That(diagnostics.First().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(line, column)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, tokenName)));
                }
            );
        }

        // case value
        //   default: p First
        //   default: p Duplicate
        //   when 1
        //     div#first#second
        // else
        //
        // A copied default section is invalid, but the later when still belongs to this case.
        // Report the duplicate default, the extra ID in the when body, and the orphaned else after the case.
        [Test]
        public static void TryParse_ShouldContinueIndependentCaseSectionsAfterDuplicateDefault()
        {
            ComposedTemplate source = Compose("case value\n  default: p First\n  default: p Duplicate\n  when 1\n    div#first#second\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 3, 5, 6 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Is.EqualTo(new[]
                    {
                        string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(DefaultToken)),
                        string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken)),
                        string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))
                    }));
                }
            );
        }

        // case value
        //   ?
        //   when 1: div#first#second
        //   default: div#third#fourth
        // else
        //
        // A stray character damages one line inside an otherwise recognizable case body. Keep its
        // lexical error, then report each later section's extra ID and the orphaned else after the case.
        [Test]
        public static void TryParse_ShouldContinueIndependentCaseSectionsAfterOpaqueDamage()
        {
            ComposedTemplate source = Compose("case value\n  ?\n  when 1: div#first#second\n  default: div#third#fourth\nelse");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 3, 4, 5 }));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(DiagnosticOrigin.Parser));
                }
            );
        }

        [TestCase("when 1: ?", 2, 11, 3)]
        [TestCase("when 1\n    ?", 3, 5, 4)]
        [TestCase("when 1: div: case 1", 3, 3, 3)]
        // After closing a nested case, the next missing body must still leave the outer sections intact.
        [TestCase("when 0: case 1\n    default: p\n  when 1: case 2", 5, 3, 5)]
        public static void TryParse_ShouldReportErrorsInLaterSectionsAfterDamagedWhenBody(string section, int line, int column, int nextSectionLine)
        {
            ComposedTemplate source = Compose($"case 0\n  {section}\n  when 2: div#a#b\n  default: br Text");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That
            (
                diagnostics.Select(static diagnostic => (diagnostic.Code, diagnostic.Location!.Value)),
                Is.EqualTo(new[]
                {
                    ("PUG001", new SourceLocation(line, column)),
                    ("PUG014", new SourceLocation(nextSectionLine, 16)),
                    ("PUG015", new SourceLocation(nextSectionLine + 1, 12))
                })
            );
        }

        // ?
        // else
        //   div#first#second
        // p#third#fourth
        //
        // An author damages a statement beyond recognition while leaving a following branch in place.
        // Conservatively skip that branch and its contents; keep the lexical error and report the later
        // paragraph's extra ID. The same policy is tested for else if, when, and default.
        [TestCase("else")]
        [TestCase("else if ready")]
        [TestCase("when 1")]
        [TestCase("default")]
        public static void TryParse_ShouldSkipDependentSiblingsAfterOpaqueStatementDamage(string alternative)
        {
            ComposedTemplate source = Compose("?\n" + alternative + "\n  div#first#second\np#third#fourth");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(4, 8)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }

        // p #[span text
        // p#first#second
        //
        // An author leaves an inline tag's closing bracket unfinished. Keep the lexical error without
        // adding a parser complaint for that line, then report the next paragraph's extra ID.
        // The other cases leave a bare inline tag, an unfinished ID, or a damaged colon expansion.
        [TestCase("p #[]")]
        [TestCase("p #[span")]
        [TestCase("p #[span text")]
        [TestCase("p #[span: strong: em text")]
        [TestCase("p #[span: em(title=)]")]
        [TestCase("p #[span: ")]
        [TestCase("p#")]
        [TestCase("p: ?")]
        public static void TryParse_ShouldSuppressCascadeFromPartialLexicalDamage(string damaged)
        {
            ComposedTemplate source = Compose(damaged + "\np#first#second");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(2, 8)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }

        // The following else still belongs to the if or each even when its body is damaged.
        [TestCase("if ready: ?", 3)]
        [TestCase("if ready: ?\nwhen 1: div#a#b\ndefault: br Text", 5)]
        [TestCase("if ready: p#", 3)]
        [TestCase("if ready: p #[strong: em", 3)]
        [TestCase("if ready\n  p#", 4)]
        [TestCase("if ready: p/#", 3)]
        [TestCase("if ready\n  p/#", 4)]
        [TestCase("each (Item item) in items: ?", 3)]
        [TestCase("each (Item item) in items: p#", 3)]
        [TestCase("each (Item item) in items\n  p#", 4)]
        [TestCase("if ready: p Valid\nelse if pending: p#", 4)]
        [TestCase("if ready: p Valid\nelse if pending\n  p#", 5)]
        public static void TryParse_ShouldDiagnoseAlternativeAfterLexicallyDamagedBody(string prefix, int diagnosticLine)
        {
            ComposedTemplate source = Compose(prefix + "\nelse\n  div#first#second");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(source.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Lexer));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(diagnosticLine, 12)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.EqualTo(s_document));
                }
            );
        }

        // if ready
        //   else
        // else
        //   else
        // p Valid
        // else
        //
        // Stray else lines were pasted into both branch bodies. Report those inner errors while
        // preserving the outer else on line 3; also report the independent orphaned else after p Valid.
        [Test]
        public static void TryParse_ShouldRecoverWithinTrustworthyConditionalBodies()
        {
            ComposedTemplate source = Compose("if ready\n  else\nelse\n  else\np Valid\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 4, 6 }));
        }

        // if ready
        //   ?
        // when 42
        //
        // The only body line is a stray character, but its indentation still establishes a body.
        // Keep that lexical error without claiming the body is missing, then report the unrelated when.
        // The same rule applies to unless, while, each, mixin, and case bodies.
        [TestCase("if ready")]
        [TestCase("unless ready")]
        [TestCase("while ready")]
        [TestCase("each (Item item) in items")]
        [TestCase("mixin panel")]
        [TestCase("case value")]
        public static void TryParse_ShouldRecognizeDamagedRequiredBody(string owner)
        {
            ComposedTemplate source = Compose(owner + "\n  ?\nwhen 42");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(WhenToken))));
                }
            );
        }

        // if
        //   p Body
        // when 42
        //
        // An author deletes the condition while leaving the statement and its body recognizable.
        // Keep the expression diagnostic and still report the orphaned when; the earlier error must
        // not suppress structural checks. Variants omit an unless/while condition, each source, or case value.
        [TestCase("if", "p Body")]
        [TestCase("unless", "p Body")]
        [TestCase("while", "p Body")]
        [TestCase("each (Item item) in", "p Body")]
        [TestCase("case", "when 1: p Body")]
        public static void TryParse_ShouldKeepDiagnosingStructureAfterRetainedExpressionError(string owner, string body)
        {
            ComposedTemplate source = Compose(owner + "\n  " + body + "\nwhen 42");
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(source.Tokens!.OfType<ErrorToken>(), Is.Empty);
                }
            );
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
                }
            );
        }

        // Entry.pug:
        //   include Child.pug
        //   div#first#second
        // Child.pug:
        //   ?
        //   div#first#second
        //
        // A broken partial and its including page both contain errors. Report the stray character
        // and extra ID against Child.pug, then the page's extra ID against Entry.pug, at their original locations.
        [Test]
        public static void TryParse_ShouldPreserveIncludedSourceLocationsAcrossRecovery()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            using StringReader
                entry = new("include Child.pug\ndiv#first#second"),
                child = new("?\ndiv#first#second");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(child);
            ComposedTemplate source = TemplateComposer.Compose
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
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(3));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[] { DiagnosticOrigin.Lexer, DiagnosticOrigin.Parser, DiagnosticOrigin.Parser }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Is.EqualTo(new[] { childDocument, childDocument, entryDocument }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(2, 10), new SourceLocation(2, 10) }));
                    Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // A failed include leaves later page content available. Retain the composition error and
        // append the independent extra-ID diagnostic without changing the composition result.
        [Test]
        public static void TryParse_ShouldAppendIndependentErrorAfterCompositionDamage()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                missingDocument = new("Missing.pug", Path.GetFullPath("Missing.pug"));
            using StringReader entry = new("include Missing.pug\ndiv#first#second");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup
                (
                    factory => factory(missingDocument)
                )
                .Throws
                (
                    new FileNotFoundException("Missing partial")
                );
            ComposedTemplate source = TemplateComposer.Compose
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
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(source.Diagnostics[0].Origin, Is.EqualTo(DiagnosticOrigin.Composition));
            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document, Is.Null);
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(DiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(2, 10)));
                    Assert.That(diagnostics.Last().Document, Is.SameAs(entryDocument));
                    Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
                }
            );
            sourceFactory.Verify(factory => factory(missingDocument), Times.Once);
        }

        // No Pug fragment is available when the entry template cannot be opened.
        // Reject the invalid parser input before observing cancellation or changing diagnostics.
        [TestCase(false)]
        [TestCase(true)]
        public static void TryParse_ShouldRejectUnavailableSource(bool canceled)
        {
            Diagnostic failure = new("TEST001", "Unavailable", DiagnosticSeverity.Error) { Origin = DiagnosticOrigin.Composition };
            ComposedTemplate source = new(null, [], [failure], []);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            ArgumentException exception = Assert.Throws<ArgumentException>(() => Parser.TryParse(source, diagnostics, out _, new CancellationToken(canceled)))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.ParamName, Is.EqualTo("source"));
                    Assert.That(diagnostics, Is.EqualTo(new[] { failure }));
                }
            );
        }

        // p Valid
        //
        // A valid fragment does not make a compilation successful when the caller already has an error.
        // This test injects that earlier error and expects no document, with the diagnostic preserved.
        [Test]
        public static void TryParse_ShouldReturnNoDocumentWhenCallerBagAlreadyHasErrors()
        {
            ComposedTemplate source = Compose("p Valid");
            Diagnostic failure = new("TEST001", "Earlier error", DiagnosticSeverity.Error) { Origin = DiagnosticOrigin.Composition };
            DiagnosticBag diagnostics = new();
            diagnostics.Add(failure);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That(diagnostics, Is.EqualTo(new[] { failure }));
        }

        // A caller-supplied warning must survive a successful parse of otherwise valid content.
        [Test]
        public static void TryParse_ShouldPreserveWarningsWhileReturningCompleteDocument()
        {
            ComposedTemplate source = Compose("p");
            Diagnostic warning = new("TEST001", "Earlier warning", DiagnosticSeverity.Warning) { Origin = DiagnosticOrigin.Composition };
            DiagnosticBag diagnostics = [warning];

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.True);

            Assert.That(document, Is.Not.Null);
            Assert.That(document!.Body.Nodes, Has.Count.EqualTo(1));
            Assert.That(((ElementNode) document.Body.Nodes[0]).Name.ToFullString(), Is.EqualTo("\"p\""));
            Assert.That(diagnostics, Is.EqualTo(new[] { warning }));
        }

        // html
        // else
        //
        // Lexical or parser errors before or after an html root must prevent returning a usable document.
        [TestCase("?\nhtml")]
        [TestCase("else\nhtml")]
        [TestCase("html\n?")]
        [TestCase("html\nelse")]
        public static void TryParse_ShouldRejectHtmlRootWhenErrorsExist(string input)
        {
            ComposedTemplate source = Compose(input);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.TryParse(source, diagnostics, out Document? document), Is.False);
            Assert.That(document, Is.Null);
            Assert.That(diagnostics.HasErrors, Is.True);
        }

        // else
        //
        // A host cancels compilation while recovery is skipping this orphaned branch.
        // Stop with the caller's cancellation token; the mocked token list makes the timing deterministic.
        [Test]
        public static void TryParse_ShouldHonorCancellationDuringRecovery()
        {
            using CancellationTokenSource cancellation = new();
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(3);
            tokens.Setup(value => value[0]).Returns(new ElseToken { SourceSpan = Source(1) });
            tokens.Setup(value => value[1]).Callback(cancellation.Cancel).Returns(new NewlineToken { SourceSpan = Source(2) });
            tokens.Setup(value => value[2]).Returns(new EosToken { SourceSpan = Source(2) });
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => Parser.TryParse(source, diagnostics, out _, cancellation.Token))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
        }

        // Token storage fails inside the node parser's recovery callback, before syntax diagnostics.
        // Propagate the original exception without turning an internal failure into template damage.
        [Test]
        public static void TryParse_ShouldPropagateInvariantFailureFromNodeParsing()
        {
            InvalidOperationException failure = new("Token storage failed");
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(2);
            tokens.Setup(value => value[0]).Returns(new ElseToken { SourceSpan = Source(1) });
            tokens.Setup(value => value[1]).Throws(failure);
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();

            Assert.That(Assert.Throws<InvalidOperationException>(() => Parser.TryParse(source, diagnostics, out _)), Is.SameAs(failure));
            Assert.That(diagnostics, Is.Empty);
        }
    }
}
