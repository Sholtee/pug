/********************************************************************************
* TokenTests.Comment.cs                                                         *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System.IO;

using NUnit.Framework;

namespace Pug.Tokenizer.Tests
{
    using Internals;

    [TestFixture]
    internal sealed class CommentTokenTests
    {
        [TestCase("// This comment is rendered.", " This comment is rendered.", true)]
        [TestCase("//- This comment is silent.", " This comment is silent.", false)]
        [TestCase("//", "", true)]
        [TestCase("//-", "", false)]
        [TestCase("///", "/", true)]
        [TestCase("//--", "-", false)]
        public static void TryTokenize_ShouldReturnCommentToken(string input, string value, bool isRendered)
        {
            SourceReader source = new(new StringReader(input));

            Assert.That(CommentToken.TryTokenize(source, out Token? token), Is.True);
            Assert.That(
                token,
                Is.EqualTo(new CommentToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, input.Length + 1),
                    Value = value,
                    IsRendered = isRendered
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [TestCase("\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithLf")]
        [TestCase("\r\n", TestName = "TryTokenize_ShouldStopBeforeLineBreak_WithCrLf")]
        public static void TryTokenize_ShouldStopBeforeLineBreak(string lineBreak)
        {
            const string comment = "// comment";
            string input = comment + lineBreak + "p Next";
            SourceReader source = new(new StringReader(input));

            Assert.That(CommentToken.TryTokenize(source, out Token? token), Is.True);
            Assert.That(
                token,
                Is.EqualTo(new CommentToken
                {
                    Start = new Location(1, 1),
                    End = new Location(1, comment.Length + 1),
                    Value = " comment",
                    IsRendered = true
                }));
            Assert.That(source.Location, Is.EqualTo(new Location(1, comment.Length + 1)));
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
            SourceReader source = new(new StringReader(input));

            Assert.That(CommentToken.TryTokenize(source, out Token? token), Is.False);
            Assert.That(token, Is.Null);
            Assert.That(source.Location, Is.EqualTo(new Location(1, 1)));
            Assert.That(source.Read(0, input.Length).ToString(), Is.EqualTo(input));
        }
    }
}
