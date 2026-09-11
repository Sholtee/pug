/********************************************************************************
* TokenTests.Layout.cs                                                          *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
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

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(2, 2)));
        }

        [TestCase("// comment\n\tcontent\np\n  span", TestName = "Tokenize_ShouldEstablishStructuralIndentationAfterRenderedComment")]
        [TestCase("script.\n\ttext\np\n  span", TestName = "Tokenize_ShouldEstablishStructuralIndentationAfterPipelessText")]
        [TestCase("-\n\tRender();\np\n  span", TestName = "Tokenize_ShouldEstablishStructuralIndentationAfterUnbufferedCode")]
        public static void Tokenize_ShouldEstablishStructuralIndentationAfterBlockContent(string input)
        {
            using SourceReader source = new(new StringReader(input));

            IndentToken indent = Lexer
                .Tokenize(source)
                .OfType<IndentToken>()
                .Single();

            Assert.That(indent.Width, Is.EqualTo(2));
        }
    }
}
