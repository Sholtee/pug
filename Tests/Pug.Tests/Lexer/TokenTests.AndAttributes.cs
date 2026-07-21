/********************************************************************************
* TokenTests.AndAttributes.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class AndAttributesTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnAndAttributesToken()
        {
            SourceReader source = new(new StringReader("&attributes(attrs) text"));

            Token token = AssertTokenizes<AndAttributesToken>(new LexerState(source));
            AssertExpressionToken<AndAttributesToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, 19),
                "attrs"
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 19)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForEmptyExpression()
        {
            SourceReader source = new(new StringReader("&attributes()"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<AndAttributesToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 13)));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedExpression()
        {
            const string c_value = "new Dictionary<string, object?> { [\"attr-2\"] = \"bar)\", ['x'] = '(' }";
            string input = $"&attributes({c_value})";

            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<AndAttributesToken>(new LexerState(source));
            AssertExpressionToken<AndAttributesToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [Test]
        public static void TryTokenize_ShouldHandleEscapedQuotes()
        {
            const string c_value = "new { title = \"She said \\\"hi)\\\"\" }";
            string input = $"&attributes({c_value}) next";

            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<AndAttributesToken>(new LexerState(source));
            AssertExpressionToken<AndAttributesToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length - 4),
                c_value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length - 4)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInCSharpExpression_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInCSharpExpression_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInCSharpExpression(string lineBreak)
        {
            string value =
                "new Dictionary<string, object?>" + lineBreak +
                "{" + lineBreak +
                "    [\"class\"] = \"primary\"" + lineBreak +
                "}";

            string input = $"&attributes({value})";
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<AndAttributesToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("&Attributes(attrs)")]
        [TestCase("&attributes")]
        [TestCase("&attributes (attrs)")]
        [TestCase("&attributes[attrs]")]
        [TestCase("&attributes{attrs}")]
        [TestCase("&attributes1(attrs)")]
        [TestCase("&attributes_(attrs)")]
        [TestCase("text&attributes(attrs)")]
        public static void TryTokenize_ShouldRejectNonAndAttributesToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            AssertRejects<AndAttributesToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidExpression()
        {
            const string c_input = "&attributes(attrs";
            SourceReader source = new(new StringReader(c_input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<AndAttributesToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(source.GetLocation(c_input.Length)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldRejectMultipleExpressions()
        {
            SourceReader source = new(new StringReader("&attributes(first, second)"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<AndAttributesToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 18)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
