/********************************************************************************
* TokenTests.If.cs                                                              *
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
    internal sealed class IfTokenTests : ExpressionTokenTest
    {
        [TestCase("if user.IsAdmin", "user.IsAdmin")]
        [TestCase("if   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("if\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("if(user.IsAdmin)", "(user.IsAdmin)")]
        [TestCase("if controller.getIsAdmin()", "controller.getIsAdmin()")]
        [TestCase("if await controller.getIsAdmin()", "await controller.getIsAdmin()")]
        [TestCase("if /* leading */ user.IsAdmin /* trailing */  ", "/* leading */ user.IsAdmin /* trailing */")]
        [TestCase("unless user.IsAdmin", "!(user.IsAdmin)")]
        [TestCase("unless(user.IsAdmin)", "!((user.IsAdmin))")]
        public static void TryTokenize_ShouldReturnIfToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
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
            string input = "if " + c_expression;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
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
            const string c_expression = "user.IsAdmin";
            string statement = "if " + c_expression + trailingWhitespace;
            string input = statement + lineBreak + "p Admin";
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, statement.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldConsumeContinuedLineIndentationAsExpressionWhitespace(string lineBreak)
        {
            const string
                c_firstExpressionLine = "user.IsEnabled`",
                c_secondExpressionLine = "    && user.CanLogin";

            string
                expression = c_firstExpressionLine + lineBreak + c_secondExpressionLine,
                input = "if " + expression + lineBreak + "p Welcome",
                expected = "user.IsEnabled " + lineBreak + c_secondExpressionLine;

            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<IfToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(2, c_secondExpressionLine.Length + 1),
                expected
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, c_secondExpressionLine.Length + 1)));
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
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IfToken>(new LexerState(source));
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
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<IfToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
