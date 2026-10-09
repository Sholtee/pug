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
        [TestCase("block content  ", "content", BlockMode.Replace)]
        public static void TryTokenize_ShouldReturnBlockToken(string input, string name, BlockMode mode)
        {
            using SourceReader source = new(new StringReader(input));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new BlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, input.Length + 1)
                    ),
                    Value = name,
                    Mode = mode
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, input.Length + 1)));
            Assert.That(source.Peek(0), Is.EqualTo(-1));
        }

        [Test]
        public static void TryTokenize_ShouldStopAfterBlockName()
        {
            const string c_input = "block content extra";
            int tokenEnd = c_input.IndexOf(" extra", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new BlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, tokenEnd + 1)
                    ),
                    Value = "content",
                    Mode = BlockMode.Replace
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 6).ToString(), Is.EqualTo(" extra"));
        }

        [Test]
        public static void TryTokenize_ShouldStopBeforeInlineComment()
        {
            const string c_input = "block content // comment";
            int tokenEnd = c_input.IndexOf(" // comment", StringComparison.Ordinal);

            using SourceReader source = new(new StringReader(c_input));

            Token token = AssertTokenizes<BlockToken>(CreateStateFor(source));
            Assert.That(
                token,
                Is.EqualTo(new BlockToken
                {
                    SourceSpan = new
                    (
                        null,
                        new SourceLocation(1, 1),
                        new SourceLocation(1, tokenEnd + 1)
                    ),
                    Value = "content",
                    Mode = BlockMode.Replace
                }));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, tokenEnd + 1)));
            Assert.That(source.Read(0, 11).ToString(), Is.EqualTo(" // comment"));
        }

        [TestCase("")]
        [TestCase("block")]
        [TestCase("block ")]
        [TestCase("append")]
        [TestCase("append ")]
        [TestCase("prepend")]
        [TestCase("prepend ")]
        [TestCase("block\tcontent")]
        [TestCase("content")]
        public static void TryTokenize_ShouldRejectNonBlockToken(string input)
        {
            using SourceReader source = new(new StringReader(input));

            AssertRejects<BlockToken>(CreateStateFor(source));
            Assert.That(source.Location, Is.EqualTo(new SourceLocation(1, 1)));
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
