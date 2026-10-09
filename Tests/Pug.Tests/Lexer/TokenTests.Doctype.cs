/********************************************************************************
* TokenTests.Doctype.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class DoctypeTokenTests : TokenTest
    {
        [TestCase("doctype html", "html")]
        [TestCase("doctype", "")]
        [TestCase("doctype ", "")]
        [TestCase("doctype    xml", "xml")]
        public static void TryTokenize_ShouldReturnDoctypeToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DoctypeToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new DoctypeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_doctype = "doctype html";
            string input = c_doctype + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DoctypeToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new DoctypeToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, c_doctype.Length + 1)
                    ),
                    Value = "html"
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_doctype.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("doc")]
        [TestCase("DOCTYPE html")]
        [TestCase("doctypecica")]
        [TestCase(" doctype html")]
        [TestCase("-doctype html")]
        public static void TryTokenize_ShouldRejectNonDoctypeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DoctypeToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void LexerMode_ShouldAdvertiseDoctypeInPreamble() =>
            Assert.That(LexerMode.Preamble.ExpectedTokenNames, Does.Contain(nameof(DoctypeToken)));
    }
}
