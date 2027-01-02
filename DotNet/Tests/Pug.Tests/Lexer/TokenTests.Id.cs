/********************************************************************************
* TokenTests.Id.cs                                                              *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IdTokenTests : TokenTest
    {
        [TestCase("#main", "main")]
        [TestCase("#MAIN", "MAIN")]
        [TestCase("#main-link", "main-link")]
        [TestCase("#main-link_1", "main-link_1")]
        [TestCase("#1up", "1up")]
        [TestCase("#-prefixed", "-prefixed")]
        [TestCase("#_", "_")]
        [TestCase("#123", "123")]
        [TestCase("#---", "---")]
        public static void TryTokenize_ShouldReturnIdToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IdToken>(CreateStateFor(source));

            Assert.That
            (
                token,
                Is.EqualTo(new IdToken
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
        }

        [TestCase(".button")]
        [TestCase("#other")]
        [TestCase(" text")]
        [TestCase("(attr)")]
        [TestCase(":after")]
        [TestCase("\ttext")]
        [TestCase("\ntext")]
        [TestCase("\r\ntext")]
        public static void TryTokenize_ShouldLeaveFollowingInput(string remaining)
        {
            using SourceReader source = new(new StringReader("#main" + remaining));

            AssertTokenizes<IdToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 6)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldUseCurrentSourceSpan()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("p\n  #main"), document);
            source.Consume(4);

            Token token = AssertTokenizes<IdToken>(CreateStateFor(source));

            Assert.That
            (
                token.SourceSpan,
                Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 3), new SourceLocation(2, 8)))
            );
        }

        [TestCase("")]
        [TestCase("main")]
        [TestCase("#")]
        [TestCase("# name")]
        [TestCase("#@main")]
        [TestCase("#.class")]
        [TestCase("#:part")]
        [TestCase("#é")]
        [TestCase(".main")]
        public static void TryTokenize_ShouldRejectNonIdToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IdToken>(CreateStateFor(source));
        }
    }
}
