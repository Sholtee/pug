/********************************************************************************
* TokenTests.Call.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis.CSharp.Syntax;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class CallTokenTests : TokenTest
    {
        #region Private
        private static CallToken AssertCallTokenProperties(Token token, SourceLocation end, string name, string? arguments)
        {
            Assert.That(token, Is.TypeOf<CallToken>());

            CallToken callToken = (CallToken) token;
            ArgumentListSyntax? argumentList = callToken.InputList;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(callToken.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(callToken.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(callToken.Name, Is.EqualTo(name));
                    Assert.That(argumentList?.ToString(), Is.EqualTo(arguments is null ? null : $"({arguments})"));
                }
            );

            return callToken;
        }

        private static CallToken AssertCallToken(LexerState state, SourceLocation end, string name, string? arguments)
        {
            Token token = AssertTokenizes<CallToken>(state);

            return AssertCallTokenProperties(token, end, name, arguments);
        }
        #endregion

        [TestCase("+list", "list", null)]
        [TestCase("+ list", "list", null)]
        [TestCase("+\tlist", "list", null)]
        [TestCase("+list-item_1", "list-item_1", null)]
        [TestCase("+list(items)", "list", "items")]
        [TestCase("+ list(items)", "list", "items")]
        [TestCase("+list  ", "list", null)]
        [TestCase("+list(items)\t ", "list", "items")]
        public static void TryTokenize_ShouldReturnCallToken(string input, string name, string? arguments)
        {
            using SourceReader source = new(new StringReader(input));

            AssertCallToken(new LexerState(source), new SourceLocation(1, input.Length + 1), name, arguments);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterCallNameWhenNoArgumentsFollow()
        {
            const string c_input = "+list text";
            int tokenEnd = c_input.IndexOf(" text", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AssertCallToken(new LexerState(source), new SourceLocation(1, tokenEnd + 1), "list", null);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldAllowSpacesBeforeArguments()
        {
            const string c_input = "+list  (items) text";
            int tokenEnd = c_input.IndexOf(" text", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AssertCallToken(new LexerState(source), new SourceLocation(1, tokenEnd + 1), "list", "items");
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedArguments()
        {
            const string c_arguments = "items[GetIndex(\"not ]\")], \"not )\"";
            string input = $"+list({c_arguments}) next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(input));

            AssertCallToken(new LexerState(source), new SourceLocation(1, tokenEnd + 1), "list", c_arguments);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInArguments(string lineBreak)
        {
            string arguments = "items" + lineBreak + "next";
            string input = $"+list({arguments})";

            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<CallToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 12)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("+")]
        [TestCase("+ ")]
        [TestCase("+\t")]
        [TestCase("+\nlist")]
        [TestCase("+@list")]
        [TestCase("list")]
        public static void TryTokenize_ShouldRejectNonCallToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<CallToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("+button(\"Save\")(class='primary large' id='save-btn' data-action='save')", "(class")]
        [TestCase("+button().primary", ".primary")]
        [TestCase("+button.primary", ".primary")]
        [TestCase("+button()#save-btn", "#save-btn")]
        [TestCase("+button#save-btn", "#save-btn")]
        [TestCase("+button()@attrs", "@attrs")]
        [TestCase("+button@attrs", "@attrs")]
        [TestCase("+button text", " text")]
        [TestCase("+button= value", "= value")]
        [TestCase("+button.\n  text", ".\n  text")]
        public static void Lexer_ShouldRejectContinuationsAfterMixinCall(string input, string remaining)
        {
            int remainingStart = input.IndexOf(remaining, StringComparison.Ordinal);
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => Lexer.Tokenize(source).ToArray()
            )!;

            Assert.That(error.Diagnostics[0].Message, Does.Contain(nameof(EosToken)));
            foreach (string expectedTokenName in LayoutToken.ExpectedTokenNames)
                Assert.That(error.Diagnostics[0].Message, Does.Contain(expectedTokenName));

            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(source.Location));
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
            using SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Lexer.Tokenize(source).ToArray();

            AssertCallTokenProperties(tokens[0], new SourceLocation(1, c_input.Length + 1), "button", c_arguments);
        }

        [Test]
        public static void Lexer_ShouldAllowIndentedCallerBlock()
        {
            const string c_input = "+button()\n  p text";
            using SourceReader source = new(new StringReader(c_input));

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
                        typeof(StartTextToken),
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
            using SourceReader source = new(new StringReader("+list("));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<CallToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForInvalidArguments()
        {
            using SourceReader source = new(new StringReader("+list(items,, count)"));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<CallToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 13)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
