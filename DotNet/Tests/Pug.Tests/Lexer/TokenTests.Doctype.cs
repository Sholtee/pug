/********************************************************************************
* TokenTests.Doctype.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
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
        [TestCase("doctype \t ", "")]
        [TestCase("doctype    xml", "xml")]
        [TestCase("doctype\thtml", "html")]
        [TestCase("doctype \t html \t ", "html")]
        [TestCase("doctype html  PUBLIC \"custom.dtd\"", "html  PUBLIC \"custom.dtd\"")]
        public static void TryTokenize_ShouldReturnDoctypeToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DoctypeToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new DoctypeToken
                        {
                            SourceSpan = new SourceSpan
                            (
                                null,
                                new SourceLocation(1, 1),
                                new SourceLocation(1, input.Length + 1)
                            ),
                            Value = value
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeLineBreak([Values("doctype", "doctype \t ", "doctype html")] string doctype, [Values("\n", "\r\n")] string lineBreak)
        {
            using SourceReader source = new(new StringReader(doctype + lineBreak + "p Next"));

            Token token = AssertTokenizes<DoctypeToken>(CreateStateFor(source));
            SourceLocation end = new(1, doctype.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan, Is.EqualTo(new SourceSpan(null, new SourceLocation(1, 1), end)));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("doc")]
        [TestCase("DOCTYPE html")]
        [TestCase("doctypecica")]
        [TestCase("doctype-html")]
        [TestCase("doctype: html")]
        [TestCase("doctype\r")]
        [TestCase(" doctype html")]
        [TestCase("-doctype html")]
        public static void TryTokenize_ShouldRejectNonDoctypeToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DoctypeToken>(CreateStateFor(source));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void LexerMode_ShouldAdvertiseDoctypeInPreamble() =>
            Assert.That(LexerMode.Preamble.ExpectedTokenNames, Does.Contain(nameof(DoctypeToken)));
    }
}
