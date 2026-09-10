/********************************************************************************
* TemplateCompilerTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Linq;

using NUnit.Framework;

namespace Pug.Compilation.Tests
{
    using Exceptions;

    [TestFixture]
    internal static class TemplateCompilerTests
    {
        [Test]
        public static void CompileText_ShouldReportMappedCompilationErrorsAsSourceDiagnostics()
        {
            SourceDocument document = new("Views/Page.pug", "C:\\Views\\Page.pug");

            SourceException exception = Assert.Throws<SourceException>
            (
                () => new TemplateCompiler().CompileText
                (
                    "p= firstMissing\np= secondMissing",
                    document
                )
            )!;

            SourceDiagnostic[] diagnostics =
            [
                .. exception.Diagnostics.Where(static diagnostic => diagnostic.Code is "CS0103")
            ];

            Assert.Multiple(() =>
            {
                Assert.That(exception.InnerException, Is.TypeOf<CompilationException>());
                Assert.That(diagnostics, Has.Length.EqualTo(2));
                Assert.That(diagnostics, Is.All.Property(nameof(SourceDiagnostic.Severity)).EqualTo(SourceDiagnosticSeverity.Error));
                Assert.That(diagnostics.Select(static diagnostic => diagnostic.Location), Is.EqualTo(new[] { new SourceLocation(1, 4), new SourceLocation(2, 4) }));
                Assert.That(diagnostics, Is.All.Property(nameof(SourceDiagnostic.Document)).EqualTo(new SourceDocument(document.Name)));
            });
        }

        [Test]
        public static void CompileText_ShouldReportMappedCompilationErrorsFromEveryRemainingLowerer()
        {
            SourceDocument document = new("Views/Page.pug", "C:\\Views\\Page.pug");
            string template = string.Join
            (
                "\n",
                [
                    "if conditionalMissing",
                    "  p text",
                    "unless unlessMissing",
                    "  p text",
                    "each (object item) in itemsMissing",
                    "  p= item",
                    "case selectorMissing",
                    "  when labelMissing",
                    "    p text",
                    "while whileMissing",
                    "  p text",
                    "#{tagMissing}",
                    "div(value=attributeMissing {...spreadMissing})",
                    ":plain(value=filterArgumentMissing)",
                    "  Text #{filterContentMissing}",
                    "mixin sample(object value = defaultMissing)",
                    "  p= value",
                    "+sample(callMissing)",
                    "- _ = codeMissing;"
                ]
            );

            SourceException exception = Assert.Throws<SourceException>
            (
                () => new TemplateCompiler().CompileText(template, document)
            )!;

            SourceLocation[] locations =
            [
                .. exception.Diagnostics
                    .Where(static diagnostic => diagnostic.Code is "CS0103")
                    .Select(static diagnostic => diagnostic.Location)
                    .OrderBy(static location => location.Line)
                    .ThenBy(static location => location.Column)
            ];

            Assert.That
            (
                locations,
                Is.EqualTo
                (
                    new[]
                    {
                        new SourceLocation(1, 4),
                        new SourceLocation(3, 8),
                        new SourceLocation(5, 23),
                        new SourceLocation(7, 6),
                        new SourceLocation(8, 8),
                        new SourceLocation(10, 7),
                        new SourceLocation(12, 3),
                        new SourceLocation(13, 11),
                        new SourceLocation(13, 32),
                        new SourceLocation(14, 14),
                        new SourceLocation(15, 10),
                        new SourceLocation(16, 29),
                        new SourceLocation(18, 9),
                        new SourceLocation(19, 7)
                    }
                ),
                string.Join
                (
                    "\n",
                    exception.Diagnostics.Select
                    (
                        static diagnostic => $"{diagnostic.Code}: {diagnostic.Location} {diagnostic.Message}"
                    )
                )
            );
        }
    }
}
