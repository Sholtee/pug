/********************************************************************************
* TokenTests.Mixin.cs                                                           *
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
    internal sealed class MixinTokenTests
    {
        [TestCase("mixin list", "list", null)]
        [TestCase("mixin  list", "list", null)]
        [TestCase("mixin\tlist", "list", null)]
        [TestCase("mixin list()", "list", "")]
        [TestCase("mixin list(string[] items)", "list", "string[] items")]
        [TestCase("mixin list (string[] items)", "list", "string[] items")]
        public static void TryTokenize_ShouldReturnMixinToken(string input, string value, string? parameters)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value,
                    Parameters = parameters
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterName()
        {
            const string c_input = "mixin list  text";
            int tokenEnd = c_input.IndexOf("text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Value = "list",
                    Parameters = null
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldConsumeTrailingSpacesAfterParameters()
        {
            const string c_input = "mixin list(string[] items)  text";
            int tokenEnd = c_input.IndexOf("text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Value = "list",
                    Parameters = "string[] items"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedParameters()
        {
            const string c_parameters = "Dictionary<string, object?> items, string label = \"not )\"";
            string input = $"mixin list({c_parameters})";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(MixinToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new MixinToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = "list",
                    Parameters = c_parameters
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInParameters_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInParameters_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInParameters(string lineBreak)
        {
            string parameters = "string[] items" + lineBreak + "string label";
            string input = $"mixin list({parameters})";

            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(MixinToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(TokenTest.GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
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
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("mixin list(", 12)]
        [TestCase("mixin list(items)", 17)]
        [TestCase("mixin list (items)", 18)]
        [TestCase("mixin list(items, count)", 17)]
        public static void TryTokenize_ShouldThrowForInvalidParameters(string input, int expectedColumn)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(MixinToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
