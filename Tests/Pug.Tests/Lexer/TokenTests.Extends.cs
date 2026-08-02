/********************************************************************************
* TokenTests.Extends.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class ExtendsTokenTests : TokenTest
    {
        [TestCase("extends layout.pug", "layout.pug")]
        [TestCase("extends  layout.pug  ", "layout.pug")]
        [TestCase("extends \tlayout.pug\t", "layout.pug")]
        [TestCase("extends\tlayout.pug ", "layout.pug")]
        public static void TryTokenize_ShouldReturnExtendsToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ExtendsToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new ExtendsToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_extendsStatement = "extends layout.pug";
            string input = c_extendsStatement + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ExtendsToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new ExtendsToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, c_extendsStatement.Length + 1),
                    Value = "layout.pug"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_extendsStatement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("extend layout.pug")]
        [TestCase("extends")]
        [TestCase("extends ")]
        [TestCase("extends  ")]
        [TestCase("extends \t")]
        [TestCase("extendslayout.pug")]
        [TestCase("extends\n")]
        [TestCase("extends\r\n")]
        [TestCase(" extends layout.pug")]
        [TestCase("-extends layout.pug")]
        public static void TryTokenize_ShouldRejectNonExtendsToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ExtendsToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
