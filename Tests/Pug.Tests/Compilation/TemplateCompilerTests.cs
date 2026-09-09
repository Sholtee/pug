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
    }
}
