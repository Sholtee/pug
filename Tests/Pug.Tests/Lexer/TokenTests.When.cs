/********************************************************************************
* TokenTests.When.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class WhenTokenTests : TokenTest
    {
        [TestCase("when Role.Admin", "Role.Admin")]
        [TestCase("when   Role.Admin  ", "Role.Admin")]
        [TestCase("when\tRole.Admin", "Role.Admin")]
        [TestCase("when(Role.Admin)", "(Role.Admin)")]
        [TestCase("when \"admin\"", "\"admin\"")]
        public static void TryTokenize_ShouldReturnWhenToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<WhenToken>(new LexerState(source));
            AssertExpressionToken<WhenToken>
            (
                token,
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
            string input = "when " + c_expression;
            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<WhenToken>(new LexerState(source));
            AssertExpressionToken<WhenToken>
            (
                token,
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
            const string c_expression = "Role.Admin";
            string statement = "when " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Administrator";
            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<WhenToken>(new LexerState(source));
            AssertExpressionToken<WhenToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("whenever Role.Admin")]
        [TestCase("WHEN Role.Admin")]
        [TestCase("whenRole.Admin")]
        [TestCase("when_Role.Admin")]
        [TestCase(" when Role.Admin")]
        [TestCase("-when Role.Admin")]
        [TestCase("case user.Role")]
        public static void TryTokenize_ShouldRejectNonWhenToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            AssertRejects<WhenToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("when")]
        [TestCase("when ")]
        [TestCase("when\t")]
        [TestCase("when\n")]
        [TestCase("when Model.Items[0")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<WhenToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
