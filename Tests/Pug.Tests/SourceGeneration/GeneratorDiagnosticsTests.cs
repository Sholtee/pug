/********************************************************************************
* GeneratorDiagnosticsTests.cs                                                  *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.Globalization;

using Microsoft.CodeAnalysis;
using NUnit.Framework;

namespace Pug.SourceGeneration.Tests
{
    [TestFixture]
    internal sealed class GeneratorDiagnosticsTests
    {
        public static IEnumerable<TestCaseData> Descriptors_ShouldExposeStableEnabledErrorIds_Cases
        {
            get
            {
                yield return new TestCaseData(GeneratorDiagnostics.InvalidDeclaration, "PUG001");
                yield return new TestCaseData(GeneratorDiagnostics.MissingInput, "PUG002");
                yield return new TestCaseData(GeneratorDiagnostics.TemplateFailure, "PUG003");
                yield return new TestCaseData(GeneratorDiagnostics.InvalidConfiguration, "PUG004");
                yield return new TestCaseData(GeneratorDiagnostics.DuplicateExport, "PUG005");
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
                    Assert.That(descriptor.DefaultSeverity, Is.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(descriptor.IsEnabledByDefault, Is.True);
                }
            );
        }

        [Test]
        public static void MissingInput_ShouldFormatTemplateName()
        {
            Diagnostic diagnostic = Diagnostic.Create(GeneratorDiagnostics.MissingInput, Location.None, "Views/Page.pug");

            Assert.That(diagnostic.GetMessage(CultureInfo.InvariantCulture), Does.Contain("Views/Page.pug"));
        }
    }
}
