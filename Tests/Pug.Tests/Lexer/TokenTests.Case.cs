/********************************************************************************
* TokenTests.Case.cs                                                            *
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
    internal sealed class CaseTokenTests
    {
        [TestCase("case user.Role", "user.Role")]
        [TestCase("case   user.Role  ", "user.Role")]
        [TestCase("case\tuser.Role", "user.Role")]
        [TestCase("case(user.Role)", "(user.Role)")]
        public static void TryTokenize_ShouldReturnCaseToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CaseToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CaseToken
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
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)";
            string input = "case " + c_expression;
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CaseToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CaseToken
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
            const string c_expression = "user.Role";
            string statement = "case " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "when Role.Admin";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(CaseToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CaseToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, statement.Length + 1),
                    Value = c_expression
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("cases user.Role")]
        [TestCase("CASE user.Role")]
        [TestCase("caseuser.Role")]
        [TestCase("case_user.Role")]
        [TestCase(" case user.Role")]
        [TestCase("-case user.Role")]
        [TestCase("when Role.Admin")]
        public static void TryTokenize_ShouldRejectNonCaseToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(CaseToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("case")]
        [TestCase("case ")]
        [TestCase("case\t")]
        [TestCase("case\n")]
        [TestCase("case user.Items[0")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TokenTest.TryTokenize(CaseToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(TokenTest.GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
