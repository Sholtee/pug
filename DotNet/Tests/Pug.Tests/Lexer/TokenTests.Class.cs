/********************************************************************************
* TokenTests.Class.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class ClassTokenTests : TokenTest
    {
        [TestCase(".button", "button")]
        [TestCase(".button-primary", "button-primary")]
        [TestCase(".button-primary_1", "button-primary_1")]
        [TestCase(".BUTTON_09-", "BUTTON_09-")]
        [TestCase(".1up", "1up")]
        [TestCase(".-prefixed", "-prefixed")]
        [TestCase("._", "_")]
        [TestCase(".123_", "123_")]
        public static void TryTokenize_ShouldReturnClassToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ClassToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new ClassToken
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

        [TestCase("#id")]
        [TestCase(".primary")]
        [TestCase(" text")]
        [TestCase("(attr)")]
        [TestCase("\ttext")]
        [TestCase("\ntext")]
        [TestCase("\r\ntext")]
        [TestCase(": span")]
        [TestCase("/")]
        [TestCase("é")]
        public static void TryTokenize_ShouldStopAfterClassName(string remaining)
        {
            using SourceReader source = new(new StringReader(".button" + remaining));

            AssertTokenizes<ClassToken>(CreateStateFor(source));

            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }

        [Test]
        public static void TryTokenize_ShouldUseCurrentSourceSpan()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("p\n  .button"), document);
            source.Consume(4);

            Token token = AssertTokenizes<ClassToken>(CreateStateFor(source));

            Assert.That
            (
                token.SourceSpan,
                Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 3), new SourceLocation(2, 10)))
            );
        }

        [TestCase("")]
        [TestCase("button")]
        [TestCase(" .button")]
        [TestCase(".")]
        [TestCase(".@button")]
        [TestCase(".éclair")]
        [TestCase(".123")]
        [TestCase(".---")]
        [TestCase(".123-")]
        [TestCase(".123.other")]
        [TestCase(". name")]
        public static void TryTokenize_ShouldRejectNonClassToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ClassToken>(CreateStateFor(source));
        }
    }
}
