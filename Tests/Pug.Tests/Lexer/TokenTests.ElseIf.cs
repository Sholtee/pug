/********************************************************************************
* TokenTests.ElseIf.cs                                                          *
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
    internal sealed class ElseIfTokenTests : TokenTest
    {
        [TestCase("else if user.IsAdmin", "user.IsAdmin")]
        [TestCase("else   if user.IsAdmin", "user.IsAdmin")]
        [TestCase("else\tif user.IsAdmin", "user.IsAdmin")]
        [TestCase("else if   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("else if\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("else if(user.IsAdmin)", "(user.IsAdmin)")]
        public static void TryTokenize_ShouldReturnElseIfToken(string input, string value)
        {
            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ElseIfToken>(new LexerState(source));
            AssertExpressionToken<ElseIfToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldReadNestedExpression()
        {
            const string c_expression = "Model.Items[GetIndex(\"not ]\")].Any(item => item.IsVisible)";
            string input = "else if " + c_expression;
            SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ElseIfToken>(new LexerState(source));
            AssertExpressionToken<ElseIfToken>
            (
                token,
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                c_expression
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
        }

        [TestCase("else")]
        [TestCase("elseif user.IsAdmin")]
        [TestCase("else iff user.IsAdmin")]
        [TestCase("ELSE IF user.IsAdmin")]
        [TestCase(" if user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonElseIfToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            AssertRejects<ElseIfToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("else if")]
        [TestCase("else if ")]
        [TestCase("else if\n")]
        [TestCase("else if user.Items[0")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            SourceReader source = new(new StringReader(input));

            LexerException error = Assert.Throws<LexerException>
            (
                () => TryTokenize<ElseIfToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
