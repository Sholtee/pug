/********************************************************************************
* TemplateCompilerTests.SourceMapping.cs                                        *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
    using Lexer;
    using Properties;

    internal static partial class TemplateCompilerTests
    {
        #region Private
        private sealed record ExpectedDiagnostic(string? Code, string? Document, int? Line, int? Column);

        private sealed record ExpectedResult(ExpectedDiagnostic[] Diagnostics, string LanguageVersion = "latest", bool IsLexerError = false);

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
        // The result retains the complete diagnostic sequence.
        [Test]
        public static void TemplateChecking_ShouldPreserveCollectedDiagnostics([Values] bool diagnosticsOnly)
        {
            SourceDocument document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug"));
            const string c_source = "div#first#second\n?\np Valid\nelse";

            TemplateDiagnostics result = diagnosticsOnly
                ? s_compiler.GetDiagnosticsText<EmptyModel>(c_source, document)
                : s_compiler.CompileText<EmptyModel>(c_source, document);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.False);
                    Assert.That(result.EntryDocument, Is.SameAs(document));
                    Assert.That(result.ModelType, Is.EqualTo(typeof(EmptyModel)));
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(3));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[]
                    {
                        DiagnosticOrigin.Lexer,
                        DiagnosticOrigin.Parser,
                        DiagnosticOrigin.Parser
                    }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location!.Value.Line), Is.EqualTo(new[] { 2, 1, 4 }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location?.Column), Is.EqualTo(new[] { 1, 10, 1 }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document), Is.All.EqualTo(document));
                    Assert.That(result.Diagnostics[1].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(result.Diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
        }

        // A failed include and an included lexer error stay ahead of parser diagnostics,
        // whose locations remain attached to their original source documents.
        [Test]
        public static void TemplateChecking_ShouldCombineDiagnosticsAcrossIncludeRecovery([Values] bool diagnosticsOnly)
        {
            SourceDocument
                document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug")),
                fragment = new("Fragment.pug", Path.GetFullPath("Fragment.pug"));

            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")))
                .Throws(new FileNotFoundException());
            sourceFactory
                .Setup(factory => factory(fragment))
                .Returns(() => new StringReader("?\ndiv#first#second"));

            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });

            const string c_source = "include Missing.pug\ninclude Fragment.pug\nelse";
            TemplateDiagnostics result = diagnosticsOnly
                ? compiler.GetDiagnosticsText<EmptyModel>(c_source, document)
                : compiler.CompileText<EmptyModel>(c_source, document);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.False);
                    Assert.That(result.Diagnostics, Has.Count.EqualTo(4));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Origin), Is.EqualTo(new[]
                    {
                        DiagnosticOrigin.Composition,
                        DiagnosticOrigin.Lexer,
                        DiagnosticOrigin.Parser,
                        DiagnosticOrigin.Parser
                    }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Document), Is.EqualTo(new[] { document, fragment, fragment, document }));
                    Assert.That(result.Diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(1, 1), new SourceLocation(1, 1), new SourceLocation(2, 10), new SourceLocation(3, 1) }));
                    Assert.That(result.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_IncludeSourceResolutionFailed, "Missing.pug")));
                    Assert.That(result.Diagnostics[2].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(IdToken))));
                    Assert.That(result.Diagnostics[3].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.Parser_UnexpectedToken, nameof(ElseToken))));
                }
            );
            sourceFactory.Verify(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")), Times.Once);
            sourceFactory.Verify(factory => factory(fragment), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        // An unavailable parent layout hides dependent grammar and includes from diagnosis.
        [Test]
        public static void TemplateChecking_ShouldReportUnavailableCompositionWithoutParserErrors([Values] bool diagnosticsOnly)
        {
            SourceDocument document = new("Diagnostics.pug", Path.GetFullPath("Diagnostics.pug"));
            Mock<Func<SourceDocument, TextReader>> sourceFactory = new(MockBehavior.Strict);
            sourceFactory
                .Setup(factory => factory(It.Is<SourceDocument>(source => source.Name == "Missing.pug")))
                .Throws(new FileNotFoundException());
            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default with { SourceFactory = sourceFactory.Object });
            const string c_source = "extends Missing.pug\nblock content\n  div#first#second\n  include Hidden.pug\n  else";

            TemplateDiagnostics result = diagnosticsOnly ? compiler.GetDiagnosticsText<EmptyModel>(c_source, document) : compiler.CompileText<EmptyModel>(c_source, document);
            Diagnostic diagnostic = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsSuccess, Is.False);
                    Assert.That(diagnostic.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.TemplateTokenReader_ExtendsSourceResolutionFailed, "Missing.pug")));
                    Assert.That(diagnostic.Origin, Is.EqualTo(DiagnosticOrigin.Composition));
                    Assert.That(diagnostic.Severity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostic.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(diagnostic.Document, Is.EqualTo(document));
                }
            );
            sourceFactory.Verify(factory => factory(It.IsAny<SourceDocument>()), Times.Once);
            sourceFactory.VerifyNoOtherCalls();
        }

        [Test]
        [SetUICulture("en-US")] // Roslyn localizes CS0103, and this test checks the exact English message.
        public static void TemplateChecking_ShouldBindSharedPartialForEachEntry([Values] bool diagnosticsOnly)
        {
            const string
                c_validEntry = "Article.pug",
                c_invalidEntry = "Index.pug",
                c_partial = "Partial.pug",
                c_layout = "Layout.pug";

            Dictionary<string, string> sources = new()
            {
                [c_validEntry] = $"extends {c_layout}",
                [c_invalidEntry] = $"extends {c_layout}",
                [c_layout] = $"include {c_partial}",
                [c_partial] = "p Heading\np= ElementName"
            };

            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out _)
            );

            TemplateDiagnostics
                valid = diagnosticsOnly ? compiler.GetDiagnosticsFile<TemplateData>(c_validEntry) : compiler.CompileFile<TemplateData>(c_validEntry),
                invalid = diagnosticsOnly ? compiler.GetDiagnosticsFile<EmptyModel>(c_invalidEntry) : compiler.CompileFile<EmptyModel>(c_invalidEntry);

            Diagnostic error = invalid.Diagnostics.Single(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(valid.IsSuccess, Is.True);
                    Assert.That(valid.EntryDocument?.Name, Is.EqualTo(c_validEntry));
                    Assert.That(valid.ModelType, Is.EqualTo(typeof(TemplateData)));
                    Assert.That(invalid.IsSuccess, Is.False);
                    Assert.That(invalid.EntryDocument?.Name, Is.EqualTo(c_invalidEntry));
                    Assert.That(invalid.ModelType, Is.EqualTo(typeof(EmptyModel)));
                    Assert.That(error.Code, Is.EqualTo("CS0103"));
                    Assert.That(error.Message, Is.EqualTo("The name 'ElementName' does not exist in the current context"));
                    Assert.That(error.Document?.Name, Is.EqualTo(c_partial));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 4)));
                }
            );
        }

        [Test]
        public static void TemplateChecking_ShouldReportUnknownIterationTypeOnceInIncludedFile([Values] bool diagnosticsOnly)
        {
            const string c_partial = "each-type.pug";
            Dictionary<string, string> sources = new()
            {
                [c_entryFile] = $"section\n  include {c_partial}",
                [c_partial] = "each (UnknownType user) in new int[1]\n  p= user"
            };
            TemplateCompiler compiler = new
            (
                CreateOptions(sources, out _)
            );

            TemplateDiagnostics result = diagnosticsOnly
                ? compiler.GetDiagnosticsFile<EmptyModel>(c_entryFile)
                : compiler.CompileFile<EmptyModel>(c_entryFile);
            Diagnostic error = result.Diagnostics.Single();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo("CS0246"));
                    Assert.That(error.Document?.Name, Is.EqualTo(c_partial));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
                }
            );
        }

        public static IEnumerable<TestCaseData> TemplateChecking_ShouldReportExpectedMappedDiagnostics_Cases
        {
            get
            {
                foreach (string expectedFile in Directory.GetFiles(Path.Combine(Environment.CurrentDirectory, "Compilation", "PugFiles", "SourceMapping"), "*.errors.json", SearchOption.AllDirectories).OrderBy(static file => file, StringComparer.Ordinal))
                {
                    string pugFile = Path.ChangeExtension(Path.ChangeExtension(expectedFile, null), ".pug");
                    foreach (bool diagnosticsOnly in new[] { false, true })
                        yield return new TestCaseData(pugFile, expectedFile, diagnosticsOnly).SetName
                        (
                            nameof(TemplateChecking_ShouldReportExpectedMappedDiagnostics) + $"({Path.GetFileName(pugFile)},diagnosticsOnly:{diagnosticsOnly})"
                        );
                }
            }
        }

        [TestCaseSource(nameof(TemplateChecking_ShouldReportExpectedMappedDiagnostics_Cases))]
        public static void TemplateChecking_ShouldReportExpectedMappedDiagnostics(string pugFile, string expectedFile, bool diagnosticsOnly)
        {
            ExpectedResult expected = JsonSerializer.Deserialize<ExpectedResult>(File.ReadAllText(expectedFile))!;
            TemplateCompiler compiler = new(TestUtilities.TestCompilationOptions.Default with { LanguageVersion = expected.LanguageVersion });
            string source = File.ReadAllText(pugFile);
            SourceDocument document = new(Path.GetFileName(pugFile), pugFile);
            TemplateDiagnostics result = diagnosticsOnly ? compiler.GetDiagnosticsText<EmptyModel>(source, document) : compiler.CompileText<EmptyModel>(source, document);

            ExpectedDiagnostic[] actual = Order
            (
                result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select
                (
                    static diagnostic => new ExpectedDiagnostic
                    (
                        diagnostic.Code,
                        diagnostic.Document?.Name,
                        diagnostic.Location?.Line,
                        diagnostic.Location?.Column
                    )
                )
            );

            Assert.Multiple(() =>
            {
                Assert.That(result.IsSuccess, Is.False);
                if (result is CompilationResult<EmptyModel> compilation)
                    Assert.That(compilation.RenderDelegate, Is.Null);

                Assert.That(result.Diagnostics.Select(diagnostic => diagnostic.Origin), Is.All.EqualTo(expected.IsLexerError ? DiagnosticOrigin.Lexer : DiagnosticOrigin.Compilation));
                Assert.That(actual, Is.EqualTo(Order(expected.Diagnostics)), string.Join("\n", result.Diagnostics));
            });
        }
    }
}
