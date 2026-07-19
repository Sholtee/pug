/********************************************************************************
* TokenTests.Call.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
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
        [TestCase("+list  ", "list", null)]
        [TestCase("+list(items)\t ", "list", "items")]
        public static void TryTokenize_ShouldReturnCallToken(string input, string value, string? arguments)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value,
                    Arguments = arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterCallNameWhenNoArgumentsFollow()
        {
            const string c_input = "+list text";
            int tokenEnd = c_input.IndexOf(" text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = null
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowSpacesBeforeArguments()
        {
            const string c_input = "+list  (items) text";
            int tokenEnd = c_input.IndexOf(" text", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(c_input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = "items"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedArguments()
        {
            const string c_arguments = "items[GetIndex(\"not ]\")], \"not )\"";
            string input = $"+list({c_arguments}) next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CallToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CallToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, tokenEnd + 1),
                    Value = "list",
                    Arguments = c_arguments
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInArguments(string lineBreak)
        {
            string arguments = "items" + lineBreak + "next";
            string input = $"+list({arguments})";

            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(CallToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 12)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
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

            TokenTest.AssertRejects(CallToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("+button(\"Save\")(class='primary large' id='save-btn' data-action='save')", "(class")]
        [TestCase("+button().primary", ".primary")]
        [TestCase("+button.primary", ".primary")]
        [TestCase("+button()#save-btn", "#save-btn")]
        [TestCase("+button#save-btn", "#save-btn")]
        [TestCase("+button()&attributes(attrs)", "&attributes")]
        [TestCase("+button&attributes(attrs)", "&attributes")]
        [TestCase("+button text", " text")]
        [TestCase("+button= value", "= value")]
        [TestCase("+button: span", ": span")]
        [TestCase("+button.\n  text", ".\n  text")]
        public static void Lexer_ShouldRejectContinuationsAfterMixinCall(string input, string remaining)
        {
            int remainingStart = input.IndexOf(remaining, StringComparison.Ordinal);
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => Lexer.Tokenize(source).ToArray()
            )!;

            Assert.That(error.Message, Does.Contain(nameof(EosToken)));
            foreach (string expectedTokenName in LayoutToken.ExpectedTokenNames)
                Assert.That(error.Message, Does.Contain(expectedTokenName));

            Assert.That(error.Location, Is.EqualTo(source.Location));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, remainingStart + 1)));
            Assert.That
            (
                source.Read(0, input.Length - remainingStart).ToString(),
                Is.EqualTo(input.Substring(remainingStart))
            );
        }

        [Test]
        public static void Lexer_ShouldAllowMixinValuesAsRegularArguments()
        {
            const string c_arguments = "\"Save\", \"primary large\", \"save-btn\", \"save\"";
            const string c_input = "+button(" + c_arguments + ")";
            SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            Assert.That
            (
                tokens[0],
                Is.EqualTo(new CallToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, c_input.Length + 1),
                    Value = "button",
                    Arguments = c_arguments
                })
            );
        }

        [Test]
        public static void Lexer_ShouldAllowIndentedCallerBlock()
        {
            const string c_input = "+button()\n  p text";
            SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            Assert.That
            (
                tokens.Select(static token => token.GetType()),
                Is.EqualTo
                (
                    new[]
                    {
                        typeof(CallToken),
                        typeof(IndentToken),
                        typeof(TagToken),
                        typeof(TextToken),
                        typeof(OutdentToken),
                        typeof(EosToken)
                    }
                )
            );
        }

        [Test]
        public static void TryTokenize_ShouldThrowWhenClosingParenthesisIsMissing()
        {
            SourceReader source = new(new StringReader("+list("));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(CallToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidArguments()
        {
            SourceReader source = new(new StringReader("+list(items,, count)"));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(CallToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 13)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
