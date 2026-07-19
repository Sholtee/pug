/********************************************************************************
* TokenTests.Default.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class DefaultTokenTests
    {
        [TestCase("default")]
        [TestCase("default ")]
        [TestCase("default\t  ")]
        public static void TryTokenize_ShouldReturnDefaultToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            Token token = TokenTest.AssertTokenizes(DefaultToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new DefaultToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "default  \t";
            SourceReader source = new(new StringReader(c_statement + lineBreak + "p Guest"));

            Token token = TokenTest.AssertTokenizes(DefaultToken.TryTokenize, new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new DefaultToken
                {
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, c_statement.Length + 1)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("defaults")]
        [TestCase("DEFAULT")]
        [TestCase(" default")]
        [TestCase("default Role.Guest")]
        [TestCase("default (Role.Guest)")]
        [TestCase("when Role.Guest")]
        public static void TryTokenize_ShouldRejectNonDefaultToken(string input)
        {
            SourceReader source = new(new StringReader(input));

            TokenTest.AssertRejects(DefaultToken.TryTokenize, new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
