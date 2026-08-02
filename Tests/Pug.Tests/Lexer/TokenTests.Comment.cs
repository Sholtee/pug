/********************************************************************************
* TokenTests.Comment.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class CommentTokenTests : TokenTest
    {
        [TestCase("// This comment is rendered.", " This comment is rendered.", true)]
        [TestCase("//- This comment is silent.", " This comment is silent.", false)]
        [TestCase("//", "", true)]
        [TestCase("//-", "", false)]
        [TestCase("///", "/", true)]
        [TestCase("//--", "-", false)]
        public static void TryTokenize_ShouldReturnCommentToken(string input, string value, bool isRendered)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<CommentToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CommentToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, input.Length + 1),
                    Value = value,
                    IsRendered = isRendered
                }));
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

            Token token = AssertTokenizes<CommentToken>(new LexerState(source));
            Assert.That(
                token,
                Is.EqualTo(new CommentToken
                {
                    Document = null,
                    Start = new SourceLocation(1, 1),
                    End = new SourceLocation(1, c_comment.Length + 1),
                    Value = " comment",
                    IsRendered = true
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, c_comment.Length + 1)));
            Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
        }

        [TestCase("")]
        [TestCase("/")]
        [TestCase("/-")]
        [TestCase("/ comment")]
        [TestCase("-// comment")]
        [TestCase("text")]
        public static void TryTokenize_ShouldRejectNonCommentToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<CommentToken>(new LexerState(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
