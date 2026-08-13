/********************************************************************************
* TemplateTokenWriterTests.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Composition.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class TemplateTokenWriterTests
    {
        #region Private
        private static string Serialize(string value)
        {
            using StringReader sourceText = new(value);
            using SourceReader source = new(sourceText);
            using StringWriter output = new() { NewLine = "\n" };

            new TemplateTokenWriter(output).Write(Lexer.Tokenize(source));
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
        [TestCase("div&attributes(attrs)")]
        [TestCase("extends layout.pug")]
        [TestCase("include includes/nav.pug")]
        [TestCase("p: strong")]
        [TestCase("br/")]
        [TestCase("p #[span]")]
        public static void Write_ShouldSerializeCanonicalStatements(string source) =>
            Assert.That(Serialize(source), Is.EqualTo(source + "\n"));

        [Test]
        public static void TextOutput_ShouldNormalizeEmbeddedLineBreaks()
        {
            using StringWriter output = new() { NewLine = "\n" };
            ITextOutput writer = new TemplateTokenWriter(output);

            writer.Write("");
            writer.Write("first\r\n\rsecond\nthird");
            writer.Write("");

            Assert.That(output.ToString(), Is.EqualTo("first\n\nsecond\nthird"));
        }

        [Test]
        public static void TokenWriteTo_ShouldHandleStructuralTokens()
        {
            using StringWriter output = new() { NewLine = "\n" };
            ITextOutput writer = new TemplateTokenWriter(output);
            SourceLocation location = new(1, 1);

            Token[] tokens =
            [
                new IndentToken
                {
                    Document = null,
                    Start = location,
                    End = location,
                    Width = 2
                },
                new StartPipelessTextToken
                {
                    Document = null,
                    Start = location,
                    End = location
                },
                new MixinBlockToken
                {
                    Document = null,
                    Start = location,
                    End = location
                }
            ];

            foreach (Token token in tokens)
                token.WriteTo(writer);

            Assert.That(output.ToString(), Is.EqualTo("block"));
        }

        [Test]
        public static void Write_ShouldEscapeLiteralInterpolationMarkers() =>
            Assert.That(Serialize(@"p \#{name} \!{html}"), Is.EqualTo("p \\#{name} \\!{html}\n"));

        [Test]
        public static void Write_ShouldSeparateAttributesWithoutCommas()
        {
            string result = Serialize("p(class=\"a\" id=\"b\")");

            Assert.That(result, Is.EqualTo("p(class=\"a\" id=\"b\")\n"));
            Assert.That(Serialize(result), Is.EqualTo(result));
        }

        [Test]
        public static void Write_ShouldPreservePipelessTextBoundaries()
        {
            const string c_source = "div\n  script.\n    hello\n    #{name}";

            Assert.That(Serialize(c_source), Is.EqualTo(c_source + "\n"));
        }

        [Test]
        public static void Write_ShouldPreserveMultilineComments()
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
        public static void Write_ShouldNormalizeUnbufferedCodeInsideNestedBlock()
        {
            const string c_source = "div\n  - Foo(); Bar()";
            const string c_expected = "div\n  -\n    Foo();\n    Bar();\n";

            Assert.That(Serialize(c_source), Is.EqualTo(c_expected));
        }
    }
}
