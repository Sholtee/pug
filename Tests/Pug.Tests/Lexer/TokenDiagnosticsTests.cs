/********************************************************************************
* TokenDiagnosticsTests.cs                                                      *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class TokenDiagnosticsTests
    {
        [Test]
        public static void Diagnostics_DefaultShouldBeEmptyAndHaveNoErrors()
        {
            EosToken token = new() { SourceSpan = default };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Diagnostics, Is.Empty);
                    Assert.That(token.HasErrors, Is.False);
                }
            );
        }

        [Test]
        public static void HasErrors_NonErrorDiagnosticsShouldReturnFalse()
        {
            SourceDiagnostic[] diagnostics =
            [
                new("Hidden diagnostic", SourceDiagnosticSeverity.Hidden),
                new("Information diagnostic", SourceDiagnosticSeverity.Information),
                new("Warning diagnostic", SourceDiagnosticSeverity.Warning)
            ];
            EosToken token = new() { SourceSpan = default, Diagnostics = diagnostics };

            Assert.That(token.HasErrors, Is.False);
        }

        [Test]
        public static void HasErrors_ErrorDiagnosticShouldReturnTrue()
        {
            SourceDiagnostic error = new("Error diagnostic", SourceDiagnosticSeverity.Error);
            SourceDiagnostic[] diagnostics = [error];
            EosToken token = new() { SourceSpan = default, Diagnostics = diagnostics };

            Assert.That(token.HasErrors, Is.True);
        }

        [Test]
        public static void HasErrors_ErrorBetweenNonErrorDiagnosticsShouldReturnTrue()
        {
            SourceDiagnostic[] diagnostics =
            [
                new("Warning diagnostic", SourceDiagnosticSeverity.Warning),
                new("Error diagnostic", SourceDiagnosticSeverity.Error),
                new("Information diagnostic", SourceDiagnosticSeverity.Information)
            ];
            EosToken token = new() { SourceSpan = default, Diagnostics = diagnostics };

            Assert.That(token.HasErrors, Is.True);
        }

        [Test]
        public static void Diagnostics_RecordCopyShouldPreserveAttachedDiagnostics()
        {
            SourceDiagnostic error = new("Error diagnostic", SourceDiagnosticSeverity.Error);
            SourceDiagnostic[] diagnostics = [error];
            EosToken original = new() { SourceSpan = default, Diagnostics = diagnostics };

            EosToken copy = original with { SourceSpan = new(null, new(1, 1), new(1, 2)) };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(copy.Diagnostics, Is.SameAs(original.Diagnostics));
                    Assert.That(copy.Diagnostics[0], Is.SameAs(error));
                    Assert.That(copy.HasErrors, Is.True);
                }
            );
        }

        [Test]
        public static void Diagnostics_ReplacingDiagnosticsOnRecordCopyShouldLeaveOriginalUnchanged()
        {
            SourceDiagnostic
                error = new("Error diagnostic", SourceDiagnosticSeverity.Error),
                warning = new("Warning diagnostic", SourceDiagnosticSeverity.Warning);
            SourceDiagnostic[]
                originalDiagnostics = [error],
                replacementDiagnostics = [warning];
            EosToken original = new() { SourceSpan = default, Diagnostics = originalDiagnostics };

            EosToken copy = original with { Diagnostics = replacementDiagnostics };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(copy.Diagnostics, Is.SameAs(replacementDiagnostics));
                    Assert.That(copy.HasErrors, Is.False);
                    Assert.That(original.Diagnostics, Is.SameAs(originalDiagnostics));
                    Assert.That(original.HasErrors, Is.True);
                }
            );
        }
    }
}
