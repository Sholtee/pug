/********************************************************************************
* TokenTests.EscapedAttributeSpread.cs                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class EscapedAttributeSpreadTokenTests : TokenTest
    {
        [TestCase("{{...attrs}}", "{...attrs}")]
        [TestCase("{{!...attrs}}", "{!...attrs}")]
        [TestCase("{{...browser && { onclick: () => alert('x') }}}", "{...browser && { onclick: () => alert('x') }}")]
        [TestCase("{{...{ outer: { inner: true }}}}", "{...{ outer: { inner: true }}}")]
        public static void TryTokenize_ShouldReturnEscapedAttributeSpreadToken(string input, string expectedName)
        {
            using SourceReader source = new(new StringReader(input + " next"));

            Token token = AssertTokenizes<EscapedAttributeSpreadToken>(new LexerState(source));

            Assert.That(token, Is.TypeOf<EscapedAttributeSpreadToken>());

            EscapedAttributeSpreadToken attribute = (EscapedAttributeSpreadToken) token;
            Assert.Multiple
            (
                () =>
                {
                    Assert.That(attribute.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(attribute.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(attribute.HasFollowingItem, Is.True);
                    Assert.That(attribute.Expression, Is.SameAs(CSharpSyntax.Empty));
                    Assert.That(attribute.MustEscape, Is.False);
                    Assert.That(attribute.Name, Is.EqualTo(expectedName));
                }
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleLeadingWhitespace()
        {
            const string c_input = " {{...attrs}}";
            using SourceReader source = new(new StringReader(c_input + " next"));

            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>
            (
                new LexerState(source)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Name, Is.EqualTo("{...attrs}"));
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_input.Length + 2)));
                    Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
                }
            );
        }

        [Test]
        public static void WriteTo_FollowingItemShouldBeSeparatedByWhitespace()
        {
            using SourceReader source = new(new StringReader("{{...attrs}} next"));
            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>
            (
                new LexerState(source)
            );
            using StringWriter output = new();

            token.WriteTo(new TokenWriter(output));

            Assert.That(output.ToString(), Is.EqualTo("{{...attrs}} "));
        }

        [Test]
        public static void TryTokenize_ShouldRecognizeClosingAttributeList()
        {
            const string c_input = "{{...attrs}}";
            using SourceReader source = new(new StringReader(c_input + ")"));

            EscapedAttributeSpreadToken token = (EscapedAttributeSpreadToken) AssertTokenizes<EscapedAttributeSpreadToken>
            (
                new LexerState(source)
            );

            Assert.That(token.HasFollowingItem, Is.False);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(')'));
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{{")]
        [TestCase("{...attrs}")]
        [TestCase("{{attrs}}")]
        [TestCase("{{..attrs}}")]
        [TestCase("text{{...attrs}}")]
        public static void TryTokenize_ShouldRejectNonEscapedAttributeSpread(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EscapedAttributeSpreadToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("{{...attrs}", 12)]
        [TestCase("{{...attrs}}x", 13)]
        public static void TryTokenize_ShouldThrowForInvalidDelimiter(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<EscapedAttributeSpreadToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
