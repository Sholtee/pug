/********************************************************************************
* TokenTests.Colon.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class ColonTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnColonToken()
        {
            using SourceReader source = new(new StringReader(":  strong"));

            Token token = AssertTokenizes<ColonToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new ColonToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, 4)
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 4)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo("strong"));
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":strong")]
        [TestCase(":\tstrong")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonColonToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ColonToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("p: ")]
        [TestCase("p: \n  span")]
        public static void Lexer_ShouldRequireAStatementAfterColon(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }

        [TestCase("p: +card()")]
        [TestCase("p: = value")]
        [TestCase("p: | text")]
        [TestCase("p: - code")]
        public static void Lexer_ShouldRejectNonTagBlockExpansion(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }
    }
}
