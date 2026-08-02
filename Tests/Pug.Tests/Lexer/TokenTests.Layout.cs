/********************************************************************************
* TokenTests.Layout.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Pug.Properties;

    [TestFixture]
    internal sealed class LayoutTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldRejectWhenInputDoesNotStartWithLineBreak()
        {
            using SourceReader source = new(new StringReader("  span"));

            AssertRejects<LayoutToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, 2).ToString(), Is.EqualTo("  "));
        }

        [Test]
        public static void TryTokenize_ShouldThrowForMixedIndentationCharacters()
        {
            using SourceReader source = new(new StringReader("\n \tspan"));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<LayoutToken>(new LexerState(source))
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 2)));
        }
    }
}
