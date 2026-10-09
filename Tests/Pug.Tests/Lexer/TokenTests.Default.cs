/********************************************************************************
* TokenTests.Default.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class DefaultTokenTests : TokenTest
    {
        [TestCase("default")]
        [TestCase("default ")]
        [TestCase("default\t  ")]
        public static void TryTokenize_ShouldReturnDefaultToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new DefaultToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "default  \t";
            using SourceReader source = new(new StringReader(c_statement + lineBreak + "p Guest"));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new DefaultToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_statement.Length + 1)
                    )
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("default: p Guest", 8)]
        [TestCase("default : p Guest", 9)]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            Assert.That
            (
                token,
                Is.EqualTo(new DefaultToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, expectedColumn)
                    )
                })
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
            Assert.That(source.Peek(0), Is.EqualTo(':'));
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
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DefaultToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
