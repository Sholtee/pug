/********************************************************************************
* CompositionResultTests.cs                                                     *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Composition.Tests
{
    [TestFixture]
    internal sealed class CompositionResultTests
    {
        [Test]
        public static void Constructor_SuccessShouldExposeTemplateAndDependencies()
        {
            ComposedTemplate template = new([], []);
            TemplateReference[] dependencies = [new(new SourceDocument("Entry.pug", "Entry.pug"))];

            CompositionResult result = new(template, [], dependencies);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.Empty);
                    Assert.That(result.Template!.Value.Tokens, Is.SameAs(template.Tokens));
                    Assert.That(result.Template!.Value.Usings, Is.SameAs(template.Usings));
                    Assert.That(result.Dependencies, Is.SameAs(dependencies));
                }
            );
        }

        [Test]
        public static void Constructor_FailureShouldExposeDiagnosticsAndDependenciesWithoutThrowing()
        {
            SourceDiagnostic[] diagnostics = [new("Composition failed", SourceDiagnosticSeverity.Error)];
            TemplateReference[] dependencies = [new(new SourceDocument("Missing.pug", "Missing.pug"))];
            CompositionResult result = new(null, diagnostics, dependencies);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.False);
                    Assert.That(result.Template, Is.Null);
                    Assert.That(result.Diagnostics, Is.SameAs(diagnostics));
                    Assert.That(result.Dependencies, Is.SameAs(dependencies));
                }
            );
        }

        [Test]
        public static void Constructor_WarningShouldNotInvalidateCompletedTemplate()
        {
            SourceDiagnostic warning = new("Warning", SourceDiagnosticSeverity.Warning);
            CompositionResult result = new(new ComposedTemplate([], []), [warning], []);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result.IsValid, Is.True);
                    Assert.That(result.Diagnostics, Is.EqualTo(new[] { warning }));
                }
            );
        }
    }
}
