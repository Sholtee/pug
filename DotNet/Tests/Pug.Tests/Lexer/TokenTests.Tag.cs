/********************************************************************************
* TokenTests.Tag.cs                                                             *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class TagTokenTests : TokenTest
    {
        [TestCase("p")]
        [TestCase("div")]
        [TestCase("DIV")]
        [TestCase("h1")]
        [TestCase("_component")]
        [TestCase("my-tag")]
        [TestCase("my--tag")]
        [TestCase("my-tag_1")]
        [TestCase("svg:path")]
        [TestCase("my-tag:part_1")]
        [TestCase("_svg2:_path-1")]
        public static void TryTokenize_ShouldReturnTagToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TagToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = input
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                }
            );
        }

        [TestCase(" Hello")]
        [TestCase("\tHello")]
        [TestCase("\nspan")]
        [TestCase(".class")]
        [TestCase("#id")]
        [TestCase("(title='x')")]
        [TestCase("/")]
        [TestCase("=title")]
        public static void TryTokenize_ShouldStopAfterTagName(string remaining)
        {
            using SourceReader source = new(new StringReader("p" + remaining));

            Token token = AssertTokenizes<TagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(((TagToken) token).Value, Is.EqualTo("p"));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("foo-", "foo", "-")]
        [TestCase("foo:", "foo", ":")]
        [TestCase("foo-:", "foo", "-:")]
        [TestCase("foo---", "foo", "---")]
        [TestCase("svg:path:", "svg:path", ":")]
        public static void TryTokenize_ShouldLeaveTrailingSeparators(string input, string value, string remaining)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<TagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new TagToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, value.Length + 1)
                            ),
                            Value = value
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, value.Length + 1)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldUseCurrentSourceSpan()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("p\n  svg:path"), document);
            source.Consume(4);

            Token token = AssertTokenizes<TagToken>(CreateStateFor(source));

            Assert.That
            (
                token.SourceSpan,
                Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 3), new SourceLocation(2, 11)))
            );
        }

        [TestCase("")]
        [TestCase("-")]
        [TestCase(":")]
        [TestCase("-tag")]
        [TestCase(":tag")]
        [TestCase("@tag")]
        [TestCase(".class")]
        [TestCase(" tag")]
        public static void TryTokenize_ShouldRejectNonTagToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<TagToken>(CreateStateFor(source));
        }

        [TestCase("123")]
        [TestCase("1svg:path")]
        [TestCase("svg:1path")]
        [TestCase("svg:-path")]
        public static void TryTokenize_ShouldReportInvalidTagName(string input)
        {
            using SourceReader source = new
            (
                new StringReader(input)
            );

            Diagnostic error = AssertReportsError<TagToken>
            (
                CreateStateFor(source)
            );

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TagToken_InvalidTagName));
                    Assert.That(error.Code, Is.EqualTo("PUG028"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("svg:path:segment", 9)]
        [TestCase("a::b", 3)]
        [TestCase("a:b:c:d", 4)]
        public static void TryTokenize_ShouldReportMultipleNamespaceSeparators(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<TagToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TagToken_MultipleNamespaceSeparators));
                    Assert.That(error.Code, Is.EqualTo("PUG011"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }
    }
}
