/********************************************************************************
* TokenTests.EndTagInterpolation.cs                                             *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class EndTagInterpolationTokenTests : TokenTest
    {
        [TestCase("")]
        [TestCase(" text")]
        [TestCase("]")]
        public static void TryTokenize_ShouldConsumeClosingBracket(string remaining)
        {
            using SourceReader source = new(new StringReader("]" + remaining));

            Token token = AssertTokenizes<EndTagInterpolationToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token.SourceSpan,
                        Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), new SourceLocation(1, 2)))
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 2)));
                    Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
                }
            );
        }

        [TestCase("")]
        [TestCase("[")]
        [TestCase(" ]")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonClosingBracket(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<EndTagInterpolationToken>(CreateStateFor(source));
        }
    }
}
