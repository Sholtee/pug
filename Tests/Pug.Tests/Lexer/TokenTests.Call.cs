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
    using Properties;

    [TestFixture]
    internal sealed class CallTokenTests : TokenTest
    {
        #region Private
        private static void AssertCallTokenProperties(Token token, SourceLocation end, string name, string? arguments)
        {
            Assert.That(token, Is.TypeOf<CallToken>());

            CallToken callToken = (CallToken) token;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(callToken.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(callToken.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(callToken.Name, Is.EqualTo(name));
                    Assert.That(callToken.InputList?.ToString(), Is.EqualTo(arguments is null ? null : $"({arguments})"));
                }
            );
        }

        private static void AssertCallToken(LexerState state, SourceLocation end, string name, string? arguments)
        {
            Token token = AssertTokenizes<CallToken>(state);

            AssertCallTokenProperties(token, end, name, arguments);
        }
        #endregion

        [TestCase("+list", "list", null)]
        [TestCase("+ list", "list", null)]
        [TestCase("+\tlist", "list", null)]
        [TestCase("+list-item_1", "list-item_1", null)]
        [TestCase("+list()", "list", "")]
        [TestCase("+list(items)", "list", "items")]
        [TestCase("+ list(items)", "list", "items")]
        [TestCase("+list  ", "list", null)]
        [TestCase("+list(items)\t ", "list", "items")]
        public static void TryTokenize_ShouldReturnCallToken(string input, string name, string? arguments)
        {
            using SourceReader source = new(new StringReader(input));

            AssertCallToken(CreateStateFor(source), new SourceLocation(1, input.Length + 1), name, arguments);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldLeaveTextAfterName()
        {
            const string c_input = "+list text";
            int tokenEnd = c_input.IndexOf(" text", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            AssertCallToken(CreateStateFor(source), new SourceLocation(1, tokenEnd + 1), "list", null);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" text"));
        }

        [TestCase("  ")]
        [TestCase("\t")]
        public static void TryTokenize_ShouldAllowWhitespaceBeforeArguments(string whitespace)
        {
            string input = $"+list{whitespace}(items)";

            using SourceReader source = new(new StringReader(input));

            AssertCallToken(CreateStateFor(source), new SourceLocation(1, input.Length + 1), "list", "items");
        }

        [Test]
        public static void TryTokenize_ShouldHandleNestedArguments()
        {
            const string c_arguments = "items[GetIndex(\"not ]\")], \"not )\"";
            string input = $"+list({c_arguments}) next";
            int tokenEnd = input.IndexOf(" next", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(input));

            AssertCallToken(CreateStateFor(source), new SourceLocation(1, tokenEnd + 1), "list", c_arguments);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 5).ToString(), Is.EqualTo(" next"));
        }

        [Test]
        public static void TryTokenize_ShouldPreserveArgumentsContainingNestedCommas()
        {
            const string c_arguments = "first: (1, 2), second: new[] { 3, 4 }, item => (item, 5)";
            string[] expected = ["(1, 2)", "new[] { 3, 4 }", "item => (item, 5)"];
            using SourceReader source = new(new StringReader($"+list({c_arguments})"));
            CallToken token = (CallToken) AssertTokenizes<CallToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.InputList!.ToString(), Is.EqualTo($"({c_arguments})"));
                    Assert.That
                    (
                        token.ArgumentExpressions.Select(static argument => argument.Syntax.ToString()),
                        Is.EqualTo(expected)
                    );
                }
            );
        }

        [TestCase("+list")]
        [TestCase("+list()")]
        public static void TryTokenize_ShouldHaveNoArgumentExpressions(string input)
        {
            using SourceReader source = new(new StringReader(input));

            CallToken token = (CallToken) AssertTokenizes<CallToken>(CreateStateFor(source));

            Assert.That(token.ArgumentExpressions, Is.Empty);
        }

        [Test]
        public static void TryTokenize_ShouldPreserveArgumentSpans()
        {
            using SourceReader source = new(new StringReader("\n  + list ( first: items, count + 1 )"));
            source.Consume(3);

            CallToken token = (CallToken) AssertTokenizes<CallToken>(CreateStateFor(source));
            string[] expectedExpressions = ["items", "count + 1"];

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.ArgumentExpressions.Select(static argument => argument.Syntax.ToString()),
                        Is.EqualTo(expectedExpressions)
                    );
                    Assert.That
                    (
                        token.ArgumentExpressions.Select(static argument => argument.SourceSpan),
                        Is.EqualTo
                        (
                            new SourceSpan?[]
                            {
                                new SourceSpan(source.Document, new SourceLocation(2, 19), new SourceLocation(2, 24)),
                                new SourceSpan(source.Document, new SourceLocation(2, 26), new SourceLocation(2, 35))
                            }
                        )
                    );
                }
            );
        }

        [Test]
        [Combinatorial]
        public static void TryTokenize_ShouldConsumeWhitespaceBeforeLineEnd([Values("", "(items)")] string arguments, [Values("\n", "\r\n")] string lineBreak)
        {
            string call = $"+list{arguments}\t ";
            using SourceReader source = new(new StringReader(call + lineBreak + "p next"));

            CallToken token = (CallToken) AssertTokenizes<CallToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, call.Length + 1)));
                    Assert.That(source.Location, Is.EqualTo(token.SourceSpan.End));
                    Assert.That(source.Peek(0), Is.EqualTo((int) lineBreak[0]));
                }
            );
        }

        [TestCase("")]
        [TestCase("(items)")]
        public static void TryTokenize_ShouldLeaveWhitespaceBeforeCarriageReturn(string arguments)
        {
            string call = $"+list{arguments}";
            const string c_remaining = "\t \rnext";
            using SourceReader source = new(new StringReader(call + c_remaining));

            Token token = AssertTokenizes<CallToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, call.Length + 1)));
                    Assert.That(source.Read(0, c_remaining.Length).ToString(), Is.EqualTo(c_remaining));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldRejectLineBreaksInArguments_WithCrLf")]
        public static void TryTokenize_ShouldRejectLineBreaksInArguments(string lineBreak)
        {
            string arguments = "items" + lineBreak + "next";
            string input = $"+list({arguments})";

            using SourceReader source = new(new StringReader(input));

            SourceDiagnostic error = AssertReportsError<CallToken>(CreateStateFor(source));

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 12)));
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

            AssertRejects<CallToken>(CreateStateFor(source));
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
            SourceLocation
                errorLocation = source.GetLocation(remainingStart),
                endLocation = source.GetLocation(input.Length);

            SourceDiagnostic error = AssertLexingError(source);

            Assert.That(error.Message, Does.Contain(nameof(EosToken)));
            foreach (string expectedTokenName in LayoutToken.ExpectedTokenNames)
                Assert.That(error.Message, Does.Contain(expectedTokenName));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Location, Is.EqualTo(errorLocation));
                    // Recovery consumes the rejected continuation through the end of input.
                    Assert.That(source.Location, Is.EqualTo(endLocation));
                }
            );
        }

        [Test]
        public static void Lexer_ShouldParseMultipleArguments()
        {
            const string c_arguments = "\"Save\", \"primary large\", \"save-btn\", \"save\"";
            const string c_input = "+button(" + c_arguments + ")";
            using SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Tokenize(source);

            AssertCallTokenProperties(tokens[0], new SourceLocation(1, c_input.Length + 1), "button", c_arguments);
        }

        [Test]
        public static void Lexer_ShouldAllowIndentedCallerBlock()
        {
            const string c_input = "+button()\n  p text";
            using SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Tokenize(source);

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
        public static void TryTokenize_ShouldRejectUnclosedArguments()
        {
            using SourceReader source = new(new StringReader("+list("));

            SourceDiagnostic error = AssertReportsError<CallToken>(CreateStateFor(source));

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 7)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldRejectInvalidArguments()
        {
            using SourceReader source = new(new StringReader("+list(items,, count)"));

            SourceDiagnostic error = AssertReportsError<CallToken>(CreateStateFor(source));

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 13)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
