/********************************************************************************
* TokenTests.PipelessText.cs                                                    *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class PipelessTextTokenTests : TokenTest
    {
        private static LexerState CreateState(SourceReader source, int parentIndent = 0)
        {
            LexerState state = CreateStateFor(source);

            if (parentIndent > 0)
                state.Indentation.PushIndent(parentIndent);

            AssertTokenizes<StartPipelessTextToken>(state);
            return state;
        }

        [Test]
        public static void TryTokenize_ShouldReadMultilineText()
        {
            using SourceReader source = new(new StringReader("\n  first\n    second\n  third\np"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That
            (
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 1), new SourceLocation(4, 8)),
                    Value = "  first\n    second\n  third"
                })
            );
        }

        [Test]
        public static void TryTokenize_ShouldStripHolderIndent()
        {
            using SourceReader source = new(new StringReader("\n    first\n      second\n  sibling"));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source, 2));

            Assert.That
            (
                token,
                Is.EqualTo(new PipelessTextToken
                {
                    SourceSpan = new(null, new SourceLocation(2, 3), new SourceLocation(3, 13)),
                    Value = "  first\n    second"
                })
            );
        }

        [TestCase("\n  first\n\n  third\np", "  first\n\n  third")]
        [TestCase("\n\n  text", "\n  text")]
        [TestCase("\n  first\n \t\n  third\np", "  first\n \t\n  third")]
        public static void TryTokenize_ShouldPreserveBlankLines(string input, string expected)
        {
            using SourceReader source = new(new StringReader(input));

            PipelessTextToken token = (PipelessTextToken) AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(token.Value, Is.EqualTo(expected));
        }

        [TestCase(0, "")]
        [TestCase(2, "  ")]
        [TestCase(2, "")]
        public static void TryTokenize_ShouldStopAtDedent(int parentIndent, string siblingIndent)
        {
            string suffix = "\n" + siblingIndent + "sibling";
            using SourceReader source = new(new StringReader("\n    text" + suffix));

            AssertTokenizes<PipelessTextToken>(CreateState(source, parentIndent));

            Assert.That(source.Read(0, suffix.Length).ToString(), Is.EqualTo(suffix));
        }

        [TestCase("#{name}")]
        [TestCase("!{name}")]
        [TestCase("#[strong name]")]
        public static void TryTokenize_ShouldStopBeforeInterpolation(string interpolation)
        {
            using SourceReader source = new(new StringReader("\n  Hello " + interpolation));

            Token token = AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new PipelessTextToken
                        {
                            SourceSpan = new(null, new SourceLocation(2, 1), new SourceLocation(2, 9)),
                            Value = "  Hello "
                        })
                    );
                    Assert.That(source.Read(0, interpolation.Length).ToString(), Is.EqualTo(interpolation));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldPreserveIndentBeforeInterpolation()
        {
            using SourceReader source = new(new StringReader("\n  #{name}"));

            PipelessTextToken token = (PipelessTextToken) AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(token.Value, Is.EqualTo("  "));
        }

        [TestCase(@"\#{name}", "#{name}")]
        [TestCase(@"\!{name}", "!{name}")]
        [TestCase(@"\#[strong name]", "#[strong name]")]
        public static void TryTokenize_ShouldUnescapeInterpolation(string input, string expected)
        {
            using SourceReader source = new(new StringReader("\n  " + input));

            PipelessTextToken token = (PipelessTextToken) AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(token.Value, Is.EqualTo("  " + expected));
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldNormalizeLineBreaks(string lineBreak)
        {
            using SourceReader source = new(new StringReader(lineBreak + "  first" + lineBreak + "  second"));

            PipelessTextToken token = (PipelessTextToken) AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.That(token.Value, Is.EqualTo("  first\n  second"));
        }

        [Test]
        public static void TryTokenize_ShouldReadToEndOfSource()
        {
            using SourceReader source = new(new StringReader("\n  text"));

            PipelessTextToken token = (PipelessTextToken) AssertTokenizes<PipelessTextToken>(CreateState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo("  text"));
                    Assert.That(source.Peek(0), Is.EqualTo(-1));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldLeaveIndentCharacterUnset()
        {
            using SourceReader source = new(new StringReader("\n\n\ttext"));
            LexerState state = CreateState(source);

            AssertTokenizes<PipelessTextToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [Test]
        public static void TryTokenize_ShouldRejectDedentAfterInterpolation()
        {
            using SourceReader source = new(new StringReader("#{name}\np"));
            LexerState state = CreateStateFor(source);
            AssertTokenizes<TextInterpolationToken>(state);

            AssertRejects<PipelessTextToken>(state);
        }

        [TestCase("#{name}")]
        [TestCase("!{name}")]
        [TestCase("#[strong name]")]
        public static void TryTokenize_ShouldRejectInterpolation(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<PipelessTextToken>(CreateStateFor(source));
        }

        [Test]
        public static void TryTokenize_ShouldRejectEndOfSource()
        {
            using SourceReader source = new(new StringReader(string.Empty));

            AssertRejects<PipelessTextToken>(CreateStateFor(source));
        }

        [Test]
        public static void TryTokenize_ShouldReportUnsupportedLineEnding()
        {
            using SourceReader source = new(new StringReader("\n  text\rnext"));

            SourceDiagnostic error = AssertReportsError<PipelessTextToken>(CreateState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.TextToken_UnsupportedLineEnding));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(2, 7)));
                }
            );
        }

        [Test]
        public static void TryTokenize_ShouldReportMixedIndentation()
        {
            using SourceReader source = new(new StringReader("\n  first\n \tsecond"));

            SourceDiagnostic error = AssertReportsError<PipelessTextToken>(CreateState(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(3, 2)));
                }
            );
        }
    }
}
