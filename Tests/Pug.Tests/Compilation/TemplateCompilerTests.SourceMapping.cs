/********************************************************************************
* TemplateCompilerTests.SourceMapping.cs                                        *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using Moq;
using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Exceptions;
    using Lexer;
    using Properties;

    internal static partial class TemplateCompilerTests
    {
        #region Private
        private sealed record ExpectedDiagnostic(string? Code, string Document, int Line, int Column);

        private sealed record ExpectedResult(ExpectedDiagnostic[] Diagnostics, string LanguageVersion = "latest", bool IsParserError = false);

        private static ExpectedDiagnostic[] Order(IEnumerable<ExpectedDiagnostic> diagnostics) =>
        [
            .. diagnostics
                .OrderBy(static diagnostic => diagnostic.Document, StringComparer.Ordinal)
                .ThenBy(static diagnostic => diagnostic.Line)
                .ThenBy(static diagnostic => diagnostic.Column)
                .ThenBy(static diagnostic => diagnostic.Code, StringComparer.Ordinal)
        ];
        #endregion

        // Upstream diagnostics are reported before parser diagnostics, without sorting by location.
        // Runtime compilation translates that complete diagnostic sequence into one SourceException.
        [Test]
        public static void CompileText_ShouldPreserveCollectedSourceDiagnostics()
        {
            SourceDocument document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug"));
            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default);
            const string c_source = "div#first#second\n?\np Valid\nelse";

            SourceException exception = Assert.Throws<SourceException>(() => compiler.CompileText(c_source, document))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.InnerException, Is.Null);
                    Assert.That(exception.Diagnostics, Has.Count.EqualTo(3));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[]
                    {
                        SourceDiagnosticOrigin.Lexer,
                        SourceDiagnosticOrigin.Parser,
                        SourceDiagnosticOrigin.Parser
                    }));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 1, 4 }));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Column), Is.EqualTo(new[] { 1, 10, 1 }));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Document), Is.All.EqualTo(document));
                    Assert.That(exception.Diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(exception.Diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // A failed include and an included lexer error stay ahead of parser diagnostics,
        // whose locations remain attached to their original source documents.
        [Test]
        public static void CompileText_ShouldCombineDiagnosticsAcrossIncludeRecovery()
        {
            SourceDocument
                document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug")),
                fragment = new("Fragment.pug", Path.GetFullPath("Fragment.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")))
                .Throws(new FileNotFoundException());
            sourceFactory.Setup(factory => factory(fragment)).Returns(() => new StringReader("?\ndiv#first#second"));
            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });

            SourceException exception = Assert.Throws<SourceException>(() => compiler.CompileText("include Missing.pug\ninclude Fragment.pug\nelse", document))!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.InnerException, Is.Null);
                    Assert.That(exception.Diagnostics, Has.Count.EqualTo(4));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[]
                    {
                        SourceDiagnosticOrigin.Composition,
                        SourceDiagnosticOrigin.Lexer,
                        SourceDiagnosticOrigin.Parser,
                        SourceDiagnosticOrigin.Parser
                    }));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Document), Is.EqualTo(new[] { document, fragment, fragment, document }));
                    Assert.That(exception.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(1, 1), new SourceLocation(2, 10), new SourceLocation(3, 1) }));
                    Assert.That(exception.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Missing.pug")));
                    Assert.That(exception.Diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(exception.Diagnostics[3].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
            sourceFactory.Verify(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(fragment), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // An unavailable parent layout hides dependent grammar and includes from diagnosis.
        [Test]
        public static void CompileText_ShouldReportUnavailableCompositionWithoutParserErrors()
        {
            SourceDocument document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")))
                .Throws(new FileNotFoundException());
            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });
            const string c_source = "extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else";

            SourceException exception = Assert.Throws<SourceException>(() => compiler.CompileText(c_source, document))!;
            SourceDiagnostic diagnostic = exception.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(exception.InnerException, Is.Null);
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostic.Origin, Is.EqualTo(SourceDiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Severity, Is.EqualTo(SourceDiagnosticSeverity.Error));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Document, Is.EqualTo(document));
                }
            );
            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        public static IEnumerable<TestCaseData> Cases
        {
            get
            {
                foreach (string expectedFile in Directory
                    .GetFiles
                    (
                        Path.Combine(Environment.CurrentDirectory, "Compilation", "PugFiles", "SourceMapping"),
                        "*.errors.json",
                        SearchOption.AllDirectories
                    )
                    .OrderBy(static file => file, StringComparer.Ordinal))
                {
                    string pugFile = Path.ChangeExtension(Path.ChangeExtension(expectedFile, null), ".pug");

                    yield return new TestCaseData(pugFile, expectedFile).SetName
                    (
                        nameof(CompileText_ShouldReportExpectedMappedDiagnostics) + $"({Path.GetFileName(pugFile)})"
                    );
                }
            }
        }

        [TestCaseSource(nameof(Cases))]
        public static void CompileText_ShouldReportExpectedMappedDiagnostics(string pugFile, string expectedFile)
        {
            ExpectedResult expected = JsonSerializer.Deserialize<ExpectedResult>(File.ReadAllText(expectedFile))!;
            CompilationOptions options = TestUtilities.TestCompilationOptions.Default with { LanguageVersion = expected.LanguageVersion };
            SourceException exception = Assert.Throws<SourceException>
            (
                () => new TemplateCompiler(options).CompileText
                (
                    File.ReadAllText(pugFile),
                    new SourceDocument(Path.GetFileName(pugFile), pugFile)
                )
            )!;

            ExpectedDiagnostic[] actual = Order
            (
                exception.Diagnostics.Select
                (
                    static diagnostic => new ExpectedDiagnostic
                    (
                        diagnostic.Code,
                        diagnostic.Document!.Name,
                        diagnostic.Location!.Value.Line,
                        diagnostic.Location!.Value.Column
                    )
                )
            );

            Assert.Multiple(() =>
            {
                Assert.That(exception.InnerException?.GetType(), Is.EqualTo(expected.IsParserError ? null : typeof(CompilationException)));
                Assert.That(exception.Diagnostics, Is.All.Property(nameof(SourceDiagnostic.Severity)).EqualTo(SourceDiagnosticSeverity.Error));
                Assert.That(exception.Diagnostics.Select(diagnostic => diagnostic.Origin), Is.All.EqualTo(expected.IsParserError ? SourceDiagnosticOrigin.Lexer : SourceDiagnosticOrigin.Compilation));
                Assert.That(actual, Is.EqualTo(Order(expected.Diagnostics)));
            });
        }
    }
}
