/********************************************************************************
* TokenTests.StartTagInterpolation.cs                                           *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System;
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using TestUtilities;

    [TestFixture]
    internal sealed class StartTagInterpolationTokenTests : TokenTest
    {
        [TestCase("#[")]
        [TestCase("#[]")]
        [TestCase("#[strong text]")]
        public static void TryTokenize_ShouldConsumeOpeningDelimiter(string input)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<StartTagInterpolationToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token, Is.EqualTo(new StartTagInterpolationToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, 3)
                        )
                    }));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 3)));
                }
            );
        }

        [TestCase("")]
        [TestCase("#")]
        [TestCase("#{value}")]
        [TestCase("![tag]")]
        [TestCase(" [tag]")]
        [TestCase(" #[tag]")]
        [TestCase(@"\#[tag]")]
        public static void TryTokenize_ShouldRejectOtherPrefixes(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<StartTagInterpolationToken>(CreateStateFor(source));
        }

        [Test]
        public static void Lexer_ShouldResumeTextAfterInterpolation()
        {
            using SourceReader source = new(new StringReader("p Before #[strong content] after"));

            Type[] tokenTypes = Tokenize(source)
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That
            (
                tokenTypes,
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TextToken),
                    typeof(StartTagInterpolationToken),
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TagInterpolationTextToken),
                    typeof(EndTagInterpolationToken),
                    typeof(TextToken),
                    typeof(EosToken)
                })
            );
        }

        [Test]
        public static void Lexer_ShouldTokenizeTagInterpolationInPipelessText()
        {
            using SourceReader source = new(new StringReader("p.\n  Before #[strong content] after"));

            Type[] tokenTypes = Tokenize(source)
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That
            (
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
                })
            );
        }

        [Test]
        public static void LexerMode_ShouldExposeTagInterpolationMode()
        {
            using SourceReader source = new(new StringReader("span content]"));

            Type[] tokenTypes = TestLexer
                .Default
                .Tokenize(source, LexerMode.TagInterpolation, new DiagnosticBag())
                .Select(static token => token.GetType())
                .ToArray();

            Assert.That
            (
                tokenTypes,
                Is.EqualTo(new[]
                {
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(TagInterpolationTextToken),
                    typeof(EndTagInterpolationToken),
                    typeof(EosToken)
                })
            );
        }

        [TestCase("p #[span]", new[] { typeof(TagToken) })]
        [TestCase("p #[.message]", new[] { typeof(ClassToken) })]
        [TestCase("p #[#message]", new[] { typeof(IdToken) })]
        [TestCase("p #[#{tagName}]", new[] { typeof(DynamicTagToken) })]
        [TestCase("p #[span(@attributes=values)]", new[] { typeof(TagToken), typeof(StartAttributesToken), typeof(AttributeToken), typeof(EndAttributesToken) })]
        [TestCase("p #[span/]", new[] { typeof(TagToken), typeof(SlashToken) })]
        [TestCase("p #[span(title=\"]\") text]", new[] { typeof(TagToken), typeof(StartAttributesToken), typeof(AttributeToken), typeof(EndAttributesToken), typeof(StartTextToken), typeof(TagInterpolationTextToken) })]
        [TestCase("p #[span: strong content]", new[] { typeof(TagToken), typeof(ColonToken), typeof(TagToken), typeof(StartTextToken), typeof(TagInterpolationTextToken) })]
        [TestCase("p #[span Hello #{name}]", new[] { typeof(TagToken), typeof(StartTextToken), typeof(TagInterpolationTextToken), typeof(TextInterpolationToken) })]
        public static void Lexer_ShouldTokenizeInterpolationContent(string input, Type[] contentTypes)
        {
            using SourceReader source = new(new StringReader(input));

            Type[]
                tokenTypes = Tokenize(source).Select(static token => token.GetType()).ToArray(),
                expected =
                [
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(StartTagInterpolationToken),
                    .. contentTypes,
                    typeof(EndTagInterpolationToken),
                    typeof(EosToken)
                ];

            Assert.That(tokenTypes, Is.EqualTo(expected));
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

            AssertLexingError(source);
        }

        [TestCase("p #[span(attr=`\nvalue)]", new[] { typeof(TagToken), typeof(StartAttributesToken), typeof(AttributeToken), typeof(EndAttributesToken) })]
        [TestCase("p #[#{tag `\n+ suffix}]", new[] { typeof(DynamicTagToken) })]
        [TestCase("p #[span #{value `\n+ other}]", new[] { typeof(TagToken), typeof(StartTextToken), typeof(TextInterpolationToken) })]
        public static void Lexer_ShouldTokenizeContinuedExpressions(string input, Type[] contentTypes)
        {
            using SourceReader source = new(new StringReader(input));

            Type[]
                tokenTypes = Tokenize(source).Select(static token => token.GetType()).ToArray(),
                expected =
                [
                    typeof(TagToken),
                    typeof(StartTextToken),
                    typeof(StartTagInterpolationToken),
                    .. contentTypes,
                    typeof(EndTagInterpolationToken),
                    typeof(EosToken)
                ];

            Assert.That(tokenTypes, Is.EqualTo(expected));
        }

        [TestCase("p #[span\n]")]
        [TestCase("p #[span text\r\n]")]
        [TestCase("p #[span\n  strong text\n]")]
        public static void Lexer_ShouldReportUnclosedInterpolation(string input)
        {
            using SourceReader source = new(new StringReader(input));
            SourceLocation lineEnd = source.GetLocation(input.IndexOfAny(['\r', '\n']));
            DiagnosticBag diagnostics = new();

            _ = TestLexer.Default.Tokenize(source, diagnostics).ToArray();

            Assert.That(diagnostics.First().Location, Is.EqualTo(lineEnd));
        }

        [TestCase("p #[span\n]")]
        [TestCase("p #[span text\r\n]")]
        [TestCase("p #[span\n  strong text\n]")]
        public static void Lexer_ShouldReportStrayInterpolationCloser(string input)
        {
            using SourceReader source = new(new StringReader(input));
            SourceLocation closerLocation = source.GetLocation(input.Length - 1);
            DiagnosticBag diagnostics = new();

            ErrorToken[] errors = TestLexer.Default.Tokenize(source, diagnostics).OfType<ErrorToken>().ToArray();

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(errors, Has.Length.EqualTo(2));
                    // Recovery left interpolation mode, so the later ] is a separate invalid statement.
                    Assert.That(diagnostics.Last().Location, Is.EqualTo(closerLocation));
                }
            );
        }
    }
}
