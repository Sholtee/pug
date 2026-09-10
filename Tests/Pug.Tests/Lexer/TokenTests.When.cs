/********************************************************************************
* TokenTests.When.cs                                                            *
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
    internal sealed class WhenTokenTests : ExpressionTokenTest
    {
        [TestCase("when Role.Admin", "Role.Admin")]
        [TestCase("when   Role.Admin  ", "Role.Admin")]
        [TestCase("when\tRole.Admin", "Role.Admin")]
        [TestCase("when(Role.Admin)", "(Role.Admin)")]
        [TestCase("when \"admin\"", "\"admin\"")]
        public static void TryTokenize_ShouldReturnWhenToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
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
            string input = "when " + c_expression;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion()
        {
            const string c_expression = "condition ? Role.Admin : Role.User";
            string input = "when " + c_expression + ": p User";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, c_expression.Length + 6),
                c_expression
            );
            Assert.That(source.Peek(0), Is.EqualTo(':'));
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
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhenToken>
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
        [TestCase("whenever Role.Admin")]
        [TestCase("WHEN Role.Admin")]
        [TestCase("whenRole.Admin")]
        [TestCase("when_Role.Admin")]
        [TestCase(" when Role.Admin")]
        [TestCase("-when Role.Admin")]
        [TestCase("case user.Role")]
        public static void TryTokenize_ShouldRejectNonWhenToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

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
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<WhenToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForTrailingContent()
        {
            const string c_input = "when Role.Admin garbage";
            using SourceReader source = new(new StringReader(c_input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<WhenToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 17)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
