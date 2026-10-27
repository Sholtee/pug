/********************************************************************************
* TokenWriterTests.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using Microsoft.CodeAnalysis.CSharp;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class TokenWriterTests
    {
        #region Private
        private static string Serialize(string value, string newLine = "\n")
        {
            using StringReader sourceText = new(value);
            using SourceReader source = new(sourceText);
            using StringWriter output = new() { NewLine = newLine };

            DiagnosticBag diagnostics = new();
            TokenWriter.Write(output, Lexer.Tokenize(source, diagnostics));
            Assert.That(diagnostics.Count, Is.Zero);
            return output.ToString();
        }
        #endregion

        [TestCase("p Hello", "p Hello\n")]
        [TestCase("p #{name}", "p #{name}\n")]
        [TestCase("| Hello", "| Hello\n")]
        [TestCase("p ", "p \n")]
        public static void Write_ShouldPreserveExplicitInlineTextBoundaries(string source, string expected) =>
            Assert.That(Serialize(source), Is.EqualTo(expected));

        [TestCase("block content")]
        [TestCase("block prepend content")]
        [TestCase("block append content")]
        [TestCase("each (Item item) in items")]
        [TestCase("each (Item item, int index) in items")]
        [TestCase("mixin list")]
        [TestCase("mixin list(string[] items)")]
        [TestCase("+list")]
        [TestCase("+list(items)")]
        [TestCase("case user.Role")]
        [TestCase("when Role.Admin")]
        [TestCase("default")]
        [TestCase("if user.IsAdmin")]
        [TestCase("unless user.IsAdmin")]
        [TestCase("else if user.IsAdmin")]
        [TestCase("else")]
        [TestCase("while user.HasItems")]
        [TestCase("using System.Collections.Generic")]
        [TestCase(":markdown")]
        [TestCase("p= title")]
        [TestCase("p!= html")]
        [TestCase("#{tagName}")]
        [TestCase(".button")]
        [TestCase("#main")]
        [TestCase("div({...attrs})")]
        [TestCase("div({!...attrs})")]
        [TestCase("div({{...attrs}})")]
        [TestCase("extends layout.pug")]
        [TestCase("include includes/nav.pug")]
        [TestCase("include:markdown article.md")]
        [TestCase("include:markdown(breaks=true) article.md")]
        [TestCase("p: strong")]
        [TestCase("br/")]
        [TestCase("p #[span]")]
        [TestCase("p !{html}")]
        [TestCase("p(title!=html)")]
        [TestCase("div({...attrs} id=\"value\")")]
        public static void Write_ShouldSerializeCanonicalStatementWithFinalLineBreak(string source) =>
            Assert.That(Serialize(source), Is.EqualTo(source + "\n"));

        [Test]
        public static void Write_ShouldNormalizeEmbeddedLineBreaksToConfiguredNewLine()
        {
            using StringWriter output = new() { NewLine = "\n" };

            TokenWriter.Write(output, new TextToken { SourceSpan = default, Value = "first\r\n\rsecond\nthird" });

            Assert.That(output.ToString(), Is.EqualTo("first\n\nsecond\nthird\n"));
        }

        // Even empty text starts a line, which is terminated when stream serialization completes.
        [TestCase("", "\n")]
        [TestCase("content", "content\n")]
        public static void Write_ShouldPreserveContentBeforeEmptyValue(string content, string expected)
        {
            using StringWriter output = new() { NewLine = "\n" };

            TokenWriter.Write
            (
                output,
                new TextToken { SourceSpan = default, Value = content },
                new TextToken { SourceSpan = default, Value = "" }
            );

            Assert.That(output.ToString(), Is.EqualTo(expected));
        }

        // Structural markers emit no text when written directly, leaving only the following visible token in the output.
        [Test]
        public static void WriteTo_ShouldEmitOnlyContentWhenStructuralMarkersPrecedeContent()
        {
            Mock<ITextOutput> writer = new(MockBehavior.Strict);
            writer.Setup(output => output.Write("block"));
            SourceLocation location = new(1, 1);

            Token[] tokens =
            [
                new IndentToken
                {
                    SourceSpan = new
                    (
                        null,
                        location,
                        location
                    ),
                    Width = 2
                },
                new StartPipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        location,
                        location
                    )
                },
                new MixinBlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        location,
                        location
                    )
                }
            ];

            foreach (Token token in tokens)
                token.WriteTo(writer.Object);

            writer.Verify(output => output.Write("block"), Times.Once);
            writer.VerifyNoOtherCalls();
        }

        [Test]
        public static void Write_ShouldKeepLiteralInterpolationMarkersEscaped() =>
            Assert.That(Serialize(@"p \#{name} \!{html}"), Is.EqualTo("p \\#{name} \\!{html}\n"));

        [Test]
        public static void Write_ShouldPreserveBareInterpolationMarkers() =>
            Assert.That(Serialize("p #!"), Is.EqualTo("p #!\n"));

        [Test]
        public static void Write_ShouldPreserveSpaceSeparatedAttributes()
        {
            string result = Serialize("p(class=\"a\" disabled id=\"b\")");

            Assert.That(result, Is.EqualTo("p(class=\"a\" disabled id=\"b\")\n"));
        }

        [Test]
        public static void Write_ShouldSerializeSpaceSeparatedAttributesIdempotently()
        {
            string result = Serialize("p(class=\"a\" disabled id=\"b\")");

            Assert.That(Serialize(result), Is.EqualTo(result));
        }

        [Test]
        public static void Write_ShouldPreserveNestedPipelessTextBoundaries()
        {
            const string c_source = "div\n  script.\n    hello\n    #{name}";

            Assert.That(Serialize(c_source), Is.EqualTo(c_source + "\n"));
        }

        [Test]
        public static void Write_ShouldIndentInitialPipelessInterpolation()
        {
            const string c_source = "script.\n  #{name}";

            Assert.That(Serialize(c_source), Is.EqualTo(c_source + "\n"));
        }

        // The pipeless-start marker changes writer state so the first interpolation receives one nested indentation level.
        [Test]
        public static void Write_ShouldAddNestedIndentationAfterPipelessStart()
        {
            using StringWriter output = new() { NewLine = "\n" };
            SourceLocation location = new(1, 1);
            Token[] tokens =
            [
                new StartPipelessTextToken
                {
                    SourceSpan = new
                    (
                        null,
                        location,
                        location
                    )
                },
                new TextInterpolationToken
                {
                    SourceSpan = new
                    (
                        null,
                        location,
                        location
                    ),
                    Expression = new(SyntaxFactory.IdentifierName("name"), null),
                    MustEscape = true
                }
            ];

            TokenWriter.Write(output, tokens);

            Assert.That(output.ToString(), Is.EqualTo("  #{name}\n"));
        }

        [Test]
        public static void Write_ShouldPreserveNestedContentInMultilineComments()
        {
            const string c_source = "main\n  // Rendered\n    first\n      second\n  //- Silent\n    ignored\n  p Outside";

            Assert.That(Serialize(c_source), Is.EqualTo(c_source + "\n"));
        }

        [Test]
        public static void Write_ShouldPreserveTrailingLineBreakAfterNestedContent()
        {
            const string c_source = "div\n  p Hello\n";

            Assert.That(Serialize(c_source), Is.EqualTo(c_source));
        }

        [Test]
        public static void Write_ShouldNormalizeNestedInlineUnbufferedCode()
        {
            const string c_source = "div\n  - Foo(); Bar()";
            const string c_expected = "div\n  -\n    Foo();\n    Bar();\n";

            Assert.That(Serialize(c_source), Is.EqualTo(c_expected));
        }

        [Test]
        public static void Write_ShouldNormalizeMultilineUnbufferedCodeIndentationWithCrLf()
        {
            const string c_source = "-\r\n      if (enabled)\r\n        Render(title);";
            const string c_expected = "-\r\n  if (enabled)\r\n    Render(title);\r\n";

            Assert.That(Serialize(c_source, "\r\n"), Is.EqualTo(c_expected));
        }

        [Test]
        public static void Stringify_ShouldReturnEmptyStringForEmptyStream() =>
            Assert.That(TokenWriter.Stringify(), Is.Empty);

        [Test]
        public static void Stringify_ShouldNormalizeLineBreaksToLineFeed()
        {
            string result = TokenWriter.Stringify(new TextToken { SourceSpan = default, Value = "first\r\nsecond\rthird\n" });

            Assert.That(result, Is.EqualTo("first\nsecond\nthird\n"));
        }

        [Test]
        public static void Write_ShouldStartEachCallWithFreshIndentation()
        {
            using StringWriter output = new() { NewLine = "\n" };

            TokenWriter.Write
            (
                output,
                new IndentToken { SourceSpan = default, Width = 2 },
                new TextToken { SourceSpan = default, Value = "first" }
            );
            TokenWriter.Write(output, new TextToken { SourceSpan = default, Value = "second" });

            Assert.That(output.ToString(), Is.EqualTo("  first\nsecond\n"));
        }
    }
}
