/********************************************************************************
* TokenTests.Comment.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;
using System.Linq;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class RenderedCommentTokenTests : TokenTest
    {
        [TestCase("// This comment is rendered.", " This comment is rendered.")]
        [TestCase("//", "")]
        [TestCase("///", "/")]
        public static void TryTokenize_ShouldReturnRenderedCommentToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<RenderedCommentToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new RenderedCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, input.Length + 1)
                        ),
                        Value = value
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_comment = "// comment";
            string input = c_comment + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<RenderedCommentToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new RenderedCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, c_comment.Length + 1)
                        ),
                        Value = " comment"
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_comment.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithCrLf")]
        public static void TryTokenize_ShouldReturnMultilineComment(string lineBreak)
        {
            string input = "// comment" + lineBreak + "    first" + lineBreak + lineBreak + "      second" + lineBreak + "  sibling";
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);
            state.Indentation.PushIndent(2);

            Token token = AssertTokenizes<RenderedCommentToken>(state);

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new RenderedCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(4, 13)
                        ),
                        Value = " comment\n  first\n\n    second"
                    }
                )
            );
            Assert.That(state.Indentation.IndentCharacter, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 13)));
            Assert.That(source.Read(0, lineBreak.Length + 9).ToString(), Is.EqualTo(lineBreak + "  sibling"));
        }

        [TestCase("")]
        [TestCase("/")]
        [TestCase("/-")]
        [TestCase("//-")]
        [TestCase("//--")]
        [TestCase("/ comment")]
        [TestCase("-// comment")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonRenderedCommentToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<RenderedCommentToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void Tokenize_ShouldClosePreambleAtRenderedComment()
        {
            const string c_input = """
                // Rendered comment
                  Multiline content
                using System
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
                    Assert.That(tokens, Has.Length.EqualTo(4));
                    Assert.That(tokens[0], Is.TypeOf<RenderedCommentToken>());
                    Assert.That(tokens[1], Is.TypeOf<TagToken>());
                    Assert.That(((TagToken) tokens[1]).Value, Is.EqualTo("using"));
                    Assert.That(tokens[2], Is.TypeOf<StartTextToken>());
                    Assert.That(tokens[3], Is.TypeOf<TextToken>());
                }
            );
        }
    }

    [TestFixture]
    internal sealed class SilentCommentTokenTests : TokenTest
    {
        [TestCase("//- This comment is silent.", " This comment is silent.")]
        [TestCase("//-", "")]
        [TestCase("//--", "-")]
        public static void TryTokenize_ShouldReturnSilentCommentToken(string input, string value)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<SilentCommentToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new SilentCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, input.Length + 1)
                        ),
                        Value = value
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string c_comment = "//- comment";
            string input = c_comment + lineBreak + "p Next";
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<SilentCommentToken>(new LexerState(source));
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new SilentCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, c_comment.Length + 1)
                        ),
                        Value = " comment"
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_comment.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithCrLf")]
        public static void TryTokenize_ShouldReturnMultilineComment(string lineBreak)
        {
            string input = "//- comment" + lineBreak + "  first" + lineBreak + "    second" + lineBreak + "sibling";
            using SourceReader source = new(new StringReader(input));
            LexerState state = new(source);

            Token token = AssertTokenizes<SilentCommentToken>(state);

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new SilentCommentToken
                    {
                        SourceSpan = new
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(3, 11)
                        ),
                        Value = " comment\n  first\n    second"
                    }
                )
            );
            Assert.That(state.Indentation.IndentCharacter, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 11)));
            Assert.That(source.Read(0, lineBreak.Length + 7).ToString(), Is.EqualTo(lineBreak + "sibling"));
        }

        [TestCase("")]
        [TestCase("/")]
        [TestCase("//")]
        [TestCase("///")]
        [TestCase("/ comment")]
        [TestCase("-// comment")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonSilentCommentToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<SilentCommentToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }

        [Test]
        public static void Tokenize_ShouldKeepPreambleOpenAcrossSilentComments()
        {
            const string c_input = """
                //- Before imports
                  Ignored content
                using System
                //- Between imports
                  More ignored content
                using System.Linq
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
                    Assert.That(tokens, Has.Length.EqualTo(4));
                    Assert.That(tokens[0], Is.TypeOf<SilentCommentToken>());
                    Assert.That(tokens[1], Is.TypeOf<UsingToken>());
                    Assert.That(tokens[2], Is.TypeOf<SilentCommentToken>());
                    Assert.That(tokens[3], Is.TypeOf<UsingToken>());
                }
            );
        }
    }
}
