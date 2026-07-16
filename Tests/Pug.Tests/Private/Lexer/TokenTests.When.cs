/********************************************************************************
* TokenTests.When.cs                                                            *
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
    internal sealed class WhenTokenTests
    {
        [TestCase("when Role.Admin", "Role.Admin")]
        [TestCase("when   Role.Admin  ", "Role.Admin")]
        [TestCase("when\tRole.Admin", "Role.Admin")]
        [TestCase("when(Role.Admin)", "(Role.Admin)")]
        [TestCase("when \"admin\"", "\"admin\"")]
        public static void TryTokenize_ShouldReturnWhenToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(WhenToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new WhenToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string expression = "Model.Items[GetIndex(\"not ]\")].First(item => item.IsVisible)";
            string input = "when " + expression;
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(WhenToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new WhenToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = expression
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        [TestCase(" \t", "\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndLf")]
        [TestCase(" \t", "\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithTrailingWhitespaceAndCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string trailingWhitespace, string lineBreak)
        {
            const string expression = "Role.Admin";
            string statement = "when " + expression + trailingWhitespace;
            string input = statement + lineBreak + "p Administrator";
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(WhenToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new WhenToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, statement.Length + 1),
                    Value = expression
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, statement.Length + 1)));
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

            TokenTest.AssertRejects(WhenToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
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

            InvalidOperationException error = Assert.Throws<InvalidOperationException>
            (
                () => TokenTest.TryTokenize(WhenToken.TryTokenize, new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
        }
    }
}
