/********************************************************************************
* TokenTests.StartAttributes.cs                                                 *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class StartAttributesTokenTests : TokenTest
    {
        [TestCase("(")]
        [TestCase("()")]
        [TestCase("(href=\"/\")")]
        public static void TryTokenize_ShouldConsumeOpeningParenthesis(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<StartAttributesToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new StartAttributesToken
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
                }
            );
        }

        [TestCase("")]
        [TestCase("href")]
        [TestCase(")")]
        [TestCase(" (")]
        [TestCase("\t(")]
        [TestCase("\n(")]
        public static void TryTokenize_ShouldRejectNonOpeningParenthesis(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartAttributesToken>(CreateStateFor(source));
        }
    }
}
