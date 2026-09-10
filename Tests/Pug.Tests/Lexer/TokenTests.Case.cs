/********************************************************************************
* TokenTests.Case.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class CaseTokenTests : ExpressionTokenTest
    {
        [TestCase("case user.Role", "user.Role")]
        [TestCase("case   user.Role  ", "user.Role")]
        [TestCase("case\tuser.Role", "user.Role")]
        [TestCase("case(user.Role)", "(user.Role)")]
        public static void TryTokenize_ShouldReturnCaseToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)";
            string input = "case " + c_expression;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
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
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<CaseToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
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
            using SourceReader source = new(new StringReader(input));

            AssertRejects<CaseToken>(new LexerState(source));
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
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<CaseToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
