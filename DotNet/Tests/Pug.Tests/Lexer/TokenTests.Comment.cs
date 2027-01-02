/********************************************************************************
* TokenTests.Comment.cs                                                         *
*                                                                               *
* License: MIT (see LICENSE)                                                    *
********************************************************************************/
using System.IO;
using System.Linq;

using Moq;
using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Properties;

    [TestFixture]
    internal sealed class CommentTokenTests : TokenTest
    {
        [TestCase("// This comment is rendered.", " This comment is rendered.", true)]
        [TestCase("//", "", true)]
        [TestCase("///", "/", true)]
        [TestCase("//- This comment is silent.", " This comment is silent.", false)]
        [TestCase("//-", "", false)]
        [TestCase("//--", "-", false)]
        public static void TryTokenize_ShouldReturnComment(string input, string value, bool isRendered)
        {
            using SourceReader source = new(new StringReader(input));
            Mock<IStringBuilderPool> pool = new(MockBehavior.Strict);

            Token token = AssertTokenizes<CommentToken>
            (
                CreateStateFor(source, stringBuilderPool: pool.Object)
            );
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new CommentToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, input.Length + 1)
                        ),
                        IsRendered = isRendered,
                        Value = value
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
            pool.VerifyNoOtherCalls();
        }

        [TestCase("// comment", "\n", true)]
        [TestCase("// comment", "\r\n", true)]
        [TestCase("//- comment", "\n", false)]
        [TestCase("//- comment", "\r\n", false)]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string comment, string lineBreak, bool isRendered)
        {
            using SourceReader source = new
            (
                new StringReader(comment + lineBreak + "p Next")
            );

            Token token = AssertTokenizes<CommentToken>(CreateStateFor(source));
            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new CommentToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(1, comment.Length + 1)
                        ),
                        IsRendered = isRendered,
                        Value = " comment"
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, comment.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldReturnMultilineComment_WithCrLf")]
        public static void TryTokenize_ShouldReturnMultilineComment(string lineBreak)
        {
            using SourceReader source = new
            (
                new StringReader("// comment" + lineBreak + "    first" + lineBreak + lineBreak + "      second" + lineBreak + "  sibling")
            );
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);
            state.Indentation.PushIndent(2);

            Token token = AssertTokenizes<CommentToken>(state);

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new CommentToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(4, 13)
                        ),
                        IsRendered = true,
                        Value = " comment\n  first\n\n    second"
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(4, 13)));
            Assert.That(source.Read(0, lineBreak.Length + 9).ToString(), Is.EqualTo(lineBreak + "  sibling"));
            pool.Verify();
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldReturnTopLevelMultilineComment(string lineBreak)
        {
            using SourceReader source = new
            (
                new StringReader("//- comment" + lineBreak + "  first" + lineBreak + "    second" + lineBreak + "sibling")
            );
            LexerState state = CreateStateFor(source);

            Token token = AssertTokenizes<CommentToken>(state);

            Assert.That
            (
                token,
                Is.EqualTo
                (
                    new CommentToken
                    {
                        SourceSpan = new SourceSpan
                        (
                            null,
                            new SourceLocation(1, 1),
                            new SourceLocation(3, 11)
                        ),
                        IsRendered = false,
                        Value = " comment\n  first\n    second"
                    }
                )
            );
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(3, 11)));
            Assert.That(source.Read(0, lineBreak.Length + 7).ToString(), Is.EqualTo(lineBreak + "sibling"));
        }

        [Test]
        public static void TryTokenize_ShouldReturnBufferAfterIndentationError()
        {
            using SourceReader source = new
            (
                new StringReader("// first\n  second\n \tbad")
            );
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            Diagnostic error = AssertReportsError<CommentToken>(state);

            Assert.That(error.Code, Is.EqualTo("PUG002"));
            pool.Verify();
        }

        [Test]
        public static void TryTokenize_ShouldReturnBufferAfterSourceFailure()
        {
            IOException failure = new();
            Mock<TextReader> reader = CreateFailingReader("// first\n  second\n ", failure);
            using SourceReader source = new(reader.Object, leaveOpen: true);
            Mock<IStringBuilderPool> pool = CreatePool();
            LexerState state = CreateStateFor(source, stringBuilderPool: pool.Object);

            IOException actual = Assert.Throws<IOException>
            (
                () => TryTokenize<CommentToken>(state)
            )!;

            Assert.That(actual, Is.SameAs(failure));
            pool.Verify();
        }

        [TestCase("//", "\n")]
        [TestCase("//", "\r\n")]
        [TestCase("//-", "\n")]
        [TestCase("//-", "\r\n")]
        public static void TryTokenize_ShouldPreserveLongMultilineContent(string prefix, string lineBreak)
        {
            string content = new('x', 8192);
            using SourceReader source = new(new StringReader(prefix + " comment" + lineBreak + "  " + content + lineBreak + "p Next"));

            CommentToken token = (CommentToken) AssertTokenizes<CommentToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.Value, Is.EqualTo(" comment\n  " + content));
                    Assert.That(token.SourceSpan.End, Is.EqualTo(new SourceLocation(2, content.Length + 3)));
                    Assert.That(source.Read(0, lineBreak.Length + 6).ToString(), Is.EqualTo(lineBreak + "p Next"));
                }
            );
        }

        [TestCase("//", "\n", "\n")]
        [TestCase("//", "\r\n", "\n")]
        [TestCase("//", "\n \t", "\n \t")]
        [TestCase("//-", "\n", "\n")]
        [TestCase("//-", "\r\n", "\n")]
        [TestCase("//-", "\n \t", "\n \t")]
        public static void TryTokenize_ShouldPreserveTrailingBlankLine(string prefix, string suffix, string expectedSuffix)
        {
            using SourceReader source = new(new StringReader(prefix + " comment" + suffix));

            CommentToken token = (CommentToken) AssertTokenizes<CommentToken>(CreateStateFor(source));

            Assert.That(token.Value, Is.EqualTo(" comment" + expectedSuffix));
        }

        [TestCase("//", "  child")]
        [TestCase("//", "\tchild")]
        [TestCase("//-", "  child")]
        [TestCase("//-", "\tchild")]
        public static void TryTokenize_ShouldLeaveIndentationUnset(string prefix, string content)
        {
            using SourceReader source = new(new StringReader(prefix + " comment\n" + content));
            LexerState state = CreateStateFor(source);

            AssertTokenizes<CommentToken>(state);

            Assert.That(state.Indentation.IndentCharacter, Is.Null);
        }

        [TestCase("//", " \tchild", 2)]
        [TestCase("//", "  valid\n\t child", 3)]
        [TestCase("//-", " \tchild", 2)]
        [TestCase("//-", "  valid\n\t child", 3)]
        public static void TryTokenize_ShouldReportMixedIndentation(string prefix, string content, int line)
        {
            using SourceReader source = new(new StringReader(prefix + " comment\n" + content));

            Diagnostic error = AssertReportsError<CommentToken>(CreateStateFor(source));

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(error.Message, Is.EqualTo(Resources.IndentToken_MixedIndentation));
                    Assert.That(error.Code, Is.EqualTo("PUG002"));
                    Assert.That(error.Location, Is.EqualTo(new SourceLocation(line, 2)));
                    Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
                }
            );
        }

        [TestCase("")]
        [TestCase("/")]
        [TestCase("/-")]
        [TestCase("/ comment")]
        [TestCase("-// comment")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectOtherInput(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<CommentToken>(CreateStateFor(source));
        }

        [Test]
        public static void Tokenize_ShouldClosePreambleAfterRenderedComment()
        {
            const string c_input = """
                // Rendered comment
                  Multiline content
                using System
                """;

            using SourceReader source = new(new StringReader(c_input));

            string[] expected = ["using"];
            Assert.That
            (
                Tokenize(source).OfType<TagToken>().Select(static token => token.Value),
                Is.EqualTo(expected)
            );
        }

        [Test]
        public static void Tokenize_ShouldKeepPreambleOpenAfterSilentComment()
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

            string[] expected = ["System", "System.Linq"];
            Assert.That
            (
                Tokenize(source).OfType<UsingToken>().Select(static token => token.Value.ToString()),
                Is.EqualTo(expected)
            );
        }
    }
}
