/********************************************************************************
* TokenTests.Colon.cs                                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class ColonTokenTests : TokenTest
    {
        [TestCase(": strong", 3, "strong")]
        [TestCase(":  strong", 4, "strong")]
        [TestCase(": ", 3, "")]
        [TestCase(":\tstrong", 3, "strong")]
        [TestCase(": \tstrong", 4, "strong")]
        [TestCase(": \nstrong", 3, "\nstrong")]
        [TestCase(": \r\nstrong", 3, "\r\nstrong")]
        public static void TryTokenize_ShouldConsumeColonWithInlineWhitespace(string input, int endColumn, string remainder)
        {
            using SourceReader source = new(new StringReader(input));
            SourceLocation end = new(1, endColumn);

            Token token = AssertTokenizes<ColonToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo
                        (
                            new ColonToken
                            {
                                SourceSpan = new SourceSpan
                                (
                                    null,
                                    new SourceLocation(1, 1),
                                    end
                                )
                            }
                        )
                    );
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("")]
        [TestCase(":")]
        [TestCase(":strong")]
        [TestCase(":\nstrong")]
        [TestCase(":\r\nstrong")]
        [TestCase(":\u00a0strong")]
        [TestCase(" : strong")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonColonToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ColonToken>(CreateStateFor(source));
        }

        [TestCase("p: ")]
        [TestCase("p: \n  span")]
        [TestCase("p: \r\n  span")]
        public static void Lexer_ShouldRequireStatementAfterColon(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertLexingError(source);
        }

        [TestCase("p: span Text")]
        [TestCase("p: .highlight Text")]
        [TestCase("p: #content Text")]
        [TestCase("p: #{tagName} Text")]
        [TestCase("p: +card()")]
        [TestCase("p: | text")]
        [TestCase("p: - Execute();")]
        [TestCase("p: // Comment")]
        [TestCase("p: //- Comment")]
        [TestCase("p: if isVisible: span Visible")]
        [TestCase("p: unless isHidden: span Visible")]
        [TestCase("if isVisible: p Visible\nelse if canRender: p Pending\nelse: p Hidden")]
        [TestCase("each (Item item) in items: p= item.Name\nelse: p Empty")]
        [TestCase("while enumerator.MoveNext(): p= enumerator.Current")]
        [TestCase("mixin card(): p Card")]
        [TestCase("+card(): p Body")]
        [TestCase("case role\n  when Role.Admin: +card()")]
        [TestCase("case role\n  default: | Guest")]
        public static void Lexer_ShouldAllowBlockExpansion(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(Tokenize(source).OfType<ColonToken>(), Is.Not.Empty);
        }

        [Test]
        public static void Lexer_ShouldTreatExpandedDoctypeAsTag()
        {
            using SourceReader source = new(new StringReader("p: doctype html"));

            Assert.That
            (
                Tokenize(source).Select(static token => token.GetType()),
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(ColonToken),
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TextToken),
                    typeof(EosToken)
                })
            );
        }
    }
}
