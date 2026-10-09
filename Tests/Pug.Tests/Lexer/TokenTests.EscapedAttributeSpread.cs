/********************************************************************************
* TokenTests.EscapedAttributeSpread.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class EscapedAttributeSpreadTokenTests : TokenTest
    {
        [TestCase("{{...attrs}}", "{...attrs}")]
        [TestCase("{{!...attrs}}", "{!...attrs}")]
        [TestCase("{{...browser && { onclick: () => alert('x') }}}", "{...browser && { onclick: () => alert('x') }}")]
        [TestCase("{{...{ outer: { inner: true }}}}", "{...{ outer: { inner: true }}}")]
        public static void TryTokenize_ShouldPreserveLiteralSpread(string input, string expectedName)
        {
            using SourceReader source = new(new StringReader(input));

            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo(expectedName));
                    Assert.That(token.Expression, Is.SameAs(CSharpSyntax.Empty));
                    Assert.That(token.MustEscape, Is.False);
                }
            );
        }

        [TestCase("", 1, 1)]
        [TestCase(" \t", 1, 3)]
        [TestCase("\r\n ", 2, 2)]
        public static void TryTokenize_ShouldExcludeWhitespaceFromSpan(string whitespace, int line, int column)
        {
            const string c_input = "{{...attrs}}";
            using SourceReader source = new(new StringReader(whitespace + c_input + " next"));

            Token token = AssertTokenizes<EscapedAttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(line, column)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(line, column + c_input.Length)));
                }
            );
        }

        [TestCase(" next", true)]
        [TestCase(",next", true)]
        [TestCase(" , \t next", true)]
        [TestCase("", false)]
        [TestCase(" \t", false)]
        [TestCase(")", false)]
        [TestCase(" \t)", false)]
        [TestCase(",)", false)]
        [TestCase(", \t)", false)]
        public static void TryTokenize_ShouldDetectFollowingItem(string suffix, bool expected)
        {
            using SourceReader source = new(new StringReader("{{...attrs}}" + suffix));

            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>(CreateStateFor(source));

            Assert.That(token.HasFollowingItem, Is.EqualTo(expected));
        }

        [TestCase(" next", "next")]
        [TestCase(",next", "next")]
        [TestCase(" \t,next", "next")]
        [TestCase(", next", " next")]
        [TestCase(")", ")")]
        [TestCase(" \t)", ")")]
        [TestCase("", "")]
        public static void TryTokenize_ShouldConsumeSeparators(string suffix, string remaining)
        {
            string input = "{{...attrs}}" + suffix;
            using SourceReader source = new(new StringReader(input));

            AssertTokenizes<EscapedAttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length - remaining.Length + 1)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("{{...attrs}}", "{{...attrs}}")]
        [TestCase("{{!...attrs}}", "{{!...attrs}}")]
        [TestCase("{{...{ inner: true }}}", "{{...{ inner: true }}}")]
        [TestCase("{{...attrs}} next", "{{...attrs}} ")]
        [TestCase("{{...attrs}},next", "{{...attrs}} ")]
        [TestCase("{{...attrs}})", "{{...attrs}}")]
        public static void WriteTo_ShouldWriteEscapedSpread(string input, string expected)
        {
            using SourceReader source = new(new StringReader(input));
            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>(CreateStateFor(source));
            using StringWriter output = new();

            token.WriteTo(new TokenWriter(output));

            Assert.That(output.ToString(), Is.EqualTo(expected));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{{")]
        [TestCase("{...attrs}")]
        [TestCase("{{attrs}}")]
        [TestCase("{{..attrs}}")]
        [TestCase("{{!..attrs}}")]
        [TestCase("text{{...attrs}}")]
        [TestCase(" \t{{attrs}}")]
        public static void TryTokenize_ShouldRejectOtherInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EscapedAttributeSpreadToken>(CreateStateFor(source));
        }

        [TestCase("{{...attrs", 11)]
        [TestCase("{{...attrs}", 12)]
        [TestCase("{{...attrs\n}}", 11)]
        [TestCase("{{...attrs\r\n}}", 11)]
        [TestCase("{{...attrs}}x", 13)]
        public static void TryTokenize_ShouldReportInvalidDelimiter(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<EscapedAttributeSpreadToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
