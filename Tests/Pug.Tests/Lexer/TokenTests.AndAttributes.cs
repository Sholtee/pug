/********************************************************************************
* TokenTests.AndAttributes.cs                                                   *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class AndAttributesTokenTests : TokenTest
    {
        [TestCase("&attributes(")]
        [TestCase("&attributes()")]
        [TestCase("&attributes(attrs)")]
        public static void TryTokenize_ShouldExplainMigration(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertReportsError<AndAttributesToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
                    Assert.That(error.Code, Is.EqualTo("PUG004"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveSourceOnError()
        {
            using SourceReader source = new(new StringReader("&attributes(attrs)"));

            AssertReportsError<AndAttributesToken>(CreateStateFor(source));

            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void TryTokenize_ShouldReturnNoTokenOnError()
        {
            using SourceReader source = new(new StringReader("&attributes(attrs)"));

            TokenizationResult result = AndAttributesToken.TryTokenize(CreateStateFor(source), out AndAttributesToken token);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(result, Is.EqualTo(TokenizationResult.Error));
                    Assert.That(token, Is.Null);
                }
            );
        }

        [TestCase("")]
        [TestCase("&attributes")]
        [TestCase("&attributes (attrs)")]
        [TestCase("&Attributes(attrs)")]
        [TestCase("text&attributes(attrs)")]
        public static void TryTokenize_ShouldRejectOtherInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<AndAttributesToken>(CreateStateFor(source));
        }

        [TestCase("div&attributes(attrs)", 1, 4)]
        [TestCase("div(attr=value)&attributes(attrs)", 1, 16)]
        [TestCase("p #[span&attributes(attrs)]", 1, 9)]
        [TestCase("div\n  span&attributes(attrs)", 2, 7)]
        public static void Lexer_ShouldExplainMigration(string input, int expectedLine, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Diagnostic error = AssertLexingError(source);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.AndAttributesToken_Unsupported));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(expectedLine, expectedColumn)));
                }
            );
        }

        [Test]
        public static void TagMode_ShouldOmitUnsupportedToken()
        {
            Assert.That(LexerMode.Tag.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
        }

        [Test]
        public static void TagInterpolationMode_ShouldOmitUnsupportedToken()
        {
            Assert.That(LexerMode.TagInterpolation.ExpectedTokenNames, Does.Not.Contain(nameof(AndAttributesToken)));
        }
    }
}
