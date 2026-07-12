/********************************************************************************
* TokenTests.Call.cs                                                            *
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
    internal sealed class CallTokenTests
    {
        [TestCase("+list", "list", null)]
        [TestCase("+ list", "list", null)]
        [TestCase("+\tlist", "list", null)]
        [TestCase("+list(items)", "list", "items")]
        [TestCase("+ list(items)", "list", "items")]
        public static void TryTokenize_ShouldReturnCallToken(string input, string value, string? arguments)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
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
        public static void TryTokenize_ShouldStopAfterCallNameWhenNoArgumentsFollow()
        {
            const string input = "+list text";
            int tokenEnd = input.IndexOf(" text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = null
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowSpacesBeforeArguments()
        {
            const string input = "+list  (items) text";
            int tokenEnd = input.IndexOf(" text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = "items"
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedArguments()
        {
            const string arguments = "items[GetIndex(\"not ]\")], \"not )\"";
            string input = $"+list({arguments}) next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldAllowLineBreaksInArguments_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldAllowLineBreaksInArguments_WithCrLf")]
        public static void TryTokenize_ShouldAllowLineBreaksInArguments(string lineBreak)
        {
            string arguments = "items" + lineBreak + "next";
            string input = $"+list({arguments})";

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new Location(1, 1),
                    End = new Location(2, 6),
                    Value = "list",
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(2, 6)));
        }

        [TestCase("")]
        [TestCase("+")]
        [TestCase("+ ")]
        [TestCase("+\t")]
        [TestCase("+\nlist")]
        [TestCase("list")]
        public static void TryTokenize_ShouldRejectNonCallToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(CallToken.TryTokenize(new LexerState(source)));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidArguments()
        {
            SourceReader source = new(new StringReader("+list("));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => CallToken.TryTokenize(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
