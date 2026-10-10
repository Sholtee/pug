/********************************************************************************
* TokenTests.Block.cs                                                           *
*                                                                               *
* Author: Denes Solti                                                           *
********************************************************************************/
using System;
using System.IO;

using NUnit.Framework;

namespace Pug.Lexer.Tests
{
    [TestFixture]
    internal sealed class BlockTokenTests : TokenTest
    {
        [TestCase("block content", "content", BlockMode.Replace)]
        [TestCase("append content", "content", BlockMode.Append)]
        [TestCase("prepend content", "content", BlockMode.Prepend)]
        [TestCase("block append content", "content", BlockMode.Append)]
        [TestCase("block prepend content", "content", BlockMode.Prepend)]
        [TestCase("block   content", "content", BlockMode.Replace)]
        [TestCase("block  append  content", "content", BlockMode.Append)]
        [TestCase("block  prepend  content", "content", BlockMode.Prepend)]
        [TestCase("block content  ", "content", BlockMode.Replace)]
        [TestCase("block content \t ", "content", BlockMode.Replace)]
        [TestCase("block content-name_1", "content-name_1", BlockMode.Replace)]
        [TestCase("block append", "append", BlockMode.Replace)]
        [TestCase("block prepend", "prepend", BlockMode.Replace)]
        [TestCase("block append \t ", "append", BlockMode.Replace)]
        [TestCase("block prepend \t ", "prepend", BlockMode.Replace)]
        [TestCase("block appendix", "appendix", BlockMode.Replace)]
        [TestCase("block prepended", "prepended", BlockMode.Replace)]
        public static void TryTokenize_ShouldReturnBlockToken(string input, string name, BlockMode mode)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            SourceLocation end = new(1, input.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That
                    (
                        token,
                        Is.EqualTo(new BlockToken
                        {
                            SourceSpan = new(null, new SourceLocation(1, 1), end),
                            Value = name,
                            Mode = mode
                        })
                    );
                    Assert.That(source.Location, Is.EqualTo(end));
                }
            );
        }

        [TestCase(" extra")]
        [TestCase("\textra")]
        [TestCase(" // comment")]
        [TestCase("// comment")]
        [TestCase("/other")]
        [TestCase("\rnext")]
        [TestCase(" \t\rnext")]
        [TestCase("\nnext")]
        [TestCase("\r\nnext")]
        public static void TryTokenize_ShouldStopAfterBlockName(string remainder)
        {
            const string c_block = "block content";
            using SourceReader source = new(new StringReader(c_block + remainder));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            SourceLocation end = new(1, c_block.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, remainder.Length).ToString(), Is.EqualTo(remainder));
                }
            );
        }

        [TestCase("\n")]
        [TestCase("\r\n")]
        public static void TryTokenize_ShouldConsumeTrailingWhitespace(string lineBreak)
        {
            const string c_block = "block content \t ";
            using SourceReader source = new(new StringReader(c_block + lineBreak));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            SourceLocation end = new(1, c_block.Length + 1);

            Assert.Multiple
            (
                () =>
                {
                    Assert.That(token.SourceSpan.End, Is.EqualTo(end));
                    Assert.That(source.Location, Is.EqualTo(end));
                    Assert.That(source.Read(0, lineBreak.Length).ToString(), Is.EqualTo(lineBreak));
                }
            );
        }

        [TestCase("")]
        [TestCase("block")]
        [TestCase("block ")]
        [TestCase("append")]
        [TestCase("append ")]
        [TestCase("prepend")]
        [TestCase("prepend ")]
        [TestCase("block\tcontent")]
        [TestCase("append\tcontent")]
        [TestCase("prepend\tcontent")]
        [TestCase("block \ncontent")]
        [TestCase("block /comment")]
        [TestCase("append /comment")]
        [TestCase("prepend /comment")]
        [TestCase("blocks content")]
        [TestCase("appendix content")]
        [TestCase("prepended content")]
        [TestCase("Block content")]
        [TestCase("Append content")]
        [TestCase("Prepend content")]
        [TestCase(" block content")]
        [TestCase("content")]
        public static void TryTokenize_ShouldRejectNonBlockToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<BlockToken>(CreateStateFor(source));
        }

        [Test]
        public static void WriteTo_ShouldRejectUnsupportedMode()
        {
            using StringWriter output = new();
            SourceLocation location = new(1, 1);
            BlockToken token = new()
            {
                SourceSpan = new
                (
                    null,
                    location,
                    location
                ),
                Value = "content",
                Mode = (BlockMode) int.MaxValue
            };

            Assert.Throws<NotSupportedException>(() => token.WriteTo(new TokenWriter(output)));
        }
    }
}
