/********************************************************************************
* TokenTests.Unless.cs                                                          *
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
    internal sealed class UnlessTokenTests : ExpressionTokenTest
    {
        [TestCase("unless user.IsAdmin", "user.IsAdmin")]
        [TestCase("unless   user.IsAdmin  ", "user.IsAdmin")]
        [TestCase("unless\tuser.IsAdmin", "user.IsAdmin")]
        [TestCase("unless(user.IsAdmin)", "(user.IsAdmin)")]
        public static void TryTokenize_ShouldReturnUnlessToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            AssertExpressionToken<UnlessToken>
            (
                new LexerState(source),
                new SourceLocation(1, 1),
                new SourceLocation(1, input.Length + 1),
                value
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("")]
        [TestCase("unlessuser.IsAdmin")]
        [TestCase("UNLESS user.IsAdmin")]
        [TestCase("if user.IsAdmin")]
        [TestCase(" unless user.IsAdmin")]
        public static void TryTokenize_ShouldRejectNonUnlessToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UnlessToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("unless")]
        [TestCase("unless ")]
        [TestCase("unless user.Items[0")]
        [TestCase("unless(user\r\n)")]
        public static void TryTokenize_ShouldThrowForInvalidExpression(string input)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<UnlessToken>(new LexerState(source))
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.ValueToken_InvalidExpression));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(GetLineEndLocation(source, input)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
