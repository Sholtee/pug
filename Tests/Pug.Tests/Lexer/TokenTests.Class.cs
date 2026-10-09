/********************************************************************************
* TokenTests.Class.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class ClassTokenTests : TokenTest
    {
        [TestCase(".button", "button")]
        [TestCase(".button-primary", "button-primary")]
        [TestCase(".button-primary_1", "button-primary_1")]
        [TestCase(".1up", "1up")]
        [TestCase(".-prefixed", "-prefixed")]
        [TestCase("._", "_")]
        [TestCase(".123_", "123_")]
        public static void TryTokenize_ShouldReturnClassToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ClassToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new ClassToken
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

        [TestCase(".button#id", "button", "#id")]
        [TestCase(".button.primary", "button", ".primary")]
        [TestCase(".button text", "button", " text")]
        [TestCase(".button(attr)", "button", "(attr)")]
        public static void TryTokenize_ShouldStopAfterClassName(string input, string value, string remaining)
        {
            int tokenEnd = input.IndexOf(remaining, StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<ClassToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new ClassToken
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
        [TestCase("button")]
        [TestCase(".")]
        [TestCase(".@button")]
        [TestCase(".123")]
        [TestCase(".---")]
        [TestCase(".123-")]
        [TestCase(". name")]
        public static void TryTokenize_ShouldRejectNonClassToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<ClassToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
