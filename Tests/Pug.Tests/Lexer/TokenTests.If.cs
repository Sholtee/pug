/********************************************************************************
* TokenTests.If.cs                                                              *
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
    internal sealed class IfTokenTests
    {
        [TestCase("if user.IsAdmin", "user.IsAdmin")]
        [TestCase("if   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("if\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("if(user.IsAdmin)", "(user.IsAdmin)")]
        [TestCase("if controller.getIsAdmin()", "controller.getIsAdmin()")]
        [TestCase("if await controller.getIsAdmin()", "await controller.getIsAdmin()")]
        [TestCase("unless user.IsAdmin", "!(user.IsAdmin)")]
        [TestCase("unless(user.IsAdmin)", "!((user.IsAdmin))")]
        public static void TryTokenize_ShouldReturnIfToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(IfToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IfToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)";
            string input = "if " + c_expression;

            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(IfToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IfToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = c_expression
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string c_expression = "user.IsAdmin";
            string statement = "if " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Admin";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(IfToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new IfToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, statement.Length + 1),
                    Value = c_expression
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("iff user.IsAdmin")]
        [TestCase("IF user.IsAdmin")]
        [TestCase("ifuser.IsAdmin")]
        [TestCase("if_user.IsAdmin")]
        [TestCase("unlessuser.IsAdmin")]
        [TestCase(" unless user.IsAdmin")]
        [TestCase("-if user.IsAdmin")]
        [TestCase("else if user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonIfToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(IfToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("if")]
        [TestCase("if ")]
        [TestCase("if\t")]
        [TestCase("if\n")]
        [TestCase("if user.Items[0")]
        [TestCase("if(user\n)")]
        [TestCase("unless")]
        [TestCase("unless ")]
        [TestCase("unless user.Items[0")]
        [TestCase("unless(user\r\n)")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(IfToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(TokenTest.GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
