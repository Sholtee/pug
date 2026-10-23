/********************************************************************************
* ParserRecoveryTests.cs                                                        *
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
    using Exceptions;
    using Lexer;
    using Properties;

    [TestFixture]
    internal sealed class ParserRecoveryTests
    {
        #region Private

        private static readonly SourceDocument s_document = new("Recovery.pug");

        private static ComposedTemplate Compose(string input)
        {
            using StringReader source = new(input);
            return TemplateComposer.Compose(s_document, source, CompilationOptions.Default.SourceFactory);
        }

        private static DiagnosticBag CreateDiagnostics(ComposedTemplate source)
        {
            DiagnosticBag diagnostics = new();
            foreach (SourceDiagnostic diagnostic in source.Diagnostics)
                diagnostics.Add(diagnostic);
            return diagnostics;
        }

        private static SourceSpan Source(int line) => new(s_document, new(line, 1), new(line, 2));

        #endregion

        [Test]
        public static void ParseWithRecovery_ShouldReturnCallbackResult()
        {
            ComposedTemplate source = Compose("p Content");
            DiagnosticBag diagnostics = CreateDiagnostics(source);
            Parser parser = new(source, diagnostics);
            object expected = new();
            Mock<Func<Parser, object>> parse = new(MockBehavior.Strict);
            parse.Setup(callback => callback(parser)).Returns(expected);

            Assert.That(parser.ParseWithRecovery(parse.Object), Is.SameAs(expected));

            parse.Verify(callback => callback(parser), Times.Once);
            Assert.That(diagnostics.ToReadOnlyList(), Is.Empty);
        }

        [Test]
        public static void ParseWithRecovery_ShouldPropagateCallbackCancellation()
        {
            ComposedTemplate source = Compose("p Content");
            DiagnosticBag diagnostics = CreateDiagnostics(source);
            Parser parser = new(source, diagnostics);
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();
            OperationCanceledException failure = new(cancellation.Token);
            Mock<Func<Parser, object>> parse = new(MockBehavior.Strict);
            parse.Setup(callback => callback(parser)).Throws(failure);

            Assert.That(Assert.Throws<OperationCanceledException>(() => parser.ParseWithRecovery(parse.Object)), Is.SameAs(failure));

            Assert.That(diagnostics.ToReadOnlyList(), Is.Empty);
        }

        [Test]
        public static void ParseWithRecovery_ShouldPropagateCallbackInvariantFailure()
        {
            ComposedTemplate source = Compose("p Content");
            DiagnosticBag diagnostics = CreateDiagnostics(source);
            Parser parser = new(source, diagnostics);
            InvalidOperationException failure = new("Callback failed");
            Mock<Func<Parser, object>> parse = new(MockBehavior.Strict);
            parse.Setup(callback => callback(parser)).Throws(failure);

            Assert.That(Assert.Throws<InvalidOperationException>(() => parser.ParseWithRecovery(parse.Object)), Is.SameAs(failure));

            Assert.That(diagnostics.ToReadOnlyList(), Is.Empty);
        }

        [TestCase("else\np Valid\nelse", new[] { 1, 3 })]
        [TestCase("div\n  else\n  p Valid\n  else\nelse", new[] { 2, 4, 5 })]
        public static void Parse_ShouldCollectIndependentErrorsInTraversalOrder(string input, int[] lines)
        {
            ComposedTemplate source = Compose(input);
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Document? document = Parser.Parse(source, diagnostics);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document, Is.Null);
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(lines));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Severity), Has.All.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Has.All.SameAs(s_document));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Has.All.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        [TestCase("div#first#second\ndiv#third#fourth")]
        [TestCase("p: div#first#second\np: div#third#fourth")]
        [TestCase("p #[div#first#second]\ndiv#third#fourth")]
        public static void Parse_ShouldRecoverAfterPartiallyConsumedElement(string input)
        {
            ComposedTemplate source = Compose(input);
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 1, 2 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Message), Has.All.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }


        // Unlike conditionals and each loops, these statements do not own a following else branch.
        [TestCase("while ready")]
        [TestCase("mixin panel")]
        public static void Parse_ShouldDiagnoseUnownedBranchAfterMissingStatementBody(string statement)
        {
            ComposedTemplate source = Compose(statement + "\nelse\n  p Body");
            Assert.That(source.Diagnostics, Is.Empty);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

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

        // The lexer diagnoses the absent expansion; recovery must retain that error and leave the next root statement independent.
        [TestCase("p: ", 2)]
        [TestCase("div\n  p: ", 3)]
        public static void Parse_ShouldContinueAfterLexicallyIncompleteExpansion(string prefix, int laterLine)
        {
            ComposedTemplate source = Compose(prefix + "\np#first#second");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            Assert.That(source.Diagnostics[0].Origin, Is.EqualTo(SourceDiagnosticOrigin.Lexer));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(laterLine, 8)));
                }
            );
        }

        // The missing body invalidates the if owner, so its else branch and nested content are dependent damage.
        [Test]
        public static void Parse_ShouldSkipDependentBranchesAfterMissingConditionalBody()
        {
            ComposedTemplate source = Compose("if ready\nelse\n  else\np Valid\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 5 }));
                    Assert.That(diagnostics.First().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // The established case body retains ownership of later when/default sections after an invalid section.
        [Test]
        public static void Parse_ShouldRecoverFromInvalidCaseSection()
        {
            ComposedTemplate source = Compose("case value\n  p Invalid\n  when 1: p One\n  default: p Other\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 5 }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Parser));
                }
            );
        }

        // Without a case body, same-level sections have no trustworthy owner and their bodies are discarded.
        [Test]
        public static void Parse_ShouldSkipDependentSectionsAfterMissingCaseBody()
        {
            ComposedTemplate source = Compose("case value\nwhen 1: div#first#second\ndefault: div#third#fourth\np Valid\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 5 }));
                    Assert.That(diagnostics.First().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        [Test]
        public static void Parse_ShouldContinueIndependentCaseSectionsAfterDuplicateDefault()
        {
            ComposedTemplate source = Compose("case value\n  default: p First\n  default: p Duplicate\n  when 1\n    div#first#second\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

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

        [Test]
        public static void Parse_ShouldContinueIndependentCaseSectionsAfterOpaqueDamage()
        {
            ComposedTemplate source = Compose("case value\n  ?\n  when 1: div#first#second\n  default: div#third#fourth\nelse");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 3, 4, 5 }));
                    Assert.That(diagnostics.Skip(1).Select(static diagnostic => diagnostic.Origin), Has.All.EqualTo(SourceDiagnosticOrigin.Parser));
                }
            );
        }


        // Opaque damage may hide an owner, so alternatives and their nested content cannot be diagnosed independently.
        [TestCase("else")]
        [TestCase("else if ready")]
        [TestCase("when 1")]
        [TestCase("default")]
        public static void Parse_ShouldSkipDependentSiblingsAfterOpaqueStatementDamage(string alternative)
        {
            ComposedTemplate source = Compose("?\n" + alternative + "\n  div#first#second\np#third#fourth");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(4, 8)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }

        [TestCase("p #[span")]
        [TestCase("p #[span text")]
        [TestCase("p#")]
        [TestCase("p: ?")]
        public static void Parse_ShouldSuppressCascadeFromPartialLexicalDamage(string damaged)
        {
            ComposedTemplate source = Compose(damaged + "\np#first#second");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(2, 8)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                }
            );
        }

        // Recovery inside the first branch leaves the outdent for the conditional to attach its else branch.
        [Test]
        public static void Parse_ShouldRecoverWithinTrustworthyConditionalBodies()
        {
            ComposedTemplate source = Compose("if ready\n  else\nelse\n  else\np Valid\nelse");
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 4, 6 }));
        }

        [TestCase("if ready")]
        [TestCase("unless ready")]
        [TestCase("while ready")]
        [TestCase("each (Item item) in items")]
        [TestCase("mixin panel")]
        [TestCase("case value")]
        public static void Parse_ShouldRecognizeDamagedRequiredBody(string owner)
        {
            ComposedTemplate source = Compose(owner + "\n  ?\nwhen 42");
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
                    Assert.That(diagnostics.Last().Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(WhenToken))));
                }
            );
        }

        [TestCase("if", "p Body")]
        [TestCase("unless", "p Body")]
        [TestCase("while", "p Body")]
        [TestCase("each (Item item) in", "p Body")]
        [TestCase("case", "when 1: p Body")]
        public static void Parse_ShouldKeepDiagnosingStructureAfterRetainedExpressionError(string owner, string body)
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

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(2));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 1)));
                }
            );
        }

        [Test]
        public static void Parse_ShouldPreserveIncludedSourceLocationsAcrossRecovery()
        {
            SourceDocument
                entryDocument = new("Entry.pug", Path.GetFullPath("Entry.pug")),
                childDocument = new("Child.pug", Path.GetFullPath("Child.pug"));
            using StringReader
                entry = new("include Child.pug\ndiv#first#second"),
                child = new("?\ndiv#first#second");
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory.Setup(factory => factory(childDocument)).Returns(child);
            ComposedTemplate source = TemplateComposer.Compose(entryDocument, entry, sourceFactory.Object);
            Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(3));
                    Assert.That(diagnostics.First(), Is.SameAs(source.Diagnostics[0]));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[] { SourceDiagnosticOrigin.Lexer, SourceDiagnosticOrigin.Parser, SourceDiagnosticOrigin.Parser }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Document), Is.EqualTo(new[] { childDocument, childDocument, entryDocument }));
                    Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(2, 10), new SourceLocation(2, 10) }));
                    Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
                }
            );
            sourceFactory.Verify(factory => factory(childDocument), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // Composition-failure recovery is a later task; this is its agreed bounded recovery-stream contract.
        [Test]
        public static void Parse_ShouldAppendIndependentErrorAfterCompositionDamage()
        {
            SourceDiagnostic
                warning = new("Earlier warning", SourceDiagnosticSeverity.Warning, new SourceLocation(7, 2), s_document) { Origin = SourceDiagnosticOrigin.Lexer },
                failure = new("Include unavailable", SourceDiagnosticSeverity.Error, new SourceLocation(1, 1), s_document) { Origin = SourceDiagnosticOrigin.Composition };
            ComposedTemplate independent = Compose("\n?\ndiv#first#second");
            Assert.That(independent.Diagnostics, Has.Count.EqualTo(1));
            SourceDiagnostic lexerFailure = independent.Diagnostics[0];
            ComposedTemplate source = new
            (
                [
                    new ErrorToken { SourceSpan = Source(1) },
                    .. independent.Tokens!
                ],
                [],
                [warning, lexerFailure, failure],
                []
            );
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Count, Is.EqualTo(4));
                    Assert.That(diagnostics.ElementAt(0), Is.SameAs(warning));
                    Assert.That(diagnostics.ElementAt(1), Is.SameAs(lexerFailure));
                    Assert.That(diagnostics.ElementAt(2), Is.SameAs(failure));
                    Assert.That(diagnostics.Where(static diagnostic => diagnostic.Severity is SourceDiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[] { SourceDiagnosticOrigin.Lexer, SourceDiagnosticOrigin.Composition, SourceDiagnosticOrigin.Parser }));
                    Assert.That(diagnostics.Last().Origin, Is.EqualTo(SourceDiagnosticOrigin.Parser));
                    Assert.That(diagnostics.Last().Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(new SourceLocation(3, 10)));
                    Assert.That(diagnostics.Last().Document, Is.SameAs(s_document));
                    Assert.That(source.Diagnostics, Is.EqualTo(new[] { warning, lexerFailure, failure }));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Parse_ShouldReturnNoDocumentForUnavailableSource(bool canceled)
        {
            SourceDiagnostic failure = new("Unavailable", SourceDiagnosticSeverity.Error) { Origin = SourceDiagnosticOrigin.Composition };
            ComposedTemplate source = new(null, [], [failure], []);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Document? document = Parser.Parse(source, diagnostics, new CancellationToken(canceled));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document, Is.Null);
                    Assert.That(diagnostics, Is.EqualTo(new[] { failure }));
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Parse_ShouldThrowUpstreamDiagnosticForUnavailableSource(bool canceled)
        {
            SourceDiagnostic failure = new("Unavailable", SourceDiagnosticSeverity.Error) { Origin = SourceDiagnosticOrigin.Composition };
            ComposedTemplate source = new(null, [], [failure], []);

            SourceException exception = Assert.Throws<SourceException>(() => Parser.Parse(source, new CancellationToken(canceled)))!;

            Assert.That(exception.Diagnostics, Is.EqualTo(new[] { failure }));
        }

        [Test]
        public static void Parse_ShouldReturnNoDocumentWhenCallerBagAlreadyHasErrors()
        {
            ComposedTemplate source = Compose("p Valid");
            SourceDiagnostic failure = new("Earlier error", SourceDiagnosticSeverity.Error) { Origin = SourceDiagnosticOrigin.Composition };
            DiagnosticBag diagnostics = new();
            diagnostics.Add(failure);

            Assert.That(Parser.Parse(source, diagnostics), Is.Null);
            Assert.That(diagnostics, Is.EqualTo(new[] { failure }));
        }

        [Test]
        public static void Parse_ShouldPreserveWarningsWhileReturningCompleteDocument()
        {
            ComposedTemplate content = Compose("using System.Text\nhtml\n  body\n    p Content");
            SourceDiagnostic warning = new("Earlier warning", SourceDiagnosticSeverity.Warning) { Origin = SourceDiagnosticOrigin.Composition };
            ComposedTemplate source = new(content.Tokens, content.Usings, [warning], content.Dependencies);
            DiagnosticBag diagnostics = CreateDiagnostics(source);

            Document? document = Parser.Parse(source, diagnostics);

            Assert.That(document, Is.Not.Null);
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(document!.DocType, Is.SameAs(DocType.Html));
                    Assert.That(document.Body.Nodes, Has.Count.EqualTo(1));
                    Assert.That(document.Usings.Select(static name => name.ToString()), Is.EqualTo(new[] { "System.Text" }));
                    Assert.That(diagnostics, Is.EqualTo(new[] { warning }));
                }
            );
        }

        [Test]
        public static void Parse_ShouldThrowCombinedDiagnosticsFromCompatibilityOverload()
        {
            ComposedTemplate source = Compose("?\ndiv#first#second\np Valid\nelse");

            SourceException exception = Assert.Throws<SourceException>(() => Parser.Parse(source))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.Diagnostics, Has.Count.EqualTo(3));
                    Assert.That(exception.Diagnostics[0], Is.SameAs(source.Diagnostics[0]));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 1, 2, 4 }));
                    Assert.That(source.Diagnostics, Has.Count.EqualTo(1));
                }
            );
        }

        [TestCase("?\nhtml")]
        [TestCase("else\nhtml")]
        [TestCase("html\n?")]
        [TestCase("html\nelse")]
        public static void Parse_ShouldNotInferDoctypeWhenErrorsExist(string input)
        {
            ComposedTemplate source = Compose(input);
            DiagnosticBag diagnostics = CreateDiagnostics(source);
            Parser parser = new(source, diagnostics);

            Assert.That(parser.Parse(), Is.Null);
            Assert.That(parser.DocumentType, Is.Null);
        }

        [Test]
        public static void Parse_ShouldHonorCancellationDuringRecovery()
        {
            using CancellationTokenSource cancellation = new();
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(3);
            tokens.Setup(value => value[0]).Returns(new ElseToken { SourceSpan = Source(1) });
            tokens.Setup(value => value[1]).Callback(cancellation.Cancel).Returns(new NewlineToken { SourceSpan = Source(2) });
            tokens.Setup(value => value[2]).Returns(new EosToken { SourceSpan = Source(2) });
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => Parser.Parse(source, diagnostics, cancellation.Token))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellation.Token));
        }

        [Test]
        public static void Parse_ShouldPropagateInvariantFailureDuringRecovery()
        {
            InvalidOperationException failure = new("Token storage failed");
            Mock<IReadOnlyList<Token>> tokens = new(MockBehavior.Strict);
            tokens.SetupGet(value => value.Count).Returns(2);
            tokens.Setup(value => value[0]).Returns(new ElseToken { SourceSpan = Source(1) });
            tokens.Setup(value => value[1]).Throws(failure);
            ComposedTemplate source = new(tokens.Object, [], [], []);
            DiagnosticBag diagnostics = new();

            Assert.That(Assert.Throws<InvalidOperationException>(() => Parser.Parse(source, diagnostics)), Is.SameAs(failure));
        }
    }
}
