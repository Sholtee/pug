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
