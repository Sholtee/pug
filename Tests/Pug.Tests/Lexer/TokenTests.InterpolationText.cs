/********************************************************************************
* TokenTests.InterpolationText.cs                                               *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class InterpolationTextTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnInterpolationTextToken()
        {
            using SourceReader source = new(new StringReader("important] trailing"));

            Token token = AssertTokenizes<InterpolationTextToken>(new LexerState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new InterpolationTextToken
                    {
                        Document = null,
                        Start = new SourceLocation(1, 1),
                        End = new SourceLocation(1, 10),
                        Value = "important"
                    }));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 10)));
                    Assert.That(source.Read(0, 10).ToString(), Is.EqualTo("] trailing"));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeValueInterpolation()
        {
            using SourceReader source = new(new StringReader("Hello #{name}]"));

            Token token = AssertTokenizes<InterpolationTextToken>(new LexerState(source));

            Assert.That(token, Is.EqualTo(new InterpolationTextToken
            {
                Document = null,
                Start = new SourceLocation(1, 1),
                End = new SourceLocation(1, 7),
                Value = "Hello "
            }));
            Assert.That(source.Read(0, 8).ToString(), Is.EqualTo("#{name}]"));
        }

        [TestCase("]")]
        [TestCase("#{name}")]
        [TestCase("#[strong text]")]
        [TestCase("\n")]
        public static void TryTokenize_ShouldRejectNonInterpolationText(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<InterpolationTextToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }
    }
}
