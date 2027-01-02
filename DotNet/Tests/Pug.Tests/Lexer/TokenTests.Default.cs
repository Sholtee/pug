/********************************************************************************
* TokenTests.Default.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class DefaultTokenTests : TokenTest
    {
        [TestCase("default")]
        [TestCase("default ")]
        [TestCase("default\t  ")]
        public static void TryTokenize_ShouldReturnDefaultToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            SourceLocation end = new(1, input.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo
                        (
                            new DefaultToken
                            {
                                SourceSpan = new SourceSpan
                                (
                                    null,
                                    new SourceLocation(1, 1),
                                    end
                                )
                            }
                        )
                    );
                    Assert.That(source.Location, Is.EqualTo(end));
                }
            );
        }

        [TestCase("default", "\n")]
        [TestCase("default", "\r\n")]
        [TestCase("default  \t", "\n")]
        [TestCase("default  \t", "\r\n")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string statement, string lineBreak)
        {
            using SourceReader source = new(new StringReader(statement + lineBreak + "p Guest"));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            SourceLocation end = new(1, statement.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("default: p Guest", 8)]
        [TestCase("default : p Guest", 9)]
        [TestCase("default\t : p Guest", 10)]
        public static void TryTokenize_ShouldStopBeforeBlockExpansion(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));
            SourceLocation end = new(1, expectedColumn);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Peek(0), Is.EqualTo(':'));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveSourceSpan()
        {
            SourceDocument document = new("template.pug", "templates/template.pug");
            using SourceReader source = new(new StringReader("p\n  default"), document);
            source.Consume(4);

            Token token = AssertTokenizes<DefaultToken>(CreateStateFor(source));

            Assert.That
            (
                token.SourceSpan,
                Is.EqualTo(new SourceSpan(document, new SourceLocation(2, 3), new SourceLocation(2, 10)))
            );
        }

        [TestCase("")]
        [TestCase("defaul")]
        [TestCase("defaults")]
        [TestCase("DEFAULT")]
        [TestCase(" default")]
        [TestCase("default:icon")]
        [TestCase("default Role.Guest")]
        [TestCase("default (Role.Guest)")]
        [TestCase("default;")]
        [TestCase("default\r")]
        [TestCase("default\v")]
        [TestCase("default\f")]
        [TestCase("default\u00a0")]
        [TestCase("when Role.Guest")]
        public static void TryTokenize_ShouldRejectNonDefaultToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<DefaultToken>(CreateStateFor(source));
        }
    }
}
