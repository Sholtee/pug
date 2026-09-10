/********************************************************************************
* TokenTests.Tag.cs                                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class TagTokenTests : TokenTest
    {
        [TestCase("p", "p")]
        [TestCase("div", "div")]
        [TestCase("h1", "h1")]
        [TestCase("_component", "_component")]
        [TestCase("my-tag", "my-tag")]
        [TestCase("my-tag_1", "my-tag_1")]
        [TestCase("svg:path", "svg:path")]
        [TestCase("my-tag:part_1", "my-tag:part_1")]
        public static void TryTokenize_ShouldReturnTagToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new TagToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterTagName()
        {
            const string c_input = "p Hello";
            int tokenEnd = c_input.IndexOf(" Hello", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            Token token = AssertTokenizes<TagToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new TagToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, tokenEnd + 1)
                    ),
                    Value = "p"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo(" Hello"));
        }

        [TestCase("foo-", "foo", "-")]
        [TestCase("foo:", "foo", ":")]
        [TestCase("foo-:", "foo", "-:")]
        [TestCase("foo---", "foo", "---")]
        [TestCase("svg:path:", "svg:path", ":")]
        public static void TryTokenize_ShouldLeaveTrailingNameSeparators(string input, string value, string remaining)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new TagToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, value.Length + 1)
                    ),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, value.Length + 1)));
            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }

        [TestCase("")]
        [TestCase("-")]
        [TestCase(":")]
        [TestCase("-tag")]
        [TestCase(":tag")]
        [TestCase("@tag")]
        [TestCase(".class")]
        [TestCase(" tag")]
        public static void TryTokenize_ShouldRejectNonTagToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TagToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("svg:path:segment", 9)]
        [TestCase("a::b", 3)]
        [TestCase("a:b:c:d", 4)]
        public static void TryTokenize_ShouldThrowForMultipleNamespaceSeparators(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<TagToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.TagToken_MultipleNamespaceSeparators));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
