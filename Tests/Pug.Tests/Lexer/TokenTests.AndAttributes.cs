/********************************************************************************
* TokenTests.AndAttributes.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;
    using Properties;

    [TestFixture]
    internal sealed class AndAttributesTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldExplainMigrationWithoutChangingState()
        {
            using SourceReader source = new(new StringReader("&attributes(attrs)"));
            List<Token> tokens = [];

            SourceException error = Assert.Throws<SourceException>
            (
                () => AndAttributesToken.TryTokenize(new LexerState(source), tokens)
            )!;

            Assert.That(error.Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(tokens, Is.Empty);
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

            Assert.That(error.Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
            Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
        }

        [Test]
        public static void Lexer_ShouldNotAdvertiseUnsupportedToken()
        {
            Assert.That(Lexer.Tag.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
            Assert.That(Lexer.TagInterpolation.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
        }
    }
}
