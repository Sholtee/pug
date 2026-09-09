/********************************************************************************
* TokenTests.AndAttributes.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;
    using Properties;

    [TestFixture]
    internal sealed class AndAttributesTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldExplainMigrationWithoutChangingState()
        {
            using SourceReader source = new(new StringReader("&attributes(attrs)"));

            SourceException error = Assert.Throws<SourceException>
            (
                () => AndAttributesToken.TryTokenize(new LexerState(source), out _)
            )!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("")]
        [TestCase("&attributes")]
        [TestCase("&attributes (attrs)")]
        [TestCase("&Attributes(attrs)")]
        [TestCase("text&attributes(attrs)")]
        public static void TryTokenize_ShouldRejectOtherInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AndAttributesToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [TestCase("div&attributes(attrs)", 4)]
        [TestCase("div(attr=value)&attributes(attrs)", 16)]
        [TestCase("p #[span&attributes(attrs)]", 9)]
        public static void Lexer_ShouldExplainMigration(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray())!;

            Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
            Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        [Test]
        public static void LexerMode_ShouldNotAdvertiseUnsupportedToken()
        {
            Assert.That(LexerMode.Tag.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
            Assert.That(LexerMode.TagInterpolation.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
        }
    }
}
