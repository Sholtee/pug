/********************************************************************************
* TokenTests.Attribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class AttributeTokenTests
    {
        [Test]
        public static void TryTokenize_ShouldReturnAttributeTokenWithNameAsValue()
        {
            SourceReader source = new(new StringReader("checked disabled"));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 8),
                    Name = "checked",
                    Value = "checked",
                    MustEscape = false
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 9)));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("disabled"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnQuotedValueWithQuotes()
        {
            const string c_input = "title=\"hello\" next";
            int tokenEnd = c_input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Name = "title",
                    Value = "\"hello\"",
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnBareExpressionValue()
        {
            const string c_expression = "GetClass(Model[0])";
            string input = $"class={c_expression} next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Name = "class",
                    Value = c_expression,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnUnescapedValue()
        {
            const string c_input = "html!=content next";
            int tokenEnd = c_input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Name = "html",
                    Value = "content",
                    MustEscape = false
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("class=isEnabled ? \"active\" : \"inactive\" next", "isEnabled ? \"active\" : \"inactive\"")]
        [TestCase("class=value/* note */ next", "value/* note */")]
        [TestCase("class=[1, 2] next", "[1, 2]")]
        [TestCase("class=\"cica\" + variable next", "\"cica\" + variable")]
        [TestCase("class=await GetClassAsync() next", "await GetClassAsync()")]
        [TestCase("class=(await GetClassAsync()).Value next", "(await GetClassAsync()).Value")]
        public static void TryTokenize_ShouldReadSpacedCSharpExpression(string input, string expression)
        {
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Name = "class",
                    Value = expression,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("title=\"unterminated", 7)]
        [TestCase("class=)", 7)]
        [TestCase("class=value;next", 12)]
        [TestCase("class=(value\n)", 13)]
        public static void TryTokenize_ShouldThrowForInvalidValue(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(AttributeToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
