/********************************************************************************
* TokenTests.Else.cs                                                            *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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

            Token token = AssertTokenizes<ElseToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new ElseToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            )
                        })
                    );
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "else  \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Guest"));

            Token token = AssertTokenizes<ElseToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("else")]
        [TestCase("else \t")]
        public static void TryTokenize_ShouldStopBeforeColon(string statement)
        {
            using SourceReader source = new(new StringReader(statement + ": p Guest"));

            Token token = AssertTokenizes<ElseToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, statement.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo((int) ':'));
                }
            );
        }

        [TestCase("")]
        [TestCase("els")]
        [TestCase("elsewhere")]
        [TestCase("ELSE")]
        [TestCase(" else")]
        [TestCase("else:icon")]
        [TestCase("else if user.IsAdmin")]
        [TestCase("else\tif user.IsAdmin")]
        [TestCase("else condition")]
        [TestCase("else (condition)")]
        public static void TryTokenize_ShouldRejectNonElseToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ElseToken>(CreateStateFor(source));
        }
    }
}
