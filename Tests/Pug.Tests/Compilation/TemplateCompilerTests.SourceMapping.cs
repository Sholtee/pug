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

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Exceptions;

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
