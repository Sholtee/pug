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
        public static void Diagnostics_ShouldDefaultToEmpty()
        {
            EosToken token = new() { SourceSpan = default };

            Assert.That(token.Diagnostics, Is.Empty);
        }

        [Test]
        public static void HasErrors_ShouldDefaultToFalse()
        {
            EosToken token = new() { SourceSpan = default };

            Assert.That(token.HasErrors, Is.False);
        }

        [TestCase(SourceDiagnosticSeverity.Hidden, false)]
        [TestCase(SourceDiagnosticSeverity.Information, false)]
        [TestCase(SourceDiagnosticSeverity.Warning, false)]
        [TestCase(SourceDiagnosticSeverity.Error, true)]
        public static void HasErrors_ShouldFollowSeverity(SourceDiagnosticSeverity severity, bool expected)
        {
            EosToken token = new()
            {
                SourceSpan = default,
                Diagnostics = [new SourceDiagnostic("Diagnostic", severity)]
            };

            Assert.That(token.HasErrors, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public static void HasErrors_ShouldFindErrorAtAnyPosition(int errorIndex)
        {
            SourceDiagnostic[] diagnostics =
            [
                new("Warning", SourceDiagnosticSeverity.Warning),
                new("Warning", SourceDiagnosticSeverity.Warning),
                new("Warning", SourceDiagnosticSeverity.Warning)
            ];
            diagnostics[errorIndex] = new SourceDiagnostic("Error", SourceDiagnosticSeverity.Error);
            EosToken token = new() { SourceSpan = default, Diagnostics = diagnostics };

            Assert.That(token.HasErrors, Is.True);
        }

        [Test]
        public static void Diagnostics_CopyShouldPreserveCollection()
        {
            EosToken
                original = new()
                {
                    SourceSpan = default,
                    Diagnostics = [new SourceDiagnostic("Error", SourceDiagnosticSeverity.Error)]
                },
                copy = original with { SourceSpan = new(null, new(1, 1), new(1, 2)) };

            // A record copy shares the stable diagnostics collection instead of cloning it.
            Assert.That(copy.Diagnostics, Is.SameAs(original.Diagnostics));
        }

        [Test]
        public static void Diagnostics_CopyShouldKeepCollectionsSeparate()
        {
            SourceDiagnostic[]
                originalDiagnostics = [new SourceDiagnostic("Error", SourceDiagnosticSeverity.Error)],
                replacementDiagnostics = [new SourceDiagnostic("Warning", SourceDiagnosticSeverity.Warning)];

            EosToken
                original = new() { SourceSpan = default, Diagnostics = originalDiagnostics },
                copy = original with { Diagnostics = replacementDiagnostics };

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(copy.Diagnostics, Is.SameAs(replacementDiagnostics));
                    Assert.That(original.Diagnostics, Is.SameAs(originalDiagnostics));
                }
            );
        }

        [TestCase(SourceDiagnosticSeverity.Error, SourceDiagnosticSeverity.Warning, false)]
        [TestCase(SourceDiagnosticSeverity.Warning, SourceDiagnosticSeverity.Error, true)]
        public static void HasErrors_CopyShouldUseReplacement(SourceDiagnosticSeverity originalSeverity, SourceDiagnosticSeverity replacementSeverity, bool expected)
        {
            EosToken
                original = new()
                {
                    SourceSpan = default,
                    Diagnostics = [new SourceDiagnostic("Original diagnostic", originalSeverity)]
                },
                copy = original with { Diagnostics = [new("Replacement diagnostic", replacementSeverity)] };

            Assert.That(copy.HasErrors, Is.EqualTo(expected));
        }
    }
}
