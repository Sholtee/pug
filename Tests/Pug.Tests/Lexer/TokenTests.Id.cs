/********************************************************************************
* TokenTests.Id.cs                                                              *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class IdTokenTests : TokenTest
    {
        [TestCase("#main", "main")]
        [TestCase("#main-link", "main-link")]
        [TestCase("#main-link_1", "main-link_1")]
        [TestCase("#1up", "1up")]
        [TestCase("#-prefixed", "-prefixed")]
        [TestCase("#_", "_")]
        [TestCase("#123", "123")]
        [TestCase("#---", "---")]
        public static void TryTokenize_ShouldReturnIdToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IdToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new IdToken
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

        [TestCase("#main.button", "main", ".button")]
        [TestCase("#main#other", "main", "#other")]
        [TestCase("#main text", "main", " text")]
        [TestCase("#main(attr)", "main", "(attr)")]
        [TestCase("#main:after", "main", ":after")]
        public static void TryTokenize_ShouldStopAfterIdName(string input, string value, string remaining)
        {
            int tokenEnd = input.IndexOf(remaining, StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<IdToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new IdToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, tokenEnd + 1)
                    ),
                    Value = value
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, remaining.Length).ToString(), Is.EqualTo(remaining));
        }

        [TestCase("")]
        [TestCase("main")]
        [TestCase("#")]
        [TestCase("# name")]
        [TestCase("#@main")]
        [TestCase("#.class")]
        [TestCase("#:part")]
        [TestCase(".main")]
        public static void TryTokenize_ShouldRejectNonIdToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<IdToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
