/********************************************************************************
* TokenTests.EndAttributes.cs                                                   *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EndAttributesTokenTests : TokenTest
    {
        [TestCase("")]
        [TestCase(" text")]
        [TestCase(")")]
        public static void TryTokenize_ShouldConsumeClosingParenthesis(string remaining)
        {
            using SourceReader source = new(new StringReader(")" + remaining));

            Token token = AssertTokenizes<EndAttributesToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new EndAttributesToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, 2)
                            )
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldSkipLeadingWhitespace()
        {
            using SourceReader source = new(new StringReader(" \t\r\n  )text"));

            Token token = AssertTokenizes<EndAttributesToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new EndAttributesToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(2, 3),
                                new SourceLocation(2, 4)
                            )
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(2, 4)));
                    Assert.That(source.Read(0, 4).ToString(), Is.EqualTo("text"));
                }
            );
        }

        [TestCase("")]
        [TestCase("text")]
        [TestCase("  text")]
        [TestCase(" \t\r\n  ")]
        [TestCase("(")]
        [TestCase("]")]
        [TestCase("text)")]
        public static void TryTokenize_ShouldRejectNonTerminator(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EndAttributesToken>(CreateStateFor(source));
        }
    }
}
