/********************************************************************************
* TokenTests.StartTagInterpolation.cs                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Exceptions;

    [TestFixture]
    internal sealed class StartTagInterpolationTokenTests : TokenTest
    {
        [Test]
        public static void TryTokenize_ShouldReturnStartTagInterpolationToken()
        {
            using SourceReader source = new(new StringReader("#[strong text]"));

            Token token = AssertTokenizes<StartTagInterpolationToken>(new LexerState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new StartTagInterpolationToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 3)
                        )
                    }));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
                    Assert.That(source.Read(0, 12).ToString(), Is.EqualTo("strong text]"));
                }
            );
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("#{value}")]
        [TestCase("![tag]")]
        [TestCase(" [tag]")]
        public static void TryTokenize_ShouldRejectNonStartTagInterpolationToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartTagInterpolationToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
        }

        [Test]
        public static void Lexer_ShouldTokenizeTagInterpolation()
        {
            using SourceReader source = new(new StringReader("p Before #[span(attr=value): strong content #{name}] after"));

            Type[] tokenTypes = Lexer
                .Tokenize(source)
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That(
                tokenTypes,
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TextToken),
                    typeof(StartTagInterpolationToken),
                    typeof(TagToken),
                    typeof(StartAttributesToken),
                    typeof(AttributeToken),
                    typeof(EndAttributesToken),
                    typeof(ColonToken),
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TagInterpolationTextToken),
                    typeof(TextInterpolationToken),
                    typeof(EndTagInterpolationToken),
                    typeof(TextToken),
                    typeof(EosToken)
                }));
        }

        [Test]
        public static void Lexer_ShouldTokenizeTagInterpolationInPipelessText()
        {
            using SourceReader source = new(new StringReader("p.\n  Before #[strong content] after"));

            Type[] tokenTypes = Lexer
                .Tokenize(source)
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That(
                tokenTypes,
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(DotToken),
                    typeof(StartPipelessTextToken),
                    typeof(PipelessTextToken),
                    typeof(StartTagInterpolationToken),
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TagInterpolationTextToken),
                    typeof(EndTagInterpolationToken),
                    typeof(PipelessTextToken),
                    typeof(EosToken)
                }));
        }

        [Test]
        public static void LexerMode_ShouldExposeTagInterpolationMode()
        {
            using SourceReader source = new(new StringReader("span content]"));

            Type[] tokenTypes = Lexer
                .Tokenize(source, LexerMode.TagInterpolation)
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That(
                tokenTypes,
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TagInterpolationTextToken),
                    typeof(EndTagInterpolationToken),
                    typeof(EosToken)
                }));
        }

        [TestCase("p #[span]")]
        [TestCase("p #[.message]")]
        [TestCase("p #[#message]")]
        [TestCase("p #[#{tagName}({...values})/]")]
        [TestCase("p #[span(title=\"]\") text]")]
        [TestCase("p #[span(attr=value): strong content]")]
        [TestCase("p #[span Hello #{name}]")]
        public static void Lexer_ShouldAllowTagInterpolationSyntax(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(Lexer.Tokenize(source).Last(), Is.TypeOf<EosToken>());
        }

        [TestCase("p #[]")]
        [TestCase("p #[)]")]
        [TestCase("p #[= value]")]
        [TestCase("p #[| text]")]
        [TestCase("p #[+card()]")]
        [TestCase("p #[span: | text]")]
        [TestCase("p #[span: +card()]")]
        [TestCase("p #[span: - Execute();]")]
        [TestCase("p #[strong= value]")]
        [TestCase("p #[span.]")]
        [TestCase("p #[span #[strong nested]]")]
        public static void Lexer_ShouldRejectNonTagInterpolationContent(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }

        [TestCase("p #[span(attr=`\nvalue)]")]
        [TestCase("p #[#{tag `\n+ suffix}]")]
        [TestCase("p #[span #{value `\n+ other}]")]
        public static void Lexer_ShouldAllowContinuedExpressionsInTagInterpolation(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.That(Lexer.Tokenize(source).Last(), Is.TypeOf<EosToken>());
        }

        [TestCase("p #[span\n]")]
        [TestCase("p #[span text\r\n]")]
        [TestCase("p #[span\n  strong text\n]")]
        public static void Lexer_ShouldRejectLineEndingBeforeTagInterpolationEnd(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Assert.Throws<SourceException>(() => Lexer.Tokenize(source).ToArray());
        }
    }
}
