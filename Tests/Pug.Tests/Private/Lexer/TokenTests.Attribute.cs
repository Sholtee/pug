/********************************************************************************
* TokenTests.Attribute.cs                                                       *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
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
                    Start = new Location(1, 1),
                    End = new Location(1, 8),
                    Name = "checked",
                    Value = "checked",
                    MustEscape = false
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 9)));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("disabled"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnQuotedValueWithQuotes()
        {
            const string input = "title=\"hello\" next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Name = "title",
                    Value = "\"hello\"",
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnBareExpressionValue()
        {
            const string expression = "GetClass(Model[0])";
            string input = $"class={expression} next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Name = "class",
                    Value = expression,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnUnescapedValue()
        {
            const string input = "html!=content next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Name = "html",
                    Value = "content",
                    MustEscape = false
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnParenthesizedExpressionValue()
        {
            const string expression = "(await GetClassAsync())";
            string input = $"class={expression} next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Name = "class",
                    Value = expression,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveExpressionWrapperWhenFollowedByMemberAccess()
        {
            const string expression = "(await GetClassAsync()).Value";
            string input = $"class={expression} next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(AttributeToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new AttributeToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Name = "class",
                    Value = expression,
                    MustEscape = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 2)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("next"));
        }

        [TestCase("title=\"unterminated")]
        [TestCase("class=)")]
        public static void TryTokenize_ShouldThrowForInvalidValue(string input)
        {
            SourceReader source = new(new StringReader(input));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(AttributeToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Does.StartWith("Invalid"));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
