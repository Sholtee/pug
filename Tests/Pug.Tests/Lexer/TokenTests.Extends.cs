/********************************************************************************
* TokenTests.Extends.cs                                                         *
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
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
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
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_extendsStatement.Length + 1)
                    ),
                    Value = "layout.pug"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_extendsStatement.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("extend layout.pug")]
        [TestCase("extendslayout.pug")]
        [TestCase(" extends layout.pug")]
        [TestCase("-extends layout.pug")]
        public static void TryTokenize_ShouldRejectNonExtendsToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ExtendsToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("extends", 8)]
        [TestCase("extends ", 9)]
        [TestCase("extends  ", 10)]
        [TestCase("extends \t", 10)]
        [TestCase("extends\n", 8)]
        [TestCase("extends\r\n", 8)]
        public static void TryTokenize_ShouldRejectEmptyValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<ExtendsToken>(new LexerState(source))
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "extends")));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldRejectNestedExtends()
        {
            const string c_input = "extends layout.pug";
            using SourceReader source = new(new StringReader(c_input));
            LexerState state = new(source);
            state.Indentation.PushIndent(2);

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<ExtendsToken>(state)
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.TemplateTokenReader_ExtendsMustBeTopLevel));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Read(0, c_input.Length).ToString(), Is.EqualTo(c_input));
                }
            );
        }
    }
}
