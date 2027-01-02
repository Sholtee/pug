/********************************************************************************
* TokenTests.Using.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;
    using TestUtilities;

    [TestFixture]
    internal sealed class UsingTokenTests : TokenTest
    {
        [TestCase("using System", "System", 7)]
        [TestCase("using  System.Collections.Generic  ", "System.Collections.Generic", 8)]
        [TestCase("using \u00a0System\u00a0 ", "System", 8)]
        [TestCase("using\tSystem.Text", "System.Text", 7)]
        [TestCase("using \tglobal::System.Text\t", "global::System.Text", 8)]
        public static void TryTokenize_ShouldReturnExpectedToken(string input, string namespaceName, int column)
        {
            using SourceReader source = new(new StringReader(input));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(token.Value.ToFullString(), Is.EqualTo(namespaceName));
                    Assert.That(token.Value.SourceSpan?.Start, Is.EqualTo(new SourceLocation(1, column)));
                    Assert.That(token.Value.SourceSpan?.End, Is.EqualTo(new SourceLocation(1, column + namespaceName.Length)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_using = "using System.Text";
            using SourceReader source = new(new StringReader(c_using + lineBreak + "p Next"));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_using.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("use System")]
        [TestCase("USING System")]
        [TestCase("usingNamespace")]
        [TestCase("using\u00a0System")]
        [TestCase(" using System")]
        [TestCase("-using System")]
        public static void TryTokenize_ShouldRejectNonMatchingInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UsingToken>(CreateStateFor(source));
        }

        [TestCase("using System;", "System;")]
        [TestCase("using   System  ;", "System  ;")]
        [TestCase("using static System.Math", "static System.Math")]
        [TestCase("using Alias = System.Text", "Alias = System.Text")]
        [TestCase("using System..Text", "System..Text")]
        public static void TryTokenize_ShouldRetainInvalidNamespaceForRecovery(string input, string namespaceName)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(UsingToken.TryTokenize(CreateStateFor(source), out UsingToken? token), Is.EqualTo(TokenizationResult.Matched));

            Assert.That(token!.Value.ToFullString(), Is.EqualTo(namespaceName));
        }

        [TestCase("using System;", 13, "CS1073")]
        [TestCase("using   System  ;", 17, "CS1073")]

        [TestCase("using Alias = System.Text", 13, "CS1073")]
        [TestCase("using System..Text", 14, "CS1001")]
        public static void TryTokenize_ShouldReportInvalidNamespaceDiagnosticAtInvalidSyntax(string input, int expectedColumn, string expectedCode)
        {
            using SourceReader source = new(new StringReader(input));

            _ = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Code, Is.EqualTo(expectedCode));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("using System /* comment */ ;", 28)]
        [TestCase("using /* leading */ System /* first */ /* second */ ;", 53)]
        public static void TryTokenize_ShouldReportTrailingTokenLocationAfterComments(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            _ = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out Diagnostic error);

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        // The source starts after pre-consumed text, so the diagnostic location must remain document-relative.
        [Test]
        public static void TryTokenize_ShouldReportAbsoluteDiagnosticLocationAfterPriorLines()
        {
            using SourceReader source = new(new StringReader("p\n  using System;"));
            source.Consume(4);

            _ = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out Diagnostic error);

            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 15)));
        }

        [TestCase("using System;")]
        [TestCase("using ")]
        public static void TryTokenize_ShouldConsumeEntireInvalidStatementAtEndOfInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            UsingToken token = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                }
            );
        }

        [TestCase("using System;", "\n")]
        [TestCase("using System;", "\r\n")]
        [TestCase("using ", "\n")]
        [TestCase("using ", "\r\n")]
        public static void TryTokenize_ShouldLeaveRemainderUnreadAfterInvalidStatement(string input, string lineBreak)
        {
            string suffix = lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input + suffix));

            UsingToken token = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out _);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Read(0, suffix.Length).ToString(), Is.EqualTo(suffix));
                }
            );
        }

        [TestCase("using")]
        [TestCase("using ")]
        [TestCase("using  ")]
        [TestCase("using \t")]
        [TestCase("using\n")]
        [TestCase("using\r\n")]
        public static void TryTokenize_ShouldRepresentMissingNamespaceWithMissingSyntax(string input)
        {
            using SourceReader source = new(new StringReader(input));

            UsingToken token = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out _);

            Assert.That(token.Value.Syntax.IsMissing, Is.True);
        }

        [TestCase("using", 6)]
        [TestCase("using ", 7)]
        [TestCase("using  ", 8)]
        [TestCase("using \t", 8)]
        [TestCase("using\n", 6)]
        [TestCase("using\r\n", 6)]
        public static void TryTokenize_ShouldReportMissingNamespaceDiagnosticAtValueLocation(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            _ = AssertTokenizesWithError<UsingToken>(CreateStateFor(source), out Diagnostic error);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "using")));
                    Assert.That(error.Code, Is.EqualTo("PUG007"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                }
            );
        }

        [TestCase("using System..Text")]
        [TestCase("using")]
        [TestCase("using /* comment */")]
        public static void Tokenize_ShouldKeepFollowingImportInPreambleAfterInvalidImport(string invalidImport)
        {
            using SourceReader source = new(new StringReader(invalidImport + "\nusing System.Linq\np Body"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();
            UsingToken[] imports = tokens.OfType<UsingToken>().ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(imports, Has.Length.EqualTo(2));
                    Assert.That(imports.Last().Value.ToFullString(), Is.EqualTo("System.Linq"));
                }
            );
        }

        [TestCase("using System..Text")]
        [TestCase("using")]
        [TestCase("using /* comment */")]
        public static void Tokenize_ShouldAllowFollowingBodyStatementAfterInvalidPreambleImport(string invalidImport)
        {
            using SourceReader source = new(new StringReader(invalidImport + "\nusing System.Linq\np Body"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.That(tokens.OfType<TagToken>().Select(static token => token.Value), Is.EqualTo(new[] { "p" }));
        }

        [TestCase("using System..Text")]
        [TestCase("using")]
        [TestCase("using /* comment */")]
        public static void Tokenize_ShouldNotProduceRecoveryTokenForInvalidPreambleImport(string invalidImport)
        {
            using SourceReader source = new(new StringReader(invalidImport + "\nusing System.Linq\np Body"));
            DiagnosticBag diagnostics = new();

            Token[] tokens = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.That(tokens.OfType<ErrorToken>(), Is.Empty);
        }

        [Test]
        public static void Tokenize_ShouldReportEachInvalidImportDiagnostic()
        {
            using SourceReader source = new(new StringReader("using System..Text\nusing\nusing System.Linq"));
            DiagnosticBag diagnostics = new();

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.That
            (
                diagnostics.Select(diagnostic => diagnostic.Location!.Value.Line),
                Is.EqualTo(new[] { 1, 2 })
            );
        }

        [TestCase("doctype html")]
        [TestCase("p Body")]
        public static void Tokenize_ShouldTreatStatementAsTagAfterPreamble(string body)
        {
            using SourceReader source = new(new StringReader(body + "\nusing System"));

            string[] tags = Tokenize(source)
                .OfType<TagToken>()
                .Select(static token => token.Value)
                .ToArray();

            Assert.That(tags, Does.Contain("using"));
        }
    }
}
