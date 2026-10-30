/********************************************************************************
* GeneratorDiagnosticsTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

using RoslynDiagnostic = Microsoft.CodeAnalysis.Diagnostic;
using RoslynDiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

namespace Pug.SourceGeneration.Tests
{
    [TestFixture]
    internal sealed class GeneratorDiagnosticsTests
    {
        public static IEnumerable<TestCaseData> Descriptors_ShouldExposeStableEnabledErrorIds_Cases
        {
            get
            {
                yield return new TestCaseData(GeneratorDiagnostics.InvalidDeclaration, "PUG901");
                yield return new TestCaseData(GeneratorDiagnostics.MissingInput, "PUG902");
                yield return new TestCaseData(GeneratorDiagnostics.TemplateFailure, "PUG903");
                yield return new TestCaseData(GeneratorDiagnostics.InvalidConfiguration, "PUG904");
                yield return new TestCaseData(GeneratorDiagnostics.DuplicateExport, "PUG905");
            }
        }

        [TestCaseSource(nameof(Descriptors_ShouldExposeStableEnabledErrorIds_Cases))]
        public static void Descriptors_ShouldExposeStableEnabledErrorIds(DiagnosticDescriptor descriptor, string expectedId)
        {
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(descriptor.Id, Is.EqualTo(expectedId));
                    Assert.That(descriptor.Category, Is.EqualTo("Pug.SourceGeneration"));
                    Assert.That(descriptor.DefaultSeverity, Is.EqualTo(RoslynDiagnosticSeverity.Error));
                    Assert.That(descriptor.IsEnabledByDefault, Is.True);
                }
            );
        }

        [Test]
        public static void MissingInput_ShouldFormatTemplateName()
        {
            RoslynDiagnostic diagnostic = RoslynDiagnostic.Create(GeneratorDiagnostics.MissingInput, Location.None, "Views/Page.pug");

            Assert.That(diagnostic.GetMessage(CultureInfo.InvariantCulture), Does.Contain("Views/Page.pug"));
        }
    }
}
