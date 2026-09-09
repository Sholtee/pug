/********************************************************************************
* TokenTests.While.cs                                                           *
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
    internal sealed class WhileTokenTests : ExpressionTokenTest
    {
        [TestCase("while user.HasItems", "user.HasItems")]
        [TestCase("while   user.HasItems  ", "user.HasItems")]
        [TestCase("while\tuser.HasItems", "user.HasItems")]
        [TestCase("while(user.HasItems)", "(user.HasItems)")]
        public static void TryTokenize_ShouldReturnWhileToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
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
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)";
            string input = "while " + c_expression;
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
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
            const string c_expression = "user.HasItems";
            string statement = "while " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Item";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<WhileToken>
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
        [TestCase("whilst user.HasItems")]
        [TestCase("WHILE user.HasItems")]
        [TestCase("whileuser.HasItems")]
        [TestCase("while_user.HasItems")]
        [TestCase(" while user.HasItems")]
        [TestCase("-while user.HasItems")]
        [TestCase("if user.HasItems")]
        public static void TryTokenize_ShouldRejectNonWhileToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<WhileToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("while")]
        [TestCase("while ")]
        [TestCase("while\t")]
        [TestCase("while\n")]
        [TestCase("while user.Items[0")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<WhileToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
