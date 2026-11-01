/********************************************************************************
* TemplateGenerationTests.Lowering.cs                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;
using System.Threading;

using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    using Lexer;
    using Properties;

    internal sealed partial class TemplateGenerationTests
    {
        [Test]
        public static void Lower_CachedGenerationShouldPreserveInputsAndProduceImplementation()
        {
            TemplateGeneration
                original = CreateGeneration("p content"),
                lowered = original.Lower(CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered.IsLowered, Is.True);
                    Assert.That(lowered.Implementation, Is.Not.Null);
                    Assert.That(lowered.TemplateFiles, Is.SameAs(original.TemplateFiles));
                    Assert.That(lowered.ParseOptions, Is.SameAs(original.ParseOptions));
                    Assert.That(lowered.Request, Is.SameAs(original.Request));
                    Assert.That(lowered, Is.EqualTo(original));
                    Assert.That(lowered.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                    Assert.That(original.Implementation, Is.Null);
                }
            );
        }

        [Test]
        public static void Lower_CachedGenerationShouldPreserveInputsWhenReportingFailure()
        {
            TemplateGeneration
                original = CreateGeneration("else\n  p orphan"),
                failed = original.Lower(CancellationToken.None);

            RoslynDiagnostic diagnostic = AssertDiagnostic
            (
                failed,
                "PUG014",
                string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(failed.IsLowered, Is.False);
                    Assert.That(failed.TemplateFiles, Is.SameAs(original.TemplateFiles));
                    Assert.That(failed.ParseOptions, Is.SameAs(original.ParseOptions));
                    Assert.That(failed.Request, Is.SameAs(original.Request));
                    Assert.That(failed, Is.EqualTo(original));
                    Assert.That(failed.GetHashCode(), Is.EqualTo(original.GetHashCode()));
                    Assert.That(original.Diagnostics, Is.Empty);
                }
            );
        }

        [TestCase("?", "PUG001")]
        [TestCase("if\n  p Body", "CS1733")]
        public static void Lower_ShouldPreserveLexicalErrorsWithoutProducingImplementation(string damaged, string expectedCode)
        {
            TemplateGeneration
                generation = CreateGeneration("p Before\n" + damaged + "\np After"),
                lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic diagnostic = lowered.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.IsValid, Is.False);
                    Assert.That(generation.Template!.Tokens, Is.Not.Null);
                    Assert.That(lowered.Template, Is.SameAs(generation.Template));
                    Assert.That(lowered.IsLowered, Is.False);
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(diagnostic.Id, Is.EqualTo(expectedCode));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.DefaultSeverity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.WarningLevel, Is.Zero);
                    Assert.That(diagnostic.Descriptor.IsEnabledByDefault, Is.True);
                    Assert.That(diagnostic.Descriptor.Category, Is.EqualTo("Pug.SourceGeneration"));
                    Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(1));
                    Assert.That(lowered.Diagnostics!.Select(static item => item.ToString()), Is.EqualTo(generation.Diagnostics!.Select(static item => item.ToString())));
                }
            );
        }

        // Composition diagnostics precede independently discovered parser errors, even when their
        // source locations are later in the template. A valid sibling makes the trailing else
        // independent of the damaged statement.
        [TestCase("?", "PUG001", 0, 3)]
        [TestCase("if\n  p Body", "CS1733", 2, 4)]
        [TestCase("include Missing.pug", "PUG018", 0, 3)]
        public static void Lower_ShouldAppendParserErrorsToUpstreamDiagnostics(string damaged, string upstreamCode, int upstreamErrorColumn, int lastErrorLine)
        {
            TemplateGeneration
                generation = CreateGeneration("div#first#second\n" + damaged + "\np Valid\nelse"),
                lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic[] diagnostics = [.. lowered.Diagnostics!];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(lowered.IsValid, Is.False);
                    Assert.That(diagnostics, Has.Length.EqualTo(3));
                    Assert.That(diagnostics[0].ToString(), Is.EqualTo(generation.Diagnostics!.Single().ToString()));
                    Assert.That(diagnostics.Select(static item => item.Id), Is.EqualTo(new[] { upstreamCode, "PUG014", "PUG014" }));
                    Assert.That(diagnostics.Select(static item => item.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().StartLinePosition.Line), Is.EqualTo(new[] { 1, 0, lastErrorLine }));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().StartLinePosition.Character), Is.EqualTo(new[] { upstreamErrorColumn, 9, 0 }));
                    Assert.That(diagnostics.Select(static item => item.Location.GetLineSpan().Path), Is.All.EqualTo(Path.Combine(Path.GetTempPath(), "PugTests", "Views", "Page.pug")));
                    Assert.That(diagnostics[1].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(diagnostics[2].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // Lowering must not append parser errors to the reusable composition snapshot.
        // The valid sibling keeps the orphan else independent of include recovery.
        [Test]
        public static void Lower_ShouldPreserveCompositionDiagnosticsAcrossRepeatedCalls()
        {
            TemplateGeneration generation = CreateGeneration("include Missing.pug\np Valid\nelse");

            TemplateGeneration
                first = generation.Lower(CancellationToken.None),
                second = generation.Lower(CancellationToken.None);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(generation.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(generation.Template!.Diagnostics, Has.Count.EqualTo(1));
                    Assert.That(first.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(second.Diagnostics, Has.Count.EqualTo(2));
                    Assert.That(second.Diagnostics!.Select(static diagnostic => diagnostic.ToString()), Is.EqualTo(first.Diagnostics!.Select(static diagnostic => diagnostic.ToString())));
                }
            );
        }

        // A missing condition leaves the if token available, so the parser must also
        // diagnose its missing indentation before the unindented sibling.
        [Test]
        public static void Lower_ShouldDiagnoseMissingBodyAfterMissingCondition()
        {
            TemplateGeneration
                generation = CreateGeneration("p Before\nif\np After"),
                lowered = generation.Lower(CancellationToken.None);
            RoslynDiagnostic[] diagnostics = [.. lowered.Diagnostics!];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics, Has.Length.EqualTo(2));
                    Assert.That(diagnostics.Select(static item => item.Id), Is.EqualTo(new[] { "CS1733", "PUG001" }));
                    Assert.That(diagnostics[0].ToString(), Is.EqualTo(generation.Diagnostics!.Single().ToString()));
                    Assert.That(diagnostics.Select(static item => item.Severity), Is.All.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostics[1].GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.Token_Expected, nameof(IndentationToken))));
                    Assert.That(diagnostics[1].Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(2));
                    Assert.That(diagnostics[1].Location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(0));
                    Assert.That(lowered.Implementation, Is.Null);
                }
            );
        }

        [TestCase(false)]
        [TestCase(true)]
        public static void Lower_ShouldPreserveUnavailableCompositionWithoutParsing(bool canceled)
        {
            TemplateGeneration generation = CreateGeneration("extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else");
            Assert.That(generation.Template!.Tokens, Is.Null);

            TemplateGeneration lowered = generation.Lower(new CancellationToken(canceled));
            RoslynDiagnostic diagnostic = lowered.Diagnostics!.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(lowered, Is.SameAs(generation));
                    Assert.That(lowered.Implementation, Is.Null);
                    Assert.That(diagnostic.Id, Is.EqualTo("PUG017"));
                    Assert.That(diagnostic.Severity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(diagnostic.GetMessage(Resources.Culture), Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Line, Is.EqualTo(0));
                    Assert.That(diagnostic.Location.GetLineSpan().StartLinePosition.Character, Is.EqualTo(0));
                }
            );
        }

        [TestCase("p content")]
        [TestCase("?\np content")]
        public static void Lower_ShouldPropagateCancellationWhenContentIsAvailable(string source)
        {
            TemplateGeneration generation = CreateGeneration(source);
            CancellationToken cancellationToken = new(canceled: true);

            OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => generation.Lower(cancellationToken))!;

            Assert.That(exception.CancellationToken, Is.EqualTo(cancellationToken));
        }
    }
}

