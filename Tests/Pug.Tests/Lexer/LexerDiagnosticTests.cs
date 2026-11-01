/********************************************************************************
* LexerDiagnosticTests.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class LexerDiagnosticTests
    {
        // +m(x +, y +)
        //
        // A single C# fragment can contain several syntax errors. Preserve every diagnostic in
        // Roslyn's reported order, including repeated codes and locations that are not sorted by
        // column. Map positions back to the Pug input and retain lexer severity, origin, and document.
        [TestCase("= x +", new[] { "CS1733" }, new[] { 6 })]
        [TestCase("= 'bad' extra", new[] { "CS1073", "CS1012" }, new[] { 9, 3 })]
        [TestCase("+m(x +, y +)", new[] { "CS1525", "CS1525" }, new[] { 7, 12 })]
        [TestCase("mixin m(int , string )", new[] { "CS1001", "CS1001" }, new[] { 13, 22 })]
        [TestCase("mixin list(items, count)", new[] { "CS1001", "CS1001" }, new[] { 17, 24 })]
        [TestCase("each (int , string ) in items", new[] { "CS1001", "CS1001" }, new[] { 11, 20 })]
        [TestCase("each (int 1item) in items", new[] { "CS1001", "CS1003", "CS1003", "CS1001" }, new[] { 11, 11, 12, 16 })]
        [TestCase("each (int item", new[] { "CS1026" }, new[] { 15 })]
        [TestCase("using A..B..", new[] { "CS1001", "CS1001", "CS1001" }, new[] { 9, 12, 13 })]
        [TestCase("using static System.Math", new[] { "CS1073", "CS1001" }, new[] { 7, 7 })]
        [TestCase("- int a = ; int b = ;", new[] { "CS1525", "CS1525" }, new[] { 11, 21 })]
        [TestCase("- var x =", new[] { "CS1525" }, new[] { 10 })]
        [TestCase("- using System;", new[] { "CS1001" }, new[] { 15 })]
        [TestCase("- class C {}", new[] { "CS1513", "CS1002" }, new[] { 3, 11 })]
        public static void Tokenize_ShouldPreserveEverySyntaxError(string input, string[] expectedCodes, int[] expectedColumns)
        {
            SourceDocument document = new
            (
                "Syntax.pug",
                Path.GetFullPath("Syntax.pug")
            );
            using SourceReader source = new
            (
                new StringReader(input),
                document
            );
            DiagnosticBag diagnostics = new();

            _ = Lexer.Tokenize(source, diagnostics)
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(expectedCodes));
                    Assert.That(diagnostics.Select(static error => error.Location!.Value.Column), Is.EqualTo(expectedColumns));
                    Assert.That(diagnostics.Select(static error => error.Location!.Value.Line), Is.All.EqualTo(1));
                    Assert.That(diagnostics.Select(static error => error.Severity), Is.All.EqualTo(DiagnosticSeverity.Error));
                    Assert.That(diagnostics.Select(static error => error.Origin), Is.All.EqualTo(DiagnosticOrigin.Lexer));
                    Assert.That(diagnostics.Select(static error => error.Document), Is.All.SameAs(source.Document));
                }
            );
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
            using SourceReader source = new
            (
                new StringReader("-" + lineBreak + "  var x = 10")
            );
            DiagnosticBag diagnostics = new();

            _ = Lexer.Tokenize(source, diagnostics)
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(diagnostics.Select(static error => error.Code), Is.EqualTo(new[] { "CS1003", "CS1002", "CS1513" }));
                    Assert.That(diagnostics.Select(static error => error.Location), Is.All.EqualTo(new SourceLocation(2, 13)));
                }
            );
        }

        // +m(value) @
        //
        // ToArray exhausts the lexer, so the entire stream is consumed. The boundary under test
        // belongs only to the embedded C# fragment: Roslyn receives "(value) @", but the call's
        // argument list ends at ')'. Its lookahead can still report CS1646 for the trailing @.
        // Discard that C# diagnostic because @ is outside the argument list, then let Pug handle
        // the remaining input. After a call or mixin declaration, Pug reports an expected-token
        // error. In "p(title=value) @" and "each ...: p @", Pug consumes @ as valid literal text.
        // The assertion excludes only CS1646; it allows other diagnostics in the bag.
        [TestCase("+m(value) @", "CS1646")]
        [TestCase("mixin m(int value) @", "CS1646")]
        [TestCase("each (int value) in items: p @", "CS1646")]
        [TestCase("p(title=value) @", "CS1646")]
        public static void Tokenize_ShouldExcludeCSharpErrorsBeyondConsumedFragment(string input, string excludedCode)
        {
            using SourceReader source = new
            (
                new StringReader(input)
            );
            DiagnosticBag diagnostics = new();

            _ = Lexer.Tokenize(source, diagnostics).ToArray();

            Assert.That(diagnostics.Select(static error => error.Code), Does.Not.Contain(excludedCode));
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
        [TestCase("-\n  #pragma warning disable CS1030\n  #warning hidden\n  ;")]
        [TestCase("= `\n  #warning ignored`\n  1")]
        [TestCase("+m(`\n  #warning ignored`\n  1)")]
        [TestCase("mixin m(`\n  #warning ignored`\n  int value)")]
        public static void Tokenize_ShouldLeaveWarningsToCompilation(string input)
        {
            using SourceReader source = new
            (
                new StringReader(input)
            );
            DiagnosticBag diagnostics = new();

            _ = Lexer.Tokenize(source, diagnostics)
                .ToArray();

            Assert.That(diagnostics, Is.Empty);
        }
    }
}
