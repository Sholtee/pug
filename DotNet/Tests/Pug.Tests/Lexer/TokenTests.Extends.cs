/********************************************************************************
* TokenTests.Extends.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class ExtendsTokenTests : TokenTest
    {
        [TestCase("extends layout.pug", "layout.pug")]
        [TestCase("extends  layout.pug  ", "layout.pug")]
        [TestCase("extends \tlayout.pug\t", "layout.pug")]
        [TestCase("extends\tlayout.pug ", "layout.pug")]
        [TestCase("extends layouts/main page.pug", "layouts/main page.pug")]
        public static void TryTokenize_ShouldReturnExtendsToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ExtendsToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new ExtendsToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = value
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_statement = "extends layout.pug";
            string remainder = lineBreak + "p Next";
            using SourceReader source = new(new StringReader(c_statement + remainder));

            Token token = AssertTokenizes<ExtendsToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_statement.Length + 1)));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("")]
        [TestCase("extend layout.pug")]
        [TestCase("Extends layout.pug")]
        [TestCase("extendslayout.pug")]
        [TestCase("extends-layout.pug")]
        [TestCase(" extends layout.pug")]
        [TestCase("-extends layout.pug")]
        public static void TryTokenize_ShouldRejectNonExtendsToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ExtendsToken>(CreateStateFor(source));
        }

        [TestCase("extends", 8)]
        [TestCase("extends ", 9)]
        [TestCase("extends  ", 10)]
        [TestCase("extends \t", 10)]
        [TestCase("extends\n", 8)]
        [TestCase("extends\r\n", 8)]
        [TestCase("extends\t", 9)]
        [TestCase("extends \t\np Next", 10)]
        public static void TryTokenize_ShouldRejectEmptyValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<ExtendsToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "extends")));
                    Assert.That(error.Code, Is.EqualTo("PUG007"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldRejectNestedExtends()
        {
            const string c_input = "extends layout.pug";
            using SourceReader source = new(new StringReader(c_input));
            LexerState state = CreateStateFor(source);
            state.Indentation.PushIndent(2);

            Diagnostic error = AssertReportsError<ExtendsToken>(state);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TemplateTokenReader_ExtendsMustBeTopLevel));
                    Assert.That(error.Code, Is.EqualTo("PUG006"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Read(0, c_input.Length).ToString(), Is.EqualTo(c_input));
                }
            );
        }
    }
}
