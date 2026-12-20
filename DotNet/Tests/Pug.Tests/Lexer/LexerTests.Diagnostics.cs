/********************************************************************************
* LexerTests.Diagnostics.cs                                                     *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using TestUtilities;

    internal sealed partial class LexerTests
    {
        #region Private
        private const string
            c_identifierExpected = "CS1001",
            c_semicolonExpected = "CS1002",
            c_syntaxTokenExpected = "CS1003",
            c_tooManyCharactersInCharacterLiteral = "CS1012",
            c_closeParenthesisExpected = "CS1026",
            c_warningDirective = "CS1030",
            c_unexpectedToken = "CS1073",
            c_closeBraceExpected = "CS1513",
            c_invalidExpressionTerm = "CS1525",
            c_expressionExpected = "CS1733";

        /// <summary>
        /// Fully tokenizes the input and returns its diagnostics after disposing the source reader.
        /// </summary>
        private static DiagnosticBag CollectDiagnostics(string input, SourceDocument? document = null)
        {
            using SourceReader source = new
            (
                new StringReader(input),
                document
            );
            DiagnosticBag diagnostics = new();

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            return diagnostics;
        }
        #endregion

        // +m(x +, y +)
        //
        // A single C# fragment can contain several syntax errors. Preserve every diagnostic in
        // Roslyn's reported order, including repeated codes and locations that are not sorted by
        // column. Map positions back to the Pug input and retain lexer severity, origin, and document.
        [TestCase("= x +", new[] { c_expressionExpected }, new[] { 6 })]
        [TestCase("= /* gap */ return", new[] { c_invalidExpressionTerm, c_unexpectedToken }, new[] { 13, 13 })]
        [TestCase("= /* gap */ return`\r\n  ", new[] { c_invalidExpressionTerm, c_unexpectedToken }, new[] { 13, 13 })]
        [TestCase("= return`\n  /* comment */", new[] { c_invalidExpressionTerm, c_unexpectedToken }, new[] { 3, 3 })]
        [TestCase("= return`\n`\n`\n", new[] { c_invalidExpressionTerm, c_unexpectedToken }, new[] { 3, 3 })]
        [TestCase("= return`\n  value", new[] { c_invalidExpressionTerm, c_unexpectedToken }, new[] { 3, 3 })]
        [TestCase("= 'bad' extra", new[] { c_unexpectedToken, c_tooManyCharactersInCharacterLiteral }, new[] { 9, 3 })]
        [TestCase("+m(x +, y +)", new[] { c_invalidExpressionTerm, c_invalidExpressionTerm }, new[] { 7, 12 })]
        [TestCase("mixin m(int , string )", new[] { c_identifierExpected, c_identifierExpected }, new[] { 13, 22 })]
        [TestCase("mixin list(items, count)", new[] { c_identifierExpected, c_identifierExpected }, new[] { 17, 24 })]
        [TestCase("each (int , string ) in items", new[] { c_identifierExpected, c_identifierExpected }, new[] { 11, 20 })]
        [TestCase("each (int 1item) in items", new[] { c_identifierExpected, c_syntaxTokenExpected, c_syntaxTokenExpected, c_identifierExpected }, new[] { 11, 11, 12, 16 })]
        [TestCase("each (int item", new[] { c_closeParenthesisExpected }, new[] { 15 })]
        [TestCase("using A..B..", new[] { c_identifierExpected, c_identifierExpected, c_identifierExpected }, new[] { 9, 12, 13 })]
        [TestCase("using static System.Math", new[] { c_unexpectedToken, c_identifierExpected }, new[] { 7, 7 })]
        [TestCase("- int a = ; int b = ;", new[] { c_invalidExpressionTerm, c_invalidExpressionTerm }, new[] { 11, 21 })]
        [TestCase("- var x =", new[] { c_invalidExpressionTerm }, new[] { 10 })]
        [TestCase("- using System;", new[] { c_identifierExpected }, new[] { 15 })]
        [TestCase("- class C {}", new[] { c_closeBraceExpected, c_semicolonExpected }, new[] { 3, 11 })]
        public static void Tokenize_ShouldPreserveEverySyntaxError(string input, string[] expectedCodes, int[] expectedColumns)
        {
            SourceDocument document = new
            (
                "Syntax.pug",
                Path.GetFullPath("Syntax.pug")
            );
            DiagnosticBag diagnostics = CollectDiagnostics(input, document);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(expectedCodes));
                    Assert.That(diagnostics.Select(static error => error.Location!.Value.Column), Is.EqualTo(expectedColumns));
                    Assert.That(diagnostics.Select(static error => error.Location!.Value.Line), Is.All.EqualTo(1));
                    Assert.That(diagnostics.Select(static error => error.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static error => error.Origin), Is.All.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostics.Select(static error => error.Document), Is.All.SameAs(document));
                }
            );
        }

        // = return`
        //   'bad'
        //
        // "return" cannot start an expression, so Roslyn treats 'bad' as a skipped token.
        // Cutting the input at the first newline would lose CS1012 for the multi-character
        // literal. The diagnostic must point to its opening quote on the continued line.
        [Test]
        public static void Tokenize_ShouldLocateErrorInSkippedTokenAfterContinuation()
        {
            DiagnosticBag diagnostics = CollectDiagnostics("= return`\n  'bad'");

            Diagnostic error = diagnostics.Single(static diagnostic => diagnostic.Code is c_tooManyCharactersInCharacterLiteral);
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 3)));
        }

        // -
        //   var x = 10
        //
        // The missing semicolon also produces errors against the synthetic C# block wrapper.
        // Map all three diagnostics to the end of the original code line, for both LF and CRLF.
        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void Tokenize_ShouldMapMissingStatementTerminatorFromSyntheticWrapper(string lineBreak)
        {
            DiagnosticBag diagnostics = CollectDiagnostics("-" + lineBreak + "  var x = 10");

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(new[] { c_syntaxTokenExpected, c_semicolonExpected, c_closeBraceExpected }));
                    Assert.That(diagnostics.Select(static error => error.Location), Is.All.EqualTo(new SourceLocation(2, 13)));
                }
            );
        }

        // Pug handles the trailing @ as an error after calls/mixins or as literal tag text.
        // C# lookahead must not contribute diagnostics for it.
        [TestCase("+m(value) @", new[] { DiagnosticCode.ExpectedToken })]
        [TestCase("mixin m(int value) @", new[] { DiagnosticCode.ExpectedToken })]
        [TestCase("each (int value) in items: p @", new DiagnosticCode[0])]
        [TestCase("p(title=value) @", new DiagnosticCode[0])]
        public static void Tokenize_ShouldExcludeCSharpErrorsBeyondConsumedFragment(string input, DiagnosticCode[] expectedCodes)
        {
            DiagnosticBag diagnostics = CollectDiagnostics(input);

            Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(expectedCodes.Select(static code => code.ToCode())));
        }

        // -
        //   #warning first
        //   ;
        //   #warning second
        //
        // Warning directives are valid C# and must not populate the lexer's syntax-error bag.
        // Cover multiple warnings, a suppressed warning, and directives in escaped multiline
        // expressions, arguments, and parameters; warning reporting belongs to compilation.
        [TestCase("-\n  #warning first\n  ;\n  #warning second")]
        [TestCase("-\n  #pragma warning disable " + c_warningDirective + "\n  #warning hidden\n  ;")]
        [TestCase("= `\n  #warning ignored`\n  1")]
        [TestCase("+m(`\n  #warning ignored`\n  1)")]
        [TestCase("mixin m(`\n  #warning ignored`\n  int value)")]
        public static void Tokenize_ShouldLeaveWarningsToCompilation(string input)
        {
            DiagnosticBag diagnostics = CollectDiagnostics(input);

            Assert.That(diagnostics, Is.Empty);
        }
    }
}
