/********************************************************************************
* TokenTests.Else.cs                                                            *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class ElseTokenTests : TokenTest
    {
        [TestCase("else")]
        [TestCase("else ")]
        [TestCase("else\t  ")]
        public static void TryTokenize_ShouldReturnElseToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ElseToken>(new LexerState(source));
            Assert.That(token, Is.EqualTo(new ElseToken
            {
                SourceSpan = new
                (
                    null,
                    new SourceLocation(1, 1),
                    new SourceLocation(1, input.Length + 1)
                )
            }));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "else  \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Guest"));

            Token token = AssertTokenizes<ElseToken>(new LexerState(source));
            Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("elsewhere")]
        [TestCase("ELSE")]
        [TestCase(" else")]
        [TestCase("else if user.IsAdmin")]
        [TestCase("else condition")]
        [TestCase("else (condition)")]
        public static void TryTokenize_ShouldRejectNonElseToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ElseToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
