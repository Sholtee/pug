/********************************************************************************
* TokenTests.Mixin.cs                                                           *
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
    internal sealed class MixinTokenTests
    {
        [TestCase("mixin list", "list", null)]
        [TestCase("mixin  list", "list", null)]
        [TestCase("mixin\tlist", "list", null)]
        [TestCase("mixin list(items)", "list", "items")]
        [TestCase("mixin list (items)", "list", "items")]
        public static void TryTokenize_ShouldReturnMixinToken(string input, string value, string? arguments)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value,
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterName()
        {
            const string input = "mixin list  text";
            int tokenEnd = input.IndexOf("text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = null
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterArguments()
        {
            const string input = "mixin list(items)  text";
            int tokenEnd = input.IndexOf("text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = "items"
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedArguments()
        {
            const string arguments = "items[GetIndex(\"not ]\")], \"not )\"";
            string input = $"mixin list({arguments})";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = "list",
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldAllowLineBreaksInArguments_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldAllowLineBreaksInArguments_WithCrLf")]
        public static void TryTokenize_ShouldAllowLineBreaksInArguments(string lineBreak)
        {
            string arguments = "items" + lineBreak + "next";
            string input = $"mixin list({arguments})";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new Location(1, 1),
                    End = new Location(2, 6),
                    Value = "list",
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(2, 6)));
        }

        [TestCase("")]
        [TestCase("mixin")]
        [TestCase("mixin ")]
        [TestCase("mixin\t")]
        [TestCase("mixin\nlist")]
        [TestCase("mixinlist")]
        [TestCase("mixin-list")]
        [TestCase("list")]
        public static void TryTokenize_ShouldRejectNonMixinToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidArguments()
        {
            SourceReader source = new(new StringReader("mixin list("));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(MixinToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
