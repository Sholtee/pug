/********************************************************************************
* TokenTests.Using.cs                                                          *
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
    internal sealed class UsingTokenTests : TokenTest
    {
        [TestCase("using System", "System")]
        [TestCase("using  System.Collections.Generic  ", "System.Collections.Generic")]
        [TestCase("using \tglobal::System.Text\t", "global::System.Text")]
        public static void TryTokenize_ShouldReturnUsingToken(string input, string namespaceName)
        {
            using SourceReader source = new(new StringReader(input));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(new LexerState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.Start, Is.EqualTo(new SourceLocation(1, 1)));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(token.Value.ToFullString(), Is.EqualTo(namespaceName));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_using = "using System.Text";
            using SourceReader source = new(new StringReader(c_using + lineBreak + "p Next"));

            UsingToken token = (UsingToken) AssertTokenizes<UsingToken>(new LexerState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(1, c_using.Length + 1)));
                    Assert.That(token.Value.ToFullString(), Is.EqualTo("System.Text"));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("use System")]
        [TestCase("USING System")]
        [TestCase("usingNamespace")]
        [TestCase(" using System")]
        [TestCase("-using System")]
        public static void TryTokenize_ShouldRejectNonUsingToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<UsingToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [TestCase("using System;", 13)]
        [TestCase("using static System.Math", 7)]
        [TestCase("using Alias = System.Text", 13)]
        [TestCase("using System..Text", 14)]
        public static void TryTokenize_ShouldRejectInvalidNamespace(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<UsingToken>(new LexerState(source))
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(Resources.UsingToken_InvalidNamespace));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("using", 6)]
        [TestCase("using ", 7)]
        [TestCase("using  ", 8)]
        [TestCase("using \t", 8)]
        [TestCase("using\n", 6)]
        [TestCase("using\r\n", 6)]
        public static void TryTokenize_ShouldRejectEmptyValue(string input, int expectedColumn)
        {
            using SourceReader source = new(new StringReader(input));

            SourceException error = Assert.Throws<SourceException>
            (
                () => TryTokenize<UsingToken>(new LexerState(source))
            )!;

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Diagnostics[0].Message, Is.EqualTo(string.Format(Resources.Culture, Resources.KeywordValueToken_MissingValue, "using")));
                    Assert.That(error.Diagnostics[0].Location, Is.EqualTo(new SourceLocation(1, expectedColumn)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldRecognizeUsingOnlyInPreamble()
        {
            const string c_input = """

                using System
                using System.Linq
                doctype html
                using ordinary tag text
                """;

            using SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Lexer
                .Tokenize(source)
                .Where(static token => token is not LayoutToken and not EosToken)
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens, Has.Length.EqualTo(6));
                    Assert.That(tokens[0], Is.TypeOf<UsingToken>());
                    Assert.That(tokens[1], Is.TypeOf<UsingToken>());
                    Assert.That(tokens[2], Is.TypeOf<DoctypeToken>());
                    Assert.That(tokens[3], Is.TypeOf<TagToken>());
                    Assert.That(((TagToken) tokens[3]).Value, Is.EqualTo("using"));
                    Assert.That(tokens[4], Is.TypeOf<StartTextToken>());
                    Assert.That(tokens[5], Is.TypeOf<TextToken>());
                }
            );
        }

        [Test]
        public static void Tokenize_ShouldClosePreambleAtFirstBodyToken()
        {
            const string c_input = """
                p Body
                using System
                """;

            using SourceReader source = new(new StringReader(c_input));

            Token[] tokens = Lexer
                .Tokenize(source)
                .Where(static token => token is TagToken)
                .ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(tokens, Has.Length.EqualTo(2));
                    Assert.That(((TagToken) tokens[0]).Value, Is.EqualTo("p"));
                    Assert.That(((TagToken) tokens[1]).Value, Is.EqualTo("using"));
                }
            );
        }
    }
}
